using System.Collections;
using System.Windows.Controls;

namespace AttendanceIsland;

/// <summary>One who fights: an animal, or a dummy of hay.</summary>
class Soldier(Actor body, Animal? animal)
{
    public readonly Actor Body = body;
    public readonly Animal? Animal = animal;
    /// <summary>The island it fights from, and its place there.</summary>
    public Spot Ground = body.At;
    public double Place;
    public double DazedUntil;
    /// <summary>How often it attacked. Some weapons do something else every third time.</summary>
    public int Turns;
    /// <summary>In the middle of something.</summary>
    public bool Busy;
    /// <summary>On enemy ground, or on the way.</summary>
    public bool Away;
}

/// <summary>One side of a war. Its soldiers may stand on several islands.</summary>
class Army(Side side, List<Soldier> all, int full)
{
    public readonly Side Side = side;
    /// <summary>The one closest to the enemy comes first and leads.</summary>
    public readonly List<Soldier> All = all;
    public readonly Soldier General = all[0];
    public int Hearts = full, Full = full;
    public Tactic Tactic;
    public bool Aim, First;
    /// <summary>Its plan goes wrong.</summary>
    public bool Spoiled;
    public Actor? Fort;
    public int FortHits;
    public double SmokeUntil;

    /// <summary>1 when the enemy is to the right.</summary>
    public double Way => Side == Side.Left ? 1 : -1;
    /// <summary>Lying in wait. False calls everybody out.</summary>
    public bool Hidden;
    /// <summary>The enemy attacked it.</summary>
    public bool ShotAt;
    /// <summary>It aims at the fort.</summary>
    public bool Besieging;
    /// <summary>A roar made it drop everything: its next turn is lost.</summary>
    public bool Scared;
    /// <summary>What lies before it, for the next one who takes a step.</summary>
    public readonly List<Actor> Peels = [];
}

/// <summary>
/// Two armies plan a battle, fight it and make up. The cast lives on one island, which is split in two camps, or on several,
/// which are cut into a left and a right army. A lone animal fights dummies of hay.
/// </summary>
public partial class War(World world, Pet[] cast, bool massive, Edge edge) : Act(world, cast)
{
    const double Longest = 40, Decider = 5;

    public bool Massive => massive;
    public override bool Trip { get; } = cast.Select(p => p.Animal.At).Distinct().Count() > 1;
    /// <summary>The battle began.</summary>
    public bool Begun { get; private set; }
    public event Action? BattleBegan;
    /// <summary>It was, or is about to be, ended by a truce.</summary>
    public bool Truced { get; private set; }

    readonly Dictionary<Animal, Action<Canvas>?> clothes = cast.ToDictionary(p => p.Animal, p => p.Animal.Outfit);
    readonly bool straw = cast.Length == 1;
    Army? left, right, beaten;
    bool armed, sudden, peace;
    int fighting; // armies that are not done with their last attack

    bool Over => beaten is not null;
    bool Shared => !Trip;

    protected override IEnumerator Play()
    {
        Recruit();
        yield return Both(Council(left!), Council(right!));
        yield return Both(Arms(left!), Arms(right!));
        yield return Battle(left!, right!);
        yield return Ending(beaten == left ? right! : left!, beaten!);
    }

    /// <summary>However it ends, everybody gets its own clothes back.</summary>
    public override void ClearStage()
    {
        base.ClearStage();
        armed = false;
        foreach (var p in Cast)
        {
            var x = p.Animal;
            x.Hold(null);
            x.Dress(clothes[x]);
            (x.Angle, x.Size, x.Puff, x.Sleeping, x.Art.Opacity) = (0, 1, 1, false, 1);
            p.House.Lived = false;
        }
    }

    // ---- The truce ----

    /// <summary>White flags at once, whatever is happening, and everybody is home within about three seconds.</summary>
    public void Truce() => Truced = true;

    public override bool Advance()
    {
        // Not in Truce itself: it may be called from inside the scene.
        if (Truced && !peace)
        {
            peace = true;
            foreach (var army in new[] { left, right })
            {
                if (army?.Fort is { } fort) Poof(fort);
                foreach (var s in army?.All.Where(s => s.Animal is null) ?? []) Poof(s.Body);
            }
            Run(Peace());
        }
        return base.Advance();
    }

