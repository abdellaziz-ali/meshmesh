namespace AttendanceIsland;

/// <summary>What all the islands share: the choices, the log and the reminders.</summary>
public class Hub
{
    readonly Store store;

    public Config Config;
    public readonly State State;
    public Settings Settings { get; private set; }
    public Attendance Attendance { get; private set; }
    public readonly Agenda Agenda;
    public readonly Campaign Campaign;
    public readonly Azkar Azkar;
    /// <summary>What this person shares in the gallery.</summary>
    public readonly MyShare Mine;
    /// <summary>The islands that are on a screen now.</summary>
    public HashSet<int> OnScreen = [1];

    public Hub(Store store)
    {
        this.store = store;
        State = store.LoadState();
        Config = store.LoadConfig(State);
        Settings = store.LoadSettings();
        Attendance = new Attendance(State, Settings);
        Agenda = new Agenda(State.Reminders, () => Config.Quiet);
        Campaign = new Campaign(State, () => Config.War, () => Settings.ShiftHours);
        Azkar = new Azkar(store);
        Mine = store.LoadShare();
    }

    /// <summary>The choices changed. True when the islands and animals must be made again, false when only their look changed.</summary>
    public event Action<bool>? Changed;
    public void Change(bool rebuild) => Changed?.Invoke(rebuild);

    readonly HashSet<(int, object)> rung = [];
    /// <summary>True only once for each alert, so rebuilding an island does not ring again.</summary>
    public bool FirstRing(int island, object alert) => rung.Add((island, alert));

    /// <summary>Something could not be written to the disk.</summary>
    public event Action<Exception>? SaveFailed;

    bool Try(Action save)
    {
        try { save(); return true; }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { SaveFailed?.Invoke(e); return false; }
    }

    public void Save() => Try(() => store.SaveState(State));
    public void SaveChoices() => Try(() => { store.SaveConfig(Config); store.SaveSettings(Settings); store.SaveState(State); });
    public bool SaveMine() => Try(() => store.SaveShare(Mine));
    public void Backup() => Try(() => store.Backup(Config));

    public void Use(Settings settings)
    {
        Settings = settings;
        Attendance = new Attendance(State, settings);
    }

    /// <summary>A reminder of an island that is not on a screen now rings on the main one, so none is lost.</summary>
    public bool RingsOn(Reminder r, int island) => r.Widget == 0 || island == (OnScreen.Contains(r.Widget) ? r.Widget : 1);

    public Reminder? DueOn(int island, DateTime now) => Agenda.AllDue(now).FirstOrDefault(r => RingsOn(r, island));

    public Reminder? NextOn(int island) => State.Reminders.Where(r => !r.Paused && RingsOn(r, island)).MinBy(r => r.NextAt);
}
