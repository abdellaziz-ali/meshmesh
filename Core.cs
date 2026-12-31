using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.Json;

namespace AttendanceIsland;

public record Session(DateTime Start, DateTime End);
public record DaySummary(DateTime Date, DateTime First, DateTime Last, TimeSpan Worked);

/// <summary>Personal details and the working week (data/settings.json).</summary>
public class Settings
{
    public string EmployeeName { get; set; } = "";
    public string Qid { get; set; } = "";
    public DayOfWeek[] WorkDays { get; set; } =
        [DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday];
    public TimeSpan RemindFrom { get; set; } = new(6, 0, 0);
    public TimeSpan RemindUntil { get; set; } = new(16, 0, 0);
    public int RemindAfterMinutes { get; set; } = 2;
    /// <summary>A full day of work, for the progress bar.</summary>
    public double ShiftHours { get; set; } = 8;
}

public enum Repeat { Once, Daily, Every }

public class Reminder
{
    public string Text { get; set; } = "";
    public Repeat Repeat { get; set; }
    /// <summary>Time of day, for Once and Daily.</summary>
    public TimeSpan At { get; set; }
    /// <summary>For Every.</summary>
    public int Minutes { get; set; }
    /// <summary>For Daily and Every. None means all days.</summary>
    public DayOfWeek[] Days { get; set; } = [];
    /// <summary>For Every: only between these hours. Equal means all day.</summary>
    public TimeSpan From { get; set; }
    public TimeSpan Until { get; set; }
    /// <summary>The island it rings on; 0 for all of them.</summary>
    public int Widget { get; set; } = 1;
    public bool Paused { get; set; }
    public DateTime NextAt { get; set; }
}

public class Agenda(List<Reminder> list, Func<Quiet>? quiet = null)
{
    // A daily reminder missed by longer than this (computer was off) waits for its next day.
    static readonly TimeSpan TooLate = TimeSpan.FromHours(2);

    public Reminder? Next => list.Where(r => !r.Paused).MinBy(r => r.NextAt);

    public void Add(Reminder r, DateTime now)
    {
        Schedule(r, now);
        list.Add(r);
    }

    public void Remove(Reminder r) => list.Remove(r);

    public static void Schedule(Reminder r, DateTime now)
    {
        bool On(DateTime day) => r.Repeat == Repeat.Once || r.Days.Length == 0 || r.Days.Contains(day.DayOfWeek);
        DateTime First(TimeSpan time) // the first allowed day whose time is still ahead
        {
            var t = now.Date + time;
            while (t <= now || !On(t)) t = t.AddDays(1);
            return t;
        }
        if (r.Repeat != Repeat.Every) { r.NextAt = First(r.At); return; }
        r.NextAt = now.AddMinutes(r.Minutes);
        if (!Allowed(r, r.NextAt)) r.NextAt = First(r.From);
    }

    static bool Allowed(Reminder r, DateTime t) =>
        (r.Days.Length == 0 || r.Days.Contains(t.DayOfWeek)) && (r.From >= r.Until || t.TimeOfDay >= r.From && t.TimeOfDay <= r.Until);

    DateTime Rings(Reminder r) => quiet?.Invoke().After(r.NextAt) ?? r.NextAt;

    /// <summary>All that should be ringing now, the oldest first.</summary>
    public List<Reminder> AllDue(DateTime now)
    {
        foreach (var r in list.Where(r => !r.Paused))
            if (r.Repeat == Repeat.Daily && now - Rings(r) > TooLate
                || r.Repeat == Repeat.Every && now - Rings(r) > TooLate && !Allowed(r, now)) Schedule(r, now);
        return list.Where(r => !r.Paused && Rings(r) <= now).OrderBy(r => r.NextAt).ToList();
    }

    public Reminder? Due(DateTime now) => AllDue(now).FirstOrDefault();

    public void Done(Reminder r, DateTime now)
    {
        if (r.Repeat == Repeat.Once) list.Remove(r); else Schedule(r, now);
    }

    public void Snooze(Reminder r, DateTime now, int minutes = 10) => r.NextAt = now.AddMinutes(minutes);

    public void Pause(Reminder r, bool paused, DateTime now)
    {
        r.Paused = paused;
        if (!paused && r.NextAt <= now) Schedule(r, now);
    }
}

public enum Blast { None, Fireworks, Explosion, Surprise }

