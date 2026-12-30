import { attachDatabasePool } from "@neon/functions";
import { Pool } from "pg";
import { makeGallery } from "./gallery.ts";

const pool = new Pool({ connectionString: process.env.DATABASE_URL, max: 5 });
attachDatabasePool(pool);

export default { fetch: makeGallery(pool) };
