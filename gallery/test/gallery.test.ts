import assert from "node:assert/strict";
import { randomBytes, randomUUID } from "node:crypto";
import { readFile } from "node:fs/promises";
import { after, beforeEach, test } from "node:test";
import { PGlite } from "@electric-sql/pglite";
import { Pool } from "pg";
import { makeGallery, type Db } from "../src/gallery.ts";
import { reported, restore, wipe, wipeDay } from "../src/review.ts";

// In memory, or with TEST_DATABASE_URL on a real Postgres, in a schema of its own that is made again each time.
async function open(url: string | undefined) {
  if (!url) return PGlite.create();
  const pool = new Pool({ connectionString: url, options: "-c search_path=gallery_test" });
  after(() => pool.end());
  await pool.query("drop schema if exists gallery_test cascade");
  await pool.query("create schema gallery_test");
  return { query: (sql: string, values?: unknown[]) => pool.query(sql, values), exec: (sql: string) => pool.query(sql) };
}
const db: Db & { exec(sql: string): Promise<unknown> } = await open(process.env.TEST_DATABASE_URL);
await db.exec(await readFile(new URL("../schema.sql", import.meta.url), "utf8"));
let time = new Date("2026-12-30T09:00:00Z");
const handle = makeGallery(db, () => time);
const later = (seconds: number) => { time = new Date(time.getTime() + seconds * 1000); };
const secret = () => randomBytes(32).toString("base64url");

beforeEach(async () => { await db.exec("truncate shares, reports, days"); });

const share = (more: object = {}) => ({
  Name: "مزرعة", Owner: "أحمد", Version: "1.4.0",
  Islands: [{ Id: 1, Shown: true, Tool: "Clock", Pets: [{ Species: "Cat", Name: "مشمش", Coat: null }], Sky: "Rain", Scale: 1.3, Opacity: 1, ZekrEvery: 0, Azkar: { Group: 0, Minutes: 10 } }],
  Party: { Blast: "Fireworks", Hours: 1, Once: false, From: "Shift", Sound: false }, ...more,
});
async function call(method: string, path: string, { key, body, raw }: { key?: string; body?: unknown; raw?: string } = {}) {
  const answer = await handle(new Request("http://x" + path, {
    method, headers: key ? { Authorization: `Bearer ${key}` } : {}, body: raw ?? (body === undefined ? undefined : JSON.stringify(body)),
  }));
  const text = await answer.text();
  return { status: answer.status, body: text ? JSON.parse(text) : null };
}
async function publish(more: object = {}) {
  const id = randomUUID(), key = secret();
  assert.equal((await call("PUT", `/shares/${id}`, { key, body: share(more) })).status, 201);
  return { id, key, path: `/shares/${id}` };
}
const names = async (query = "") => (await call("GET", "/shares" + query)).body.Shares.map((s: any) => s.Name);

test("publish, list, open", async () => {
  const s = await publish();
  const { body } = await call("GET", "/shares");
  assert.deepEqual(body, { Shares: [{ Id: s.id, Name: "مزرعة", Owner: "أحمد", Islands: 1, Pets: ["Cat"], Azkar: false, Version: "1.4.0", At: time.toISOString() }], Next: null });
  assert.deepEqual((await call("GET", s.path)).body, share());
});

test("the key is needed and is not stored", async () => {
  const s = await publish();
  later(60);
  for (const key of [undefined, "short", secret()]) {
    assert.equal((await call("PUT", s.path, { key, body: share({ Name: "x" }) })).status, 403);
    assert.equal((await call("DELETE", s.path, { key })).status, 403);
  }
  const { rows } = await db.query("select * from shares");
  assert.equal(JSON.stringify(rows).includes(s.key), false);
  assert.deepEqual(await names(), ["مزرعة"]);
});

test("a lost answer can be asked for again", async () => {
  const s = await publish();
  assert.equal((await call("PUT", s.path, { key: s.key, body: share() })).status, 200);
  assert.equal((await names()).length, 1);
  assert.equal((await db.query("select made from days")).rows[0].made, 1);
});

test("the same publish twice at once makes one share", async () => {
  const path = `/shares/${randomUUID()}`, key = secret();
  const got = await Promise.all([1, 2].map(() => call("PUT", path, { key, body: share() })));
  assert.deepEqual(got.map((g) => g.status).sort(), [200, 201]);
});

test("one update every ten seconds, newest first", async () => {
  const s = await publish();
  later(5);
  await publish({ Name: "second" });
  assert.deepEqual((await call("PUT", s.path, { key: s.key, body: share({ Name: "new" }) })).body, { error: "soon" });
  later(5);
  assert.equal((await call("PUT", s.path, { key: s.key, body: share({ Name: "new" }) })).status, 200);
  assert.deepEqual(await names(), ["new", "second"]);
});

test("delete, twice", async () => {
  const s = await publish();
  assert.equal((await call("DELETE", s.path, { key: s.key })).status, 204);
  assert.equal((await call("DELETE", s.path, { key: s.key })).status, 204);
  assert.equal((await call("GET", s.path)).status, 404);
  assert.deepEqual(await names(), []);
});

test("200 a day, and deleting gives nothing back", async () => {
  const s = await publish();
  await db.query("update days set made = 199");
  await call("DELETE", s.path, { key: s.key });
  await publish();
  const over = await call("PUT", `/shares/${randomUUID()}`, { key: secret(), body: share() });
  assert.deepEqual([over.status, over.body.error], [429, "today"]);
  later(24 * 3600);
  await publish();
});