public enum CountFrom { Shift, Midnight }

/// <summary>A celebration on every screen each time some hours have passed.</summary>
public class Party
{
    public const double Least = 0.25, Most = 24;

    public Blast Blast { get; set; } = Blast.Fireworks;
    public double Hours { get; set; } = 1;
    /// <summary>Only the first time in a shift or a day, instead of every time.</summary>
    public bool Once { get; set; }
    public CountFrom From { get; set; }
    public bool Sound { get; set; }

    /// <summary>What to celebrate if the hours were reached after <paramref name="before"/> and by <paramref name="now"/>.</summary>
    public string? Due(DateTime? shift, DateTime before, DateTime now)
    {
        if (Blast == Blast.None || Hours < Least) return null;
        if ((From == CountFrom.Midnight ? before.Date : shift) is not { } start) return null;
        int Times(DateTime t) => Math.Clamp((int)((t - start).TotalHours / Hours), 0, Once ? 1 : int.MaxValue);
        int times = Times(now);
        if (times <= Times(before)) return null;
        var passed = TimeSpan.FromHours(times * Hours);
        return From == CountFrom.Midnight ? "الساعة " + Text.Clock(start + passed) : $"كمّلت {Text.Duration(passed)}!";
    }
}

/// <summary>Where the user put the platform of one screen.</summary>
public record Platform(double Middle, double Top);

/// <summary>A focus or a break that is running on one island.</summary>
public record Countdown(DateTime Ends, bool OnBreak);

/// <summary>What happened and what is going on (data/state.json). The choices are in Config.</summary>
public class State
{
    public DateTime? ActiveStart { get; set; }
    public DateTime? LastActivity { get; set; }
    public DateTime? FirstSeen { get; set; }
    public DateTime? DismissedOn { get; set; }
    /// <summary>By the number of the island.</summary>
    public Dictionary<int, Countdown> Timers { get; set; } = [];
    public List<Reminder> Reminders { get; set; } = [];
    /// <summary>By screen name, for the screens without the main island.</summary>
    public Dictionary<string, Platform> Platforms { get; set; } = [];
    /// <summary>The middle of the main island's top edge.</summary>
    public double? Middle { get; set; }
    public double? Above { get; set; }
    /// <summary>Where version 1.0 kept the main window.</summary>
    public double? Left { get; set; }
    public double? Top { get; set; }
    public List<Session> Sessions { get; set; } = [];
    /// <summary>The last version that was installed by itself. It is not tried twice.</summary>
    public string? TriedUpdate { get; set; }
    /// <summary>The wars of the day. Null before the first war day.</summary>
    public WarDay? War { get; set => field = value is { Began.Year: > 1 } ? value : null; } // no beginning: no day
}

public class Attendance(State state, Settings settings)
{
    // A shift still open after this long means "finish" was forgotten.
    static readonly TimeSpan StaleAfter = TimeSpan.FromHours(16);

    public State State => state;

    /// <summary>Record that the user is at the computer. Returns true when the state changed.</summary>
    public bool Seen(DateTime now)
    {
        if (state.ActiveStart is { } start)
        {
            // Once stale, freeze the last activity: it is the suggested finish time.
            if (now - start > StaleAfter) return false;
            if (state.LastActivity is { } last && now - last < TimeSpan.FromMinutes(1)) return false;
            state.LastActivity = now;
            return true;
        }
        if (now.TimeOfDay < settings.RemindFrom || state.FirstSeen?.Date == now.Date) return false;
        state.FirstSeen = now;
        return true;
    }

    public bool ReminderDue(DateTime now) =>
        state.ActiveStart is null
        && settings.WorkDays.Contains(now.DayOfWeek)
        && now.TimeOfDay < settings.RemindUntil
        && state.DismissedOn?.Date != now.Date
        && state.FirstSeen is { } seen && seen.Date == now.Date
        && now - seen >= TimeSpan.FromMinutes(settings.RemindAfterMinutes)
        && !state.Sessions.Any(s => s.Start.Date == now.Date);

    public bool ForgotToFinish(DateTime now) =>
        state.ActiveStart is { } start && start.Date < now.Date && now - start > StaleAfter;

    public DateTime SuggestedFinish()
    {
        var start = state.ActiveStart!.Value;
        return state.LastActivity is { } last && last > start ? last : start;
    }

    public void Begin(DateTime at)
    {
        state.ActiveStart = at;
        state.LastActivity = at;
    }

