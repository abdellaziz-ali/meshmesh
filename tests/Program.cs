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

// Days, hours, pausing and quiet time.
var meeting = new Reminder { Text = "m", Repeat = Repeat.Daily, At = new(10, 30, 0), Days = [DayOfWeek.Sunday, DayOfWeek.Tuesday] };
Agenda.Schedule(meeting, T(28, 8));
Check("chosen days only", T(29, 10, 30), meeting.NextAt);
Agenda.Schedule(meeting, T(29, 10, 30));
Check("then the next chosen day", new DateTime(2027, 1, 3, 10, 30, 0), meeting.NextAt);
var drink = new Reminder { Text = "w", Repeat = Repeat.Every, Minutes = 60, From = new(8, 0, 0), Until = new(16, 0, 0), Days = [DayOfWeek.Monday, DayOfWeek.Wednesday] };
Agenda.Schedule(drink, T(28, 14)); Check("inside its hours", T(28, 15), drink.NextAt);
Agenda.Schedule(drink, T(28, 15, 30)); Check("after its hours: next chosen day", T(30, 8), drink.NextAt);
Agenda.Schedule(drink, T(28, 5)); Check("before its hours: when they start", T(28, 8), drink.NextAt);
var night = new Quiet { On = true };
Check("quiet across midnight, evening", T(29, 7), night.After(T(28, 23)));
Check("quiet across midnight, morning", T(29, 7), night.After(T(29, 3)));
Check("not quiet", T(28, 12), night.After(T(28, 12)));
Check("quiet at noon", T(28, 14), new Quiet { On = true, From = new(12, 0, 0), Until = new(14, 0, 0) }.After(T(28, 12)));
var calm = new Agenda([], () => night);
var pill = new Reminder { Text = "p", Repeat = Repeat.Daily, At = new(23, 0, 0), Widget = 2 };
calm.Add(pill, T(28, 12));
Check("held back in quiet time", null, calm.Due(T(29, 6, 59)));
Check("rings when quiet time ends", pill, calm.Due(T(29, 7)));
calm.Pause(pill, true, T(29, 7));
Check("paused", 0, calm.AllDue(T(29, 8)).Count);
Check("paused is not next", null, calm.Next);
calm.Pause(pill, false, T(29, 8));
Check("resumed for the next time", T(29, 23), pill.NextAt);
calm.Snooze(pill, T(29, 12), 5);
Check("chosen snooze", T(29, 12, 5), pill.NextAt);
var two = new Agenda([]);
two.Add(new Reminder { Text = "late", Repeat = Repeat.Once, At = new(9, 1, 0) }, T(28, 8));
two.Add(new Reminder { Text = "early", Repeat = Repeat.Once, At = new(9, 0, 0) }, T(28, 8));
Check("two at once wait in order", "early late", string.Join(" ", two.AllDue(T(28, 9, 5)).Select(r => r.Text)));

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
a.State.Timers[2] = new Countdown(T(28, 9), true); a.State.Reminders.Add(pray); a.State.Platforms["S2"] = new Platform(400, 90);
store.SaveState(a.State);
var back = store.LoadState();
Check("running shift survives restart", T(28, 8, 19), back.ActiveStart);
Check("log survives restart", new Session(T(27, 8, 15), T(27, 16, 5)), back.Sessions.Single());
Check("reminder survives restart", (pray.Text, pray.NextAt), (back.Reminders[0].Text, back.Reminders[0].NextAt));
Check("countdown survives restart", new Countdown(T(28, 9), true), back.Timers[2]);
Check("platform place survives restart", new Platform(400, 90), back.Platforms["S2"]);

// Updates.
const string Repo = "me/it";
string Answer(string tag = "v1.2.0", string name = "AttendanceIsland.exe", string url = "https://github.com/me/it/releases/download/v1.2.0/AttendanceIsland.exe", string? digest = null, string pre = "false") => $$"""
    { "tag_name": "{{tag}}", "draft": false, "prerelease": {{pre}}, "assets": [{ "name": "notes.txt", "size": 5, "browser_download_url": "x" }, { "name": "{{name}}", "size": 100, "digest": "{{digest ?? "sha256:" + new string('a', 64)}}", "browser_download_url": "{{url}}" }] }
    """;
bool Offers(string json, string current = "1.1.0.0") => Release.Newer(json, new Version(current), Repo) is not null;
Check("newer version", true, Offers(Answer()));
Check("1.10 is newer than 1.9", true, Offers(Answer("v1.10.0"), "1.9.0.0"));
Check("same version", false, Offers(Answer(), "1.2.0.0"));
Check("short number is the same version", false, Offers(Answer("v1.2"), "1.2.0.0"));
Check("older version", false, Offers(Answer("v1.0.0")));
Check("preview is ignored", false, Offers(Answer(pre: "true")));
Check("release without the program", false, Offers(Answer(name: "other.exe")));
Check("no checksum, no update", false, Offers(Answer(digest: "")));
Check("another place is refused", false, Offers(Answer(url: "https://example.com/AttendanceIsland.exe")));
Check("another repository is refused", false, Offers(Answer(url: "https://github.com/you/it/releases/download/v1.2.0/AttendanceIsland.exe")));
Check("odd version name", false, Offers(Answer("latest")));

