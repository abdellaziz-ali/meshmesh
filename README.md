# Attendance Island

A small always-on-top Windows widget, styled like the iPhone Dynamic Island, that times a work shift.

- Press start to begin and finish to end; the start time can be nudged by 5 minutes.
- If the computer is in use on a work day and no shift was started, it pulses and suggests the time the computer was first used.
- If a shift was left open overnight, it suggests the last activity time as the finish.
- A cat lives on top: it walks, hops, flips and naps, and plays short scenes (bath, a cat friend, a mouse chase, shopping, fishing, laptop work, skateboarding). It gets excited by reminders, and celebrates a finished shift. Click it to play; hide it from the right-click menu.
- Right-click for the log, Excel export, settings, start with Windows, and exit. Drag to move.

Data stays in `data/` (not committed): `state.json` is the log, `settings.json` holds the name and QID for export, work days and reminder hours.

Build: `dotnet publish AttendanceIsland.csproj -c Release -o app`
Test: `dotnet run --project tests`
