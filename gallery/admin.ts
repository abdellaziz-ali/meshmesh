import { readFile } from "node:fs/promises";
import { Pool } from "pg";
import { reported, restore, wipe, wipeDay } from "./src/review.ts";

const url = process.env.DATABASE_URL_UNPOOLED ?? process.env.DATABASE_URL;
if (!url) throw new Error("DATABASE_URL is missing. See "The gallery service" in the README.");
const db = new Pool({ connectionString: url, max: 1 });
const [what, which = ""] = process.argv.slice(2);
try {
  if (what === "setup") { await db.query(await readFile(new URL("schema.sql", import.meta.url), "utf8")); console.log("The tables are ready."); }
  else if (what === "list") for (const s of await reported(db)) {
    const pets = s.content.Islands.flatMap((i: any) => i.Pets.map((p: any) => p.Name)).join(", ");
    console.log(`${s.id}  ${s.hidden ? "HIDDEN" : "shown "}  ${s.reports} reports  ${JSON.stringify(s.name)} by ${JSON.stringify(s.owner)}  animals: ${JSON.stringify(pets)}`);
  }
  else if (what === "restore" && which) console.log(await restore(db, which) ? "Shown again." : "No such share.");
  else if (what === "delete" && which) console.log(await wipe(db, which) ? "Deleted." : "No such share.");
  else if (what === "delete-day" && /^\d{4}-\d\d-\d\d$/.test(which)) console.log(`Deleted ${await wipeDay(db, which)} shares.`);
  else console.log("setup | list | restore <id> | delete <id> | delete-day <yyyy-mm-dd>");
} finally { await db.end(); }