// Moving from version 1.0.
string Old(string screens) => """
    { "ActiveStart": "2026-12-29T08:02:09+03:00", "ShowPet": true, "Screens": "MODE", "Names": ["لولو", " ", "بندق"], "Animals": ["Cat", "Mouse", "Panda"],
      "Tool": "Focus", "FocusMinutes": 40, "TimerEnds": "2026-12-29T09:00:00", "OnBreak": true, "Left": 100, "Top": 30,
      "Reminders": [{ "Text": "x", "Repeat": "Daily", "At": "12:00:00", "NextAt": "2026-12-29T12:00:00" }],
      "Party": { "Blast": "Surprise", "Hours": 0.25, "Sound": true }, "Platforms": { "S2": { "Middle": 5, "Top": 90 } },
      "Sessions": [{ "Start": "2026-12-28T08:09:00", "End": "2026-12-28T16:00:00" }] }
    """.Replace("MODE", screens);
(State, Config) Move(string screens)
{
    foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
    File.WriteAllText(Path.Combine(dir, "state.json"), Old(screens));
    var st = store.LoadState();
    store.LoadConfig(st);
    st = store.LoadState(); // as after a restart
    return (st, store.LoadConfig(st));
}
var (moved, chosen) = Move("Each");
var w = chosen.For(3);
Check("animals move", "Cat Mouse Panda", string.Join(" ", w.Select(x => x.Pets.Single().Species)));
Check("names move, blank gets one", "لولو سمسم بندق", string.Join(" ", w.Select(x => x.Pets[0].Name)));
Check("tool moves to the main island", (Tool.Focus, 40, Tool.Reminders), (w[0].Tool, w[0].FocusMinutes, w[1].Tool));
Check("running countdown moves", new Countdown(new DateTime(2026, 12, 29, 9, 0, 0), true), moved.Timers[1]);
Check("celebration moves", (Blast.Surprise, 0.25, true), (chosen.Party.Blast, chosen.Party.Hours, chosen.Party.Sound));
Check("shift, log and reminder stay", (true, 1, "x", 1), (moved.ActiveStart is not null, moved.Sessions.Count, moved.Reminders[0].Text, moved.Reminders[0].Widget));
Check("island stays in its place", (295.0, 82.0, new Platform(5, 90)), (moved.Middle!.Value, moved.Above!.Value, moved.Platforms["S2"]));
Check("old file is kept aside", true, File.ReadAllText(Path.Combine(dir, "state.before-1.1.json")).Contains("\"Panda\""));
Check("one screen only", "True False False", string.Join(" ", Move("One").Item2.For(3).Select(x => x.Shown)));
Check("one traveller", "1 0 0", string.Join(" ", Move("Roam").Item2.For(3).Select(x => x.Pets.Count)));
Check("a fourth screen gets an island", 4, chosen.For(4).Count);

chosen.City = "Somewhere"; chosen.Profile.Widgets[1].Sky = SkyMode.Rain;
var sent = chosen.Export();
Check("the city is not exported", false, sent.Contains("Somewhere"));
Check("export and import", SkyMode.Rain, Config.Import(sent)!.Profile.Widgets[1].Sky);
Check("not our file", null, Config.Import("{ \"a\": 1 }"));
Check("not json", null, Config.Import("hello"));
var odd = Config.Import("""{ "Active": 9, "Profiles": [{ "Name": "", "Widgets": [{ "Shown": false, "FocusMinutes": -4, "Opacity": 0, "Pets": [{ "Name": "a very very long name" }, null, {}, {}, {}, {}] }] }] }""")!;
Check("odd values are repaired", (0, "بروفايل", true, 1, 0.4, 4, 14), (odd.Active, odd.Profile.Name, odd.Profile.Widgets[0].Shown, odd.Profile.Widgets[0].FocusMinutes, odd.Profile.Widgets[0].Opacity, odd.Profile.Widgets[0].Pets.Count, odd.Profile.Widgets[0].Pets[0].Name.Length));
foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
Check("new user", (1, Species.Cat), (store.LoadConfig(new State()).For(1).Count, store.LoadConfig(new State()).For(1)[0].Pets[0].Species));
File.WriteAllText(Path.Combine(dir, "state.json"), "{ broken");
Check("damaged file starts empty", 0, store.LoadState().Sessions.Count);