    IEnumerator Peace()
    {
        var leaders = new[] { left?.General.Animal ?? Cast[0].Animal, right?.General.Animal }.OfType<Animal>().ToArray();
        foreach (var x in leaders) { x.Hold(Draw.WhiteFlag); Say(x, Pick("هدنة!", "خلاص خلاص"), Green); }
        int away = Cast.Length;
        foreach (var p in Cast) Also(Return(p));
        yield return Wait(1.8);
        while (away > 0) yield return null;
        foreach (var x in leaders) x.Hold(null);

        IEnumerator Return(Pet p)
        {
            var x = p.Animal;
            var home = world.Roaming ? x.At : p.Home;
            // Its lane there, also while it is on a wider or a narrower island.
            double lane = p.Mates == 1 ? 0 : home.Reach * ((2 * p.Index + 1.0) / p.Mates - 1);
            if (x.Free || x.At != home) yield return Leap(x, home, lane);
            else
            {
                while (x.InAir) yield return null;
                yield return March(x, lane, 1.5);
            }
            away--;
        }
    }

    // ---- Before the battle ----

    /// <summary>Two armies from the Cast, each with its places.</summary>
    void Recruit()
    {
        var islands = Cast.GroupBy(p => p.Animal.At).OrderBy(g => g.Key.Offset).Select(g => g.OrderBy(p => p.Index).ToArray()).ToArray();
        var row = islands.SelectMany(i => i).ToArray();
        int cut = islands.Length > 1 ? islands.Take(Campaign.CutAt([.. islands.Select(i => i.Length)])).Sum(i => i.Length) : (row.Length + 1) / 2;
        int full = massive ? 12 : 5;

        List<Soldier> Enlist(IEnumerable<Pet> who) => [.. who.Select(p => new Soldier(p.Animal, p.Animal))];
        left = Lead(new Army(Side.Left, Enlist(row[..cut].Reverse()), full), edge.Left);
        right = Lead(new Army(Side.Right, straw ? [Dummy(), Dummy()] : Enlist(row[cut..]), full), edge.Right);
        foreach (var s in right.All.Where(s => s.Animal is null)) s.Body.X = s.Place;

        Army Lead(Army army, Tactic? plan)
        {
            army.Tactic = plan ?? Pick(Enum.GetValues<Tactic>());
            (army.Aim, army.First, army.Spoiled) = (edge.Aim == army.Side, edge.First == army.Side, Chance(25));
            foreach (var camp in army.All.GroupBy(s => s.Ground))
            {
                // The first one stands close to the enemy, the others behind it. On a shared island each army has its half.
                double reach = camp.Key.Reach, front = Front(camp.Key, camp.Count()), step = Math.Min(44, (front + reach) / Math.Max(1, camp.Count() - 1));
                int i = 0;
                foreach (var s in camp) s.Place = army.Way * (front - step * i++);
            }
            return army;
        }

        Soldier Dummy() => new(Enter(new Actor(38, 50, 10, Draw.HayMan) { Floating = true, Face = -1 }, 0, -60), null);
    }

    double Front(Spot at, int count) => !Shared ? at.Reach - 34 : -at.Reach * (count > 1 ? 0.45 : 0.7);

    static readonly Dictionary<Tactic, string> plans = new() { [Tactic.Ambush] = "كمين", [Tactic.Siege] = "حصار", [Tactic.Raid] = "هجوم مفاجئ" };

