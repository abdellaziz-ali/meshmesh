using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static AttendanceIsland.Look;

namespace AttendanceIsland;

/// <summary>The page of the gallery: this person's share, and everyone else's.</summary>
public partial class SettingsWindow
{
    readonly StackPanel mine = new(), shelf = new();
    bool writing;              // the names are being typed for a new share
    string? ownerText, nameText; // as they are typed
    string mineSays = "", shelfSays = "";
    bool mineBad, shelfBad;

    readonly List<Shared> shares = [];
    string search = "", typed = "";
    string? next;
    bool looked, looking, lookFailed, taking, takeParty;
    int turn; // an answer to an older question is thrown away

    bool OnSharing => IsLoaded && pages[open].Fill == Sharing;

    void Sharing()
    {
        Add(mine, shelf);
        ShowMine();
        ShowShelf();
        if (!looked) { looked = true; _ = Look(more: false); }
    }

    static string Why(GalleryProblem e) => e.Why switch
    {
        "today" => "المعرض استقبل أقصى عدد مشاركات النهارده. جرّب بكرة.",
        "full" => "المعرض مليان دلوقتي ومش بيستقبل مشاركات جديدة.",
        "soon" => "استنى 10 ثواني بين كل تحديث والتاني.",
        "missing" => "المشاركة دي مبقتش موجودة.",
        "removed" => "صاحب المعرض شال المشاركة دي. تقدر تنشر واحدة جديدة.",
        "bad" or "large" => "المعرض ما قبلش الإعدادات دي. غيّر الأسماء وجرّب تاني.",
        "key" => "المفتاح اللي على الجهاز ده مش بتاع المشاركة، فا مش هينفع تتغيّر من هنا.",
        _ => "مش قادر أوصل للمعرض دلوقتي. اتأكد من النت وجرّب تاني.",
    };

    // The names come from other people: whatever their direction, they must not turn the rest of the line around.
    static string Apart(string text) => $"\u2068{Share.Tidy(text, Share.MostName)}\u2069";
    static string Count(int islands) => islands switch { 1 => "ويدجت واحدة", 2 => "ويدجتين", <= 10 => $"{islands} ويدجتس", _ => $"{islands} ويدجت" };

    // ---- This person's share ----

    void ShowMine()
    {
        var my = hub.Mine;
        bool on = my.Id != "";
        mine.Children.Clear();
        var card = new StackPanel();
        card.Children.Add(Title("شارك إعداداتك"));
        card.Children.Add(Row(Switch("خلي الناس تشوف إعداداتي وتستخدمها", on || writing, now => Dispatcher.BeginInvoke(() =>
        {
            if (now) { (writing, mineSays) = (true, ""); ShowMine(); }
            else if (hub.Mine.Id == "") { (writing, mineSays) = (false, ""); ShowMine(); }
            else _ = Stop();
        }))));
        if (on || writing)
        {
            TextBox Name(string label, string text, Action<string> set)
            {
                var box = new TextBox { Text = text, Width = 260, MaxLength = Share.MostName }.Named(label);
                box.TextChanged += (_, _) => set(box.Text);
                return box;
            }
            card.Children.Add(Row(Label("اسمك", 90), Name("اسمك في المعرض", ownerText ??= my.Owner, t => ownerText = t)));
            card.Children.Add(Row(Label("اسم المشاركة", 90), Name("اسم المشاركة", nameText ??= my.Name, t => nameText = t)));
            var now = Share.Of(hub.Config, screens, "", "", Updater.Current);
            string pets = string.Join("، ", now.Islands.SelectMany(w => w.Pets).Select(p => $"{p.Name} ({AnimalNames[(int)p.Species]})"));
            card.Children.Add(Note($"{(my.At is null ? "هيتنشر" : "لو حدّثت هيتنشر")} بروفايل «{hub.Config.Profile.Name}»: {Count(now.Islands.Count)}{(pets == "" ? "" : " · " + pets)}، وإعدادات الاحتفال."));
            card.Children.Add(Note("اسمك واسم المشاركة وأسماء الحيوانات هيبقوا ظاهرين لأي حد عنده البرنامج. الـQID والمدينة والسجل والتذكيرات مش بيتنشروا."));
            if (my is { Id: not "", At: null }) card.Children.Add(Note("ما وصلش رد من المعرض، فا ممكن تكون المشاركة اتنشرت. جرّب تاني، أو أوقفها.", Bad));
            if (my.At is { } at) card.Children.Add(Note($"منشورة، وآخر تحديث {at.ToLocalTime():d/M/yyyy}. أي تغيير بعد كده مش بيتنشر غير لما تحدّثها. لو وقّفتها، اللي خد نسخة قبل كده هتفضل عنده."));
            if (my.Hidden) card.Children.Add(Note("ناس بلّغت عن مشاركتك، فا هي مخفية لحد ما تتراجع.", Bad));
            card.Children.Add(Row(Button(my.At is null ? "انشر" : "حدّث المشاركة", () => _ = Publish(), main: true),
                on ? Button("أوقف المشاركة", () => _ = Stop()) : Button("إلغاء", () => { (writing, mineSays) = (false, ""); ShowMine(); })));
        }
        if (mineSays != "") card.Children.Add(Note(mineSays, mineBad ? Bad : Accent));
        mine.Children.Add(Card(card));
    }