var shift = new State { ActiveStart = T(28, 12), Sessions = [new(T(28, 8), T(28, 10)), new(T(27, 8), T(27, 16))] };
Check("shift counts the whole day", 0.5, Progress.Shift(shift, 8, T(28, 14)));
Check("shift never passes full", 1.0, Progress.Shift(shift, 8, T(28, 23)));
Check("no shift, no bar", null, Progress.Shift(new State(), 8, T(28, 9)));
Check("focus", 0.4, Progress.Timer(new Countdown(T(28, 9, 25), false), 25, T(28, 9, 10)));
Check("a longer focus starts empty", 0.0, Progress.Timer(new Countdown(T(28, 9, 40), false), 25, T(28, 9)));
Check("no timer, no bar", null, Progress.Timer(null, 25, T(28, 9)));
Check("reminder by minutes", 0.75, Progress.Wait(new Reminder { Repeat = Repeat.Every, Minutes = 60, NextAt = T(28, 10) }, T(28, 9, 45)));
Check("reminder far away", 0.0, Progress.Wait(new Reminder { Repeat = Repeat.Once, NextAt = T(30, 10) }, T(28, 9)));
Check("daily reminder", 0.5, Progress.Wait(new Reminder { Repeat = Repeat.Daily, NextAt = T(28, 21) }, T(28, 9)));
Check("the day", 0.25, Progress.Day(T(28, 6)));
Check("azkar", (0.25, 1.0), (Progress.Reading(0, 4)!.Value, Progress.Reading(3, 4)!.Value));

var read = Azkar.Read("""{ "أذكار": [{ "ARABIC_TEXT": " ((ذكر)) (ثلاث مرات). ", "REPEAT": 3 }, { "ARABIC_TEXT": "" }, { "ID": 5 }, { "ARABIC_TEXT": "تاني" }] }""", T(28, 9))!;
Check("azkar are read, empty ones are not", ("أذكار", 2, 3, 1), (read.Title, read.Items.Count, read.Items[0].Repeat, read.Items[1].Repeat));
Check("the words are kept as they are", "((ذكر)) (ثلاث مرات).", read.Items[0].Text);
Check("one line has no double brackets", "ذكر (ثلاث مرات).", read.Items[0].Brief);
Check("not azkar", (true, true, true), (Azkar.Read("<html>", T(28, 9)) is null, Azkar.Read("[]", T(28, 9)) is null, Azkar.Read("{ \"a\": 1 }", T(28, 9)) is null));
Check("azkar by the time of day", "28 27 130 27 28", string.Join(" ", new[] { 3, 4, 12, 15, 21 }.Select(h => Azkar.At(0, T(28, h)))));
Check("a chosen chapter all day", 25, Azkar.At(25, T(28, 3)));
store.SaveAzkar(new() { [27] = read });
Check("the copy works without internet", "((ذكر)) (ثلاث مرات).", new Azkar(store).For(27, T(28, 9))?.Items[0].Text);
string Chapters(params WidgetConfig[] w) => string.Join(" ", Azkar.Wanted(w));
Check("azkar stay offline until chosen", "", Chapters([.. new Config().For(3)]));
Check("each island has its own azkar", "25 28 129", Chapters(new() { Tool = Tool.Azkar, Azkar = new() { Group = 28 } }, new() { Tool = Tool.Azkar, Azkar = new() { Group = 25 } }, new() { ZekrEvery = 30, Azkar = new() { Group = 129 } }));
Check("the day needs three chapters", "27 28 130", Chapters(new WidgetConfig { Tool = Tool.Azkar }));
Check("a hidden island needs nothing", "", Chapters(new WidgetConfig { Tool = Tool.Azkar, Shown = false }));
Check("hidden from shared screens unless turned off", (true, false), (Config.Import("""{ "Profiles": [] }""")!.HideFromCapture, Config.Import("""{ "Profiles": [], "HideFromCapture": false }""")!.HideFromCapture));
var zc = Config.Import("""{ "Profiles": [{ "Widgets": [{ "Azkar": { "Group": -3, "Minutes": 0 } }, { "Azkar": null }] }] }""")!.Profile.Widgets;
Check("odd azkar choices are repaired", (0, 1, 0, 10), (zc[0].Azkar.Group, zc[0].Azkar.Minutes, zc[1].Azkar.Group, zc[1].Azkar.Minutes));

