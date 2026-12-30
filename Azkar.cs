using System.Net.Http;
using System.Text.Json;

namespace AttendanceIsland;

/// <summary>One zekr, word for word as the service gives it.</summary>
public record Zekr(string Text, int Repeat)
{
    /// <summary>For one line: without the double brackets around the words.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Brief => Text.Replace("((", "").Replace("))", "").Trim();
}

public record ZekrGroup(string Title, List<Zekr> Items, DateTime Taken);

/// <summary>Which azkar to show, and how long each one stays.</summary>
public class ZekrChoice
{
    /// <summary>The number of a chapter at hisnmuslim.com, or 0 to follow the time of day.</summary>
    public int Group { get; set; }
    public int Minutes { get; set; } = 10;
}

/// <summary>Azkar from hisnmuslim.com. Goes online only when an island shows them, and keeps a copy for when there is no internet.</summary>
public class Azkar(Store store)
{
    public const int MorningEvening = 27, Sleep = 28, Praise = 130;
    static readonly TimeSpan Fresh = TimeSpan.FromDays(30);
    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(20) };

    readonly Dictionary<int, ZekrGroup> groups = store.LoadAzkar();
    DateTime again;
    string asked = "";
    bool busy;

    /// <summary>What went wrong, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>The chapter for a choice at this moment.</summary>
    public static int At(int choice, DateTime now) => choice != 0 ? choice : now.Hour switch
    {
        >= 4 and < 12 or >= 15 and < 21 => MorningEvening,
        >= 12 and < 15 => Praise,
        _ => Sleep,
    };

    /// <summary>Null until it has been downloaded once.</summary>
    public ZekrGroup? For(int choice, DateTime now) => groups.GetValueOrDefault(At(choice, now));

    /// <summary>The chapters that the islands need: all those of the day at once, so it goes on without internet.</summary>
    public static int[] Wanted(IEnumerable<WidgetConfig> widgets) =>
        [.. widgets.Where(w => w.ShowsAzkar).SelectMany(w => w.Azkar.Group == 0 ? [MorningEvening, Sleep, Praise] : new[] { w.Azkar.Group }).Distinct().Order()];

    /// <summary>Call often: it goes online only for chapters that are missing or a month old.</summary>
    public async void Update(Config config, DateTime now)
    {
        if (busy) return;
        var wanted = Wanted(config.Profile.Widgets);
        string all = string.Join(",", wanted);
        if (wanted.Length == 0 || all == asked && now < again) return;
        (busy, asked, again) = (true, all, now.AddMinutes(5));
        try
        {
            foreach (int id in wanted)
            {
                if (groups.TryGetValue(id, out var have) && now - have.Taken < Fresh) continue;
                var got = Read(await Web.GetStringAsync($"https://www.hisnmuslim.com/api/ar/{id}.json"), now);
                if (got is null) { Problem = "خدمة الأذكار ردّت برد مش مفهوم. هجرّب تاني لوحدي."; return; }
                groups[id] = got;
                store.SaveAzkar(groups);
            }
            Problem = null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            Problem = "مش قادر أوصل لخدمة الأذكار دلوقتي. هجرّب تاني لوحدي.";
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            Problem = "الأذكار وصلت، بس مش قادر أحفظ نسخة منها على الجهاز.";
        }
        finally { busy = false; }
    }

    /// <summary>{ "title": [{ "ARABIC_TEXT": "...", "REPEAT": 3 }] }. Null when it is anything else.</summary>
    public static ZekrGroup? Read(string json, DateTime now)
    {
        try
        {
            using var file = JsonDocument.Parse(json.TrimStart('\uFEFF'));
            if (file.RootElement.ValueKind != JsonValueKind.Object) return null;
            foreach (var chapter in file.RootElement.EnumerateObject())
            {
                if (chapter.Value.ValueKind != JsonValueKind.Array) return null;
                var items = new List<Zekr>();
                foreach (var x in chapter.Value.EnumerateArray())
                {
                    if (x.ValueKind != JsonValueKind.Object || !x.TryGetProperty("ARABIC_TEXT", out var text) || text.ValueKind != JsonValueKind.String) continue;
                    if (text.GetString()!.Trim() is not { Length: > 0 } words) continue;
                    int times = x.TryGetProperty("REPEAT", out var r) && r.ValueKind == JsonValueKind.Number && r.TryGetInt32(out int n) ? n : 1;
                    items.Add(new Zekr(words, Math.Max(1, times)));
                }
                return items.Count == 0 ? null : new ZekrGroup(chapter.Name.Trim(), items, now);
            }
            return null;
        }
        catch (JsonException) { return null; }
    }
}
