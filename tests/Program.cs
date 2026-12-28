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

var dir = Path.Combine(Path.GetTempPath(), "attendance-" + Guid.NewGuid());
var store = new Store(dir);
a = New(); a.Begin(T(27, 8, 15)); a.Finish(T(27, 16, 5)); a.Begin(T(28, 8, 19));
store.SaveState(a.State);
var back = store.LoadState();
Check("running shift survives restart", T(28, 8, 19), back.ActiveStart);
Check("log survives restart", new Session(T(27, 8, 15), T(27, 16, 5)), back.Sessions.Single());
File.WriteAllText(Path.Combine(dir, "state.json"), "{ broken");
Check("damaged file starts empty", 0, store.LoadState().Sessions.Count);
Check("damaged file is kept", 1, Directory.GetFiles(dir, "*.damaged-*").Length);
Directory.Delete(dir, true);
if (args.Length > 0) Excel.Write(args[0], a.Days(), new Settings { EmployeeName = "Test <A&B>", Qid = "000" });

Console.WriteLine(failed == 0 ? "ALL PASSED" : $"{failed} FAILED");
return failed;