    /// <summary>The general shows its plan on a map. The others nod, argue, or sleep.</summary>
    IEnumerator Council(Army army)
    {
        var (general, body, ground) = (army.General, army.General.Body, army.General.Ground);
        if (general.Animal is null)
        {
            foreach (var s in army.All) { Also(Rise(s.Body)); yield return Wait(0.4); }
            yield return Wait(3);
            var title = Enter(new Sign(plans[army.Tactic]), at: ground);
            Also(Hover(title, general, body.X));
            foreach (var s in army.All) Also(Shake(s.Body, 1.2, 9, 14));
            Say(body, "...", Amber);
            yield return Wait(4);
            Exit(title);
            yield break;
        }
        // Side by side around the table, the general in the middle.
        var here = army.All.Where(s => s.Ground == ground).ToArray();
        double from = -ground.Reach, to = Shared ? -ground.Reach * 0.2 : ground.Reach, middle = army.Way * (from + to) / 2;
        double step = Math.Min(48, (to - from) / Math.Max(1, here.Length - 1));
        double At(int i) => middle + army.Way * (here.Length / 2 - i) * step;
        int seat = here.Length / 2;
        double desk = At(seat);
        general.Animal.Dress(Draw.Helmet);
        Say(body, "اجتماع!", Red);
        for (int i = 1, free = 0; i < here.Length; i++, free++)
        {
            if (free == seat) free++;
            Also(Gather(here[i].Body, At(free)));
        }
        yield return March(body, desk, 1.4);
        body.Face = army.Way;
        var table = Enter(new Actor(50, 27, 14, Draw.MapTable) { Size = 1.2, Floating = true }, desk, 0, ground);
        yield return Rise(table);
        var map = Enter(new Actor(50, 27, 15) { Size = 1.2, Floating = true }, desk, 0, ground);
        Also(Listen(here[1..], general));
        if (here.Length == 1) Also(Consult(body));
        foreach (var stroke in Arrows(army.Tactic))
        {
            stroke(map.Art);
            Also(Shake(body, 0.3, 7, 22));
            Say(body, Pick("هنا", "وبعدين", "من هنا", "بص"), Amber);
            yield return Wait(0.7);
        }
        var name = Enter(new Sign(plans[army.Tactic]), at: ground);
        Also(Hover(name, general, desk));
        yield return Jump(body, 80);
        yield return Wait(3.6);
        Exit(name);
        Exit(map);
        Also(Sink(table));

        IEnumerator Gather(Actor a, double x)
        {
            yield return March(a, x, 1.4);
            a.Face = Math.Sign(desk - x);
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

    /// <summary>The strokes of a plan, for the free middle of the map.</summary>
    static Action<Canvas>[] Arrows(Tactic plan) => plan switch
    {
        Tactic.Ambush =>
        [
            c => c.Line("M 25,5.4 L 25,8.6 M 23.4,7 L 26.6,7", "#1F4E8A", 1.6),
            c => c.Line("M 8,11 C 11,5.4 15,5 20,6.6 M 17,4 L 20.4,6.8 L 16.6,9", Red, 1.7),
            c => c.Line("M 42,11 C 39,5.4 35,5 30,6.6 M 33,4 L 29.6,6.8 L 33.4,9", Red, 1.7),
        ],
        Tactic.Siege =>
        [
            c => c.Line("M 25,10 L 25,3 L 29,4.6 L 25,6.2", "#1F4E8A", 1.6),
            c => c.Line("M 25,1.4 C 36,1.4 38,12 25,12", Red, 1.7),
            c => c.Line("M 25,12 C 12,12 14,1.4 25,1.4", Red, 1.7),
        ],
        _ =>
        [
            c => c.Line("M 40,4.4 L 43,10 M 43,4.4 L 40,10", "#1F4E8A", 1.6),
            c => c.Shape("M 8,5.4 L 27,5.4 L 27,2 L 37,7.2 L 27,12.4 L 27,9 L 8,9 Z", Red),
        ],
    };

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
        if (armed) s.Animal?.Hold(Armory.Of(s.Animal.Species).Weapon);
    }

    // ---- The score ----

    readonly Dictionary<Army, Sign> scores = [];

    void Show(Army army)
    {
        scores[army] = Enter(new Sign(""), at: army.General.Ground);
        // Two signs over one island must not touch.
        double x = Shared ? -army.Way * Math.Max(Math.Abs(army.General.Place), 78) : army.General.Place;
        Also(Hover(scores[army], army.General, x));
        Count(army);
    }

    void Count(Army army)
    {
        string who = army.General.Animal is not { } x ? "جيش القش" : x.Name + (army.All.Count > 1 && !Shared ? " وجيشه" : "");
        string hearts = army.Full > 7 ? $"♥ {army.Hearts}/{army.Full}" : new string('♥', army.Hearts) + new string('♡', army.Full - army.Hearts);
        if (scores.TryGetValue(army, out var sign)) sign.Text = $"{who}  {hearts}";
    }

    IEnumerator Hover(Sign sign, Soldier over, double x)
    {
        while (true)
        {
            (sign.At, sign.X, sign.Y) = (over.Ground, x, Math.Min(over.Body.Tall + 15, over.Ground.Headroom - sign.H - 1));
            yield return null;
        }
    }

    void Hurt(Army army, int hearts)
    {
        if (Over) return;
        // Hay never wins from an animal.
        bool lone = straw && army == left;
        army.Hearts = Math.Max(lone ? 1 : 0, army.Hearts - hearts);
        if (army.Hearts == 0 || sudden && !lone) beaten = army;
        Count(army);
    }

    // ---- The battle ----

    IEnumerator Battle(Army one, Army two)
    {
        Begun = true;
        BattleBegan?.Invoke();
        fighting = 2;
        Also(Fight(one, two));
        Also(Fight(two, one));
        for (double t = 0; !Over; t += dt)
        {
            if (t > Longest && !sudden)
            {
                if (straw) beaten = two;
                else if (one.Hearts != two.Hearts) beaten = one.Hearts < two.Hearts ? one : two;
                else { sudden = true; Say(one.General.Body, "آخر ضربة!", Red); }
            }
            if (t > Longest + Decider) beaten ??= two;
            yield return null;
        }
        // Whoever is still on enemy ground comes home first.
        while (fighting > 0) yield return null;
    }

    IEnumerator Fight(Army own, Army enemy)
    {
        yield return Open(own, enemy);
        while (!Over)
        {
            // Everybody gets its turn.
            var next = own.All.Where(Ready).OrderBy(s => s.Turns).ThenBy(_ => Random.Shared.Next()).FirstOrDefault();
            if (next is null) { yield return null; continue; }
            yield return Attack(next, own, enemy);
            yield return Wait(R(0.1, 0.5));
        }
        fighting--;
    }

    bool Ready(Soldier s) => !s.Busy && !s.Body.Free && clock >= s.DazedUntil;

    /// <summary>These attack at the same time.</summary>
    IEnumerator Together(IEnumerable<Soldier> who, Army own, Army enemy)
    {
        int busy = 0;
        foreach (var s in who.Where(Ready).ToList()) { busy++; Also(One(s, R(0, 0.3))); }
        while (busy > 0) yield return null;

        IEnumerator One(Soldier s, double wait)
        {
            s.Busy = true;
            yield return Wait(wait);
            yield return Attack(s, own, enemy);
            busy--;
        }
    }

    // ---- The three plans ----

    /// <summary>How an army begins: by its plan, or by the funny way it goes wrong.</summary>
    IEnumerator Open(Army own, Army enemy)
    {
        if (own.Tactic == Tactic.Ambush) { yield return Ambush(own, enemy); yield break; }
        if (enemy.First) yield return Wait(1.2);
        yield return own.Tactic == Tactic.Siege ? Siege(own, enemy) : Raid(own, enemy);
    }

    IEnumerator Ambush(Army own, Army enemy)
    {
        var leader = own.General.Body;
        if (own.First && !own.Spoiled)
        {
            Say(leader, "هجوووم!", Red);
            yield return Together(own.All, own, enemy);
            yield break;
        }
        // Both wait for the other, until somebody sneezes.
        bool silence = !own.Spoiled && enemy is { Tactic: Tactic.Ambush, First: false, Spoiled: false };
        own.Hidden = true;
        foreach (var s in own.All) Also(Hide(s, own));
        double most = own.Spoiled ? 2 : silence ? 3 : 5;
        for (double t = 0; t < most && !own.ShotAt && !Over; t += dt) yield return null;
        if (own.Spoiled || silence && own.Side == Side.Left)
        {
            var nose = Pick(own.All.ToArray());
            Emit(Letters("عطسسس!", 14, Blue), nose.Body.X - 20, nose.Body.Tall + 12, 0, 4, 1.4, 0, nose.Ground);
            for (int i = 0; i < 6; i++) Dot(nose.Body.X + own.Way * 18, 16, own.Way * R(30, 100), R(-10, 40), 2.5, Blue, 0.6, 120, at: nose.Ground);
            yield return Wait(0.4);
        }
        own.Hidden = false;
        yield return Wait(0.35);
        if (own.Spoiled) { Say(leader, Pick("اتكشفنا!", "يا فضيحتنا"), Red); yield return Wait(0.8); }
        else if (silence) Say(leader, "!", Amber);
        else { Say(leader, "دلوقتي!", Red); yield return Together(own.All, own, enemy); }
    }

    /// <summary>In its home, where only the eyes show, or low behind the fort. Comes out when the army is called.</summary>
    IEnumerator Hide(Soldier s, Army own)
    {
        var body = s.Body;
        s.Busy = true;
        var pet = Cast.FirstOrDefault(p => p.Animal == s.Animal && p.Home == s.Ground);
        if (s.Animal is null)
        {
            for (; own.Hidden && body.Y > -24; body.Y -= 70 * dt) yield return null;
            while (own.Hidden) { body.Angle = Math.Sin(clock * 5) * 3; yield return null; }
            for (body.Angle = 0; body.Y < 0; body.Y += 160 * dt) yield return null;
            body.Y = 0;
        }
        else if (pet is not null)
        {
            double speed = Math.Max(60, Math.Abs(pet.Door - body.X) / 0.9);
            while (own.Hidden && !Go(body, pet.Door, speed)) yield return null;
            while (body.InAir) yield return null;
            for (; own.Hidden && body.Art.Opacity > 0; body.Art.Opacity -= 5 * dt) yield return null;
            if (own.Hidden) (body.Art.Opacity, pet.House.Lived, pet.House.Shut) = (0, true, false);
            for (double blink = R(0.5, 1.5); own.Hidden; blink -= dt)
            {
                pet.House.Shut = blink < 0.15;
                if (blink < 0) blink = R(0.7, 2);
                yield return null;
            }
            (body.Art.Opacity, pet.House.Lived) = (1, false);
        }
        else
        {
            double low = own.Fort is { } fort && fort.At == s.Ground ? fort.X - own.Way * 8 : s.Place;
            double speed = Math.Max(60, Math.Abs(low - body.X) / 0.9);
            while (own.Hidden && !Go(body, low, speed)) yield return null;
            while (own.Hidden) { body.Size = 0.6 + Math.Max(0, Math.Sin(clock * 2.5) - 0.6) * 0.6; yield return null; } // it peeks
            body.Size = 1;
        }
        body.Face = own.Way;
        if (s.Animal is not null && !body.InAir) body.Vy = Spring(body, 90);
        s.Busy = false;
    }

    /// <summary>Two of them aim at the fort until it falls.</summary>
    IEnumerator Siege(Army own, Army enemy)
    {
        Say(own.General.Body, "على الحصن!", Red);
        if (own.Spoiled)
        {
            // Out of ammunition.
            yield return Wait(0.6);
            Say(own.General.Body, "الذخيرة خلصت!", Amber);
            yield return Wait(0.6);
            enemy.ShotAt = true;
            var body = own.General.Body;
            var pillow = Enter(new Actor(20, 14, 16, Pillow) { Free = true, Floating = true }, body.X + own.Way * 16, 18, body.At);
            Also(Shake(body, 0.3, 10, 25));
            var goal = enemy.Fort ?? enemy.General.Body;
            yield return Fly(pillow, world.Row(goal), 10, Time(body, goal, 1500, 0.7, 1.4), 50, own.Way * 360);
            for (int i = 0; i < 10; i++) Dot(pillow.X, 14, R(-45, 45), R(10, 60), R(3, 6), "#FFFFFF", R(0.8, 1.4), 50, at: pillow.At);
            Exit(pillow);
            Say(enemy.General.Body, "مخدة؟!", Green);
            yield return Wait(0.6);
            yield break;
        }
        own.Besieging = true;
        int busy = 0;
        foreach (var s in own.All.Take(2)) { busy++; Also(Pound(s)); }
        while (busy > 0) yield return null;
        own.Besieging = false;

        IEnumerator Pound(Soldier s)
        {
            while (!Over && enemy.Fort is not null)
            {
                if (Ready(s)) { yield return Attack(s, own, enemy); yield return Wait(R(0.1, 0.4)); }
                else yield return null;
            }
            busy--;
        }
    }

    static void Pillow(Canvas c)
    {
        c.Shape("M 1,1 C 6,3 14,3 19,1 C 17.6,5 17.6,9 19,13 C 14,11 6,11 1,13 C 2.4,9 2.4,5 1,1 Z", "#FFFFFF", "#85B7EB");
        c.Line("M 5,6 L 15,6 M 5,9 L 15,9", "#B5D4F4", 1.2);
    }

    /// <summary>One jumps over to the enemy while two others cover it.</summary>
    IEnumerator Raid(Army own, Army enemy)
    {
        var raider = own.All.Where(s => s.Animal is not null && Ready(s)).OrderBy(s => s == own.General).ThenBy(_ => Random.Shared.Next()).FirstOrDefault();
        Say(own.General.Body, "هجوووم!", Red);
        if (own.Spoiled)
        {
            enemy.ShotAt = true;
            if (raider is null) { yield return Shake(own.General.Body, 1.2, 28, 9); yield break; }
            // The wrong place: behind everybody.
            var far = Anyone(enemy);
            raider.Busy = raider.Away = true;
            yield return Leap(raider.Body, far.Ground, own.Way * far.Ground.Reach);
            for (int i = 0; i < 2; i++) { Say(raider.Body, i == 0 ? "أنا فين؟" : "؟", Blue); yield return Wait(0.6); raider.Body.Face = -raider.Body.Face; }
            Say(far.Body, "هههه", Amber);
            yield return Leap(raider.Body, raider.Ground, raider.Place);
            raider.Body.Face = own.Way;
            raider.Busy = raider.Away = false;
            yield break;
        }
        var target = Anyone(enemy);
        var cover = own.All.Where(s => s != raider).Take(2).ToList();
        if (raider is null) { yield return Together(cover, own, enemy); yield break; }
        raider.Busy = true;
        yield return Both(Together(cover, own, enemy), Strike());

        IEnumerator Strike()
        {
            yield return Sally(raider, own, enemy, new Mark(target.Body, target), Chance(80));
            raider.Busy = false;
        }
    }

    // ---- The end ----

    /// <summary>White flag, crown, and no hard feelings.</summary>
    IEnumerator Ending(Army winners, Army losers)
    {
        armed = false;
        var all = winners.All.Concat(losers.All).ToArray();
        foreach (var s in all) { s.Animal?.Hold(null); (s.Body.Angle, s.Body.Size) = (0, 1); }
        Actor? flag = null;
        if (losers.General.Animal is { } loser) loser.Hold(Draw.WhiteFlag);
        else flag = Enter(new Actor(40, 28, 12, Draw.WhiteFlag) { Floating = true, Face = -1 }, losers.General.Body.X, 12, losers.General.Ground);
        Say(losers.General.Body, Pick("خلاص خلاص", "استسلمنا"), Green);
        yield return Wait(0.8);

        var hero = winners.General.Animal!;
        hero.Dress(Draw.Crown);
        for (int i = 0; i < 2; i++)
        {
            Burst(hero, 10, 110, Pink, Amber, Green, Blue);
            foreach (var s in winners.All.Skip(1)) if (!s.Body.InAir) Also(Jump(s.Body, 110));
            yield return Jump(hero, 130, flip: true);
        }
        Say(hero, Pick("كسبنااا!", "هيييه!"), Amber);
        yield return Wait(0.6);

        if (flag is null) losers.General.Animal!.Hold(null); else Exit(flag);
        foreach (var army in new[] { winners, losers })
        {
            if (army.Fort is { } fort) { army.Fort = null; Also(Sink(fort)); }
            foreach (var peel in army.Peels) Exit(peel);
            army.Peels.Clear();
            if (scores.Remove(army, out var sign)) Exit(sign);
        }
        var bodies = winners.All.Concat(losers.All).Select(s => s.Animal).OfType<Animal>().ToArray();
        foreach (var x in bodies) if (x != hero) x.Dress(clothes[x]);
        foreach (var s in all.Where(s => s.Animal is null)) Also(Shake(s.Body, 2.6, 8, 8));
        Say(losers.General.Body, "مبروك يا بطل", Green);
        yield return Wait(0.6);
        Say(hero, Pick("حبايب", "♥"), Pink);
        yield return Dance(bodies, 2.4);
        foreach (var s in all) Say(s.Body, "♥", Pink);
        yield return Wait(0.6);
        hero.Dress(clothes[hero]);
        foreach (var s in all.Where(s => s.Animal is null)) Also(Sink(s.Body));
        yield return Back(Cast);
    }

    // ---- Ways to move ----

    /// <summary>Walk there within this time, however wide the island is.</summary>
    IEnumerator March(Actor a, double x, double seconds) => Walk(a, x, Math.Max(60, Math.Abs(x - a.X) / seconds));

    double Time(Actor from, Actor to, double speed, double least, double most) => Math.Clamp(Math.Abs(world.Row(to) - world.Row(from)) / speed, least, most);

    /// <summary>A jump to any island. It always ends on the ground.</summary>
    IEnumerator Leap(Actor a, Spot to, double x)
    {
        a.Walks++; // a walk that is still going would pull it back
        double Goal() => Math.Clamp(x, -to.Reach, to.Reach);
        double row = world.Row(to, Goal());
        yield return Fly(a, row, 0, Math.Clamp(Math.Abs(row - world.Row(a)) / 1700, 0.55, 1.3), 60);
        (a.At, a.X) = (to, Goal());
        Land(a);
    }
}
