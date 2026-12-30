# Sharing gallery implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let people publish their current islands to a public gallery, and take other people's, from the settings window.

**Architecture:** A small HTTP service in `gallery/` (Neon Function, Postgres) stores snapshots. In the app, `Share.cs` decides what is published and how a share is taken (no network), `Gallery.cs` talks to the service, and `SharingPage.cs` is the settings page.

**Tech Stack:** C# / WPF on .NET 10; TypeScript on Node 24, `pg`, `@neon/functions`; PGlite for local tests.

**Spec:** [design](../specs/2026-12-30-sharing-gallery-design.md)

## Global constraints

- Names: person 1 to 24, share 1 to 24. Animals' names 14. Body at most 32 KB. 12 islands, 4 animals each.
- 20 shares a page. 200 new a day, 5,000 in total, one update every 10 seconds, 3 reports hide.
- Calls time out after 15 seconds. The gallery is never contacted at start or in the background.
- The key is stored only in `share.json`, sent only in `Authorization`, kept in the database only as SHA-256.
- Interface text is Egyptian Arabic. No commits, deployments or releases without the owner's yes.

## Review focus

1. The answer to a publish is lost: retrying makes no duplicate and is not refused as too soon (service test).
2. A name cut in the middle of an emoji, or with control characters: cleaned by the app, refused by the service, never a 500 (both tests).
3. Deleting and publishing again in a loop does not get around the daily limit (service test).
4. A share from a newer version with an unknown animal: not added, and nothing changes (app test).
5. An answer that arrives after the person searched again, left the page or closed the window does not show or crash (in the app).

## Task 1: the service

**Files:** create `gallery/package.json`, `gallery/schema.sql`, `gallery/src/shape.ts`, `gallery/src/gallery.ts`, `gallery/src/index.ts`, `gallery/neon.ts`, `gallery/admin.ts`, `gallery/test/gallery.test.ts`, `gallery/dev.ts`.

**Produces:** `makeGallery(db: Db, now?: () => Date): (request: Request) => Promise<Response>`, where `Db.query(sql, values)` gives `{ rows }`.

- `PUT /shares/{uuid}` body `{ Name, Owner, Version, Islands: WidgetConfig[], Party }`, answers `{ At, Hidden }`.
- `GET /shares` answers `{ Shares: [{ Id, Name, Owner, Islands, Pets, Azkar, Version, At }], Next }`.
- `GET /shares/{uuid}` answers the body as stored. `DELETE` and `POST …/reports` (`{ Reporter }`) answer 204.
- Refusals are `{ error }`: `bad`, `key`, `missing`, `removed`, `soon`, `today`, `full`, `large`.

- [ ] Tests: every row of the design's table, plus Review focus 1 to 3. Run `npm test`, see them fail.
- [ ] Implement. Run `npm test`, all pass.
- [ ] `admin.ts`: `list`, `restore <id>`, `delete <id>`, `delete-day <yyyy-mm-dd>`, `setup`, using `DATABASE_URL`. Its operations are functions tested like the rest.

## Task 2: what is shared and taken

**Files:** create `Share.cs`; modify `Core.cs` (`Store`), `Hub.cs`, `tests/Tests.csproj`, `tests/Program.cs`.

**Produces:**
- `Share.Of(Config, int screens, string owner, string name, Version) : Share`
- `Share.Read(string json) : Share?`, null when it cannot be used
- `Share.AddTo(Config, bool party)`: appends a profile and makes it active
- `Share.Tidy(string?, int most) : string`
- `MyShare` with `Id, Key, Name, Owner, At, Hidden, Reporter, Reported`; `Store.LoadShare/SaveShare`; `Hub.Mine`, `Hub.SaveMine() : bool`

- [ ] Tests: hidden islands and islands beyond the screens are left out; city and quiet hours are absent; the exact field names; real weather becomes by-time; existing profiles stay; party only when asked; unknown animal gives null; emoji and control characters; the key is not in `Config.Export()`.
- [ ] Implement. Run `dotnet run --project tests`, `ALL PASSED`.

## Task 3: the page

**Files:** create `Gallery.cs`, `SharingPage.cs`; modify `SettingsWindow.cs` (partial, page list), `App.xaml.cs` (`--gallery`), `AttendanceIsland.csproj` (leave `gallery/` out), `README.md`.

- [ ] Implement as drawn in the design. The page exists only when there is a gallery address.
- [ ] Build with no warnings.

## Task 4: together

- [ ] Run `gallery/dev.ts` (the service on PGlite), and the app twice with separate `--data` folders: publish, find, take, undo, update, report, stop, and with the service stopped.
- [ ] Owner signs in to Neon; then, each with a yes: create the project, deploy, run the checks against a test branch, put the address in `Gallery.cs`, release.
