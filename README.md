# AlKobri (الكوبري)

Self-hosted, end-to-end encrypted remote screen control for Windows.

An operator on one side sees a Windows desktop and sends mouse and keyboard input. The
Windows machine on the other side asks its own user for consent before anything happens,
and every byte that crosses the network is encrypted on both ends. The only hosted piece
is a Cloudflare Worker that relays ciphertext and never holds a key.

The project is meant for the case where an assistant, a technician or a family member
needs to drive a Windows machine that its owner has explicitly handed over, without
handing over the machine to a third-party service.

## What it does

- **Live screen** from the Windows host to a browser canvas or a headless client, sent as
  compressed tiles and decoded locally.
- **Input**: clicks, double clicks, right clicks, drags, wheel, key chords and unicode text,
  each acknowledged by the host with a status code.
- **Consent on the machine itself**: the first pairing shows a 6-digit code on the Windows
  screen that the operator has to read back, and the host app has a stop bar that ends the
  session immediately.
- **End-to-end encryption**: ECDH P-256 key agreement, HKDF-SHA256 key derivation,
  AES-256-GCM per direction with monotonic sequence numbers and transport epoch fencing.
- **Self-hosted relay**: the relay runs on the user's own free Cloudflare account, so there
  is no shared broker and no account to trust beyond Cloudflare itself.
- **Optional WebRTC path**: the session can upgrade from the relay WebSocket to a direct
  peer-to-peer data channel with signed signalling and DTLS fingerprint pinning, and falls
  back to the relay if the direct path drops.

## How it fits together

```
 Windows machine                        Your Cloudflare account              Operator side
+--------------------------+           +----------------------------+       +---------------------------+
| host app (alkobri.exe)   |    WSS    | alkobri-relay              |  WSS  | viewer/     browser UI    |
|  screen capture          |<--------->|  Worker + Room Durable     |<----->| controller/ headless API  |
|  input injection         |  cipher-  |  Object                    |       | keeper/     session state |
|  local consent prompts   |  text     |  forwards bytes, no keys   |       | proto/      protocol impl |
|  AES-256-GCM endpoint    |           |  rate limits per IP        |       | AES-256-GCM endpoint      |
+--------------------------+           +----------------------------+       +---------------------------+
```

The relay only ever sees ciphertext plus the metadata it needs to route: a room id, the
role of each socket (host or viewer), connection IPs and timing. Keys are derived between
the two endpoints.

## Components

| Path | Role |
| --- | --- |
| `worker/` | Cloudflare Worker and SQLite-backed Durable Object. Terminates the WebSocket, keeps per-room state and rate limits, relays signed handshake messages and encrypted frames. |
| `keeper/` | A second Worker that keeps the operator's side of the session alive between requests, so a headless operator does not have to hold a socket open. Command API is HMAC signed. |
| `controller/` | Headless Node client. Connects, pairs, keeps the session warm, composes tiles into a PNG and exposes a small token-protected JSON API on `127.0.0.1`. |
| `viewer/` | Local browser UI served from `127.0.0.1`: canvas view, input controls, IndexedDB key store, WebRTC upgrade. |
| `proto/` | Protocol reference implementation: crypto, canonical transcripts, binary frame codec, host session state machine, relay core, input guard model, local relay for testing. |
| `docs/` | Architecture, protocol, security model, deployment and host app notes. |

## Requirements

- Node.js 22.12 or newer.
- A Cloudflare account on the free plan (Workers, Durable Objects, `workers.dev` subdomain).
- Windows 10 or 11 x64 for the host side.
- A modern Chromium-based browser if you use the viewer.

## Quickstart

1. **Install dependencies**

   ```bash
   npm install
   ```

2. **Deploy the relay** to your own Cloudflare account

   ```bash
   cd worker
   npx wrangler deploy
   ```

   Wrangler prints the deployed URL, for example
   `https://alkobri-relay.<your-subdomain>.workers.dev`. The host app connects to
   `wss://alkobri-relay.<your-subdomain>.workers.dev`.