test("5,000 in total", async () => {
  await db.query("insert into shares select gen_random_uuid(), 'x', 'n', 'o', '{}', '{}', now(), now() from generate_series(1, 5000)");
  const over = await call("PUT", `/shares/${randomUUID()}`, { key: secret(), body: share() });
  assert.deepEqual([over.status, over.body.error], [409, "full"]);
});

test("pages have no gaps or repeats, also at the same moment", async () => {
  for (let i = 0; i < 45; i++) await publish({ Name: `n${i}` });
  const seen: string[] = [];
  let next: string | null = "", pages = 0;
  while (next !== null) {
    const { body }: any = await call("GET", "/shares" + (next ? `?after=${next}` : ""));
    seen.push(...body.Shares.map((s: any) => s.Name));
    next = body.Next;
    pages++;
  }
  assert.deepEqual([pages, seen.length, new Set(seen).size], [3, 45, 45]);
});

test("search by either name, and its signs are plain text", async () => {
  await publish({ Name: "100% Cats", Owner: "Sara" });
  await publish({ Name: "Dogs_1", Owner: "Ali" });
  assert.deepEqual(await names("?q=cat"), ["100% Cats"]);
  assert.deepEqual(await names("?q=ALI"), ["Dogs_1"]);
  assert.deepEqual(await names("?q=%25"), ["100% Cats"]);
  assert.deepEqual(await names("?q=_"), ["Dogs_1"]);
  assert.deepEqual(await names("?q=%5C"), []);
});

test("three different reports hide it, and an update does not bring it back", async () => {
  const s = await publish(), same = secret();
  const report = (Reporter = secret()) => call("POST", `${s.path}/reports`, { body: { Reporter } });
  for (let i = 0; i < 4; i++) assert.equal((await report(same)).status, 204);
  await report();
  assert.equal((await names()).length, 1);
  await report();
  assert.deepEqual(await names(), []);
  assert.equal((await call("GET", s.path)).status, 404);
  later(60);
  assert.equal((await call("PUT", s.path, { key: s.key, body: share({ Name: "again" }) })).body.Hidden, true);
  assert.deepEqual(await names(), []);

  assert.equal((await reported(db))[0].reports, 3);
  assert.equal(await restore(db, s.id), true);
  for (let i = 0; i < 4; i++) await report();
  assert.deepEqual(await names(), ["again"]);
  later(60);
  await call("PUT", s.path, { key: s.key, body: share({ Name: "changed" }) });
  await report(); await report();
  assert.equal((await names()).length, 1);
  await report();
  assert.equal((await names()).length, 0);
});

test("removed by the owner of the gallery", async () => {
  const s = await publish();
  assert.equal(await wipe(db, s.id), 1);
  later(60);
  assert.equal((await call("PUT", s.path, { key: s.key, body: share() })).status, 410);
  assert.equal((await call("DELETE", s.path, { key: s.key })).status, 204);
  assert.equal((await call("GET", s.path)).status, 404);
  await publish(); await publish();
  assert.equal(await wipeDay(db, time.toISOString().slice(0, 10)), 2);
  assert.deepEqual(await names(), []);
});

test("what is not a share is refused", async () => {
  const [one] = share().Islands;
  const wrong: Record<string, unknown> = {
    "no name": share({ Name: "" }), "invisible name": share({ Name: "\u200b\u202e " }), "long name": share({ Name: "x".repeat(25) }),
    "half an emoji": share({ Owner: "a\ud83d" }), "private field": { ...share(), City: "Doha" }, "field in an island": share({ Islands: [{ ...one, City: "Doha" }] }),
    "no islands": share({ Islands: [] }), "13 islands": share({ Islands: Array(13).fill(one) }), "5 animals": share({ Islands: [{ ...one, Pets: Array(5).fill(one.Pets[0]) }] }),
    "markup as animal": share({ Islands: [{ ...one, Pets: [{ Species: "<b>" }] }] }), "huge": share({ Islands: [{ ...one, Scale: 40 }] }), "opacity": share({ Islands: [{ ...one, Opacity: 0 }] }),
    "version": share({ Version: "latest" }), "null": null, "list": [], "proto": JSON.parse(`{"__proto__":{}}`),
  };
  for (const [why, body] of Object.entries(wrong)) assert.equal((await call("PUT", `/shares/${randomUUID()}`, { key: secret(), body })).status, 400, why);
  const at = `/shares/${randomUUID()}`;
  assert.equal((await call("PUT", at, { key: secret(), raw: "{ no" })).status, 400);
  assert.equal((await call("PUT", at, { key: secret(), raw: " ".repeat(33 * 1024) })).status, 413);
  assert.equal((await call("POST", `${at}/reports`, { raw: "null" })).status, 400);
  assert.equal((await db.query("select 1 from shares")).rows.length, 0);
});

test("a name loses its unseen characters", async () => {
  const s = await publish({ Name: " a\u202eb\u0000 " });
  assert.equal((await call("GET", s.path)).body.Name, "ab");
});

test("odd addresses", async () => {
  for (const path of ["/", "/shares/1", `/shares/${randomUUID()}`, `/shares/${randomUUID()}/x`, "/other"]) assert.equal((await call("GET", path)).status, 404, path);
  for (const q of ["?after=x", "?after=99999999999999_x", "?q=" + "x".repeat(25), "?q=%00", `?after=99999999999999_${randomUUID()}`])
    assert.ok((await call("GET", "/shares" + q)).status < 500, q);
});
