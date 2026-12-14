# The Windows host app

The host side is a single Windows executable, `alkobri.exe`, for Windows 10 and 11 on x64.
Its source is in [`host/`](../host/); only the compiled binary is absent from this repository.

## What it does

- Shows a small setup window on first run and asks for the relay URL and the room id.
- Registers the machine with the relay under that room id.
- Captures the screen, compresses it into tiles and encrypts the frames.
- Decrypts input commands and injects them with `SendInput`.
- Shows the pairing and session prompts locally, including the 6-digit code the user has to
  compare.
- Shows a status bar during a session with a stop control that ends everything at once.

## First run

1. Start `alkobri.exe`. Windows may ask whether to allow the program to make changes; that is
   the normal elevation prompt.
2. The setup window walks through the relay URL, the room id and the Cloudflare account email.
   The Cloudflare side of that is the relay and keeper deployment in
   [`DEPLOYMENT.md`](DEPLOYMENT.md).
3. The window can generate a pairing code. The code is short lived (five minutes) and is meant
   to be handed to the operator once.
4. The operator pairs with that code. Both sides show the same 6-digit number. The user on the
   Windows machine compares them and approves.

## Consent behaviour

The reference state machine in `proto/host-session-fsm.mjs` is written so that opening the app
grants nothing, every session needs a local approval, a disconnect invalidates the session, and
the stop path is immediate. The packaged app documents one relaxation: once a pairing is saved,
a new session can resume without a fresh prompt while the app is running, and the stop bar,
closing the window, or deleting the saved pairing ends it.

If you build your own host, keep the stricter behaviour from the state machine. A saved pairing
that reconnects silently is the difference between a support tool and a backdoor.

## Updates

The packaged app checks a signed release feed for updates and asks before installing one. Only
accept an update you expect. If you build the host yourself, point it at your own feed.

## Uninstall

1. End any session and close the app.
2. Delete `%LOCALAPPDATA%\AlKobri`.
3. Delete the folder you unzipped.

Deleting `%LOCALAPPDATA%\AlKobri` also removes the saved pairing and the local identity key, so
the machine will need a fresh pairing afterwards.

## Why the binary is not here

The repository publishes the relay, keeper, controller, viewer and the protocol reference
implementation. The host binary is a compiled artifact; shipping a compiled executable in a
source repository makes review harder, not easier. The source the shipped build was made from is
in [`host/`](../host/). Build your own host from `proto/host-session-fsm.mjs` and
`proto/wire-frames.mjs` if you need one you can audit, and verify the provenance of any binary
you run.

## File layout on Windows

| Path | Contents |
| --- | --- |
| `%LOCALAPPDATA%\AlKobri\` | Saved pairing, identity key, settings |
| The unzipped package folder | `alkobri.exe` and its runtime files |