Config Mine()
{
    var c = new Config { City = "Doha", Profiles = [new Profile { Name = "Private" }], Party = new Party { Hours = 3 } };
    c.For(4);
    (c.Profile.Widgets[1].Shown, c.Profile.Widgets[1].Pets[0].Name, c.Profile.Widgets[3].Pets[0].Name) = (false, "Hidden", "Unplugged");
    c.Profile.Widgets[2].Sky = SkyMode.Real;
    return c;
}
var made = Share.Of(Mine(), 3, " Ali ", "Farm", new Version(1, 4, 0, 0));
var words = Store.Write(made);
Check("only the islands that are seen are shared", "1 3", string.Join(" ", made.Islands.Select(x => x.Id)));
Check("nothing private is shared", "", string.Join(" ", new[] { "Doha", "Private", "Hidden", "Unplugged", "Quiet", "City", "Qid" }.Where(words.Contains)));
string Keys(System.Text.Json.JsonElement e) => string.Join(" ", e.EnumerateObject().Select(x => x.Name));
var doc = System.Text.Json.JsonDocument.Parse(words).RootElement;
// The service refuses other fields. Before adding one here, add it to gallery/src/shape.ts and deploy that first.
Check("fields of a share", "Name Owner Version Islands Party", Keys(doc));
Check("fields of an island", "Id Shown Tool Pets Sky Tint Size Scale Opacity Sound Bar FocusMinutes BreakMinutes ZekrEvery Azkar", Keys(doc.GetProperty("Islands")[0]));
Check("fields of an animal", "Species Name Coat", Keys(doc.GetProperty("Islands")[0].GetProperty("Pets")[0]));
Check("fields of azkar and celebration", "Group Minutes, Blast Hours Once From Sound", Keys(doc.GetProperty("Islands")[0].GetProperty("Azkar")) + ", " + Keys(doc.GetProperty("Party")));
var taker = new Config { City = "Cairo" };
taker.For(1)[0].Pets[0].Name = "Mine";
Share.Read(words)!.AddTo(taker, party: false);
Check("a taken share is a new profile", (2, 1, "Farm", 2, "Mine", 1.0), (taker.Profiles.Count, taker.Active, taker.Profile.Name, taker.Profile.Widgets.Count, taker.Profiles[0].Widgets[0].Pets[0].Name, taker.Party.Hours));
Check("a taken share never sends the city", SkyMode.ByTime, taker.Profile.Widgets[1].Sky);
Share.Read(words)!.AddTo(taker, party: true);
Check("the celebration only when asked", 3.0, taker.Party.Hours);
Check("an animal of a newer version", null, Share.Read(words.Replace("\"Cat\"", "\"Dragon\"")));
Check("not a share", true, Share.Read("null") is null && Share.Read("<html>") is null && Share.Read("{ \"Islands\": null }") is null);
var bad = Share.Read("""{ "Name": null, "Islands": [null, { "Pets": null, "Opacity": 9 }], "Party": null }""")!;
bad.AddTo(taker, party: true);
Check("an odd share is repaired", ("بروفايل", 1, 1.0), (taker.Profile.Name, taker.Profile.Widgets.Count, taker.Profile.Widgets[0].Opacity));
Check("half an emoji is dropped", ("a", "a😀"), (Share.Tidy("a😀", 2), Share.Tidy("a😀", 3)));
Check("unseen characters are dropped", ("ab", ""), (Share.Tidy(" a\u202eb\0 ", 24), Share.Tidy("\u200b", 24)));
store.SaveShare(new MyShare { Id = "i", Key = "secret-key" });
Check("the key is kept", "secret-key", store.LoadShare().Key);
Check("the key is not exported", false, taker.Export().Contains("secret-key"));

var sizes = Config.Import("""{ "Profiles": [{ "Widgets": [{ "Size": "Small" }, { "Size": "Large" }, {}, { "Size": "Small", "Scale": 1.5 }, { "Scale": 99 }, { "Scale": 0 }] }] }""")!.Profile.Widgets;
Check("old sizes are kept, odd ones repaired", "0.85 1.15 1 1.5 1.75 0.7", string.Join(" ", sizes.Select(x => FormattableString.Invariant($"{x.Zoom}"))));
Check("older versions get the closest size", (IslandSize.Large, IslandSize.Small), (sizes[3].Size, sizes[5].Size));

(Campaign C, State S, WarChoices W) Wars(int n = 4, int massive = 1)
{
    var state = new State(); var w = new WarChoices { PerDay = n, Massive = massive };
    var c = new Campaign(state, () => w, () => 8);
    c.Seen(T(28, 8));
    return (c, state, w);
}
string Day(int n, int massive) // every minute from 8 to 16, each war fought at once
{
    var (c, _, _) = Wars(n, massive); var all = new List<string>();
    for (var t = T(28, 8); t <= T(28, 16); t = t.AddMinutes(1))
        if (c.Due(t) is { Kind: not Alarm.Prepare } call) { c.Fought(call.Kind == Alarm.Massive, t); all.Add((call.Kind == Alarm.Massive ? "M" : "s") + t.ToString("H:mm")); }
    return string.Join(" ", all);
}
Check("a default day", "s9:00 s11:00 M13:00 s15:00", Day(4, 1));
Check("one war", "M12:00", Day(1, 1));
Check("five wars: the later on a tie", "s8:48 s10:24 s12:00 M13:36 s15:12", Day(5, 1));
Check("two massive", "s9:00 M11:00 s13:00 M15:00", Day(4, 2));
Check("twelve wars", 12, Day(12, 1).Split(' ').Length);