    public void MoveStart(int minutes, DateTime now) =>
        state.ActiveStart = Clamp(state.ActiveStart!.Value.AddMinutes(minutes), state.ActiveStart.Value.Date, now);

    public Session Finish(DateTime at)
    {
        var session = new Session(state.ActiveStart!.Value, at);
        state.Sessions.Add(session);
        state.ActiveStart = null;
        return session;
    }

    /// <summary>Undo an accidental finish: the last shift keeps counting from its original start.</summary>
    public void Resume(Session session)
    {
        state.Sessions.Remove(session);
        state.ActiveStart = session.Start;
        state.LastActivity = session.End;
    }

    public void DismissToday(DateTime now) => state.DismissedOn = now.Date;

    public List<DaySummary> Days() => state.Sessions
        .GroupBy(s => s.Start.Date)
        .OrderBy(g => g.Key)
        .Select(g => new DaySummary(g.Key, g.Min(s => s.Start), g.Max(s => s.End),
            TimeSpan.FromTicks(g.Sum(s => (s.End - s.Start).Ticks))))
        .ToList();

    public static DateTime Clamp(DateTime value, DateTime min, DateTime max) =>
        value < min ? min : value > max ? max : value;
}

public static class Text
{
    static readonly string[] DayNames = ["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"];

    public static string DayName(DateTime d) => DayNames[(int)d.DayOfWeek];
    public static string Clock(DateTime d) => d.ToString("HH:mm", CultureInfo.InvariantCulture);
    public static string Date(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Timer(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return string.Create(CultureInfo.InvariantCulture, $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}");
    }

    public static string Duration(TimeSpan t)
    {
        int total = Math.Max(0, (int)t.TotalMinutes), h = total / 60, m = total % 60;
        var hours = Count(h, "ساعة", "ساعتين", "ساعات");
        var minutes = Count(m, "دقيقة", "دقيقتين", "دقايق");
        if (h == 0) return m == 0 ? "أقل من دقيقة" : minutes;
        return m == 0 ? hours : $"{hours} و{minutes}";
    }

    static string Count(int n, string one, string two, string few) => n switch
    {
        1 => one,
        2 => two,
        >= 3 and <= 10 => $"{n} {few}",
        _ => $"{n} {one}",
    };
}

public class Store(string folder)
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    /// <summary>
    /// Where the data lives: beside the program, so both can be moved together, or in the user's own folder when
    /// the program is somewhere that cannot be written to. A build in "app" keeps using the "data" folder next to it.
    /// </summary>
    public static string Folder(string program, string own)
    {
        program = Path.TrimEndingDirectorySeparator(Path.GetFullPath(program));
        if (Path.GetFileName(program) == "app") return Path.GetFullPath(Path.Combine(program, "..", "data"));
        string beside = Path.Combine(program, "AttendanceIsland data");
        try
        {
            Directory.CreateDirectory(beside);
            using (File.Create(Path.Combine(beside, ".write-test"), 1, FileOptions.DeleteOnClose)) { }
            return beside;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return own; }
    }

    string StatePath => Path.Combine(folder, "state.json");
    string ConfigPath => Path.Combine(folder, "config.json");
    string SettingsPath => Path.Combine(folder, "settings.json");

    public State LoadState() => Load<State>(StatePath);

    string AzkarPath => Path.Combine(folder, "azkar.json");
    public Dictionary<int, ZekrGroup> LoadAzkar() => Load<Dictionary<int, ZekrGroup>>(AzkarPath);
    public void SaveAzkar(Dictionary<int, ZekrGroup> groups) => Save(AzkarPath, groups);

    string SharePath => Path.Combine(folder, "share.json");
    public MyShare LoadShare() => Load<MyShare>(SharePath);
    public void SaveShare(MyShare share) => Save(SharePath, share);

    /// <summary>The choices. The first time, they are taken from the file of version 1.0, which is copied aside before.</summary>
    public Config LoadConfig(State state)
    {
        if (File.Exists(ConfigPath) || !File.Exists(StatePath)) return Load<Config>(ConfigPath).Clean();
        var old = Read<OldChoices>(File.ReadAllText(StatePath)) ?? new();
        string aside = Path.Combine(folder, "state.before-1.1.json");
        if (!File.Exists(aside)) File.Copy(StatePath, aside);
        if (old.TimerEnds is { } ends) state.Timers[1] = new Countdown(ends, old.OnBreak);
        // The window was 390 wide with the island 52 below its top.
        if (state.Left is { } left && state.Top is { } top) (state.Middle, state.Above, state.Left, state.Top) = (left + 195, top + 52, null, null);
        var config = old.Upgrade();
        SaveConfig(config);
        SaveState(state);
        return config;
    }