    void SayMine(string text, bool bad = false)
    {
        (mineSays, mineBad) = (text, bad);
        mine.IsEnabled = true;
        ShowMine();
    }

    async Task Publish()
    {
        var my = hub.Mine;
        string owner = Share.Tidy(ownerText, Share.MostName), name = Share.Tidy(nameText, Share.MostName);
        if (owner == "" || name == "") { SayMine("اكتب اسمك واسم للمشاركة.", bad: true); return; }
        var share = Share.Of(hub.Config, screens, owner, name, Updater.Current);
        if (my.Id == "") (my.Id, my.Key) = (Guid.NewGuid().ToString(), Gallery.Secret());
        (my.Owner, my.Name) = (owner, name);
        // Without the key on the disk nobody could ever take the share back.
        if (!hub.SaveMine())
        {
            if (my.At is null) my.Forget();
            SayMine("مش قادر أحفظ مفتاح المشاركة على الجهاز، فا ما نشرتش حاجة.", bad: true);
            return;
        }
        (mine.IsEnabled, writing) = (false, true);
        try
        {
            (my.At, my.Hidden) = await Gallery.Put(my.Id, my.Key, share);
            hub.SaveMine();
            (ownerText, nameText, writing) = (null, null, false);
            SayMine("اتنشرت.");
            if (OnSharing) _ = Look(more: false);
        }
        catch (GalleryProblem e)
        {
            // Refused for sure, so there is nothing in the gallery to take back.
            if (e.Why == "removed" || my.At is null && e.Why is "today" or "full" or "bad" or "large") { my.Forget(); hub.SaveMine(); }
            SayMine(Why(e), bad: true);
        }
    }

    async Task Stop()
    {
        var my = hub.Mine;
        mine.IsEnabled = false;
        try
        {
            await Gallery.Delete(my.Id, my.Key);
            shares.RemoveAll(s => s.Id == my.Id);
            my.Forget();
            hub.SaveMine();
            (ownerText, nameText, writing) = (null, null, false);
            SayMine("المشاركة اتشالت من المعرض.");
            ShowShelf();
        }
        catch (GalleryProblem e) { SayMine("المشاركة لسه منشورة. " + Why(e), bad: true); }
    }

    // ---- Everyone's shares ----

    async Task Look(bool more)
    {
        int asked = ++turn;
        (looking, lookFailed) = (true, false);
        if (!more) { shares.Clear(); next = null; }
        ShowShelf();
        try
        {
            var got = await Gallery.List(search, next);
            if (asked != turn || !IsLoaded) return;
            shares.AddRange(got.Shares.Where(s => shares.All(x => x.Id != s.Id)));
            next = got.Next;
        }
        catch (GalleryProblem e)
        {
            if (asked != turn || !IsLoaded) return;
            (lookFailed, shelfSays, shelfBad) = (true, Why(e), true);
        }
        looking = false;
        ShowShelf();
    }

    void ShowShelf()
    {
        shelf.Children.Clear();
        shelf.Children.Add(Title("مشاركات الناس"));
        var box = new TextBox { Text = typed, Width = 260, MaxLength = Share.MostName }.Named("ابحث باسم الشخص أو المشاركة");
        box.TextChanged += (_, _) => typed = box.Text;
        void Search() { search = Share.Tidy(typed, Share.MostName); shelfSays = ""; _ = Look(more: false); }
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Search(); };
        shelf.Children.Add(Row(Label("اسم الشخص أو المشاركة"), box, Button("ابحث", Search)));
        shelf.Children.Add(Row(Switch("خد إعدادات الاحتفال كمان (بتتغيّر في كل البروفايلات)", takeParty, on => takeParty = on)));
        shelf.Children.Add(Note("المشاركة بتتضاف كبروفايل جديد، وبروفايلاتك بتفضل زي ما هي. الأسماء كاتبها أصحابها ومحدش اتأكد منها."));
        if (shelfSays != "") shelf.Children.Add(Note(shelfSays, shelfBad ? Bad : Accent));

