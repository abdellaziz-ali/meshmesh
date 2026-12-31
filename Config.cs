using System.Text.Json;
using System.Text.Json.Serialization;

namespace AttendanceIsland;

public enum Species { Cat, Dog, Squirrel, Mouse, Rabbit, Fox, Panda, Giraffe, Lion, Penguin, Monkey, Elephant }

/// <summary>What an island is used for. Reminders ring whichever one is chosen.</summary>
public enum Tool { Attendance, Focus, Reminders, Clock, Azkar }

public enum Tint { Green, Blue, Pink, Amber, Violet }

public enum IslandSize { Small, Normal, Large }

/// <summary>The weather around one platform.</summary>
public enum Sky { Clear, Sun, Rain, Snow, Wind, Storm, Night, Rainbow }

/// <summary>How the weather is chosen. The first ones after Off are in the order of Sky.</summary>
public enum SkyMode { Off, Sun, Rain, Snow, Wind, Storm, Night, Surprise, ByTime, Real }

public class PetConfig
{
    public Species Species { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Its colour, given when it first appears and kept wherever it moves.</summary>
    public int? Coat { get; set; }
}

/// <summary>One island on one screen. The first one can be dragged to any screen; the others fill the rest from left to right.</summary>
public class WidgetConfig
{
    public const int MostPets = 4;

    /// <summary>1 for the main island. The same in every profile, so a reminder keeps its place.</summary>
    public int Id { get; set; }
    public bool Shown { get; set; } = true;
    public Tool Tool { get; set; }
    public List<PetConfig> Pets { get; set; } = [];
    public SkyMode Sky { get; set; }
    public Tint Tint { get; set; }
    /// <summary>How versions before 1.5 kept the size. Still written, as the closest one, for them.</summary>
    public IslandSize Size { get; set; } = IslandSize.Normal;
    public const double LeastZoom = 0.7, MostZoom = 1.75;
    /// <summary>The size of the island with its animals and their homes. Null in a file of an older version.</summary>
    public double? Scale { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public double Zoom => Scale ?? Size switch { IslandSize.Small => 0.85, IslandSize.Large => 1.15, _ => 1 };
    public double Opacity { get; set; } = 1;
    public bool Sound { get; set; } = true;
    /// <summary>A thin bar that shows how far its job has come.</summary>
    public bool Bar { get; set; } = true;
    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    /// <summary>A zekr appears for a minute every so many minutes; 0 for never. An azkar island always shows one.</summary>
    public int ZekrEvery { get; set; }
    /// <summary>The azkar of this island, always or now and then.</summary>
    public ZekrChoice Azkar { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public bool ShowsAzkar => Shown && (Tool == Tool.Azkar || ZekrEvery > 0);

    static readonly string[] Names = ["مشمش", "سمسم", "بندق", "قطن", "لولو", "كراميل", "فستق", "زيزو"];
    static readonly Species[] First = [Species.Cat, Species.Dog, Species.Squirrel, Species.Mouse];

    public static WidgetConfig Default(int id) => new()
    {
        Id = id,
        Tool = id == 1 ? Tool.Attendance : Tool.Reminders,
        Pets = [new PetConfig { Species = First[(id - 1) % First.Length], Name = NameFor(id - 1) }],
    };

    public static string NameFor(int i) => Names[i % Names.Length];
}

public class Profile
{
    public string Name { get; set; } = "الأساسي";
    public List<WidgetConfig> Widgets { get; set; } = [];
}

/// <summary>Reminders wait while it lasts.</summary>
public class Quiet
{
    public bool On { get; set; }
    public TimeSpan From { get; set; } = new(22, 0, 0);
    public TimeSpan Until { get; set; } = new(7, 0, 0);

    /// <summary>The same moment, or the end of the quiet time that holds it.</summary>
    public DateTime After(DateTime t)
    {
        if (!On || From == Until) return t;
        var time = t.TimeOfDay;
        if (From < Until) return time >= From && time < Until ? t.Date + Until : t;
        return time >= From ? t.Date.AddDays(1) + Until : time < Until ? t.Date + Until : t;
    }
}

/// <summary>Everything the user chooses (data/config.json). Holds no log, reminders or personal details, so it can be shared.</summary>
public class Config
{
    public List<Profile> Profiles { get; set; } = [new()];
    public int Active { get; set; }
    public bool ShowPets { get; set; } = true;
    /// <summary>The animals are shown in 3D.</summary>
    public bool Solid { get; set; } = true;
    /// <summary>The animals trade places by themselves now and then.</summary>
    public bool Trades { get; set; } = true;
    /// <summary>Shared screens, recordings and screenshots do not show the widget.</summary>
    public bool HideFromCapture { get; set; } = true;
    public Party Party { get; set; } = new();
    public Quiet Quiet { get; set; } = new();
    public WarChoices War { get; set; } = new();
    /// <summary>Look for new versions once a day and install them while nobody is at the computer.</summary>
    public bool AutoUpdate { get; set; } = true;
    /// <summary>For the real weather only. Never exported.</summary>
    public string City { get; set; } = "";

    [System.Text.Json.Serialization.JsonIgnore] public Profile Profile => Profiles[Active];

    /// <summary>The islands for this many screens; new screens get a default one.</summary>
    public List<WidgetConfig> For(int screens)
    {
        var all = Profile.Widgets;
        while (all.Count < Math.Max(1, screens)) all.Add(WidgetConfig.Default(all.Count + 1));
        return all.Take(Math.Max(1, screens)).ToList();
    }

    /// <summary>Repair whatever a hand-edited or imported file got wrong.</summary>
    public Config Clean()
    {
        Profiles = (Profiles ?? []).Where(p => p is not null).ToList();
        if (Profiles.Count == 0) Profiles.Add(new Profile());
        Active = Math.Clamp(Active, 0, Profiles.Count - 1);
        Party ??= new();
        if (!(Party.Hours >= Party.Least && Party.Hours <= Party.Most)) Party.Hours = 1;
        Party.Blast = Known(Party.Blast);
        Party.From = Known(Party.From);
        Quiet ??= new();
        War ??= new();
        War.PerDay = Math.Clamp(War.PerDay, 1, WarChoices.Most);
        War.Massive = Math.Clamp(War.Massive, 1, War.PerDay);
        (War.Weapons, War.Finish) = (Known(War.Weapons), Known(War.Finish));
        City = Short(City, 60);
        foreach (var p in Profiles)
        {
            p.Name = Short(p.Name, 24);
            if (p.Name == "") p.Name = "بروفايل";
            p.Widgets = (p.Widgets ?? []).Where(w => w is not null).Take(12).ToList();
            for (int i = 0; i < p.Widgets.Count; i++)
            {
                var w = p.Widgets[i];
                w.Id = i + 1;
                w.Shown |= i == 0; // the main island is always there
                w.Pets = (w.Pets ?? []).Where(x => x is not null).Take(WidgetConfig.MostPets).ToList();
                foreach (var pet in w.Pets) (pet.Species, pet.Name, pet.Coat) = (Known(pet.Species), Short(pet.Name, 14), pet.Coat < 0 ? null : pet.Coat);
                (w.Tool, w.Sky, w.Tint, w.Size) = (Known(w.Tool), Known(w.Sky), Known(w.Tint), Known(w.Size));
                w.Scale = double.IsFinite(w.Zoom) ? Math.Round(Math.Clamp(w.Zoom, WidgetConfig.LeastZoom, WidgetConfig.MostZoom), 2) : 1;
                w.Size = w.Scale < 0.93 ? IslandSize.Small : w.Scale > 1.07 ? IslandSize.Large : IslandSize.Normal;
                w.Opacity = double.IsFinite(w.Opacity) ? Math.Clamp(w.Opacity, 0.4, 1) : 1;
                w.FocusMinutes = Math.Clamp(w.FocusMinutes, 1, 600);
                w.BreakMinutes = Math.Clamp(w.BreakMinutes, 1, 600);
                w.ZekrEvery = Math.Clamp(w.ZekrEvery, 0, 600);
                w.Azkar ??= new();
                w.Azkar.Group = Math.Clamp(w.Azkar.Group, 0, 132); // the chapters of the book
                w.Azkar.Minutes = Math.Clamp(w.Azkar.Minutes, 1, 600);
            }
        }
        return this;

        static T Known<T>(T value) where T : struct, Enum => Enum.IsDefined(value) ? value : default;
        static string Short(string? s, int most) => (s ??= "").Length > most ? s[..most] : s;
    }

    public string Export()
    {
        var copy = Store.Copy(this);
        copy.City = "";
        return Store.Write(copy);
    }

    /// <summary>Null when the text is not a file of ours.</summary>
    public static Config? Import(string text)
    {
        try
        {
            using var file = JsonDocument.Parse(text);
            if (file.RootElement.ValueKind != JsonValueKind.Object || !file.RootElement.TryGetProperty(nameof(Profiles), out _)) return null;
            return Store.Read<Config>(text)?.Clean();
        }
        catch (JsonException) { return null; }
    }
}

/// <summary>A choice kept by its name. One that this version does not know becomes the default, where others make the whole file count as damaged.</summary>
public class KnownName<T> : JsonConverter<T> where T : struct, Enum
{
    public override bool HandleNull => true;

    public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && Enum.TryParse(reader.GetString(), true, out T value) && Enum.IsDefined(value)) return value;
        reader.Skip(); // also over a whole list or object
        return default;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}

/// <summary>The choices as version 1.0 kept them, inside state.json.</summary>
public class OldChoices
{
    public enum Mode { One, Roam, Each }

