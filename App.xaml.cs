using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace AttendanceIsland;

public partial class App : Application
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "AttendanceIsland";
    static Mutex? instance;

    void OnStartup(object sender, StartupEventArgs e)
    {
        // Options: --autostart (enable start with Windows), --data <folder> (separate data, used for testing),
        // --update (install a newer version at once, without waiting for a quiet moment),
        // --play <n> (open with scene n of the main island), --party <Fireworks|Explosion> (celebrate at once),
        // --gallery <address> (another gallery, used for testing),
        // --arms [army] [Pistol|Sniper|Gun|Bazooka|Grenade] (the animals of the main island stand still with their weapons, only to
        // look at them: their own or the one that is named, in bright colours or in the military look),
        // --war <short|massive> (go to war at once; short:Ambush-Siege gives the two armies their plans, and
        // massive:Ambush-Siege-Left-Right-Left also who strikes first, who has more hearts and who aims better),
        // --war massive:<Airdrop|Saucer> (with that surprise between the acts),
        // --war <Council|Training|Spying|Supplies|Oath> (one preparation for the massive war at once; Spying:Disguise, Spying:Box or
        // Spying:Drone chooses how the spying is done)
        int i = Array.IndexOf(e.Args, "--data");
        bool custom = i >= 0 && i + 1 < e.Args.Length;
        string data = custom ? Path.GetFullPath(e.Args[i + 1]) : Store.Folder(AppContext.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AttendanceIsland"));
        if (e.Args.Contains("--autostart")) Autostart = true;

        instance = new Mutex(true, "AttendanceIsland" + (custom ? data.Replace('\\', '/') : ""), out bool first);
        if (!first) { Shutdown(); return; }
        int gallery = Array.IndexOf(e.Args, "--gallery");
        if (gallery >= 0 && gallery + 1 < e.Args.Length) Gallery.Use(e.Args[gallery + 1]);
        var window = new MainWindow(new Store(data)) { Arms = Arms(e.Args) };
        window.Show();
        if (e.Args.Contains("--update")) window.UpdateNow();
        int play = Array.IndexOf(e.Args, "--play");
        if (play >= 0 && int.TryParse(e.Args.ElementAtOrDefault(play + 1), out int scene))
            window.Dispatcher.BeginInvoke(() => window.PlayScene(scene), System.Windows.Threading.DispatcherPriority.Background);
        int war = Array.IndexOf(e.Args, "--war");
        string? order = war >= 0 ? e.Args.ElementAtOrDefault(war + 1) : null;
        if (order?.Split(':') is [var scenery, .. var how] && Enum.TryParse(scenery, true, out Moment moment))
            window.Dispatcher.BeginInvoke(() => window.Rehearse(moment, Enum.TryParse(how.FirstOrDefault(), true, out Ruse ruse) ? ruse : null), System.Windows.Threading.DispatcherPriority.Background);
        else if (order is not null)
            window.Dispatcher.BeginInvoke(() => window.StartWar(order), System.Windows.Threading.DispatcherPriority.Background);
        int party = Array.IndexOf(e.Args, "--party");
        if (party >= 0 && Enum.TryParse(e.Args.ElementAtOrDefault(party + 1), true, out Blast blast))
            window.Dispatcher.BeginInvoke(() => window.Celebrate(blast, "تجربة!", false), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>Which weapon to show, and how it looks. Null when it was not asked for.</summary>
    static (Weapon, Finish)? Arms(string[] args)
    {
        int at = Array.IndexOf(args, "--arms");
        if (at < 0) return null;
        var (weapon, finish) = (Weapon.Own, Finish.Toy);
        foreach (string option in args.Skip(at + 1).TakeWhile(a => !a.StartsWith("--")))
            if (Enum.TryParse(option, true, out Finish look)) finish = look;
            else if (Enum.TryParse(option, true, out Weapon named)) weapon = named;
        return (weapon, finish);
    }

    /// <summary>Let another copy run while this one is on its way out.</summary>
    public static void StepAside()
    {
        Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Current.MainWindow?.Close();
        instance?.ReleaseMutex();
        instance?.Dispose();
        instance = null;
    }

    public static bool Autostart
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }
}
