# Sharing gallery: design

Status: approved on 2026-12-30.

"Asked for" marks what the owner of the project said or chose. Everything else is a proposal.

## Intent

Asked for: a person can let other people who have the app use their current setup, with every island, its animals and its configuration. It is an option. Turning it on asks for the person's name and a name for the share. Anyone with the app can see the shares, inside the app. It runs on a Neon Function and Postgres.

The owner has not said why they want it. The design assumes it is for fun and for giving others a good starting point.

## Goals

- Publish the current profile in under a minute, without an account.
- Browse, search and use someone else's share without leaving the settings window.
- Never lose or overwrite the setup of the person who takes a share.
- Never publish anything without a clear action by the person.

## Not included

- Accounts, verified names, likes, comments, following, or live syncing between people.
- Pictures of a share. The list describes it in words.
- More than one share per copy of the app.

## It fails if

- A QID, city, attendance log, reminder, Excel name or Windows user name reaches the gallery.
- The app contacts the gallery when nobody asked it to.
- The gallery being down, full or abused affects anything else in the app.

## Approaches

| Way | Trade-off |
|---|---|
| Cloudflare Worker and D1 | Daily limits that recover at midnight UTC, and limits at the edge. A new account. It was recommended. |
| **Neon Function and Postgres (chosen by the owner)** | One service and a normal database; its CLI is already on the PC. Going over a monthly allowance stops it until the next period or an upgrade, and there is no trustworthy client address for limits per person. |
| Files in GitHub, approved one by one | No hosting, but sharers need a GitHub account and must wait. |

## What a share holds

- The person's name (1 to 24 characters) and the share's name (1 to 24, the same limit as a profile name). Both are typed for this and are public. The name is not filled in from the Excel details.
- The active `Profile`: the islands that are shown on the person's screens now, with their jobs, look, weather mode, azkar choice, animals and the animals' names.
- The `Party` choices (celebration).
- The app version that wrote it, and when it was last updated.

Islands that are hidden, or saved for a screen that is not connected, are left out, so nothing is published that the person cannot see. The preview, the counts and the animal list all describe exactly what is sent.

It is built from a new type with only these fields, not from `Config` with fields removed, so a field added to `Config` later is not published by accident. The profile's own name is replaced with the share's name.

Quiet hours, updates, start with Windows, hiding from screen sharing, 3D and trading places are personal and are not shared.

## In the app

A new page, المشاركة, after البروفايلات. The first card is the person's own share, the second is the gallery.

```
┌ شارك إعداداتك ───────────────────────────────┐
│ [ ] خلي الناس تشوف إعداداتي وتستخدمها         │
└──────────────────────────────────────────────┘

بعد التفعيل:
┌ شارك إعداداتك ───────────────────────────────┐
│ اسمك          [____________]                 │
│ اسم المشاركة  [____________]                 │
│ هيتنشر: 3 ويدجتس · مشمش (قطة)، سمسم (كلبة)…  │
│ الاسمين وأسماء الحيوانات هيبقوا ظاهرين لأي حد │
│ [انشر]  [إلغاء]                              │
└──────────────────────────────────────────────┘

┌ مشاركات الناس ───────────────────────────────┐
│ [ابحث باسم الشخص أو المشاركة____]  [ابحث]    │
│ مزرعة أحمد — أحمد                            │
│ 3 ويدجتس · قطة، أسد، بطريق    [ضيفه] [بلّغ]  │
│ [المزيد]                                     │
└──────────────────────────────────────────────┘
```

**Publishing.** Turning the switch on only opens the two fields. Nothing is sent until انشر. After it succeeds, the card shows the names, the last update, and two actions: update, which sends the names in the two fields with the current setup, and stop sharing. A share is a snapshot: later changes are not sent until the person presses update. Update sends whichever profile is active, and says its name.

**Stopping.** The switch shows off only after the gallery confirms the share is deleted. If it cannot be reached, the switch stays on and says that the share is still public. Copies that others took stay with them, and the card says so.

**Taking a share.** ضيفه downloads it, saves the usual backup, adds it as a new profile and switches to it. Undo works as it does for other changes. The celebration choices belong to the whole app, so they are taken only through a separate checkbox, off by default.

If the share has more islands than the person has screens, the row says how many will show now; the rest stay in the profile for more screens.

