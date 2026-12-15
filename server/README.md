# JamaatHush server

A tiny Cloudflare Worker with a D1 database. It keeps **only the shared settings document** (prayer
times, Jamaat rules, silence windows), one version number, and the list of PCs that checked in. It
also serves the browser settings page in `public/`.

Most people set it up with the **Deploy to Cloudflare** button in the
[main README](../README.md#2-sync-between-two-pcs-optional-one-time). This project's own deployment
is at <https://jamaathush.itdesk-791.workers.dev/> (it needs the deployment's `PASSPHRASE` to sign
in).

The repository root also has a `wrangler.toml` and `package.json` that point at `server/`, so
connecting the whole repository in Cloudflare (Workers Builds with the default root directory)
deploys the same Worker. `worker.js` creates the `settings` table on a fresh database by itself,
so the first deploy works even if the migration step did not run.

## By hand

```bash
npm install
npx wrangler login
npm run deploy                       # creates the database, applies migrations, publishes
npx wrangler secret put PASSPHRASE   # after the first deploy (or set it in the dashboard)
```

`PASSPHRASE` is the only secret. Every PC and the browser settings page sign in with it.

## Local test

```bash
echo 'PASSPHRASE="local-dev-passphrase"' > .dev.vars
npm run dev                          # http://127.0.0.1:8787
```

Open `http://127.0.0.1:8787` in a browser and sign in with `local-dev-passphrase`.

## API (all need `Authorization: Bearer <passphrase>`)

| Method | Path | Body / query | Answer |
| --- | --- | --- | --- |
| GET | `/api/settings?since=<ver>` | | `{ver, unchanged:true}` when `since` matches, else `{ver, updated, doc}` |
| PUT | `/api/settings` | `{doc, baseVer}` | `{ver, updated}` - stores the document as a new version (newest write wins) |
| POST | `/api/heartbeat` | `{id, name, appliedVer}` | `{ok, ver, updated, now, devices}` - records the PC and returns the status |
| GET | `/api/status` | | `{ver, updated, now, devices}` - used by the browser settings page |

`doc` is the settings JSON described in the main README. It must be a JSON object under 32 KB.
`devices` is `[{id, name, appliedVer, lastSeen}]`. PCs not seen for 7 days are forgotten.
