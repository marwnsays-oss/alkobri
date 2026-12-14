# Deployment

Everything runs on the operator's own Cloudflare account. The free plan is enough: Workers,
Durable Objects with SQLite storage, and a `workers.dev` subdomain.

## 1. Relay

```bash
npm install
cd worker
npx wrangler login          # opens the browser, the account owner clicks Allow
npx wrangler whoami         # check it is the account you expect
npx wrangler deploy
```

Wrangler prints the deployed URL, for example:

```
https://alkobri-relay.<your-subdomain>.workers.dev
```

The host app connects to the same host over `wss://`. If the account already has a
`workers.dev` subdomain, keep it; the URL just has to match what you enter in the host app.

Optional hardening: require a relay token.

```bash
npx wrangler secret put RELAY_TOKEN    # paste a long random value
```

With a token set, every WebSocket upgrade must offer `alkobri.v1` and `tok.<token>` as
subprotocols. The controller takes the token through `--relay-token-file`.

Health check:

```bash
curl https://alkobri-relay.<your-subdomain>.workers.dev/health
```

## 2. Keeper (optional)

Needed for the headless controller and for sessions that must survive between requests.

```bash
cd ../keeper
node gen-secrets.mjs ~/.alkobri-keeper-secrets
npx wrangler secret put KEEPER_IDENTITY_JWK < ~/.alkobri-keeper-secrets/KEEPER_IDENTITY_JWK.json
npx wrangler secret put KEEPER_CMD_SECRET   < ~/.alkobri-keeper-secrets/KEEPER_CMD_SECRET.txt
npx wrangler deploy
```

`gen-secrets.mjs` writes the two files and prints no secret. Keep them in your own secret
store. The keeper reaches the relay through the `RELAY` service binding declared in
`keeper/wrangler.toml`, so deploy the relay first.

Health check:

```bash
curl https://alkobri-keeper.<your-subdomain>.workers.dev/health
```

Then drive it:

```bash
export KEEPER_URL=https://alkobri-keeper.<your-subdomain>.workers.dev
export KEEPER_CMD_SECRET_FILE=~/.alkobri-keeper-secrets/KEEPER_CMD_SECRET.txt
node keeper-client.mjs /connect '{"roomId":"<ROOM_ID>"}'
node keeper-client.mjs /pair    '{"pairSecret":"<PAIRING_CODE>"}'
node keeper-client.mjs /session '{}'
node keeper-client.mjs /state   '{}'
node keeper-client.mjs /end     '{}'
```

## 3. Viewer

```bash
node viewer/serve-local.mjs
# Al-Kobri Trusted Viewer listening on http://127.0.0.1:8788/viewer/index.html
```

Open that address in a Chromium-based browser, fill in the relay URL (`wss://...`), the room
id and, for the first pairing only, the pairing code from the Windows screen. The viewer
keeps its identity and paired hosts in IndexedDB for that origin, so use the same port next
time.

## 4. Controller

```bash
node controller/alkobri-controller.mjs --port 8790
# Al-Kobri controller API on http://127.0.0.1:8790 (bearer token in ~/.alkobri-controller.token)
```

Optional flags: `--state`, `--identity-seed-file`, `--relay-token-file`, `--token-file`.

Then, with the bearer token:

```bash
TOKEN=$(cat ~/.alkobri-controller.token)
curl -s -H "Authorization: Bearer $TOKEN" http://127.0.0.1:8790/state
curl -s -H "Authorization: Bearer $TOKEN" -H 'content-type: application/json' \
  -d '{"relay":"wss://alkobri-relay.<your-subdomain>.workers.dev","roomId":"<ROOM_ID>"}' \
  http://127.0.0.1:8790/connect
```

## 5. Local test relay

To test without deploying anything, run the zero-dependency relay that reuses the same room
logic as the Worker:

```bash
node proto/local-relay-server.mjs       # ws://127.0.0.1:8787
```

Override with `ALKOBRI_RELAY_PORT` and `ALKOBRI_RELAY_HOST`.

## Troubleshooting

- `wrangler` complains about Durable Object migrations: the Worker needs SQLite-backed
  classes, which `wrangler.toml` already declares with `new_sqlite_classes`.
- A socket closes immediately after upgrade: check the room id matches
  `^[A-Za-z0-9_-]{16,44}$` and that the role parameter is `host` or `viewer`.
- Upgrade returns 404 with `RELAY_TOKEN` set: the client is not offering `alkobri.v1` and
  `tok.<token>` in `Sec-WebSocket-Protocol`.
- Keeper answers 404 on every route: `KEEPER_CMD_SECRET` or `KEEPER_IDENTITY_JWK` is missing.
- Keeper answers 401: the signature, sequence or timestamp is wrong. Check the client clock.