An island with real weather is changed to follow the time of day when it is taken, even if the person has a city, so taking a share never starts sending the city. They can choose the real weather again themselves. If it has azkar, the row says that using it downloads them from hisnmuslim.com.

**Loading.** The gallery is contacted when the page is opened, on search, on المزيد, and by the share actions. Never at start or in the background. The page says so. Calls do not block the window, time out after 15 seconds, and show a short message with a retry button.

**Reporting.** بلّغ asks to confirm, then the share disappears from that person's list.

**Files.** `share.json` in the data folder holds the share's id, its private key, the names, the last update, a separate random id for reports, and reported shares. It is separate from `config.json`, so exporting, importing, undo and profiles never carry the key or change the sharing state. Losing the file means the person can no longer change the share; only the owner of the gallery can delete it. Two copies of the data folder control the same share.

## The service

A folder `gallery/` in this repository: one Function, its tables, and an admin command. Proposed region: Frankfurt (`aws-eu-central-1`).

| Call | Does |
|---|---|
| `GET /shares?q=&after=` | 20 shares, last updated first: id, names, number of islands, animals, whether it has azkar, version, time. No profile. |
| `GET /shares/{id}` | One whole share. |
| `PUT /shares/{id}` | Creates or replaces. Needs the key. |
| `DELETE /shares/{id}` | Deletes. Needs the key. Deleting one that is already gone succeeds. |
| `POST /shares/{id}/reports` | One report per report id. |

- The app makes the random id and a 256-bit key, and writes them to disk before the first `PUT`, so a lost answer can be retried without a duplicate. The database keeps only a SHA-256 of the key. A wrong key gets 403.
- The key goes in the `Authorization` header, never in the address or the logs.
- A share removed by the owner of the gallery answers 410. The app says it was removed, and the person can start a new one.
- The body is at most 32 KB. The service checks the shape: up to 12 islands and 4 animals each, known field names, lengths of text and ranges of numbers. Enum values are checked only as short words, so a new animal does not need a new deployment.
- Control and text-direction characters are removed from names on both sides.
- The app treats every answer as untrusted: a size limit while reading, then the same `Clean()` as an imported file. A share with a value this version does not know is not added, and says that it needs a newer version.
- Search matches part of either name, with the special characters of `LIKE` escaped.

## Abuse

Neon gives a Function no trustworthy client address, and nobody signs in. So a limit per person cannot be enforced: a determined person can make new keys and report ids. What is possible:

- At most 200 new shares a day and 5,000 in total, for everyone together. The daily limit says to try tomorrow; the total says that the gallery is full. Browsing and updates keep working in both. Shares do not expire; the owner's command can delete in bulk by day of creation, for cleaning up after abuse.
- One share can be updated once every 10 seconds.
- Three reports hide a share until it is reviewed. Someone could misuse this to hide a good share. Restoring one makes it immune to reports until its names or content change; then reports count from zero again.
- A hidden share stays hidden when it is updated, so an update does not get around a report. Others get 404 for it. Its owner can still update or delete it, and the answer to an update tells the app, which shows that it is hidden until review.
- The owner runs a command on their PC to list reported shares and to restore or delete any share. It uses the database connection directly, so there is no public admin address.
- Heavy abuse can use up the free allowance and stop the gallery until the next period. The rest of the app is unaffected. Putting a Cloudflare Worker in front is the way out if it happens.

## Privacy text

The README and the page say what is published, that names are public and not verified, when the gallery is contacted, and that Neon hosts it and, like any website, receives the caller's network address. The sentence that the widget never goes online with updates, weather and azkar off gets the gallery added to it.

## Checking

- Tests in `tests/`: what a share contains and does not contain, repair of odd shares, unknown values, taking a share keeps the existing profiles, the key stays out of exports.
- Tests of the service against a Neon branch that is not production: wrong key, retry, delete, removed shares, limits, reports, sizes and search.
- In the app against that branch, with two separate `--data` folders as two people. A `--gallery <address>` option selects the test service.

## Going live

The owner signs in to Neon. Creating the project, deploying, and publishing an app release each wait for the owner's yes. The service goes first, then its address goes into the app, then a new version is released. A build without an address does not show the page.

## Left to the builder

Table layout, libraries, exact wording in Egyptian Arabic, spacing, and how files are split, following the style of the existing code.
