# Security model

## What the system protects

- The contents of the Windows screen.
- Every mouse and keyboard command sent to it.
- The operator's identity key and the paired host list.
- The pairing code, which is the only short secret in the flow.

## Who can attack, and what they can do

| Adversary | Position | What they can try |
| --- | --- | --- |
| Relay operator (including Cloudflare) | Sees every packet and connection | Read frames, drop or reorder them, swap handshake messages, refuse service |
| Network attacker | Between either endpoint and the relay | Same as above, plus traffic analysis |
| Someone with the pairing code | Holds the code for five minutes | Start a pairing, still needs local approval on the Windows screen |
| Malware on either machine | Inside an endpoint | Everything that endpoint can do |
| Someone with the Cloudflare account | Can redeploy relay or keeper | Change the code that runs, not read frames without the session keys |

## How each risk is handled

**Reading frames.** Keys are derived between the two endpoints with ephemeral ECDH P-256 and
HKDF-SHA256, with the session id in the HKDF info string. The relay never receives key
material. Relayed frames are AES-256-GCM ciphertext.

**Handshake tampering.** Every handshake message is signed over a length prefixed transcript
with a domain separation prefix (`ALKOBRI-SIG-v1`). The host identity key signs
`host_register`, `host_challenge`, `pair_confirm` and `session_approved`; the viewer identity
key signs `pair_request` and `session_request`. A modified message fails signature
verification.

**Public key substitution.** The pair token HMAC covers the challenge id and both public
keys, so a relay that swaps a key invalidates the token. The 6-digit SAS is computed from
the room id, both nonces and both public keys, so a substituted key also changes the code
the Windows user is asked to compare.

**Replay and reordering.** Each direction has a monotonic 64-bit sequence carried in the
associated data and in the IV. The sequence never resets, including after a transport
switch, which rules out nonce reuse. The epoch in the associated data fences a retired
transport, so a delayed packet from the old path is rejected. Receive state advances only
after the tag verifies, so a forged packet cannot desynchronise the receiver.

**Pairing brute force.** Pairing invites expire after five minutes, a wrong token three times
locks the invite, and the relay limits pairing attempts to five per client key per ten
minutes. The Windows side is the one that must approve, so guessing the code is not enough.

**Unwanted sessions.** `proto/host-session-fsm.mjs` requires local approval for a session,
not only for the first pairing, and a disconnect invalidates the session so a reconnect
needs a fresh challenge and a fresh approval. Revocation removes the paired peer entirely.
The stop path (`stopImmediately`) closes sockets and refuses further frames.

**Runaway input.** Input is validated before it leaves the operator: coordinates must be in
bounds, open-ended holds are refused, and a batch must pair every press with a release. The
input guard inspects the `SendInput` return value and sends compensating releases when only
part of a batch landed. Windows UIPI blocks are reported back as `BLOCKED_BY_UIPI` rather
than silently ignored.

**Operator API exposure.** The controller listens on `127.0.0.1` only and requires a bearer
token written to a file with mode 600. The viewer is served from loopback only, and its page
carries a content security policy that allows scripts from itself and connections only to
`ws:` and `wss:`.

**Keeper command forgery.** Keeper commands are HMAC signed over sequence, timestamp, path
and body hash, and the sequence must increase, so an intercepted request cannot be replayed.
The keeper identity key is a P-256 JWK held as a Worker secret.

**Relay abuse.** An optional `RELAY_TOKEN` secret requires a matching token on the WebSocket
subprotocol. Room ids are 16 to 44 characters of random material, so they are not guessable
in practice, and the relay serves no web content.

## What this does not protect against

- **The Windows binary.** The host application is distributed as a compiled executable and is
  not built from this repository. Its behaviour cannot be checked from the source here. Treat
  it as you would any closed binary: verify where you got it, and prefer to build your own.
- **A compromised endpoint.** Malware with the same rights as the host app can read the screen
  and inject input directly. Encryption does not help there.
- **Physical access during a session.** Someone at the Windows machine can click stop, or use
  the machine themselves. That is a feature, not a flaw.
- **Metadata.** The relay learns room ids, connection IPs, timing and traffic volume. It does
  not learn screen content, but it can tell that a session is happening.
- **Cloudflare account compromise.** Whoever controls the account can deploy different code
  to the relay and the keeper. They still lack the session keys for past traffic, but they can
  change what future traffic does. Protect the account with a strong password and 2FA.
- **No audit.** This code has not been reviewed by a third party.

## Operating guidance

- Use a Cloudflare account dedicated to this, with 2FA.
- Set `RELAY_TOKEN` so a stranger who learns the relay URL still cannot open a socket.
- Keep `KEEPER_IDENTITY_JWK`, `KEEPER_CMD_SECRET` and `~/.alkobri-controller.token` out of
  version control and out of chat. `.gitignore` covers the usual file names.
- Rotate `KEEPER_CMD_SECRET` by generating a new one and setting it again with
  `wrangler secret put`.
- Share a room id only with the operator who should use it, and revoke pairings you no longer
  need.
- End sessions explicitly. Closing the host app ends everything at once.