var (war, day, wanted) = Wars();
Check("the first preparation", new Call(Alarm.Prepare, Moment.Council), war.Due(T(28, 8, 50)));
war.Prepared(Moment.Council, war.Prepare(Moment.Council, new Random(1)));
Check("shown once", null, war.Due(T(28, 8, 55)));
Check("both have a plan", true, day.War!.Edge is { Left: not null, Right: not null });
Check("a war goes first", Alarm.Short, war.Due(T(28, 9, 40))!.Kind);
war.Fought(false, T(28, 9, 40));
Check("a missed preparation is skipped", Moment.Spying, war.Due(T(28, 10, 35))!.Moment);
Check("the massive war is kept, the short one dropped", Alarm.Massive, war.Due(T(28, 22))!.Kind);
war.Fought(true, T(28, 22));
Check("nothing piles up", null, war.Due(T(28, 23)));
Check("a new plan for a new war", null, day.War!.Edge.Left);
Check("still the same day at 3", false, war.Seen(T(29, 3, 59)));
Check("a new day at 4", true, war.Seen(T(29, 4)));
Check("nothing left from yesterday", null, war.Due(T(29, 4, 1)));

(war, day, _) = Wars();
string untouched = Store.Write(day);
Check("a massive war waits for its chance, however often it is asked for", true, Enumerable.Range(0, 61).All(m => war.Due(T(28, 13).AddMinutes(m)) == new Call(Alarm.Massive)));
Check("asking changes nothing", untouched, Store.Write(day));

(war, day, _) = Wars();
war.Prepared(Moment.Supplies, war.Prepare(Moment.Supplies, new Random(1)));
Check("sandbags until the day ends", (true, true, false), (war.Stocked(T(28, 13)), war.Stocked(T(29, 3, 59)), war.Stocked(T(29, 4))));
war.Fought(false, T(28, 13));
Check("a short war leaves them", true, war.Stocked(T(28, 13, 1)));
war.Fought(true, T(28, 14));
Check("the massive one takes them", false, war.Stocked(T(28, 14, 1)));

(war, day, wanted) = Wars();
war.Fought(false, T(28, 12, 50)); war.Over(T(28, 12, 51));
Check("20 minutes between wars", ((Call?)null, Alarm.Massive), (war.Due(T(28, 13, 10)), war.Due(T(28, 13, 11))!.Kind));
wanted.PerDay = 12;
Check("more wars: no burst", Alarm.Prepare, war.Due(T(28, 12, 52))!.Kind); // only the oath, whose time it is
wanted.On = false;
Check("switched off", ((Call?)null, (DateTime?)null), (war.Due(T(28, 14)), war.Next(T(28, 14))));

(war, day, _) = Wars();
war.Finished(new Session(T(27, 8), T(28, 8, 1)), T(28, 8, 1));
Check("a forgotten shift starts nothing", null, war.Due(T(28, 8, 2)));
war.Fought(false, T(28, 11)); war.Over(T(28, 11, 1));
war.Finished(new Session(T(28, 8), T(28, 11, 5)), T(28, 11, 5));
Check("finishing starts it, whatever the 20 minutes", Alarm.Massive, war.Due(T(28, 11, 5))!.Kind);
war.Cut(T(28, 11, 5));
Check("not again at once", ((Call?)null, Alarm.Massive), (war.Due(T(28, 11, 6)), war.Due(T(28, 11, 7))!.Kind));
war.Fought(true, T(28, 11, 7));
Check("only the last short one is left", ((Call?)null, Alarm.Short), (war.Due(T(28, 13, 1)), war.Due(T(28, 15))!.Kind));

var again = new Campaign(Store.Read<State>(Store.Write(day))!, () => new WarChoices(), () => 8);
Check("a restart continues the day", null, again.Due(T(28, 13, 1)));
Check("the next war", T(28, 15), again.Next(T(28, 13, 1)));
Check("cutting the armies", (1, 1, 2, 3), (Campaign.CutAt([2]), Campaign.CutAt([4, 1, 1]), Campaign.CutAt([1, 1, 2]), Campaign.CutAt([1, 1, 1, 4])));
Check("odds", (65, 90, 0), (Campaign.Odds(false, false, false, false), Campaign.Odds(true, true, false, false), Campaign.Odds(true, true, false, true)));
var spies = Enumerable.Range(0, 200).Select(i => war.Prepare(Moment.Spying, new Random(i))).ToList();
Check("some spies are caught", true, spies.Any(e => e.Spy == e.First) && spies.Any(e => e.Spy != e.First));
var strange = Config.Import("""{ "Profiles": [], "War": { "PerDay": 99, "Massive": 0 } }""")!.War;
Check("odd war choices are repaired", (12, 1), (strange.PerDay, strange.Massive));
Check("an old file gets the default", (true, 4, 1), Config.Import("""{ "Profiles": [], "War": null }""")!.War is var o ? (o.On, o.PerDay, o.Massive) : default);

