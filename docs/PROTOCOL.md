# Protocol

Version 1. Multi-byte integers are big endian. Binary fields inside JSON messages are
base64url encoded.

## Layers

1. Relay channel: WebSocket at `wss://<relay>/ws/room/<roomId>?role=host|viewer`.
2. Handshake messages: JSON text frames, each carrying a signature over a canonical byte
   transcript.
3. Session frames: binary frames, each encrypted with AES-256-GCM.

## Canonical transcripts

Every signed message signs a length prefixed transcript:

```
ASCII("ALKOBRI-SIG-v1\0") || ASCII("<msgType>\0") || for each field: uint32_be(len) || bytes
```

Length prefixing removes delimiter collisions and JSON key order ambiguity, so independent
implementations produce the same bytes. Signatures are ECDSA P-256 over SHA-256 in IEEE
P1363 form.

Layouts defined in `proto/transcript.mjs`:

| Transcript | Fields, in order |
| --- | --- |
| `host_register` | v u8, roomId, hostPubSpki, pairingOpen u8, tsMs u64 |
| `host_challenge` | v u8, roomId, challengeId, nonceH (16 bytes), hostPubSpki, viewerPubSpki, expiresAtMs u64 |
| `pair_request` | v u8, roomId, challengeId, nonceH (16), nonceV (16), hostPubSpki, viewerPubSpki, viewerLabel, pairTokenHmac (32) |
| `pair_confirm` | v u8, roomId, challengeId, hostPubSpki, viewerPubSpki, sas6Digits |
| `session_request` | v u8, roomId, challengeId, nonceH (16), nonceV (16), hostPubSpki, viewerPubSpki, viewerEphemEcdhSpki |
| `session_approved` | v u8, roomId, sessionId, challengeId, nonceH (16), nonceV (16), hostPubSpki, viewerPubSpki, viewerEphemEcdhSpki, hostEphemEcdhSpki, dtlsFpSha256 |
| `webrtc_signal` | v u8, sessionId, signalSeq u32, kind, payloadJson |
| `session_end` | v u8, sessionId, reasonCode, tsMs u64 |
| `sas_v1` | roomId, nonceH (16), nonceV (16), hostPubSpki, viewerPubSpki |

## Pairing

The host shows a one-time pairing code on the Windows screen. The viewer derives the pair
token from it:

```
pairTokenHmac = HMAC-SHA256(
  ASCII("ALKOBRI-PAIR-TOKEN-v1\0") ||
  uint32_be(len(challengeId))   || challengeId   ||
  uint32_be(len(hostPubSpki))   || hostPubSpki   ||
  uint32_be(len(viewerPubSpki)) || viewerPubSpki,
  pairingCode)
```

The HMAC input binds the challenge id and both public keys, so a pair token cannot be moved
to another challenge or another key pair.

The short authentication string is 6 decimal digits taken from SHA-256 over the `sas_v1`
transcript. Both sides display it and the Windows user compares them before approving. A
relay that swapped public keys would make the two screens show different codes.

## Session keys

```
shared   = ECDH_P256(ephemeralPrivate, peerEphemeralPublic)
salt     = nonceH || nonceV
h2v      = HKDF-SHA256(shared, salt, info = "alkobri-v1-h2v:<sessionId>", 36 bytes)
v2h      = HKDF-SHA256(shared, salt, info = "alkobri-v1-v2h:<sessionId>", 36 bytes)
```

Each direction yields a 32-byte AES-256 key followed by a 4-byte IV prefix.

## Encrypted packet

```
wire = aad(14) || ciphertext || tag(16)
```

Associated data, 14 bytes:

| Offset | Size | Field |
| --- | --- | --- |
| 0 | 1 | protocol version (1) |
| 1 | 1 | direction: 0x01 host to viewer, 0x02 viewer to host |
| 2 | 4 | epoch, uint32 |
| 6 | 8 | sequence, uint64 |

Initialization vector, 12 bytes: the direction's 4-byte IV prefix followed by the 64-bit
sequence.

The sequence is monotonic for the whole session and never resets, including across a
transport switch, so a nonce is never reused. A packet whose epoch is below the current
receive epoch is rejected with `E_STALE_EPOCH`. Receive state (epoch, highest sequence) is
updated only after the authentication tag verifies.

## Inner frame types

| Type | Name | Layout |
| --- | --- | --- |
| 0x01 | `SCREEN_META` | 21 bytes: type, frameId u32, originX i32, originY i32, captureW u16, captureH u16, dpiPercent u16, monitorIdx u8, codec u8 |
| 0x02 | `FRAME_TILES` | 10-byte header: type, frameId u32, chunkIdx u8, chunkTotal u8, flags u8 (bit 0 keyframe), tileCount u16; then per tile: x u16, y u16, w u16, h u16, len u32, data |
| 0x03 | `CURSOR_POS` | 6 bytes: type, x u16, y u16, visible u8 |
| 0x04 | `PING` | 9 bytes: type, timestamp u64 |
| 0x05 | `PONG` | 13 bytes: type, echoed timestamp u64, host queue depth u32 |
| 0x06 | `INPUT_ACK` | 10 bytes: type, cmdId u32, status u8, insertedCount u16, expectedCount u16 |
| 0x10 | `INPUT_CMD` | type byte followed by a UTF-8 JSON command |

`FRAME_TILES` chunks are split so no chunk exceeds 458752 bytes of payload, and a single
tile may not exceed that limit.

## Input commands

Input travels as JSON inside `INPUT_CMD`. Commands are atomic: `key_down`, `key_up`,
`mouse_down` and `mouse_up` are refused on their own. A batch (`op: "input_batch"`) may
contain press and release pairs, and validation requires each press to have its matching
release inside the same batch.

Validation before send:

- `cmd_id` must be a uint32.
- Coordinates must be integers inside the captured screen bounds.
- Key codes come from a fixed allow list: letters, digits, F1 to F12, arrows, Enter, Escape,
  Tab, Backspace, Delete, Insert, Space, Home, End, PageUp, PageDown, PrintScreen, Meta.
- Modifiers come from `ctrl`, `alt`, `shift`, `win`; buttons from `left`, `right`, `middle`.

Acknowledgement status codes:

| Code | Meaning |
| --- | --- |
| 0 | OK |
| 1 | OUT_OF_BOUNDS |
| 2 | RATE_LIMITED |
| 3 | BLOCKED_BY_UIPI |
| 4 | DESKTOP_UNAVAILABLE |
| 5 | PARTIAL_ROLLED_BACK |
| 6 | PARTIAL_RELEASE_PENDING |

Codes 5 and 6 come from the input guard. When `SendInput` inserts fewer events than
requested, the host sends compensating release events so no key or button is left held, and
reports exactly how many events landed.

## Coordinate mapping

Two steps, both in `proto/wire-frames.mjs`:

1. Canvas to captured pixel: clamp the pointer position to the canvas rectangle, scale by
   the capture size, round.
2. Captured pixel to Win32 absolute: add the capture origin, subtract the virtual desktop
   origin, scale to `0..65535`, and add half a pixel of rounding compensation so integer
   division in the input stack does not shift the point by one pixel.

## Timing and limits

| Constant | Value |
| --- | --- |
| Pairing invite lifetime | 5 minutes |
| Failed pairing attempts before lock | 3 |
| Local approval window | 45 seconds |
| Session request challenge lifetime | 30 seconds |
| Pairing attempts per client key | 5 per 10 minutes |
| Accepted clock skew | 120 seconds |
| Maximum wire packet | 512 KiB |
