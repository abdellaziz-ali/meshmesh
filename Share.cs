using System.Text.Json;
using System.Text.RegularExpressions;

namespace AttendanceIsland;

/// <summary>What is published in the gallery, and nothing else. The service refuses any field it does not know.</summary>
public partial class Share
{
    public const int MostName = 24;

    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    /// <summary>Of the program that published it.</summary>
    public string Version { get; set; } = "";
    public List<WidgetConfig> Islands { get; set; } = [];
    public Party Party { get; set; } = new();

    /// <summary>The islands the person sees now. Hidden ones, and those of screens that are not connected, stay private.</summary>
    public static Share Of(Config config, int screens, string owner, string name, Version version)
    {
        var share = new Share
        {
            Name = Tidy(name, MostName),
            Owner = Tidy(owner, MostName),
            Version = version.ToString(3),
            Islands = Store.Copy(config.For(screens).Where(w => w.Shown).Take(12).ToList()),
            Party = Store.Copy(config.Party),
        };
        foreach (var pet in share.Islands.SelectMany(w => w.Pets)) pet.Name = Tidy(pet.Name, 14);
        return share;
    }

    /// <summary>Null when it is damaged, or holds something that this version does not know.</summary>
    public static Share? Read(string text)
    {
        try { return Store.Read<Share>(text) is { Islands.Count: > 0 } share ? share : null; }
        catch (JsonException) { return null; }
    }

    /// <summary>Add it as a new profile and switch to it. The celebration belongs to all profiles, so it changes only when asked.</summary>
    public void AddTo(Config config, bool party)
    {
        var clean = new Config { Profiles = [new Profile { Name = Tidy(Name, MostName), Widgets = Store.Copy(Islands) }], Party = Store.Copy(Party) }.Clean();
        foreach (var w in clean.Profile.Widgets)
        {
            if (w.Sky == SkyMode.Real) w.Sky = SkyMode.ByTime; // or taking a share would start sending the city
            foreach (var pet in w.Pets) pet.Name = Tidy(pet.Name, 14);
        }
        config.Profiles.Add(clean.Profile);
        config.Active = config.Profiles.Count - 1;
        if (party) config.Party = clean.Party;
    }

    // Control characters, and the invisible ones that turn the text around or make a name look empty. The service has the same list.
    [GeneratedRegex(@"[\u0000-\u001f\u007f-\u009f\u061c\u200b\u200e\u200f\u2028\u2029\u202a-\u202e\u2060\u2066-\u2069\ufeff]")]
    private static partial Regex Unseen();
    // Half of an emoji, left by cutting a text.
    [GeneratedRegex(@"[\ud800-\udbff](?![\udc00-\udfff])|(?<![\ud800-\udbff])[\udc00-\udfff]")]
    private static partial Regex Half();

    public static string Tidy(string? text, int most)
    {
        text = Half().Replace(Unseen().Replace(text ?? "", ""), "").Trim();
        return text.Length <= most ? text : Half().Replace(text[..most], "").TrimEnd();
    }
}

/// <summary>This person's own share (share.json). Kept apart from the choices, so exporting or undoing them never touches the key.</summary>
public class MyShare
{
    /// <summary>Empty when nothing is shared.</summary>
    public string Id { get; set; } = "";
    /// <summary>Proves to the gallery that the share is ours.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    /// <summary>The last update that the gallery confirmed. Null with an Id: it was sent, and no answer came.</summary>
    public DateTimeOffset? At { get; set; }
    /// <summary>Reported, and waiting for a review.</summary>
    public bool Hidden { get; set; }
    /// <summary>Lets the gallery count each person's report once.</summary>
    public string Reporter { get; set; } = "";
    public List<string> Reported { get; set; } = [];

    public void Forget() => (Id, Key, At, Hidden) = ("", "", null, false);
}