(war, day, wanted) = Wars();
war.Fought(true, T(28, 13));
wanted.PerDay = 5; // the massive place moves to 13:36
Check("a fought massive war is not repeated by more wars", (Alarm.Short, (DateTime?)T(28, 13, 36)), (war.Due(T(28, 13, 36))!.Kind, war.Next(T(28, 13, 30))));
Check("and gets no preparations", null, war.Due(T(28, 13, 20)));
(wanted.PerDay, wanted.Massive) = (4, 2);
Check("asking for two brings another", Alarm.Massive, war.Due(T(28, 15))!.Kind);

(war, day, _) = Wars();
war.Fought(true, T(28, 13));
war.Finished(new Session(T(28, 8), T(28, 13, 30)), T(28, 13, 30));
Check("a finish after the massive war starts nothing", null, war.Due(T(28, 13, 30)));

double length = 8;
var longer = new Campaign(new State(), () => new WarChoices(), () => length);
longer.Seen(T(28, 8));
longer.Finished(new Session(T(28, 8), T(28, 11, 5)), T(28, 11, 5));
longer.Fought(true, T(28, 11, 5));
length = 10; // the massive place moves to 14:15
longer.Fought(false, T(28, 11, 50));
Check("a longer day does not repeat it", (Alarm.Short, T(28, 14, 15)), (longer.Due(T(28, 14, 15))!.Kind, longer.Next(T(28, 14, 15))!.Value));

(war, day, _) = Wars(4, 2);
war.Fought(false, T(28, 10, 45)); war.Over(T(28, 11, 30));
Check("a held back massive war blocks the next one's preparations", null, war.Due(T(28, 11, 41)));
war.Fought(true, T(28, 11, 50));
Check("which come after it", new Call(Alarm.Prepare, Moment.Council), war.Due(T(28, 11, 51)));

(war, day, _) = Wars();
war.Fought(false, T(28, 9)); war.Over(T(28, 9, 1));
Check("an overdue preparation leaves a minute after a war", ((Call?)null, new Call(Alarm.Prepare, Moment.Council)), (war.Due(T(28, 9, 1).AddSeconds(59)), war.Due(T(28, 9, 2))));

(war, day, _) = Wars();
war.Fought(false, T(28, 12, 50)); war.Over(T(28, 12, 51));
Check("the next war is after the rest, before and after its place", ((DateTime?)T(28, 13, 11), (DateTime?)T(28, 13, 11)), (war.Next(T(28, 12, 55)), war.Next(T(28, 13, 5))));
Check("which is when it comes", ((Call?)null, Alarm.Massive), (war.Due(T(28, 13, 11).AddSeconds(-1)), war.Due(T(28, 13, 11))!.Kind));
Check("after the rest a waiting war is now", T(28, 13, 30), war.Next(T(28, 13, 30)));
war.Finished(new Session(T(28, 8), T(28, 13)), T(28, 13));
Check("a called war does not rest", (T(28, 13), Alarm.Massive), (war.Next(T(28, 13))!.Value, war.Due(T(28, 13))!.Kind));
war.Cut(T(28, 13));
Check("only when it was cut", (T(28, 13, 2), (Call?)null), (war.Next(T(28, 13, 1))!.Value, war.Due(T(28, 13, 1))));
var late = new Campaign(new State(), () => new WarChoices(), () => 8);
late.Seen(T(28, 22)); // places at 23, 1, 3 and 5
late.Fought(true, T(29, 3));
Check("a place after the war day has ended never comes", null, late.Next(T(29, 3, 30)));

// The clock is set back.
(war, day, _) = Wars();
war.Fought(false, T(28, 9)); war.Cut(T(28, 20));
Check("a cut in the future holds nothing back", (new Call(Alarm.Massive), (DateTime?)T(28, 13, 5)), (war.Due(T(28, 13, 5)), war.Next(T(28, 13, 5))));
(war, day, _) = Wars();
war.Fought(false, T(28, 15)); war.Over(T(28, 15, 1));
Check("nor does a war in the future", (new Call(Alarm.Massive), (DateTime?)T(28, 13), (DateTime?)T(28, 13, 30)), (war.Due(T(28, 13, 30)), war.Next(T(28, 9)), war.Next(T(28, 13, 30))));
length = 0;
var none = new Campaign(new State(), () => new WarChoices(), () => length);
none.Seen(T(28, 8));
Check("a day of no hours, before its beginning", null, none.Due(T(28, 7, 59)));

