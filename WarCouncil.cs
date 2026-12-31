using System.Collections;

namespace AttendanceIsland;

/// <summary>What comes before the battle: the councils, the weapons, and the score over both armies.</summary>
public partial class War
{
    internal static readonly Dictionary<Tactic, string> PlanNames = new() { [Tactic.Ambush] = "كمين", [Tactic.Siege] = "حصار", [Tactic.Raid] = "هجوم مفاجئ" };

    /// <summary>The general shows its plan on a map. The others nod, argue, or sleep.</summary>
    IEnumerator Council(Army army)
    {
        var (general, body, ground) = (army.General, army.General.Body, army.General.Ground);
        if (general.Animal is null)
        {
            foreach (var s in army.All) { Also(Rise(s.Body)); yield return Wait(0.4); }
            yield return Wait(3);
            var title = Enter(new Sign(PlanNames[army.Tactic]), at: ground);
            Also(Hover(title, general, body.X));
            foreach (var s in army.All) Also(Shake(s.Body, 1.2, 9, 14));
            Say(body, "...", Amber);
            yield return Wait(4);
            Exit(title);
            yield break;
        }
        // The general stands before the table with the others behind it, so that nobody covers the plan.
        var others = army.All.Skip(1).Where(s => s.Ground == ground).ToArray();
        double reach = ground.Reach, desk = Shared ? Math.Max(-reach, -reach * 0.2 - 58) : Math.Min(0, reach - 74), step = Math.Min(46, (desk + reach) / Math.Max(1, others.Length));
        general.Animal.Dress(Draw.Helmet);
        Say(body, "اجتماع!", Red);
        for (int i = 0; i < others.Length; i++) Also(Gather(others[i].Body, army.Way * (desk - step * (i + 1))));
        yield return March(body, army.Way * desk, 1.4);
        body.Face = army.Way;
        var table = Enter(new Actor(50, 27, 14, Draw.MapTable) { Floating = true }, army.Way * (desk + 38), 0, ground);
        yield return Rise(table);
        var chart = Enter(new Actor(58, 38, 30, Drill.Paper) { Free = true, Floating = true }, table.X + army.Way * 5, 34, ground);
        yield return Grow(chart, 0.05, 1, 0.3);
        Also(Listen(others, general));
        if (others.Length == 0) Also(Consult(body));
        var plan = chart.Art.Put(Drill.PlanOf(army.Tactic), 0, 0);
        Also(Shake(body, 0.6, 7, 22));
        Say(body, Pick("بصوا هنا", "الخطة أهي"), Amber);
        for (double t = 0; t < 1; t += dt) { plan.Opacity = t; yield return null; }
        plan.Opacity = 1;
        var name = Enter(new Sign(PlanNames[army.Tactic]), at: ground);
        Also(Hover(name, general, body.X));
        yield return Jump(body, 80);
        yield return Wait(4);
        Exit(name);
        Exit(chart);
        Also(Sink(table));

        IEnumerator Gather(Actor a, double x)
        {
            yield return March(a, x, 1.4);
            a.Face = army.Way;
        }
    }

    IEnumerator Consult(Actor one)
    {
        foreach (var words in new[] { "إيه رأيك؟", "رأيي تمام", "اتفقنا يا أنا" })
        {
            yield return Wait(1.7);
            one.Face = -one.Face;
            Say(one, words, Blue);
        }
    }

    IEnumerator Listen(Soldier[] others, Soldier general)
    {
        var sleeper = Chance(50) ? others.LastOrDefault()?.Animal : null;
        if (sleeper is not null) sleeper.Sleeping = true;
        for (int i = 0; i < 6; i++)
        {
            yield return Wait(R(0.7, 1));
            foreach (var s in others)
            {
                if (s.Animal == sleeper) { if (i % 2 == 0) Say(s.Body, "z", Blue); continue; }
                if (!Chance(60)) continue;
                bool agrees = Chance(65);
                Say(s.Body, agrees ? Pick("تمام يا فندم", "عُلم", "حاضر") : Pick("لأ مش كده!", "ده كلام؟", "أنا جعان"), agrees ? Green : Red);
                Also(Shake(s.Body, 0.4, agrees ? 7 : 12, agrees ? 14 : 32));
            }
        }
        if (sleeper is null) yield break;
        sleeper.Sleeping = false;
        Say(general.Body, "اصحى!", Red);
        yield return Jump(sleeper, 100);
    }

