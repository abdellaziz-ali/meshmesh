using AttendanceIsland;

int failed = 0;
void Check(string name, object? expected, object? actual)
{
    bool ok = Equals(expected, actual);
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}{(ok ? "" : $": expected {expected}, got {actual}")}");
}
DateTime T(int day, int h, int m = 0) => new(2026, 12, day, h, m, 0); // 28 Dec 2026 is a Monday
Attendance New() => new(new State(), new Settings());

var a = New();
a.Seen(T(28, 8, 19));
Check("no reminder inside grace", false, a.ReminderDue(T(28, 8, 20)));
Check("reminder after grace", true, a.ReminderDue(T(28, 8, 21)));
a.Seen(T(28, 9));
Check("first seen is kept", T(28, 8, 19), a.State.FirstSeen);
Check("no reminder late in the day", false, a.ReminderDue(T(28, 16)));
a.DismissToday(T(28, 9));
Check("dismissed today", false, a.ReminderDue(T(28, 9)));
a.Seen(T(29, 8));
Check("reminds again tomorrow", true, a.ReminderDue(T(29, 8, 5)));

a = New(); a.Seen(T(25, 9));
Check("no reminder on Friday", false, a.ReminderDue(T(25, 10)));
a = New(); a.Seen(T(28, 0, 30));
Check("after-midnight use is not the morning open", null, a.State.FirstSeen);

a = New(); a.Seen(T(28, 8, 19)); a.Begin(T(28, 8, 19));
Check("no reminder while running", false, a.ReminderDue(T(28, 10)));
a.MoveStart(-5, T(28, 10));
Check("start moves back", T(28, 8, 14), a.State.ActiveStart);
a.MoveStart(500, T(28, 10));
Check("start never passes now", T(28, 10), a.State.ActiveStart);
a.MoveStart(-5000, T(28, 10));
Check("start stays in its day", T(28, 0), a.State.ActiveStart);

a = New(); a.Begin(T(28, 8, 19));
var s = a.Finish(T(28, 14, 52));
Check("duration", "6 ساعات و33 دقيقة", Text.Duration(s.End - s.Start));
Check("no reminder after finishing", false, a.ReminderDue(T(28, 15)));
a.Resume(s);
Check("resume restores start", T(28, 8, 19), a.State.ActiveStart);
Check("resume removes the log entry", 0, a.State.Sessions.Count);
a.Finish(T(28, 12)); a.Begin(T(28, 13)); a.Finish(T(28, 15));
var d = a.Days().Single();
Check("first punch", T(28, 8, 19), d.First);
Check("last punch", T(28, 15), d.Last);
Check("break is not counted", new TimeSpan(5, 41, 0), d.Worked);

a = New(); a.Begin(T(28, 8)); a.Seen(T(28, 16, 5));
Check("same evening is not stale", false, a.ForgotToFinish(T(28, 23, 50)));
a.Seen(T(29, 8));
Check("next morning is stale", true, a.ForgotToFinish(T(29, 8)));
Check("suggests last activity", T(28, 16, 5), a.SuggestedFinish());

Check("two hours", "ساعتين", Text.Duration(TimeSpan.FromHours(2)));
Check("eleven hours", "11 ساعة ودقيقة", Text.Duration(new TimeSpan(11, 1, 0)));
Check("under a minute", "أقل من دقيقة", Text.Duration(TimeSpan.FromSeconds(30)));
Check("timer", "26:03:09", Text.Timer(new TimeSpan(26, 3, 9)));

var cats = new State { Names = ["لولو", "  "] };
Check("chosen cat name", "لولو", cats.NameOf(0));
Check("blank name falls back", "سمسم", cats.NameOf(1));
Check("default animals differ", Species.Dog, cats.AnimalOf(1));

var agenda = new Agenda([]);
var pray = new Reminder { Text = "a", Repeat = Repeat.Daily, At = new(12, 0, 0) };
var water = new Reminder { Text = "b", Repeat = Repeat.Every, Minutes = 30 };
var call = new Reminder { Text = "c", Repeat = Repeat.Once, At = new(7, 0, 0) };
agenda.Add(pray, T(28, 8)); agenda.Add(water, T(28, 8)); agenda.Add(call, T(28, 8));
Check("a passed time means tomorrow", T(29, 7), call.NextAt);
Check("nothing due yet", null, agenda.Due(T(28, 8, 29)));
Check("interval is due", water, agenda.Due(T(28, 8, 30)));
agenda.Snooze(water, T(28, 8, 30));
Check("snooze", null, agenda.Due(T(28, 8, 39)));
agenda.Done(water, T(28, 12, 0));
Check("interval restarts when done", T(28, 12, 30), water.NextAt);
Check("daily is due", pray, agenda.Due(T(28, 12, 1)));
agenda.Snooze(pray, T(28, 12, 1)); agenda.Done(pray, T(28, 12, 15));
Check("daily keeps its time after a snooze", T(29, 12), pray.NextAt);
agenda.Remove(water);
Check("one-time reminder is due", call, agenda.Due(T(29, 7)));
agenda.Done(call, T(29, 7));
Check("one-time reminder is gone, stale daily is skipped", null, agenda.Due(T(29, 18)));
Check("stale daily moves on", T(30, 12), pray.NextAt);
Check("fifth screen still gets a name", "مشمش", cats.NameOf(4));