    public bool ShowPet { get; set; } = true;
    public Mode Screens { get; set; } = Mode.Each;
    public string?[]? Names { get; set; }
    public Species[]? Animals { get; set; }
    public Tool Tool { get; set; }
    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    public DateTime? TimerEnds { get; set; }
    public bool OnBreak { get; set; }
    public Party? Party { get; set; }

    public Config Upgrade()
    {
        var widgets = new List<WidgetConfig>();
        // Three at least, as someone with more screens may have never opened the choices.
        for (int i = 0; i < Math.Max(3, Math.Max(Names?.Length ?? 0, Animals?.Length ?? 0)); i++)
        {
            var w = WidgetConfig.Default(i + 1);
            if (i < Animals?.Length) w.Pets[0].Species = Animals[i];
            if (i < Names?.Length && !string.IsNullOrWhiteSpace(Names[i])) w.Pets[0].Name = Names[i]!.Trim();
            if (i > 0 && Screens == Mode.One) w.Shown = false;
            if (i > 0 && Screens == Mode.Roam) w.Pets.Clear(); // a lone animal travels
            widgets.Add(w);
        }
        (widgets[0].Tool, widgets[0].FocusMinutes, widgets[0].BreakMinutes) = (Tool, FocusMinutes, BreakMinutes);
        return new Config { ShowPets = ShowPet, Party = Party ?? new(), Profiles = [new Profile { Widgets = widgets }] }.Clean();
    }
}