// At least one massive war a day, whatever is changed.
(war, day, wanted) = Wars();
war.Fought(false, T(28, 12, 10)); war.Over(T(28, 12, 11));
wanted.PerDay = 1; // its place is 12:00
Check("fewer wars do not lose the massive one", ((Call?)null, new Call(Alarm.Massive), (DateTime?)T(28, 12, 31)), (war.Due(T(28, 12, 30)), war.Due(T(28, 12, 31)), war.Next(T(28, 12, 30))));
war.Fought(true, T(28, 12, 31));
Check("and it is not repeated", ((Call?)null, (DateTime?)null), (war.Due(T(28, 20)), war.Next(T(28, 20))));
bool repeated = false;
for (int n = 1; n <= 12; n++) { wanted.PerDay = n; for (var t = T(28, 12, 52); t < T(29, 4); t = t.AddMinutes(10)) repeated |= war.Due(t)?.Kind == Alarm.Massive; }
Check("by no number of wars", false, repeated);

foreach (var (name, json) in new[] {
    ("no list of shown", """{ "War": { "Began": "2026-12-28T08:00:00", "Shown": null } }"""),
    ("no results", """{ "War": { "Began": "2026-12-28T08:00:00", "Edge": null } }"""),
    ("an empty day", """{ "War": {} }""") })
{
    var loaded = Store.Read<State>(json)!;
    var broken = new Campaign(loaded, () => new WarChoices(), () => 8);
    broken.Due(T(28, 8, 50)); broken.Next(T(28, 8, 50));
    broken.Seen(T(28, 8));
    broken.Prepared(Moment.Council, broken.Prepare(Moment.Council, new Random(1)));
    Check("a damaged war day: " + name, ((Call?)null, (DateTime?)T(28, 9), true), (broken.Due(T(28, 8, 55)), broken.Next(T(28, 8, 55)), loaded.War!.Edge.Left is not null));
}

// The weapons of an army, the general first, over many throws of the dice.
IEnumerable<Weapon[]> Dealt(Arsenal arsenal, int soldiers, bool sniper = false) => Enumerable.Range(0, 500).Select(seed => new Kit(arsenal, Finish.Toy).Deal(soldiers, sniper, new Random(seed)));
bool Always(Arsenal arsenal, Func<Weapon[], int, bool> holds, int from = 1, bool sniper = false) => Enumerable.Range(from, 7 - from).All(n => Dealt(arsenal, n, sniper).All(w => holds(w, n)));
var arsenals = Enum.GetValues<Arsenal>();
Check("a weapon for everybody", true, arsenals.All(k => Always(k, (w, n) => w.Length == n) && Always(k, (w, n) => w.Length == n, sniper: true)));
Check("funny weapons only", true, Always(Arsenal.Own, (w, _) => w.All(x => x == Weapon.Own)) && Always(Arsenal.Own, (w, _) => w.All(x => x == Weapon.Own), sniper: true));
Check("modern weapons only", true, Always(Arsenal.Modern, (w, _) => !w.Contains(Weapon.Own)));
Check("both: the general keeps its own", true, Always(Arsenal.Both, (w, _) => w[0] == Weapon.Own, from: 2) && Always(Arsenal.Both, (w, _) => w[0] == Weapon.Own, from: 2, sniper: true));
Check("both: half of them modern", true, Always(Arsenal.Both, (w, n) => w.Count(x => x != Weapon.Own) == n / 2, from: 2));
Check("both: any soldier may get one", true, Enumerable.Range(1, 5).All(i => Dealt(Arsenal.Both, 6).Any(w => w[i] != Weapon.Own)));
Check("both: a lone animal gets either", 2, Dealt(Arsenal.Both, 1).Select(w => w[0] == Weapon.Own).Distinct().Count());
Check("one sniper and one bazooka at most", true, arsenals.All(k => new[] { false, true }.All(s => Always(k, (w, _) => w.Count(x => x == Weapon.Sniper) < 2 && w.Count(x => x == Weapon.Bazooka) < 2, sniper: s))));
Check("never only grenades", true, arsenals.All(k => new[] { false, true }.All(s => Always(k, (w, _) => w.Any(x => x != Weapon.Grenade), sniper: s))));
Check("every modern weapon is used", 5, Dealt(Arsenal.Modern, 3).SelectMany(w => w).Distinct().Count());
Check("who won the training has the sniper", true, new[] { Arsenal.Both, Arsenal.Modern }.All(k => Always(k, (w, _) => w.Count(x => x == Weapon.Sniper) == 1, sniper: true)));
Check("nobody to arm", 0, new Kit(Arsenal.Modern, Finish.Army).Deal(0, true, new Random(1)).Length);