var hourly = new Party();
Check("nothing at the start of a shift", null, hourly.Due(T(28, 8), T(28, 7, 59), T(28, 8)));
Check("nothing between hours", null, hourly.Due(T(28, 8), T(28, 9, 1), T(28, 9, 59)));
Check("first hour", "كمّلت ساعة!", hourly.Due(T(28, 8), T(28, 8, 59), T(28, 9)));
Check("third hour", "كمّلت 3 ساعات!", hourly.Due(T(28, 8), T(28, 10, 59), T(28, 11)));
Check("asleep for hours: only the latest", "كمّلت 5 ساعات!", hourly.Due(T(28, 8), T(28, 9, 30), T(28, 13, 10)));
Check("no shift, no party", null, hourly.Due(null, T(28, 8, 59), T(28, 9)));
var half = new Party { Hours = 2.5 };
Check("two and a half hours", "كمّلت 5 ساعات!", half.Due(T(28, 8), T(28, 12, 59), T(28, 13)));
var single = new Party { Hours = 8, Once = true };
Check("once", "كمّلت 8 ساعات!", single.Due(T(28, 8), T(28, 15, 59), T(28, 16)));
Check("once is not repeated", null, single.Due(T(28, 0), T(28, 15, 59), T(28, 16)));
var clock = new Party { Hours = 1, From = CountFrom.Midnight };
Check("on the hour", "الساعة 14:00", clock.Due(null, T(28, 13, 59), T(28, 14)));
Check("at midnight", "الساعة 00:00", clock.Due(null, T(28, 23, 59), T(29, 0)));
Check("off", null, new Party { Blast = Blast.None }.Due(T(28, 8), T(28, 8, 59), T(28, 9)));
Check("damaged hours", null, new Party { Hours = 0 }.Due(T(28, 8), T(28, 8, 59), T(28, 9)));

var dir = Path.Combine(Path.GetTempPath(), "attendance-" + Guid.NewGuid());
var store = new Store(dir);
a = New(); a.Begin(T(27, 8, 15)); a.Finish(T(27, 16, 5)); a.Begin(T(28, 8, 19));
a.State.Screens = ScreenMode.Roam; a.State.Reminders.Add(pray); a.State.Platforms["S2"] = new Platform(400, 90);
a.State.Party.Hours = 1.5; a.State.Party.Blast = Blast.Explosion;
store.SaveState(a.State);
var back = store.LoadState();
Check("running shift survives restart", T(28, 8, 19), back.ActiveStart);
Check("log survives restart", new Session(T(27, 8, 15), T(27, 16, 5)), back.Sessions.Single());
Check("reminder survives restart", (pray.Text, pray.NextAt), (back.Reminders[0].Text, back.Reminders[0].NextAt));
Check("screen mode survives restart", ScreenMode.Roam, back.Screens);
Check("celebration survives restart", (1.5, Blast.Explosion), (back.Party.Hours, back.Party.Blast));
Check("platform place survives restart", new Platform(400, 90), back.Platforms["S2"]);
File.WriteAllText(Path.Combine(dir, "state.json"), """{ "ShowPet": true, "Sessions": [] }""");
Check("older file gets the new defaults", ScreenMode.Each, store.LoadState().Screens);
File.WriteAllText(Path.Combine(dir, "state.json"), "{ broken");
Check("damaged file starts empty", 0, store.LoadState().Sessions.Count);
string place = Path.Combine(dir, "place"), own = Path.Combine(dir, "own");
Check("data goes beside the program", Path.Combine(place, "AttendanceIsland data"), Store.Folder(place + Path.DirectorySeparatorChar, own));
Check("nothing left by the write test", 0, Directory.GetFiles(Path.Combine(place, "AttendanceIsland data")).Length);
File.WriteAllText(Path.Combine(dir, "locked"), "");
Check("no write access: the user's folder", own, Store.Folder(Path.Combine(dir, "locked"), own));
Check("app folder keeps its data folder", Path.Combine(dir, "data"), Store.Folder(Path.Combine(dir, "app"), own));
Check("damaged file is kept", 1, Directory.GetFiles(dir, "*.damaged-*").Length);
Directory.Delete(dir, true);
if (args.Length > 0) Excel.Write(args[0], a.Days(), new Settings { EmployeeName = "Test <A&B>", Qid = "000" });

Console.WriteLine(failed == 0 ? "ALL PASSED" : $"{failed} FAILED");
return failed;
