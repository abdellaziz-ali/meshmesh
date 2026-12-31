# Attendance Island

A small always-on-top Windows widget, styled like the iPhone Dynamic Island, with animals living on it. The interface is in Egyptian Arabic.

Every screen has its own island. Each one has its own job, reminders, animals, weather, colour and size, and can be dragged or hidden.

![Two rows of floating islands: rabbit, fox, panda and giraffe, then lion, penguin, monkey and elephant, each beside its own home](docs/islands.png)

## Download

Get `AttendanceIsland.exe` from the [latest release](https://github.com/abdellaziz-ali/meshmesh/releases/latest) and double-click it. It is one file: no installer, no .NET, no administrator rights. It needs 64-bit Windows 10 or 11, and it is not signed, so Windows may warn the first time.

Then right-click an island: بتعرض إيه chooses what it shows, and الإعدادات has everything else.

## What an island does (right-click > بتعرض إيه, or الإعدادات)

- **Attendance**: press start and finish. It reminds you if you forgot either one, keeps a log and exports it to Excel. Several attendance islands show the same shift.
- **Focus**: a countdown for focus and break. Every focus island has its own.
- **Reminders**: shows its next reminder.
- **Clock**: time and date only.
- **Azkar**: shows a zekr and changes it every few minutes. Click for the whole text, how often to repeat it, and the next one.

Any other island can also show a zekr for a minute every 15 minutes to 3 hours (ذكر يظهر). It makes no sound, and does not appear during quiet hours or over a full-screen program.

A reminder rings on the island you choose, or on all of them, whatever the island does. It can be once, on chosen days, or every N minutes between chosen hours, and it can be snoozed for 5, 10 or 30 minutes. If its island is hidden or its screen is unplugged, it rings on the main island. During quiet hours reminders wait.

## Size

Pull the handle that appears at the lower corner of an island, or hold Ctrl and turn the wheel over it. The island, its text, its animals and their homes grow together, from 70% to 175%, and every island has its own size. A double click on the handle brings it back to 100%. The size is also in the right-click menu and in the settings (الشكل والصوت).

## Progress bar

A thin bar on every island follows its own job:

- **Attendance**: the hours worked today against a full day (8 hours, or as set under الحضور).
- **Focus**: how much of the focus or break has passed.
- **Reminders**: how close the next one is, over its interval or its last 24 hours.
- **Clock**: how much of the day has passed.
- **Azkar**: the place of the zekr in its chapter.

It hides when there is nothing to measure or while the island asks something. Turn it off for one island under الشكل والصوت.

## Animals

![The twelve animals in 3D](docs/animals.png)

- Cat, dog, squirrel, mouse, rabbit, fox, panda, giraffe, lion, penguin, monkey and elephant. Up to four on each island, with names. They are shown in 3D, with their hats, clothes and tools, or in 2D if you turn that off under عام.
- Each has a favourite toy: yarn, a buried bone, a hidden acorn, a wheel of cheese, a giant carrot, a butterfly, a bamboo pole, tree leaves, a drum, a fish and a belly slide, a banana, a bucket of water.
- Solo scenes: bath, friend, mouse chase, shopping, fishing, work, skateboard, magic, guitar, football, balloons, garden.
- Together on one island: chase, ball, nap, a fight over a toy, pyramid, dance, a show for the others, the lion's roar, a slide down the giraffe, the elephant's shower, the banana peel.
- Across the screens: hopping over platforms, web swinging, visits, gifts, tennis, and a snowball war in teams.
- Click an animal to play.

## Wars

The animals have weapons and go to war: a yarn slingshot, a bone boomerang, a cheese cannon, a carrot missile, a wooden sword, an elephant's water cannon and more, each animal its own, and modern ones that any of them can hold. No blood and no sound: a hit gives stars, a somersault or a sooty face and a funny word, and everyone makes up at the end.

- Four wars a day, spread over your working hours: three short ones and a massive one. A general picks a plan (ambush, siege or surprise attack) and the battle follows it.
- Every island with animals joins the massive war. They prepare for it all day: a council, training, a spy, supplies and an oath, and what happens there changes the battle. A lone animal fights straw dummies.
- Modern weapons: a pistol, a sniper with a red dot, a machine gun, a bazooka that costs two hearts and knocks over its own shooter, and a grenade that costs none but takes a turn. One rocket or grenade in ten is a dud, with a small flag in it.
- In the massive war one army gets a helicopter and the other a tank. The army that won the supplies flies. Two hits bring the helicopter down, and its pilot comes home under a parachute.
- With three screens or more, the first and the last are neighbours: shots, rockets and jumps leave at one outer edge and come in at the other when that is shorter. The helicopter flies over every screen, unless it is shot down first or an island has too little sky above it.
- A sign on each island names who fights there, with a line in the colour of its army, and counts the hearts of the army.
- Surprises: a crate from the sky or a flying saucer in the middle of a massive war, a last shot in slow motion, a jetpack, a sniper in a bush, and spies in disguise, under a cardboard box or with a drone.
- Finishing your shift before the massive war starts it then.
- A war waits while you are away, during quiet hours, a full-screen program or presentation, or while an island shows a reminder or question. One that is already running stops, with a truce, only for a reminder, a question or a full-screen program. Missed short wars do not pile up.
- الأسلحة chooses their weapons: الاتنين (both, as it comes), أسلحتهم المضحكة (only their own, without vehicles and surprises) or أسلحة حديثة (only modern ones).
- شكل الأسلحة chooses the look of all of them: ألوان فاقعة (bright toys that shoot corks, popcorn and melons, as it comes) or عسكري (black and olive, with bullets, rockets and explosions). What a hit does is the same. Both choices count from the next war or preparation.
- Turn them off, choose 1 to 12 a day and how many are massive, or try one, under الحرب. You can also start one from an island's menu (شغّل مشهد). There are no wars while the animals are hidden or Windows animations are off.

## Weather

Sun, rain, snow, wind, thunder or night around an island, a surprise that changes, or one that follows the time of day. The animals react: umbrellas, scarves, a snowman, a kite, a nightcap. Clicks go through it.

The real weather of a city is off unless you choose it. Then the name you type, and the place found for it, are sent to open-meteo.com about every half hour. Nothing else is sent.

## Azkar

The texts are those of Hisn al-Muslim, from hisnmuslim.com, shown word for word. Every island has its own choice of chapter, or can follow the time of day: morning and evening azkar from 4 to 12 and from 15 to 21, praise from 12 to 15, and sleep azkar at night.

Off unless an island uses it. Then the chapters are downloaded once and again after a month, and a copy in `azkar.json` keeps them working without internet. Nothing about you is sent.

## Hourly celebration

Every hour of the shift, or after any number of hours, every screen shows fireworks or breaks to pieces and mends itself. Choose the effect, how many hours (0.25 to 24), every time or once, counting from the start of the shift or from midnight, and whether it has sound.

It waits while you are away or while a full-screen program or presentation is running. Click a broken screen to end it at once. For the breaking effect the widget takes a picture of the screens, which stays in memory and is never saved.

## Screen sharing

Only you see the widget. Meetings, screen recordings and screenshots leave out its islands, animals, weather, celebrations, menus and settings, and show what is behind them. This includes your own screenshots. The Windows window for saving or opening a file can still show. Turn it off under عام (إخفاء الويدجت عن مشاركة الشاشة) to show the widget to others. It needs Windows 10 version 2004 or later.

## Profiles

A profile keeps the islands, their jobs, looks and animals. Switching never touches the log or the reminders. Exported settings leave out your name, QID, city, log and reminders.

## Sharing

Under المشاركة you can publish your islands for anyone who has the widget, and use theirs. It is off until you turn it on, type a name for yourself and a name for the share, and press انشر.

A share holds those two names, the islands on your screens now with their jobs, looks, weather and animals (and the animals' names), and the celebration choices. Everyone can see it, and nobody checks the names. It never holds your QID, city, log, reminders or the name for Excel. It stays as you published it until you update it. When you stop sharing it is deleted from the gallery, but people who already took it keep their copy.

A share you take becomes a new profile, so yours stay as they are. The celebration changes only if you ask for it.

The widget contacts the gallery only when you open that page or press something in it. The gallery runs on Neon, which receives your network address as any website does. The key that lets you change your share is in `share.json`; without that file you cannot change it any more.

## Lands and homes

Each island is a floating piece of ground. Every animal has its own part of it, with its own earth, edge and home: a cave for the lion, an igloo for the penguin, a tent for the fox, a piece of cheese for the mouse, and so on. Animals go home to sleep or to get out of the rain. Click a home to send its owner in, or to call it out.

Two animals can trade places, on one island or between two screens, and their homes and ground move with them. Ask for it with a right click (بدّل مكان) or with ⇄ in the settings. They also do it by themselves now and then, unless that is turned off under عام.

## Updates

Once a day the widget asks GitHub for the latest release of this repository. A newer `AttendanceIsland.exe` is downloaded, compared with the SHA-256 that GitHub gives for it, and installed when nobody has touched the computer for three minutes. If the new version does not start, the old one comes back. The log and choices stay where they are.

Turn it off, or check at once, in the settings under عام. Nothing about you is sent. With updates, the real weather and azkar off, and the sharing page not opened, the widget never goes online. Version 1.0.0 cannot update itself.

Before going back to a version older than 1.3.0 by hand, export your settings or copy `config.json`: older versions cannot read the choices of an azkar island and start with new ones. The log and reminders stay.

To publish a version: raise `Version` in `AttendanceIsland.csproj`, make the portable build, and attach it as `AttendanceIsland.exe` to a release tagged `v` and that number.

## Run it without installing

`AttendanceIsland.exe` from the portable build is one file with everything inside. Copy it anywhere, even a USB stick, and double-click.

Its data goes in `AttendanceIsland data` beside it, or in `%LOCALAPPDATA%\AttendanceIsland` if that place cannot be written to. It starts with Windows only if you choose that in the settings.

## Build

Data of a build in `app/` stays in `data/` (not committed): `state.json` is the log and reminders, `config.json` the choices and profiles, `share.json` the key of your share, `settings.json` the name and QID for export, work days and reminder hours. Version 1.1 moves the choices of 1.0 to `config.json` by itself and keeps the old file as `state.before-1.1.json`.

Build: `dotnet publish AttendanceIsland.csproj -c Release -o app`
Portable: `dotnet publish AttendanceIsland.csproj -p:PublishProfile=Portable` (makes `portable/AttendanceIsland.exe`)
Test: `dotnet run --project tests`

Options: `--autostart` starts it with Windows, `--update` installs a newer version at once, `--data <folder>` uses separate data, `--play <n>` opens with scene n of the main island, `--party Fireworks` or `--party Explosion` celebrates at once, `--war short` or `--war massive` starts a war at once (`--war massive:Airdrop` or `massive:Saucer` with that surprise, `short:Ambush-Siege` with these plans, of `Ambush`, `Siege` and `Raid`), `--war Council`, `Training`, `Spying`, `Supplies` or `Oath` plays that preparation (`Spying:Disguise`, `Spying:Box` or `Spying:Drone` in that way), `--arms` lets the animals of the main island stand still with their weapons (`--arms army Pistol` shows one weapon in the military look; the others are `Sniper`, `Gun`, `Bazooka` and `Grenade`), `--gallery <address>` uses another gallery.

## The gallery service

`gallery/` is the service behind المشاركة: a Neon Function and Postgres.

Test: `npm test`. Try it on this PC, with a database in memory: `npm run local`, then start the widget with `--gallery http://localhost:8787`.

To look after it: run `npx neon env pull --branch main --file .env.live` in `gallery/`, then `node --env-file=.env.live admin.ts` with `setup` (make the tables), `list` (reported shares), `restore <id>`, `delete <id>` or `delete-day <yyyy-mm-dd>`. To publish a change to the service: `npx neon deploy --branch main --env .env.live --no-env-pull`. Three reports hide a share until you restore or delete it.
