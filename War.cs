using System.Collections;
using System.Windows.Controls;

namespace AttendanceIsland;

/// <summary>One who fights: an animal, or a dummy of hay.</summary>
class Soldier(Actor body, Animal? animal, Weapon weapon, Arm arm)
{
    public readonly Actor Body = body;
    public readonly Animal? Animal = animal;
    public Weapon Weapon = weapon;
    /// <summary>How its weapon looks, and what it shoots.</summary>
    public Arm Arm = arm;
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
    /// <summary>It wears the golden helmet: its next hit counts double.</summary>
    public bool Golden;
    /// <summary>In a vehicle, or on the way to it.</summary>
    public bool Rides;
    /// <summary>It helps to push the tank away.</summary>
    public bool Pushes;
    /// <summary>Nothing throws it over, and nobody counts on it.</summary>
    public bool Manning => Rides || Pushes;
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
    /// <summary>Its helicopter or its tank, also when that is gone again.</summary>
    public Ride? Ride;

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
public partial class War(World world, Pet[] cast, bool massive, Edge edge, Kit kit, Surprise? wish = null) : Act(world, cast)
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
    /// <summary>With three screens or more the first and the last are neighbours too.</summary>
    protected override bool Ring => Trip && world.Spots.Count > 2;

    protected override IEnumerator Play()
    {
        Recruit();
        if (massive) { yield return Grand(left!, right!); yield break; }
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
            Machine.Release(x);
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
                if (army?.Ride is { } ride) Abandon(ride);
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
            if (Aloft(x)) yield return Chute(x, home, lane);
            else if (x.Free || x.At != home) yield return Leap(x, home, lane);
            else
            {
                while (x.InAir) yield return null;
                yield return March(x, lane, 1.5);
            }
            away--;
        }
    }

    // ---- Before the battle ----

    /// <summary>Two armies from the cast, each with its places.</summary>
    void Recruit()
    {
        var (ours, theirs) = world.Armies(Cast.Select(p => p.Home));

        int Full(Side side) => !massive ? 5 : edge.Stock == side ? 14 : 12;
        // Only who was called: another may live here by now.
        List<Soldier> Enlist(Side side, IEnumerable<Pet> who)
        {
            Animal[] all = [.. who.Where(Has).Select(p => p.Animal)];
            var weapons = kit.Deal(all.Length, sniper: massive && edge.Aim == side, Random.Shared);
            return [.. all.Zip(weapons, (x, weapon) => new Soldier(x, x, weapon, Armory.Of(weapon, x.Species, kit.Finish)))];
        }
        left = Lead(new Army(Side.Left, Enlist(Side.Left, ours.Pets.Reverse()), Full(Side.Left)), edge.Left);
        right = Lead(new Army(Side.Right, straw ? [.. Enumerable.Range(0, massive ? 3 : 2).Select(_ => Dummy())] : Enlist(Side.Right, theirs.Pets), Full(Side.Right)), edge.Right);
        foreach (var s in right.All.Where(s => s.Animal is null)) s.Body.X = s.Place;

        Army Lead(Army army, Tactic? plan)
        {
            army.Tactic = plan ?? Pick(Enum.GetValues<Tactic>());
            (army.Aim, army.First, army.Spoiled) = (edge.Aim == army.Side, edge.First == army.Side, Chance(25));
            foreach (var camp in army.All.GroupBy(s => s.Ground))
            {
                // The first one stands close to the enemy, the others behind it. On a shared island each army has its half.
                double reach = camp.Key.Reach, front = Front(camp.Key, camp.Count()), step = Math.Min(76, (front + reach) / Math.Max(1, camp.Count() - 1));
                int i = 0;
                foreach (var s in camp) s.Place = army.Way * (front - step * i++);
            }
            return army;
        }

        Soldier Dummy() => new(Enter(new HayMan { Floating = true }, 0, -60), null, Weapon.Own, hay);
    }

    double Front(Spot at, int count) => !Shared ? at.Reach - 48 : -at.Reach * (count > 1 ? 0.4 : 0.7);

    // ---- The battle ----

    IEnumerator Battle(Army one, Army two)
    {
        Begun = true;
        BattleBegan?.Invoke();
        fighting = 2;
        Also(Fight(one, two));
        Also(Fight(two, one));
        yield return Judge(one, two, Longest);
    }

    /// <summary>Until one army has fallen, and everybody is done with the last attack.</summary>
    IEnumerator Judge(Army one, Army two, double longest)
    {
        for (double t = 0; !Over; t += dt)
        {
            if (t > longest && !sudden && !last)
            {
                if (straw) beaten = two;
                else if (one.Hearts != two.Hearts) beaten = one.Hearts < two.Hearts ? one : two;
                else { sudden = true; Say(one.General.Body, "آخر ضربة!", Red); }
            }
            if (t > longest + Decider && !last) beaten ??= two;
            yield return null;
        }
        // Whoever is still on enemy ground comes home first.
        while (fighting > 0) yield return null;
    }

    IEnumerator Fight(Army own, Army enemy)
    {
        yield return Open(own, enemy);
        yield return Barrage(own, enemy);
    }

    /// <summary>One after the other, until an army falls.</summary>
    IEnumerator Barrage(Army own, Army enemy)
    {
        while (!Over)
        {
            if (Next(own) is not { } next) { yield return null; continue; }
            yield return Attack(next, own, enemy);
            yield return Wait(R(0.1, 0.5));
        }
        fighting--;
    }

    /// <summary>Everybody gets its turn.</summary>
    Soldier? Next(Army own) => own.All.Where(Ready).OrderBy(s => s.Turns).ThenBy(_ => Random.Shared.Next()).FirstOrDefault();

    bool Ready(Soldier s) => !last && !s.Busy && !s.Body.Free && clock >= s.DazedUntil;

    /// <summary>These attack at the same time.</summary>
    IEnumerator Together(IEnumerable<Soldier> who, Army own, Army enemy)
    {
        int busy = 0;
        foreach (var s in who.Where(Ready).ToList()) { busy++; s.Busy = true; Also(One(s, R(0, 0.3))); }
        while (busy > 0) yield return null;

        IEnumerator One(Soldier s, double wait)
        {
            yield return Wait(wait);
            if (clock >= s.DazedUntil) yield return Attack(s, own, enemy); else s.Busy = false; // it was hit while it waited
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
            Also(Talk(nose.Body, "عطسسس!", 1.4));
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
        if (s.Weapon == Weapon.Sniper) yield return Lurk(s, own);
        else if (s.Animal is null)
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
            while (massive && kit.Modern && flying >= Crowd && !Over) yield return null; // a burst may fill the sky
            var pillow = Enter(new Actor(20, 14, 16, Pillow) { Free = true, Floating = true }, body.X + own.Way * 16, 18, body.At);
            Also(Shake(body, 0.3, 10, 25));
            flying++;
            var goal = enemy.Fort ?? enemy.General.Body;
            yield return Fly(pillow, world.Row(goal), 10, Time(body, goal, 1500, 0.7, 1.4), 50, own.Way * 360);
            for (int i = 0; i < 10; i++) Dot(pillow.X, 14, R(-45, 45), R(10, 60), R(3, 6), "#FFFFFF", R(0.8, 1.4), 50, at: pillow.At);
            Exit(pillow);
            flying--;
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
            while (!Over && !late && enemy.Fort is not null)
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
            var far = Anyone(enemy, raider);
            raider.Busy = raider.Away = true;
            double wrong = own.Way * far.Ground.Reach;
            yield return kit.Modern ? Soar(raider.Body, far.Ground, wrong, broken: true) : Leap(raider.Body, far.Ground, wrong);
            for (int i = 0; i < 2; i++) { Say(raider.Body, i == 0 ? "أنا فين؟" : "؟", Blue); yield return Wait(0.6); raider.Body.Face = -raider.Body.Face; }
            Say(far.Body, "هههه", Amber);
            yield return Leap(raider.Body, raider.Ground, raider.Place);
            raider.Body.Face = own.Way;
            raider.Busy = raider.Away = false;
            yield break;
        }
        var target = Anyone(enemy, own.General);
        var cover = own.All.Where(s => s != raider).Take(2).ToList();
        if (raider is null) { yield return Together(cover, own, enemy); yield break; }
        raider.Busy = true;
        yield return Both(Together(cover, own, enemy), Strike());

        IEnumerator Strike()
        {
            yield return Sally(raider, own, enemy, new Mark(target.Body, target), Chance(80), jet: kit.Modern);
            raider.Busy = false;
        }
    }

    // ---- The end ----

    /// <summary>White flag, crown, and no hard feelings.</summary>
    IEnumerator Ending(Army winners, Army losers)
    {
        yield return Surrender(winners, losers);
        var (hero, all) = (winners.General.Animal!, winners.All.Concat(losers.All).ToArray());
        var bodies = all.Select(s => s.Animal).OfType<Animal>().ToArray();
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

    /// <summary>The white flag goes up, the winner gets its crown, and the battlefield is cleared.</summary>
    IEnumerator Surrender(Army winners, Army losers)
    {
        armed = false;
        var all = winners.All.Concat(losers.All).ToArray();
        foreach (var s in all) { s.Animal?.Hold(null); (s.Body.Angle, s.Body.Size) = (0, 1); }
        Actor? flag = null;
        if (losers.General.Animal is { } loser) loser.Hold(Draw.WhiteFlag);
        else flag = Enter(new Actor(40, 28, 12, Draw.WhiteFlag) { Floating = true, Face = -1 }, losers.General.Body.X, 12, losers.General.Ground);
        if (massive) foreach (var s in losers.All.Skip(1)) s.Animal?.Hold(Draw.WhiteFlag); // the general has one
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
            if (scores.Remove(army, out var signs)) foreach (var sign in signs) Exit(sign);
        }
    }

    // ---- Ways to move ----

    /// <summary>Walk there within this time, however wide the island is.</summary>
    IEnumerator March(Actor a, double x, double seconds) => Walk(a, x, Math.Max(60, Math.Abs(x - a.X) / seconds));

    double Time(Actor from, Actor to, double speed, double least, double most) => Math.Clamp(Math.Abs(Gap(from, to)) / speed, least, most);

    /// <summary>A jump to any island. It always ends on the ground.</summary>
    IEnumerator Leap(Actor a, Spot to, double x)
    {
        a.Walks++; // a walk that is still going would pull it back
        a.Angle = 0; // it may have been in a somersault
        double Goal() => Math.Clamp(x, -to.Reach, to.Reach);
        double row = Toward(world.Row(a), world.Row(to, Goal()));
        yield return Fly(a, row, 0, Math.Clamp(Math.Abs(row - world.Row(a)) / 1700, 0.55, 1.3), 60);
        (a.At, a.X) = (to, Goal());
        Land(a);
    }
}