    /// <summary>Helmets on, weapons out, forts up, and everyone to its place.</summary>
    IEnumerator Arms(Army army)
    {
        armed = true;
        foreach (var s in army.All)
        {
            if (s.Animal is null) continue;
            s.Animal.Sleeping = false;
            s.Animal.Dress(Draw.Helmet);
            Rearm(s);
            Also(March(s.Body, s.Place, 1.6));
            yield return Wait(0.12);
        }
        yield return Wait(1.7);
        var ground = army.General.Ground;
        double wall = Shared ? Math.Min(-15, Front(ground, army.All.Count) + 30) : ground.Reach - 6;
        army.Fort = Enter(new Actor(26, 17, 14, Draw.Fort) { Floating = true }, army.Way * wall, -17, ground);
        Also(Rise(army.Fort));
        Show(army);
        foreach (var s in army.All)
        {
            s.Body.Face = army.Way;
            Twinkle(s.Body);
            if (s.Animal is not null) Also(Jump(s.Body, 80)); else Also(Shake(s.Body, 0.6, 8, 20));
        }
        Say(army.General.Body, Pick("جاهزين!", "استعدوا!"), Red);
        yield return Wait(0.9);
    }

    void Rearm(Soldier s)
    {
        if (armed && !s.Rides) s.Animal?.Hold(s.Arm.Weapon);
    }

    // ---- The score ----

    readonly Dictionary<Army, Sign[]> scores = [];

    void Show(Army army)
    {
        // Over each of its islands. Two signs over one island must not touch.
        scores[army] = [.. army.All.GroupBy(s => s.Ground).Select(camp =>
        {
            var (sign, first) = (Enter(new Sign("") { Fixed = true, Edge = Draw.Paint(Draw.Colours(army.Side).Fill) }, at: camp.Key), camp.First());
            Also(Hover(sign, first, Shared ? -army.Way * Math.Max(Math.Abs(first.Place), 78) : first.Place));
            return sign;
        })];
        Count(army);
    }

    void Count(Army army)
    {
        string hearts = army.Full > 7 ? $"♥ {army.Hearts}/{army.Full}" : new string('♥', army.Hearts) + new string('♡', army.Full - army.Hearts);
        foreach (var sign in scores.GetValueOrDefault(army) ?? []) sign.Text = $"{Who(sign.At)}  {hearts}";

        // An army on several islands has its own name on each of them: that of the general, and elsewhere who fights with it.
        string Who(Spot at)
        {
            if (army.General.Animal is not { } x) return "جيش القش";
            if (army.General.Ground != at && army.All.FirstOrDefault(s => s.Ground == at)?.Animal is { } ally) return $"{ally.Name} مع {x.Name}";
            return x.Name + (army.All.Count > 1 && !Shared ? " وجيشه" : "");
        }
    }

    IEnumerator Hover(Sign sign, Soldier over, double x)
    {
        while (true)
        {
            (sign.At, sign.X, sign.Y) = (over.Ground, x, Math.Min(over.Body.Tall + 28, over.Ground.Headroom - sign.H - 1));
            // Near the top of the screen there is room for the score or for what is said over it, not for both.
            var place = sign.Place;
            sign.Art.Opacity = sign.Veiled || world.Signs(over.Ground).Any(s => !scores.Values.Any(own => own.Contains(s)) && s.Place.IntersectsWith(place)) ? 0 : 1;
            yield return null;
        }
    }

    void Hurt(Army army, int hearts)
    {
        if (Over) return;
        // Hay never wins from an animal, and nobody falls before the last act.
        bool lone = straw && army == left;
        // While the last shot is on its way nothing else decides.
        army.Hearts = Math.Max(lone || early || last ? 1 : 0, army.Hearts - hearts);
        if (army.Hearts == 0 || sudden && !lone && !last) beaten = army;
        Count(army);
    }
}