// What comes between the acts, and how the spying is done.
Surprise?[] Drawn(Arsenal arsenal) => [.. Enumerable.Range(0, 10_000).Select(seed => Kit.Between(new Kit(arsenal, Finish.Toy), new Random(seed)))];
Check("no surprises with funny weapons only", true, Drawn(Arsenal.Own).All(s => s is null));
foreach (var arsenal in new[] { Arsenal.Both, Arsenal.Modern })
{
    var drawn = Drawn(arsenal);
    double Share(Surprise? kind) => drawn.Count(s => s == kind) / (double)drawn.Length;
    Check($"{arsenal}: an airdrop in a third of the wars", true, Share(Surprise.Airdrop) is > 0.31 and < 0.36);
    Check($"{arsenal}: a saucer in an eighth of the wars", true, Share(Surprise.Saucer) is > 0.11 and < 0.14);
    Check($"{arsenal}: the three ways to spy are as likely", true, Enumerable.Range(0, 9000).Select(seed => new Kit(arsenal, Finish.Army).Spy(new Random(seed))).GroupBy(r => r).Select(g => g.Count()).ToArray() is { Length: 3 } ways && ways.All(n => n is > 2800 and < 3200));
}
Check("funny weapons only: a spy in disguise", true, Enumerable.Range(0, 500).All(seed => new Kit(Arsenal.Own, Finish.Toy).Spy(new Random(seed)) == Ruse.Disguise));

// Who gets the helicopter in a massive war.
Side?[] Flyers(Side? stock, bool lone = false) => [.. Enumerable.Range(0, 500).Select(seed => Kit.Flyer(new Edge { Stock = stock }, lone, new Random(seed))).Distinct().Order()];
Check("who won the supplies flies", (true, true), (Flyers(Side.Left).SequenceEqual([Side.Left]), Flyers(Side.Right).SequenceEqual([Side.Right])));
Check("without supplies it is drawn by lot", true, Flyers(null).SequenceEqual([Side.Left, Side.Right]));
Check("fairly", true, Enumerable.Range(0, 1000).Count(seed => Kit.Flyer(new Edge(), false, new Random(seed)) == Side.Left) is > 400 and < 600);
Check("a lone animal always flies", true, new Side?[] { null, Side.Left, Side.Right }.All(s => Flyers(s, lone: true).SequenceEqual([Side.Left])));

Check("both kinds in bright colours at first", (Arsenal.Both, Finish.Toy, new Kit(Arsenal.Both, Finish.Toy)), (new WarChoices().Weapons, new WarChoices().Finish, new WarChoices().Kit));
foreach (var (name, chosenKit) in new[] {
    ("an old file", ""),
    ("null", """, "Weapons": null, "Finish": null"""),
    ("unknown numbers", """, "Weapons": 9, "Finish": -1"""),
    ("unknown names", """, "Weapons": "Lasers", "Finish": "Golden" """),
    ("something else", """, "Weapons": { "a": [1] }, "Finish": [true]""") })
{
    var c = Config.Import($$"""{ "City": "Doha", "Profiles": [{ "Name": "Mine" }], "War": { "PerDay": 7{{chosenKit}}, "Massive": 2 } }""");
    Check("weapons of a config with " + name, (Arsenal.Both, Finish.Toy, 7, 2, "Mine", "Doha"), c is null ? default : (c.War.Weapons, c.War.Finish, c.War.PerDay, c.War.Massive, c.Profile.Name, c.City));
}
var armedConfig = new Config { War = new WarChoices { Weapons = Arsenal.Modern, Finish = Finish.Army } };
Check("the choice of weapons is exported", new Kit(Arsenal.Modern, Finish.Army), Config.Import(armedConfig.Export())!.War.Kit);
Check("and written by name, without the kit", true, armedConfig.Export() is var file && file.Contains("\"Weapons\": \"Modern\"") && file.Contains("\"Finish\": \"Army\"") && !file.Contains("\"Kit\""));
foreach (var f in Directory.GetFiles(dir, "config.json*")) File.Delete(f);
File.WriteAllText(Path.Combine(dir, "config.json"), """{ "Profiles": [{ "Name": "Mine" }], "War": { "Weapons": "Lasers", "Finish": "Army" } }""");
var kept = store.LoadConfig(new State());
Check("an unknown weapon does not damage the file", ("Mine", Finish.Army, 0), (kept.Profile.Name, kept.War.Finish, Directory.GetFiles(dir, "config.json.damaged-*").Length));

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