        foreach (var s in shares.Where(s => !hub.Mine.Reported.Contains(s.Id))) shelf.Children.Add(ShareCard(s));
        if (looking) shelf.Children.Add(Note("بحمّل..."));
        else if (lookFailed) shelf.Children.Add(Row(Button("جرّب تاني", () => { shelfSays = ""; _ = Look(more: shares.Count > 0); })));
        else if (next is not null) shelf.Children.Add(Row(Button("المزيد", () => _ = Look(more: true))));
        else if (shares.Count == 0) shelf.Children.Add(Note(search == "" ? "مفيش مشاركات لسه. ممكن تبقى أول واحد." : "مفيش مشاركات بالاسم ده."));
        shelf.Children.Add(Note("البرنامج بيتصل بالمعرض لما تفتح الصفحة دي أو تدوس على حاجة فيها بس. المعرض مستضاف على Neon، وزي أي موقع بيوصله عنوان الشبكة بتاعك."));
    }

    Border ShareCard(Shared s)
    {
        bool own = s.Id == hub.Mine.Id;
        string name = Apart(s.Name);
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        var take = Button("ضيفه", () => _ = Take(s), main: true).Named("ضيف " + name);
        take.IsEnabled = !taking;
        tools.Children.Add(take);
        if (!own) tools.Children.Add(Button("بلّغ", () => _ = Complain(s)).Named("بلّغ عن " + name));
        DockPanel.SetDock(tools, Dock.Right);

        var info = new StackPanel();
        info.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        string pets = string.Join("، ", s.Pets.Select(p => Enum.TryParse<Species>(p, out var kind) && Enum.IsDefined(kind) ? AnimalNames[(int)kind] : "حيوان جديد").Distinct());
        info.Children.Add(Note($"{Apart(s.Owner)}{(own ? " (إنت)" : "")} · {Count(s.Islands)}{(pets == "" ? "" : " · " + pets)}"));
        if (s.Islands > screens) info.Children.Add(Note($"هيظهر عندك {Count(screens)} دلوقتي، والباقي لما توصّل شاشات أكتر."));
        if (s.Azkar) info.Children.Add(Note("فيها أذكار، فا هتتنزّل من hisnmuslim.com."));
        return Card(new DockPanel { Children = { tools, info } });
    }

    void SayShelf(string text, bool bad = false) { (shelfSays, shelfBad) = (text, bad); ShowShelf(); }

    async Task Take(Shared s)
    {
        taking = true;
        SayShelf("");
        try
        {
            var share = await Gallery.Get(s.Id);
            if (!OnSharing) return; // the person has moved on
            if (share is null)
            {
                bool newer = Version.TryParse(s.Version, out var made) && made > new Version(Updater.Current.ToString(3));
                SayShelf(newer ? "المشاركة دي محتاجة نسخة أحدث من البرنامج." : "المشاركة دي مش سليمة، فا ما ضفتهاش.", bad: true);
                return;
            }
            hub.Backup();
            bool party = takeParty;
            Change(() => share.AddTo(hub.Config, party), refill: true);
            SayShelf($"{Apart(s.Name)} اتضافت وشغالة دلوقتي. «تراجع» بيرجّعك زي ما كنت.");
        }
        catch (GalleryProblem e) { SayShelf(Why(e), bad: true); }
        finally { taking = false; if (OnSharing) ShowShelf(); }
    }

    async Task Complain(Shared s)
    {
        if (MessageBox.Show(this, $"تبلّغ إن {Apart(s.Name)} فيها كلام أو اسم مش مناسب؟ مش هتظهرلك تاني.", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        var my = hub.Mine;
        if (my.Reporter == "") my.Reporter = Gallery.Secret();
        try { await Gallery.Report(s.Id, my.Reporter); }
        catch (GalleryProblem e) when (e.Why == "missing") { }
        catch (GalleryProblem e) { SayShelf(Why(e), bad: true); return; }
        my.Reported.Add(s.Id);
        hub.SaveMine();
        SayShelf("وصل البلاغ، شكرًا.");
    }
}
