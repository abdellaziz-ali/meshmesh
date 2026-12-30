using System.Buffers.Text;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AttendanceIsland;

/// <summary>Why the gallery did not do what was asked: a word from the service, or "offline".</summary>
public class GalleryProblem(string why) : Exception(why)
{
    public string Why => Message;
}

/// <summary>One line of the gallery.</summary>
public record Shared(string Id, string Name, string Owner, int Islands, List<string> Pets, bool Azkar, string Version, DateTimeOffset At);

/// <summary>The public gallery of shared islands (the service in gallery/). Goes online only when the user opens its page or presses something in it.</summary>
public static class Gallery
{
    /// <summary>Of the service. If it is empty the page is not shown.</summary>
    const string Home = "https://br-wild-sunset-bg1tymky-gallery.compute.c-9.eu-central-1.aws.neon.tech/";

    record Page(List<Shared> Shares, string? Next);
    record Answer(DateTimeOffset At, bool Hidden);

    static readonly HttpClient Web = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 64 * 1024 };
    static Uri? address = Safe(Home);

    public static bool Open => address is not null;
    /// <summary>Another gallery, for testing.</summary>
    public static void Use(string other) => address = Safe(other);

    static Uri? Safe(string text) => Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri is { Scheme: "http", IsLoopback: true }) ? uri : null;

    public static string Secret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static async Task<(List<Shared> Shares, string? Next)> List(string search, string? after)
    {
        var page = Read<Page>(await Send(HttpMethod.Get, $"shares?q={Uri.EscapeDataString(search)}{(after is null ? "" : "&after=" + Uri.EscapeDataString(after))}"));
        if (page.Shares is null || page.Shares.Any(s => s is not { Id: not null, Name: not null, Owner: not null, Pets: not null })) throw new GalleryProblem("broken");
        return (page.Shares, page.Next);
    }

    /// <summary>Null when this version cannot use it.</summary>
    public static async Task<Share?> Get(string id) => Share.Read(await Send(HttpMethod.Get, "shares/" + Uri.EscapeDataString(id)));

    public static async Task<(DateTimeOffset At, bool Hidden)> Put(string id, string key, Share share)
    {
        var answer = Read<Answer>(await Send(HttpMethod.Put, "shares/" + Uri.EscapeDataString(id), key, Store.Write(share)));
        return (answer.At, answer.Hidden);
    }

    public static Task Delete(string id, string key) => Send(HttpMethod.Delete, "shares/" + Uri.EscapeDataString(id), key);

    public static Task Report(string id, string reporter) => Send(HttpMethod.Post, $"shares/{Uri.EscapeDataString(id)}/reports", null, Store.Write(new { Reporter = reporter }));

    static T Read<T>(string text) where T : class
    {
        try { return Store.Read<T>(text) ?? throw new GalleryProblem("broken"); }
        catch (JsonException) { throw new GalleryProblem("broken"); }
    }

    static async Task<string> Send(HttpMethod method, string path, string? key = null, string? body = null)
    {
        if (address is null) throw new GalleryProblem("offline");
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(address, path));
            if (key is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var answer = await Web.SendAsync(request);
            string text = await answer.Content.ReadAsStringAsync();
            if (answer.IsSuccessStatusCode) return text;
            throw new GalleryProblem(Reason(text));
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { throw new GalleryProblem("offline"); }
    }

    static string Reason(string text)
    {
        try
        {
            using var json = JsonDocument.Parse(text);
            return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("error", out var why) && why.ValueKind == JsonValueKind.String ? why.GetString()! : "offline";
        }
        catch (JsonException) { return "offline"; }
    }
}
