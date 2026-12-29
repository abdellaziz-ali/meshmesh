# Attendance Island

A small always-on-top Windows widget, styled like the iPhone Dynamic Island, with animals living on it. The interface is in Egyptian Arabic.

## What it does (right-click > تخصيص)

- **Attendance**: press start and finish. It reminds you if you forgot either one, keeps a log and exports it to Excel.
- **Focus**: a countdown for focus and break, with your own lengths.
- **Reminders**: shows the next reminder. Reminders (once, daily, or every N minutes) ring in every mode, and the animals on all screens hold up the text.

## Hourly celebration

Every hour of the shift, or after any number of hours, every screen shows fireworks or breaks to pieces and mends itself. In the customize window choose the effect, how many hours (0.25 to 24), every time or once, counting from the start of the shift or from midnight, and whether it has sound.

It waits while you are away or while a full-screen program or presentation is running. Click a broken screen to end it at once. For the breaking effect the widget takes a picture of the screens, which stays in memory and is never saved.

## Animals

- Cat, dog, squirrel, mouse, rabbit, fox or panda, chosen and named per screen.
- With several screens: one animal on the island's screen, one that travels between screens, or one on every screen. Drag a platform to move it.
- Solo scenes: bath, friend, mouse chase, shopping, fishing, work, skateboard, magic, guitar, football, balloons, garden.
- Across the screens: hopping over platforms, web swinging, visits, gifts, tennis, and a snowball war (cats have seven lives, everyone else five).
- Click an animal to play. Hide them all from the right-click menu.

## Run it without installing

`AttendanceIsland.exe` from the portable build is one file with everything inside. Copy it anywhere, even a USB stick, and double-click: no .NET, no installer, no administrator rights. It needs 64-bit Windows 10 or 11. The file is not signed, so Windows may warn the first time if it was downloaded.

Its data goes in `AttendanceIsland data` beside it, or in `%LOCALAPPDATA%\AttendanceIsland` if that place cannot be written to. It starts with Windows only if you choose that in the right-click menu.

## Build

Data of a build in `app/` stays in `data/` (not committed): `state.json` is the log and choices, `settings.json` holds the name and QID for export, work days and reminder hours.

Build: `dotnet publish AttendanceIsland.csproj -c Release -o app`
Portable: `dotnet publish AttendanceIsland.csproj -p:PublishProfile=Portable` (makes `portable/AttendanceIsland.exe`)
Test: `dotnet run --project tests`

Options: `--autostart` starts it with Windows, `--data <folder>` uses separate data, `--play <n>` opens with scene n, `--party Fireworks` or `--party Explosion` celebrates at once.
