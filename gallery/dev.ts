// The service on this PC with a database in memory, to try the app with: AttendanceIsland.exe --gallery http://localhost:8787
import { readFile } from "node:fs/promises";
import { createServer } from "node:http";
import { PGlite } from "@electric-sql/pglite";
import { makeGallery } from "./src/gallery.ts";

const db = await PGlite.create();
await db.exec(await readFile(new URL("schema.sql", import.meta.url), "utf8"));
const handle = makeGallery(db);

createServer(async (from, to) => {
  const parts: Buffer[] = [];
  for await (const part of from) parts.push(part);
  const answer = await handle(new Request(`http://localhost${from.url}`, {
    method: from.method, headers: from.headers as Record<string, string>,
    body: from.method === "GET" || !parts.length ? undefined : Buffer.concat(parts),
  }));
  console.log(from.method, from.url, answer.status);
  to.writeHead(answer.status, Object.fromEntries(answer.headers)).end(Buffer.from(await answer.arrayBuffer()));
}).listen(8787, "127.0.0.1", () => console.log("http://localhost:8787"));
