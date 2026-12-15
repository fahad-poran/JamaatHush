// JamaatHush sync server: one tiny JSON API over Cloudflare D1 plus the static settings page
// in ./public. Only settings are stored, never passwords or audio.
//
//   GET  /api/settings?since=<ver>   the shared settings document, or {ver, unchanged:true}
//   PUT  /api/settings               {doc, baseVer} -> saves a new version (newest write wins)
//   POST /api/heartbeat              {id, name, appliedVer} -> records this PC and returns status
//   GET  /api/status                 {ver, updated, now, devices} for the web settings page
//
// Every /api/* call needs "Authorization: Bearer <PASSPHRASE>" (the Cloudflare secret).

const MAX_DOC = 32 * 1024;            // bytes of JSON for the settings document
const MAX_DEVICES = 50;
const DEVICE_KEEP_MS = 7 * 24 * 3600 * 1000;
const ID_RE = /^[\w-]{1,64}$/;
const CORS = {
  'access-control-allow-origin': '*',
  'access-control-allow-methods': 'GET, PUT, POST, OPTIONS',
  'access-control-allow-headers': 'authorization, content-type',
  'access-control-max-age': '86400',
};

const json = (data, status = 200) =>
  new Response(JSON.stringify(data), {
    status,
    headers: { 'content-type': 'application/json', 'cache-control': 'no-store', ...CORS },
  });

// Constant-time comparison so the passphrase can't be guessed by timing.
function sameSecret(a, b) {
  const enc = new TextEncoder();
  const x = enc.encode(a), y = enc.encode(b);
  let diff = x.length ^ y.length;
  for (let i = 0; i < Math.max(x.length, y.length); i++) diff |= (x[i] ?? 0) ^ (y[i] ?? 0);
  return diff === 0;
}

const clampVer = (v) => {
  const n = Number(v);
  if (!Number.isFinite(n) || n < 0) return 0;
  return Math.min(1_000_000_000, Math.floor(n));
};

const cleanName = (s) =>
  String(s ?? '').replace(/[\u0000-\u001f\u007f]/g, ' ').trim().slice(0, 40) || 'PC';

// Creates the tables on a fresh database so the first deploy works even if the migration step
// did not run (the deploy button and Workers Builds run it, a plain `wrangler deploy` does not).
let schemaReady = null;
function ensureSchema(db) {
  if (!schemaReady) {
    schemaReady = db.batch([
      db.prepare(
        'CREATE TABLE IF NOT EXISTS settings (' +
        'key TEXT PRIMARY KEY, json TEXT NOT NULL DEFAULT \'\', ' +
        'ver INTEGER NOT NULL DEFAULT 0, updated INTEGER NOT NULL DEFAULT 0)'
      ),
      db.prepare("INSERT OR IGNORE INTO settings (key, json, ver, updated) VALUES ('doc', '', 0, 0)"),
    ]).catch((err) => {
      schemaReady = null;
      throw err;
    });
  }
  return schemaReady;
}

async function readDoc(db) {
  const row = await db.prepare("SELECT json, ver, updated FROM settings WHERE key = 'doc'").first();
  return { json: row?.json ?? '', ver: row?.ver ?? 0, updated: row?.updated ?? 0 };
}

async function readDevices(db) {
  const { results } = await db
    .prepare("SELECT key, json, updated FROM settings WHERE key LIKE 'dev:%' ORDER BY updated DESC LIMIT ?")
    .bind(MAX_DEVICES)
    .all();
  const out = [];
  for (const r of results ?? []) {
    try {
      const d = JSON.parse(r.json);
      out.push({
        id: String(d.id ?? String(r.key).slice(4)),
        name: String(d.name ?? ''),
        appliedVer: clampVer(d.appliedVer),
        lastSeen: Number(r.updated) || 0,
      });
    } catch {
      // skip a malformed row
    }
  }
  return out;
}

async function handle(request, env, url) {
  const db = env.DB;
  const path = url.pathname;
  const method = request.method;
  await ensureSchema(db);

  // ----- settings document -----
  if (path === '/api/settings') {
    if (method === 'GET') {
      const doc = await readDoc(db);
      const since = url.searchParams.get('since');
      if (since !== null && String(doc.ver) === since) return json({ ver: doc.ver, unchanged: true });
      let parsed = null;
      if (doc.json) {
        try { parsed = JSON.parse(doc.json); } catch { parsed = null; }
      }
      return json({ ver: doc.ver, updated: doc.updated, doc: parsed });
    }
    if (method === 'PUT') {
      let body;
      try { body = await request.json(); } catch { return json({ error: 'bad json' }, 400); }
      const d = body?.doc;
      if (!d || typeof d !== 'object' || Array.isArray(d)) return json({ error: 'doc must be an object' }, 400);
      const text = JSON.stringify(d);
      if (text.length > MAX_DOC) return json({ error: 'settings too large' }, 413);
      const now = Date.now();
      const res = await db.batch([
        db.prepare("UPDATE settings SET json = ?1, ver = ver + 1, updated = ?2 WHERE key = 'doc'").bind(text, now),
        db.prepare("SELECT ver, updated FROM settings WHERE key = 'doc'"),
      ]);
      const row = res[1]?.results?.[0] ?? {};
      return json({ ver: row.ver ?? 0, updated: row.updated ?? now });
    }
    return json({ error: 'method not allowed' }, 405);
  }

  // ----- heartbeat from a PC -----
  if (path === '/api/heartbeat' && method === 'POST') {
    let body;
    try { body = await request.json(); } catch { return json({ error: 'bad json' }, 400); }
    const id = String(body?.id ?? '');
    if (!ID_RE.test(id)) return json({ error: 'bad device id' }, 400);
    const info = JSON.stringify({
      id,
      name: cleanName(body?.name),
      appliedVer: clampVer(body?.appliedVer),
    });
    const now = Date.now();
    const doc = await readDoc(db);
    await db.batch([
      db.prepare(
        "INSERT INTO settings (key, json, ver, updated) VALUES ('dev:' || ?1, ?2, 0, ?3) " +
        "ON CONFLICT(key) DO UPDATE SET json = excluded.json, updated = excluded.updated"
      ).bind(id, info, now),
      // forget PCs that have not been seen for a week
      db.prepare("DELETE FROM settings WHERE key LIKE 'dev:%' AND updated < ?").bind(now - DEVICE_KEEP_MS),
    ]);
    const devices = await readDevices(db);
    return json({ ok: true, ver: doc.ver, updated: doc.updated, now, devices });
  }

  // ----- status for the web page -----
  if (path === '/api/status' && method === 'GET') {
    const doc = await readDoc(db);
    const devices = await readDevices(db);
    return json({ ver: doc.ver, updated: doc.updated, now: Date.now(), devices });
  }

  return json({ error: 'not found' }, 404);
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (!url.pathname.startsWith('/api/')) return env.ASSETS.fetch(request);
    if (request.method === 'OPTIONS') return new Response(null, { status: 204, headers: CORS });

    const token = (request.headers.get('authorization') || '').replace(/^Bearer\s+/i, '');
    if (!env.PASSPHRASE || !sameSecret(token, env.PASSPHRASE)) return json({ error: 'unauthorized' }, 401);

    try {
      return await handle(request, env, url);
    } catch (err) {
      return json({ error: 'server error', detail: String(err?.message || err) }, 500);
    }
  },
};
