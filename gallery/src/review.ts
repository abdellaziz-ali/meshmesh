import type { Db } from "./gallery.ts";

// What the owner of the gallery can do. Used by admin.ts only: the service has no address for it.

export const reported = async (db: Db) => (await db.query(
  `select s.id, s.name, s.owner, s.hidden, count(*)::int as reports, s.content from shares s join reports r on r.share_id = s.id
   where not s.removed group by s.id order by s.hidden desc, count(*) desc`)).rows;

export async function restore(db: Db, id: string): Promise<boolean> {
  const { rows } = await db.query("update shares set hidden = false, trusted = true where id = $1 and not removed returning id", [id]);
  await db.query("delete from reports where share_id = $1", [id]);
  return rows.length > 0;
}

const WIPE = "update shares set removed = true, name = '', owner = '', content = '{}', summary = '{}' where not removed and";

export const wipe = async (db: Db, id: string) => (await db.query(`${WIPE} id = $1 returning id`, [id])).rows.length;

/** Every share first published on a day (UTC), for cleaning up after someone flooded the gallery. */
export const wipeDay = async (db: Db, day: string) =>
  (await db.query(`${WIPE} (created_at at time zone 'utc')::date = $1::date returning id`, [day])).rows.length;