    public void SaveConfig(Config config) => Save(ConfigPath, config);

    /// <summary>Keep the choices as they are now, before something replaces many of them.</summary>
    public void Backup(Config config) => Save(Path.Combine(folder, "config.backup.json"), config);

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
    public static T? Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Json);
    public static T Copy<T>(T value) => Read<T>(Write(value))!;

    public Settings LoadSettings()
    {
        var settings = Load<Settings>(SettingsPath);
        if (!File.Exists(SettingsPath)) Save(SettingsPath, settings);
        return settings;
    }

    public void SaveSettings(Settings settings) => Save(SettingsPath, settings);

    public void SaveState(State state) => Save(StatePath, state);

    static T Load<T>(string path) where T : new()
    {
        if (!File.Exists(path)) return new T();
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) ?? new T(); }
        catch (JsonException)
        {
            // Never overwrite a damaged log: set it aside so it can be repaired.
            File.Move(path, $"{path}.damaged-{DateTime.Now:yyyyMMddHHmmss}");
            return new T();
        }
    }

    // Write beside the file, then swap, so a power cut cannot leave half a log.
    void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value, Json));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}

/// <summary>Writes one row per day: name, QID, date, first punch, last punch.</summary>
public static class Excel
{
    public static void Write(string path, IEnumerable<DaySummary> days, Settings who)
    {
        var rows = new StringBuilder();
        rows.Append("<row r=\"1\">");
        foreach (var (col, title) in new[] { ("A", "Employee Name"), ("B", "QID"), ("C", "Date"), ("D", "First Punch"), ("E", "Last Punch") })
            rows.Append(Str(col + "1", title, 3));
        rows.Append("</row>");
        int r = 1;
        foreach (var d in days)
        {
            r++;
            rows.Append($"<row r=\"{r}\">").Append(Str($"A{r}", who.EmployeeName, 0)).Append(Str($"B{r}", who.Qid, 0))
                .Append(Num($"C{r}", d.Date.ToOADate(), 1)).Append(Num($"D{r}", d.First.TimeOfDay.TotalDays, 2))
                .Append(Num($"E{r}", d.Last.TimeOfDay.TotalDays, 2)).Append("</row>");
        }

        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string pkg = "http://schemas.openxmlformats.org/package/2006";
        const string ct = "application/vnd.openxmlformats-officedocument.spreadsheetml";
        using var file = File.Create(path);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        Add(zip, "[Content_Types].xml", $"<Types xmlns=\"{pkg}/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"{ct}.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"{ct}.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"{ct}.styles+xml\"/></Types>");
        Add(zip, "_rels/.rels", $"<Relationships xmlns=\"{pkg}/relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
        Add(zip, "xl/workbook.xml", $"<workbook xmlns=\"{main}\" xmlns:r=\"{rel}\"><sheets><sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
        Add(zip, "xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{pkg}/relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"{rel}/styles\" Target=\"styles.xml\"/></Relationships>");
        Add(zip, "xl/styles.xml", $"<styleSheet xmlns=\"{main}\"><numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"yyyy\\-mm\\-dd\"/><numFmt numFmtId=\"165\" formatCode=\"h:mm:ss\"/></numFmts><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"4\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
        Add(zip, "xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"{main}\"><cols><col min=\"1\" max=\"1\" width=\"36\" customWidth=\"1\"/><col min=\"2\" max=\"5\" width=\"16\" customWidth=\"1\"/></cols><sheetData>{rows}</sheetData></worksheet>");
    }

    static string Str(string cell, string text, int style) =>
        $"<c r=\"{cell}\" s=\"{style}\" t=\"inlineStr\"><is><t>{SecurityElement.Escape(text)}</t></is></c>";

    static string Num(string cell, double value, int style) =>
        $"<c r=\"{cell}\" s=\"{style}\"><v>{value.ToString("R", CultureInfo.InvariantCulture)}</v></c>";

    static void Add(ZipArchive zip, string name, string xml)
    {
        using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + xml);
    }
}
