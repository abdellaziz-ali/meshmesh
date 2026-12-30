using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace AttendanceIsland;

/// <summary>
/// Gets new versions from the releases on GitHub. The program is one file, so an update is that file changing places with
/// the running one, which is kept until the new one has proved that it starts.
/// </summary>
public class Updater(Hub hub)
{
    const string Repository = "abdellaziz-ali/meshmesh";
    static readonly TimeSpan Often = TimeSpan.FromHours(24), Retry = TimeSpan.FromHours(1);

    static readonly HttpClient Web = MakeWeb();
    static string Program => Environment.ProcessPath!;
    static string Fresh => Program + ".new";
    static string Old => Program + ".old";

    DateTime next = DateTime.Now.AddMinutes(1);
    bool busy;
    Release? ready;

    public static Version Current => typeof(App).Assembly.GetName().Version!;
    /// <summary>For the settings window.</summary>
    public string Status { get; private set; } = "";
    public event Action? Changed;
    /// <summary>Downloaded, checked, and waiting to be installed.</summary>
    public string? Ready => ready?.Tag;

    static HttpClient MakeWeb()
    {
        var web = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        web.DefaultRequestHeaders.UserAgent.ParseAdd("AttendanceIsland"); // GitHub refuses requests without a name
        return web;
    }

    void Tell(string status) { Status = status; Changed?.Invoke(); }

    /// <summary>Call often: it goes online once a day, and only when the user allows it.</summary>
    public void Tick()
    {
        if (DateTime.Now < next || busy) return;
        next = DateTime.Now + Often;
        Remove(Old); // left by the last update
        if (ready is null) Remove(Fresh); // or by one that failed
        if (hub.Config.AutoUpdate) _ = Check(asked: false);
    }

    /// <param name="asked">The user pressed the button, so a version that failed before may be tried again.</param>
    public async Task Check(bool asked)
    {
        if (busy) return;
        busy = true;
        try
        {
            Tell("بشوف فيه نسخة جديدة...");
            using var quick = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            string answer = await Web.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest", quick.Token);
            var found = Release.Newer(answer, Current, Repository);
            if (found is null) { ready = null; Tell("عندك آخر نسخة."); return; }
            if (!asked && found.Tag == hub.State.TriedUpdate) { Tell($"النسخة {found.Version} ما اشتغلتش هنا قبل كده، فا سايبها."); return; }
            if (ready == found && File.Exists(Fresh)) { Tell($"النسخة {found.Version} جاهزة."); return; }
            Tell($"بنزّل النسخة {found.Version}...");
            await Download(found);
            ready = found;
            Tell($"النسخة {found.Version} جاهزة.");
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Fail("مش قادر أوصل لـGitHub دلوقتي. هجرّب تاني بعدين.");
        }
        catch (InvalidDataException) { Fail("الملف اللي نزل مش سليم، فا مسحته. هجرّب تاني بعدين."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail("مش قادر أكتب في مكان البرنامج، فا التحديث محتاج يتنزّل بإيدك."); }
        finally { busy = false; }

        void Fail(string why)
        {
            ready = null;
            Remove(Fresh);
            next = DateTime.Now + Retry;
            Tell(why);
        }
    }

    static async Task Download(Release release)
    {
        using var answer = await Web.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead);
        answer.EnsureSuccessStatusCode();
        await using (var from = await answer.Content.ReadAsStreamAsync())
        await using (var to = File.Create(Fresh))
        {
            var piece = new byte[1 << 16];
            long total = 0;
            for (int n; (n = await from.ReadAsync(piece)) > 0;)
            {
                if ((total += n) > release.Size) throw new InvalidDataException();
                await to.WriteAsync(piece.AsMemory(0, n));
            }
        }
        if (!await Matches(release)) throw new InvalidDataException();
    }

    static async Task<bool> Matches(Release release)
    {
        await using var file = File.OpenRead(Fresh);
        return Convert.ToHexString(await SHA256.HashDataAsync(file)) == release.Sha256;
    }

    /// <summary>
    /// Change places and start the new version. If it does not start, the old one comes back.
    /// <paramref name="leave"/> closes the windows and lets another copy run.
    /// </summary>
    public async Task Install(Action leave)
    {
        if (busy || ready is not { } release) return;
        busy = true;
        try
        {
            if (!await Matches(release)) throw new IOException("changed since the download");
            hub.State.TriedUpdate = release.Tag; // whatever happens next, never in a loop
            hub.Save();
            Remove(Old);
            File.Move(Program, Old);
            try { File.Move(Fresh, Program); }
            catch { File.Move(Old, Program); throw; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            (ready, busy) = (null, false);
            Remove(Fresh);
            Tell("التحديث ما اتركبش، والنسخة دي شغالة زي ما هي.");
            return;
        }
        leave();
        if (!await Starts())
        {
            try
            {
                File.Move(Program, Fresh, overwrite: true);
                File.Move(Old, Program);
                Start()?.Dispose();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) { }
        }
        App.Current.Shutdown();
    }

    static Process? Start()
    {
        var args = Environment.GetCommandLineArgs();
        int data = Array.IndexOf(args, "--data");
        return Process.Start(new ProcessStartInfo(Program, data > 0 && data + 1 < args.Length ? ["--data", args[data + 1]] : []) { UseShellExecute = false });
    }

    static async Task<bool> Starts()
    {
        try
        {
            using var started = Start();
            if (started is null) return false;
            for (int i = 0; i < 20 && !started.HasExited; i++) await Task.Delay(500);
            return !started.HasExited || started.ExitCode == 0; // the user may have closed it already
        }
        catch (Win32Exception) { return false; } // not a program that can run here
    }

    static void Remove(string file)
    {
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // still in use: next time
    }
}