3. **Deploy the keeper** (optional, needed for the headless controller)

   ```bash
   cd ../keeper
   node gen-secrets.mjs ~/.alkobri-keeper-secrets
   npx wrangler secret put KEEPER_IDENTITY_JWK   < ~/.alkobri-keeper-secrets/KEEPER_IDENTITY_JWK.json
   npx wrangler secret put KEEPER_CMD_SECRET     < ~/.alkobri-keeper-secrets/KEEPER_CMD_SECRET.txt
   npx wrangler deploy
   ```

   `gen-secrets.mjs` writes both secrets to files and prints nothing. Keep those files out
   of the repository; `.gitignore` already covers them.

4. **Run an operator client**

   Browser viewer:

   ```bash
   node viewer/serve-local.mjs        # http://127.0.0.1:8788/viewer/index.html
   ```

   Headless controller:

   ```bash
   node controller/alkobri-controller.mjs --port 8790
   # API token is written to ~/.alkobri-controller.token (mode 600)
   ```

5. **Pair once, then connect**

   Open the host app on the Windows machine, generate a pairing code there, and give the
   code to the operator client together with the room id. Both sides show the same 6-digit
   code; approving it on the Windows machine is what creates the pairing. After that a
   session can be requested again, and the host app still shows its own stop bar.

   With the keeper deployed:

   ```bash
   export KEEPER_URL=https://alkobri-keeper.<your-subdomain>.workers.dev
   export KEEPER_CMD_SECRET_FILE=~/.alkobri-keeper-secrets/KEEPER_CMD_SECRET.txt
   node keeper/keeper-client.mjs /connect '{"roomId":"<ROOM_ID>"}'
   node keeper/keeper-client.mjs /pair    '{"pairSecret":"<PAIRING_CODE>"}'
   ```

## Security model

Short version, with the full version in [`docs/SECURITY-MODEL.md`](docs/SECURITY-MODEL.md):

- The relay is treated as untrusted. It routes ciphertext and can refuse service, but it
  cannot read frames or forge input without the session keys.
- Pairing is bound to both public keys through an HMAC over the pairing code, and the
  result is confirmed by a 6-digit code shown on the Windows machine.
- Frames are AES-256-GCM with a 14-byte associated-data header (direction, epoch,
  sequence), so replayed, reordered or cross-transport packets are rejected.
- The host state machine in `proto/host-session-fsm.mjs` requires local approval, expires
  pairing invitations after five minutes, locks after three failed attempts, and
  invalidates a session on disconnect.
- Input commands are validated and bounded: coordinates are checked against the captured
  screen, open-ended key or button holds are refused, and a partially applied batch is
  rolled back.
- The relay can require a shared token on the WebSocket subprotocol, and rate limits
  pairing attempts per client IP.

What this does **not** protect against: a compromised Windows machine, a compromised
operator machine, a malicious host build, or someone who has physical access to the
Windows box during a session. The Windows host is distributed as a compiled binary, so its
behaviour cannot be audited from this repository.

## Repository layout

```
.
├── controller/   headless operator client (Node)
├── docs/         architecture, protocol, security, deployment, host app
├── host/         Windows host app (C#, .NET Framework 4.8)
├── keeper/       Cloudflare Worker that holds the operator session
├── proto/        protocol reference implementation and local test relay
├── viewer/       local browser UI
├── worker/       Cloudflare Worker relay + Durable Object
├── LICENSE
└── package.json
```

## Status and limitations

- Protocol version 1. The reference implementation is complete enough to pair, stream and
  drive a host, and the host state machine, relay core and input guard also ship as
  deterministic models with their edge cases spelled out.
- `keeper/index.js` is a prebuilt bundle of the keeper worker together with the shared
  `proto/` modules, which is what Wrangler deploys. The readable sources of those modules
  live in `proto/`.
- The Windows host application source is in [`host/`](host/) and builds with
  `dotnet build -c Release`. See [`docs/HOST-APP.md`](docs/HOST-APP.md).
- No third-party security audit.

## Responsible use

This is remote administration software. Use it only on machines you own or are explicitly
authorized to control, and keep the consent prompts in place. Removing the local approval
step turns a support tool into a backdoor.

## License

MIT. See [`LICENSE`](LICENSE).
