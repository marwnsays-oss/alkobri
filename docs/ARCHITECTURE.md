# Architecture

## Roles

| Role | Runs where | Job |
| --- | --- | --- |
| Host | Windows 10/11 x64, `alkobri.exe` | Captures the screen, injects input, shows consent prompts, runs the encryption endpoint. |
| Viewer | Browser on the operator machine | Renders frames, sends input, stores the operator identity key. |
| Controller | Node process on the operator machine | Same protocol without a browser, exposes a JSON API on loopback. |
| Relay | Cloudflare Worker + Durable Object | Routes handshake messages and encrypted frames between host and viewer. |
| Keeper | Cloudflare Worker + Durable Object | Holds the operator's side of a session between requests. |

## Trust boundaries

1. Host to relay: TLS WebSocket. Payload is already encrypted.
2. Relay to operator: TLS WebSocket. Payload is already encrypted.
3. Operator to keeper: HTTPS with an HMAC-signed command envelope.
4. Operator process to controller API: loopback plus a bearer token.
5. Viewer page to its static server: loopback only, served by `viewer/serve-local.mjs`.

The relay is the only component that talks to both ends, and it is built to keep working
while being unable to read anything it forwards.

## Connection, pairing and session flow

1. **Host registers.** The host opens `wss://<relay>/ws/room/<roomId>?role=host` and sends a
   `host_register` message signed with its identity key. The Durable Object stores the room
   id, the host peer id (SHA-256 of the host public key), the host public key and whether
   pairing is open.
2. **Challenge.** A viewer connects with `role=viewer` and asks the host for a challenge. The
   host answers with `host_challenge`, carrying a challenge id, a 16-byte host nonce, both
   public keys and an expiry. Challenge requests are rate limited per client IP.
3. **Pair request.** The viewer derives a pair token from the pairing code shown on the
   Windows machine and sends `pair_request`, binding the challenge id, both nonces, both
   public keys and a viewer label through HMAC-SHA256.
4. **Local confirmation.** The host verifies the token, computes a 6-digit SAS from the room
   id, both nonces and both public keys, shows it on the Windows screen, and waits for the
   local user to compare it and approve. Approval has a 45 second window. On approval the
   host sends a signed `pair_confirm` and the viewer pins the host peer id.
5. **Session.** The viewer sends `session_request` with a fresh challenge and its ephemeral
   ECDH key. The host asks for local approval, then answers `session_approved` with a session
   id, its own ephemeral key and, when present, the DTLS fingerprint of the peer connection.
6. **Keys.** Both sides derive the session keys and start exchanging frames.
7. **Transport upgrade.** Either side can propose a WebRTC data channel through signed
   `webrtc_signal` envelopes. On success the session cipher advances its epoch and continues
   over the data channel. If the channel drops, traffic returns to the relay WebSocket on a
   new epoch.
8. **Teardown.** `session_end` or a socket close invalidates the session. A reconnect starts
   again from step 5.

## Relay internals

`worker/src/index.mjs` is the Worker entry point:

- `GET /health` returns a small JSON status.
- `GET /ws/room/<roomId>?role=host|viewer` upgrades to a WebSocket. Room ids must match
  `^[A-Za-z0-9_-]{16,44}$`; roles must be `host` or `viewer`.
- If `RELAY_TOKEN` is set as a Worker secret, the upgrade must offer the subprotocol
  `alkobri.v1` plus `tok.<token>`. The comparison is constant time and the server echoes back
  only `alkobri.v1`, so the token never appears in the response.
- Everything else returns 404. No HTML or JavaScript is served from the cloud.

`RoomDurableObject` keeps state in SQLite (`room_owner`, `rate_limits`) and in WebSocket
attachments, using the hibernation API (`ctx.acceptWebSocket`, `webSocketMessage`,
`webSocketClose`, `webSocketError`). It holds no timers, so the object can be evicted from
memory while idle and rebuild itself from storage and attachments when a message arrives. A
protocol level text `ping` is answered by the edge with `pong` without waking the object.

`worker/src/room-do-logic.mjs` holds the routing logic:

- Sockets are tagged by role so a waking object can find the host or one specific viewer.
- Signature verification uses the identity public key stored in `room_owner`; messages
  outside a 120 second clock skew window are rejected.
- Pairing attempts are limited to 5 per client key per 10 minute window.

## Keeper

`keeper/` is a second Worker on the same account with a service binding to `alkobri-relay`.
It exists so a headless operator can hold a session without keeping a process connected.

- Secrets: `KEEPER_IDENTITY_JWK` (P-256 identity key) and `KEEPER_CMD_SECRET` (HMAC key).
  `keeper/gen-secrets.mjs` generates both into files and prints nothing.
- Every request is signed. Headers `x-seq`, `x-ts`, `x-sig`, where
  `x-sig = HMAC-SHA256(secret, "<seq>.<ts>.<path>.<sha256hex(body)>")`. The sequence must
  increase, so a captured request cannot be replayed.
- Routes: `/health`, `/connect`, `/pair`, `/session`, `/click`, `/move`, `/down`, `/up`,
  `/drag`, `/wheel`, `/key`, `/type`, `/batch`, `/shot`, `/state`, `/end`, plus a file
  transfer set: `/fs/list`, `/fs/stat`, `/fs/read`, `/fs/put-begin`, `/fs/put-part`,
  `/fs/put-commit`, `/fs/put-abort`.
- `keeper/index.js` is the deployed bundle. It contains the keeper worker plus the shared
  modules from `proto/`; the readable sources of those modules are in `proto/`.

## Controller

`controller/alkobri-controller.mjs` is a headless client for machines without a browser.

- Keeps an identity key (from `--identity-seed-file` or generated) and the pinned host in a
  state file, default `~/.alkobri-controller.json`.
- Sends a heartbeat once a second so the relay session stays warm.
- Composes incoming tiles into a PNG and serves it.
- Listens only on `127.0.0.1` and requires a bearer token, written to
  `~/.alkobri-controller.token` with mode 600.
- Routes: `GET /state`, `GET /screenshot.png`, and `POST` `/connect`, `/pair`, `/session`,
  `/click`, `/move`, `/drag`, `/wheel`, `/batch`, `/key`, `/type`, `/end`.
- It has no way to bypass the host's local approval. The consent step happens on Windows.

## Viewer

`viewer/` is plain ES modules, no build step.

- `serve-local.mjs` serves `viewer/` and `proto/` from `127.0.0.1` (default port 8788,
  override with `ALKOBRI_VIEWER_PORT`). It refuses paths outside those directories.
- `index.html` sets a content security policy: `default-src 'self'`, `script-src 'self'`,
  `connect-src ws: wss:`, `object-src 'none'`, `base-uri 'none'`.
- `app.mjs` owns the canvas, an offscreen buffer for tile compositing, the cursor overlay,
  input capture and the `window.alkobriAgent` API used by automated clients.
- `idb-keystore.mjs` stores a non-extractable ECDSA P-256 identity and the paired rooms in
  IndexedDB (database `alkobri_trusted_viewer_v1`), with an in-memory fallback for tests.
- `webrtc-upgrade.mjs` negotiates the data channel, verifies the SDP fingerprint against the
  fingerprint the host signed, advances the cipher epoch on switch and falls back to the
  relay when the channel closes.

Pointer coordinates are mapped twice: canvas position to captured pixel, then captured pixel
to Win32 absolute coordinates in the `0..65535` virtual desktop space, with half pixel
rounding so integer division in the input stack does not shift the click by a pixel.

## Protocol models

`proto/` doubles as a set of deterministic models that can be tested without Windows or
Cloudflare:

- `relay-do-core.mjs` models the Durable Object logic in memory.
- `host-session-fsm.mjs` models the host state machine: idle start, pairing with TTL and
  strike lock, local approval for every session, revocation, instant stop, input execution.
- `sendinput-guard-sim.mjs` models `SendInput` return value inspection, compensating releases
  and partial rollback, plus a shared input ledger.
- `local-relay-server.mjs` runs the same room logic over `ws://127.0.0.1:8787` so the host
  app and a viewer can be tested without deploying anything.
