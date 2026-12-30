import { createHash, timingSafeEqual } from "node:crypto";
import { Bad, MAX_NAME, readShare, summaryOf } from "./shape.ts";

export interface Db {
  query(sql: string, values?: unknown[]): Promise<{ rows: any[] }>;
}

export const LIMITS = { page: 20, perDay: 200, total: 5000, secondsBetweenUpdates: 10, reports: 3, bytes: 32 * 1024 };

const UUID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/;
const SECRET = /^[A-Za-z0-9_-]{43}$/; // 256 bits
const STATUS = { bad: 400, key: 403, missing: 404, removed: 410, soon: 429, today: 429, full: 409, large: 413 };

class Refused extends Error {
  readonly why: keyof typeof STATUS;
  constructor(why: keyof typeof STATUS) { super(why); this.why = why; }
}

const hash = (secret: string) => createHash("sha256").update(secret).digest();
const nothing = () => new Response(null, { status: 204 });
const json = (value: unknown, status = 200) => Response.json(value, { status, headers: { "Cache-Control": "no-store" } });

function keyOf(request: Request): Buffer {
  const [kind, key] = (request.headers.get("authorization") ?? "").split(" ");
  if (kind !== "Bearer" || !SECRET.test(key ?? "")) throw new Refused("key");
  return hash(key);
}

async function bodyOf(request: Request): Promise<unknown> {
  const parts: Uint8Array[] = [];
  let size = 0;
  for await (const part of request.body ?? []) {
    if ((size += part.byteLength) > LIMITS.bytes) throw new Refused("large");
    parts.push(part);
  }
  try { return JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(Buffer.concat(parts))); }
  catch { throw new Bad(); }
}

export function makeGallery(db: Db, now: () => Date = () => new Date()) {
  async function list(url: URL) {
    const q = (url.searchParams.get("q") ?? "").trim();
    if (q.length > MAX_NAME || q.includes("\0") || !q.isWellFormed()) throw new Bad();
    let [at, id]: (string | null)[] = [null, null];
    const after = url.searchParams.get("after");
    if (after) {
      [at, id] = after.split("_");
      if (!/^\d{1,14}$/.test(at ?? "") || !UUID.test(id ?? "")) throw new Bad();
      at = new Date(Number(at)).toISOString();
    }
    const { rows } = await db.query(
      `select id, name, owner, summary, updated_at from shares
       where not hidden and not removed
         and ($1 = '' or name ilike $2 or owner ilike $2)
         and ($3::timestamptz is null or (updated_at, id) < ($3::timestamptz, $4::uuid))
       order by updated_at desc, id desc limit ${LIMITS.page + 1}`,
      [q, `%${q.replace(/[\\%_]/g, "\\$&")}%`, at, id],
    );
    const shown = rows.slice(0, LIMITS.page), last = shown.at(-1);
    return json({
      Shares: shown.map((r) => ({ Id: r.id, Name: r.name, Owner: r.owner, ...r.summary, At: r.updated_at })),
      Next: rows.length > LIMITS.page ? `${last.updated_at.getTime()}_${last.id}` : null,
    });
  }

  async function get(id: string) {
    const { rows } = await db.query("select content from shares where id = $1 and not hidden and not removed", [id]);
    if (!rows.length) throw new Refused("missing");
    return json(rows[0].content);
  }

  async function put(id: string, request: Request) {
    const key = keyOf(request), share = readShare(await bodyOf(request)), content = JSON.stringify(share), time = now();
    const old = async () => (await db.query(
      "select key_hash, removed, hidden, updated_at, content = $2::jsonb as same from shares where id = $1", [id, content])).rows[0];

    let row = await old();
    if (!row) {
      const { rows } = await db.query("select count(*)::int as n from shares where not removed");
      if (rows[0].n >= LIMITS.total) throw new Refused("full");
      const place = await db.query(
        `insert into days (day, made) values (($1::timestamptz at time zone 'utc')::date, 1)
         on conflict (day) do update set made = days.made + 1 where days.made < ${LIMITS.perDay} returning made`, [time]);
      if (!place.rows.length) throw new Refused("today");
      const made = await db.query(
        `insert into shares (id, key_hash, name, owner, content, summary, created_at, updated_at)
         values ($1, $2, $3, $4, $5::jsonb, $6::jsonb, $7, $7) on conflict (id) do nothing returning id`,
        [id, key, share.Name, share.Owner, content, JSON.stringify(summaryOf(share)), time]);
      if (made.rows.length) return json({ At: time, Hidden: false }, 201);
      row = await old(); // the same request arrived twice
      if (!row) throw new Refused("soon");
    }
    if (!timingSafeEqual(Buffer.from(row.key_hash), key)) throw new Refused("key");
    if (row.removed) throw new Refused("removed");
    // Asked again because the first answer was lost.
    if (row.same) return json({ At: row.updated_at, Hidden: row.hidden });
    const { rows } = await db.query(
      `update shares set name = $2, owner = $3, content = $4::jsonb, summary = $5::jsonb, updated_at = $6, trusted = false
       where id = $1 and not removed and updated_at <= $7 returning hidden`,
      [id, share.Name, share.Owner, content, JSON.stringify(summaryOf(share)), time, new Date(time.getTime() - LIMITS.secondsBetweenUpdates * 1000)]);
    if (!rows.length) throw new Refused("soon");
    return json({ At: time, Hidden: rows[0].hidden });
  }

  async function remove(id: string, request: Request) {
    const key = keyOf(request);
    const { rows } = await db.query("select key_hash from shares where id = $1", [id]);
    if (!rows.length) return nothing();
    if (!timingSafeEqual(Buffer.from(rows[0].key_hash), key)) throw new Refused("key");
    await db.query("delete from shares where id = $1 and not removed", [id]);
    return nothing();
  }

  async function report(id: string, request: Request) {
    const body = await bodyOf(request) as { Reporter?: unknown } | null;
    if (typeof body?.Reporter !== "string" || !SECRET.test(body.Reporter)) throw new Bad();
    const { rows } = await db.query("select trusted from shares where id = $1 and not hidden and not removed", [id]);
    if (!rows.length) throw new Refused("missing");
    if (rows[0].trusted) return nothing();
    await db.query("insert into reports (share_id, reporter_hash) select id, $2 from shares where id = $1 on conflict do nothing", [id, hash(body.Reporter)]);
    await db.query(
      `update shares set hidden = true where id = $1 and not trusted
       and (select count(*) from reports where share_id = $1) >= ${LIMITS.reports}`, [id]);
    return nothing();
  }

  return async function handle(request: Request): Promise<Response> {
    try {
      const url = new URL(request.url), [first, id, last, ...more] = url.pathname.split("/").slice(1);
      if (first !== "shares" || more.length) throw new Refused("missing");
      if (id === undefined) {
        if (request.method === "GET") return await list(url);
      } else if (!UUID.test(id)) throw new Refused("missing");
      else if (last === undefined) {
        if (request.method === "GET") return await get(id);
        if (request.method === "PUT") return await put(id, request);
        if (request.method === "DELETE") return await remove(id, request);
      } else if (last === "reports" && request.method === "POST") return await report(id, request);
      throw new Refused("missing");
    } catch (e) {
      const why = e instanceof Refused ? e.why : e instanceof Bad ? "bad" : null;
      if (why) return json({ error: why }, STATUS[why]);
      console.error("gallery", e instanceof Error ? e.message : e);
      return json({ error: "broken" }, 500);
    }
  };
}
