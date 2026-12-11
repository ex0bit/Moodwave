// Moodwave ratings relay: accepts answers from the rating pages on GitHub Pages and stores each send as a file in
// the private data repo (ratings/incoming/<rater>/<rater>-<time>.json). The GitHub token lives only here, as a
// Cloudflare secret; the pages carry a per-rater key that maps to the rater's name and can do nothing but send.
//
// Settings (Cloudflare dashboard -> the worker -> Settings -> Variables and Secrets):
//   GITHUB_TOKEN    secret  fine-grained token: only the data repo, Contents: Read and write
//   RATER_KEYS      secret  JSON {"<key>": "<rater>", ...}  (print it with scripts/rating/relay_keys.py)
//   REPO            text    owner/name of the data repo, e.g. ex0bit/Moodwave-data
//   BRANCH          text    default: main
//   ALLOWED_ORIGIN  text    e.g. https://ex0bit.github.io  (comma-separate several)

const MAX_BYTES = 1024 * 1024;   // one send; a full export with every answer is far below this

function cors(origin, env) {
  const allowed = (env.ALLOWED_ORIGIN || "").split(",").map(s => s.trim()).filter(Boolean);
  const ok = allowed.includes(origin);
  return {
    "Access-Control-Allow-Origin": ok ? origin : allowed[0] || "null",
    "Access-Control-Allow-Methods": "POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type, X-Moodwave-Key",
    "Access-Control-Max-Age": "86400",
    "Vary": "Origin",
  };
}

function reply(status, body, headers) {
  return new Response(JSON.stringify(body), { status, headers: { ...headers, "Content-Type": "application/json" } });
}

function base64(bytes) {
  let s = "";
  for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  return btoa(s);
}

export default {
  async fetch(request, env) {
    const origin = request.headers.get("Origin") || "";
    const h = cors(origin, env);
    if (request.method === "OPTIONS") return new Response(null, { status: 204, headers: h });
    const url = new URL(request.url);
    if (request.method !== "POST" || url.pathname !== "/answers") return reply(404, { ok: false, error: "not found" }, h);

    let keys;
    try { keys = JSON.parse(env.RATER_KEYS || "{}"); } catch { return reply(500, { ok: false, error: "relay not configured" }, h); }
    const rater = keys[request.headers.get("X-Moodwave-Key") || ""];
    if (!rater) return reply(403, { ok: false, error: "unknown key" }, h);

    const raw = new Uint8Array(await request.arrayBuffer());
    if (!raw.length || raw.length > MAX_BYTES) return reply(413, { ok: false, error: "empty or too large" }, h);
    let data;
    try { data = JSON.parse(new TextDecoder().decode(raw)); } catch { return reply(400, { ok: false, error: "not JSON" }, h); }
    if (data?.format !== "moodwave-rating-v0" || typeof data.placements !== "object")
      return reply(400, { ok: false, error: "not a rating export" }, h);
    data.rater = rater;                       // the key decides who sent it, not the name typed into the page
    data.received = new Date().toISOString();

    const name = rater.toLowerCase().replace(/[^a-z0-9_-]+/g, "-").slice(0, 32) || "rater";
    const stamp = data.received.replace(/[:.]/g, "-");
    const path = `ratings/incoming/${name}/${name}-${stamp}.json`;
    const body = new TextEncoder().encode(JSON.stringify(data));
    const gh = await fetch(`https://api.github.com/repos/${env.REPO}/contents/${path}`, {
      method: "PUT",
      headers: {
        "Authorization": `Bearer ${env.GITHUB_TOKEN}`,
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
        "User-Agent": "moodwave-ratings-relay",
        "Content-Type": "application/json",
      },
      body: JSON.stringify({ message: `Ratings from ${name}`, content: base64(body), branch: env.BRANCH || "main" }),
    });
    if (!gh.ok) return reply(502, { ok: false, error: `storing failed (${gh.status})` }, h);
    const placed = Object.values(data.placements).reduce((n, ax) => n + Object.keys(ax || {}).length, 0);
    return reply(200, { ok: true, placements: placed }, h);
  },
};
