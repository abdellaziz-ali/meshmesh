using System.Text.Json;

namespace AttendanceIsland;

/// <summary>A published version that is newer than this one.</summary>
public record Release(string Tag, Version Version, string Url, string Sha256, long Size)
{
    public const string FileName = "AttendanceIsland.exe";
    const long Most = 300_000_000;

    /// <summary>Reads GitHub's answer about the latest release. Null when there is nothing newer, or nothing that can be checked after the download.</summary>
    public static Release? Newer(string json, Version current, string repository)
    {
        using var file = JsonDocument.Parse(json);
        var root = file.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        if (!Version.TryParse(tag.TrimStart('v'), out var version) || Plain(version) <= Plain(current)) return null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != FileName) continue;
            string url = asset.GetProperty("browser_download_url").GetString() ?? "";
            string digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            long size = asset.GetProperty("size").GetInt64();
            bool good = url.StartsWith($"https://github.com/{repository}/releases/download/", StringComparison.OrdinalIgnoreCase)
                && digest.StartsWith("sha256:") && digest.Length == 7 + 64 && size is > 0 and < Most;
            return good ? new Release(tag, Plain(version), url, digest[7..].ToUpperInvariant(), size) : null;
        }
        return null;
    }

    /// <summary>1.1 and 1.1.0.0 are the same version.</summary>
    static Version Plain(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
