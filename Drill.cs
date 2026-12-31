using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>One preparation for the massive war. What it changes was decided before; the scene shows it.</summary>
public class Drill(World world, Pet[] cast, Moment moment, Edge edge, Kit kit, Ruse? wish = null) : Act(world, cast)
{
    /// <summary>The part of an army that stands on one island, or on one half of it. The first one leads.</summary>
    class Camp
    {
        public required Side Side;
        public required Spot Spot;
        public required Actor[] All;
        /// <summary>It shares the island with the enemy.</summary>
        public required bool Half;

        public Actor Chief => All[0];
        public Actor[] Others => All[1..];
        /// <summary>Towards the enemy.</summary>
        public double Front => Side == Side.Left ? 1 : -1;
        /// <summary>As much as is wanted, if the platform is that long.</summary>
        public double Fit(double wanted) => Math.Min(wanted, Half ? Spot.Reach - 14 : 2 * Spot.Reach);
        /// <summary>A place so far from the outer end. On an island of its own, a group of this length is in the middle.</summary>
        public double Place(double far, double length) => -Front * (Half ? Spot.Reach : Math.Min(Spot.Reach, length / 2)) + Front * far;
    }

    readonly Ruse ruse = wish ?? kit.Spy(Random.Shared);

    public Moment Moment => moment;
    public Edge Edge => edge;
    public override bool Trip => trip;

    // Also when a lone animal has to come home first.
    readonly bool trip = cast.Any(p => p.Home != cast[0].Home || p.Animal.At != p.Home);
    readonly Action<Canvas>?[] clothes = [.. cast.Select(p => p.Animal.Outfit)];
    Camp[] camps = [];
    readonly Dictionary<Actor, Arm> arms = [];

    /// <summary>However it ends, everybody has its own clothes and an empty paw.</summary>
    public override void ClearStage()
    {
        base.ClearStage();
        Undress();
    }

    void Undress()
    {
        for (int i = 0; i < Cast.Length; i++)
        {
            var x = Cast[i].Animal;
            x.Dress(clothes[i]);
            x.Hold(null);
            x.Angle = 0;
            x.Sleeping = false;
            x.Art.Opacity = 1;
        }
    }

    protected override IEnumerator Play()
    {
        // A lone animal that travels comes home first.
        foreach (var p in Cast) if (p.Animal.At != p.Home) yield return Ride(p.Animal, p.Home, 140);
        var (left, right) = world.Armies();
        camps = [.. Pitch(Side.Left, left), .. Pitch(Side.Right, right)];
        Equip(camps.Where(c => c.Side == Side.Left).Reverse());
        Equip(camps.Where(c => c.Side == Side.Right));
        yield return moment switch
        {
            Moment.Council => Council(),
            Moment.Training => Training(),
            Moment.Spying => Spying(),
            Moment.Supplies => Supplies(),
            _ => Oath(),
        };
        foreach (var x in camps.SelectMany(c => c.All)) x.Floor = 0;
        foreach (var hay in camps.SelectMany(c => c.All).Where(x => x is not Animal)) Also(Sink(hay));
        Undress();
        yield return Back(Cast);
        yield return Wait(0.3);
    }

    /// <summary>
    /// Everybody of an army gets a weapon, by the rules of the war. The oath comes after the training, so its sniper is there.
    /// With both kinds of weapons, those who lead keep their own: first the one on the island at the front.
    /// </summary>
    void Equip(IEnumerable<Camp> army)
    {
        Camp[] own = [.. army];
        Actor[] others = [.. own.SelectMany(c => c.Others)];
        Random.Shared.Shuffle(others);
        Animal[] all = [.. own.Select(c => c.Chief).Concat(others).OfType<Animal>()];
        var weapons = kit.Deal(all.Length, sniper: moment == Moment.Oath && edge.Aim == own[0].Side, Random.Shared).OrderBy(w => w != Weapon.Own);
        foreach (var (x, weapon) in all.Zip(weapons)) arms[x] = Armory.Of(weapon, x.Species, kit.Finish);
    }

    void TakeArms()
    {
        foreach (var (who, arm) in arms) ((Animal)who).Hold(arm.Weapon);
    }

    IEnumerable<Camp> Pitch(Side side, World.Force force)
    {
        bool half = Cast.All(p => p.Home == Cast[0].Home);
        foreach (var spot in force.Islands)
        {
            Actor[] all = force.Pets.Length == 0 ? [Dummy(60, spot), Dummy(26, spot)] : [.. force.Pets.Where(p => p.Home == spot).Select(p => p.Animal)];
            if (side == Side.Right && force.Pets.Length > 0) Array.Reverse(all); // the leader is the outermost
            yield return new Camp { Side = side, Spot = spot, All = all, Half = half };
        }
    }

    Actor Dummy(double x, Spot at)
    {
        var hay = Enter(new HayMan(), x, -50, at);
        Also(Rise(hay));
        return hay;
    }

    // ---- Shared ----

    IEnumerator Together(IEnumerable<IEnumerator> all)
    {
        int busy = 0;
        foreach (var one in all.ToList()) { busy++; Also(Marked(one)); }
        while (busy > 0) yield return null;

        IEnumerator Marked(IEnumerator one) { yield return one; busy--; }
    }

    IEnumerator Each(Func<Camp, IEnumerator> play) => Together(camps.Select(play));

    /// <summary>An animal walks, a dummy hops.</summary>
    IEnumerator Move(Actor who, double x, double speed = 60)
    {
        if (who is Animal) { yield return Walk(who, x, speed); yield break; }
        while (who.InAir || who.Y < 0) yield return null;
        x = Math.Clamp(x, -who.At.Reach, who.At.Reach);
        while (Math.Abs(x - who.X) > 1) yield return Jump(who, 60, who.X + Math.Clamp(x - who.X, -26, 26));
    }

    /// <summary>The leader at its place and the others in a row from there. All look at the enemy.</summary>
    IEnumerator Line(Camp camp, double length, double first, double step)
    {
        yield return Together(camp.All.Select((x, i) => Move(x, camp.Place(i == 0 ? 0 : first + step * (i - 1), length))));
        foreach (var x in camp.All) x.Face = camp.Front;
    }

    /// <summary>To another island in a few seconds, however far it is, on a clod of grass.</summary>
    IEnumerator Ride(Animal who, Spot to, double speed)
    {
        double there = Math.Sign(to.Offset - who.At.Offset);
        yield return Walk(who, there * who.At.Reach, speed);
        while (who.InAir) yield return null;
        double start = world.Row(who), end = world.Row(to, -there * to.Reach), seconds = Math.Clamp(Math.Abs(end - start) / 800, 1.4, 2.8);
        var clod = Enter(new Actor(58, 11, 5, Draw.Step) { Free = true, Floating = true }, who.X, -11, who.At);
        who.Free = who.Floating = true;
        who.Face = there;
        for (double t = 0; t < seconds; t += dt)
        {
            double part = t / seconds, row = start + (end - start) * part * part * (3 - 2 * part);
            world.MoveTo(who, row);
            world.MoveTo(clod, row);
            who.Y = Math.Sin(t * 6) * 2 * Math.Sin(Math.PI * part);
            clod.Y = who.Y - 11;
            yield return null;
        }
        world.MoveTo(who, end);
        Exit(clod);
        Land(who);
    }

    static double LengthOf(Camp camp, double first, double step) => first + step * Math.Max(0, camp.Others.Length - 1);

    void Helmets()
    {
        foreach (var x in camps.SelectMany(c => c.All).OfType<Animal>()) x.Dress(Draw.Helmet);
    }

    /// <summary>A dummy falls on its side, away from its feet.</summary>
    IEnumerator Topple(Actor who, double way)
    {
        for (double t = 0; t < 0.35; t += dt) { who.Angle = way * 82 * t / 0.35; yield return null; }
        who.Angle = way * 82;
        for (int i = 0; i < 6; i++) Dot(who.X + R(-18, 18), 3, R(-30, 30), R(10, 40), 3, "#EDB93A", 0.6, 100, at: who.At);
    }

    // ---- Council ----

    IEnumerator Council()
    {
        const double table = 36, first = 76, step = 38;
        Helmets();
        yield return Each(c => Line(c, LengthOf(c, first, step), first, step));
        foreach (var x in camps.SelectMany(c => c.Others)) x.Face = -x.Face;
        var charts = new List<Actor>();
        var tables = new List<Actor>();
        foreach (var c in camps)
        {
            double x = c.Place(table, LengthOf(c, first, step));
            tables.Add(Enter(new Actor(50, 27, 14, Draw.MapTable), x, -27, c.Spot));
            charts.Add(Enter(new Actor(58, 38, 30, Paper) { Free = true, Floating = true, Size = 0.05 }, x + 5 * c.Front, 34, c.Spot));
        }
        yield return Together(tables.Select(t => Rise(t)));
        yield return Together(camps.Select(c => Talk(c.Chief, c.Side == Side.Left ? "اسمعوا الخطة!" : "محدش يقاطعني", 1.5)));
        // One after the other, so that both can be read.
        foreach (var side in new[] { Side.Left, Side.Right })
        {
            var plan = side == Side.Left ? edge.Left : edge.Right;
            var ours = charts.Where((_, i) => camps[i].Side == side).ToList();
            foreach (var c in camps.Where(c => c.Side == side)) Also(Shake(c.Chief, 0.5, 8, 20));
            yield return Together(ours.Select(x => Grow(x, 0.05, 1, 0.3)));
            yield return Wait(0.3);
            var lines = new List<Canvas>();
            foreach (var x in ours) lines.Add(x.Art.Put(PlanOf(plan), 0, 0));
            for (double t = 0; t < 0.7; t += dt) { foreach (var l in lines) l.Opacity = t / 0.7; yield return null; }
            foreach (var l in lines) l.Opacity = 1;
            yield return Wait(0.9);
        }
        // One nods, one argues, one sleeps. A leader without soldiers listens itself, and when only two listen, one plays two parts.
        var listeners = camps.SelectMany(c => c.Others.Length > 0 ? c.Others : [c.Chief]).ToArray();
        yield return Together(Cast.Length == 1 ? [Turn(Argue(listeners[0]), Nod(listeners[0])), Doze(listeners[1])]
            : listeners.Length == 2 ? [Nod(listeners[0]), Turn(Argue(listeners[1]), Doze(listeners[1]))]
            : listeners.Select((x, i) => (i % 3) switch { 0 => Nod(x), 1 => Argue(x), _ => Doze(x) }));
        foreach (var c in camps) Also(Talk(c.Chief, "اتفقنا؟", 1.2));
        yield return Wait(1.2);
        foreach (var x in listeners) Say(x, "تمام!", Green);
        yield return Together(camps.SelectMany(c => c.All).Select(x => Jump(x, 95)));
        yield return Wait(0.8);
        foreach (var x in charts) Exit(x);
        yield return Together(tables.Select(Sink));

        IEnumerator Turn(IEnumerator one, IEnumerator two)
        {
            yield return one;
            yield return two;
        }

        IEnumerator Nod(Actor x)
        {
            Also(Talk(x, "تمام يا فندم", 1.6));
            for (double t = 0; t < 3; t += dt) { x.Angle = Math.Abs(Math.Sin(t * 5)) * 9 * x.Face; yield return null; }
            x.Angle = 0;
        }

        IEnumerator Argue(Actor x)
        {
            foreach (var word in new[] { "لأ!", "من هنا!", "طب والغدا؟" })
            {
                Also(Talk(x, word, 0.9));
                yield return Jump(x, 80);
                yield return Shake(x, 0.5, 10, 28);
                yield return Wait(0.2);
            }
        }

        IEnumerator Doze(Actor x)
        {
            if (x is Animal animal) animal.Sleeping = true; else yield return Topple(x, x.Face);
            for (int i = 0; i < 4; i++) { Say(x, "z", Blue); yield return Wait(0.8); }
            if (x is Animal awake) awake.Sleeping = false;
            x.Angle = 0;
            Say(x, "موافق!", Amber);
            yield return Jump(x, 110);
        }
    }

    /// <summary>58 by 38, for the plan of a battle.</summary>
    internal static void Paper(Canvas c)
    {
        c.Box(1, 2, 56, 35, "#FFF4DC", 2).Stroke = Draw.Paint("#A8906A");
        c.Line("M 1,2 L 57,2 M 1,37 L 57,37", "#D9BE8A", 3);
    }

    /// <summary>The arrows of a plan, with its name. Without a plan, a place marked with a cross.</summary>
    internal static Canvas PlanOf(Tactic? plan)
    {
        var c = new Canvas();
        const string red = "#E24B4A";
        // The enemy's flag.
        if (plan is not null)
        {
            c.Line("M 29,20 L 29,7", "#854F0B", 1.4);
            c.Shape("M 29,6.5 L 37,9.5 L 29,12.5 Z", "#4E8FE0");
        }
        switch (plan)
        {
            case Tactic.Ambush: c.Line("M 7,8 C 7,17 12,19 20,18 M 16,14.5 L 20.5,18 L 16,21 M 51,8 C 51,17 46,19 38,18 M 42,14.5 L 37.5,18 L 42,21", red, 2.2); break;
            case Tactic.Siege: c.Put(new System.Windows.Shapes.Ellipse { Width = 38, Height = 18, Stroke = Draw.Paint(red), StrokeThickness = 2.2, StrokeDashArray = [2.4, 1.2] }, 10, 4.5); break;
            case Tactic.Raid: c.Shape("M 5,11 L 17,11 L 17,6.5 L 27,14 L 17,21.5 L 17,17 L 5,17 Z", red); break;
            default: c.Line("M 8,9 C 16,5 18,20 29,14 M 40,9 L 49,19 M 49,9 L 40,19", red, 2.2); break;
        }
        c.Put(new TextBlock
        {
            Text = plan is { } known ? War.PlanNames[known] : "سرّي جدًا", Width = 58, FontSize = 9.5,
            FontWeight = FontWeights.Bold, Foreground = Draw.Paint("#5E3410"), TextAlignment = TextAlignment.Center, FlowDirection = FlowDirection.RightToLeft,
        }, 0, 22);
        return c;
    }

    // ---- Training ----

    IEnumerator Training()
    {
        const double first = 36, step = 34;
        double Length(Camp c) => c.Fit(LengthOf(c, first, step) + 80);
        Helmets();
        TakeArms();
        var targets = camps.ToDictionary(c => c, c => Enter(new Actor(30, 42, 8, Draw.Target), c.Place(Length(c), Length(c)), -42, c.Spot));
        var stuck = new List<Actor>();
        foreach (var t in targets.Values) Also(Rise(t));
        yield return Each(c => Line(c, Length(c), first, step));
        foreach (var side in new[] { Side.Left, Side.Right })
        {
            bool busy = true;
            foreach (var c in camps.Where(c => c.Side != side)) Also(March(c, () => busy));
            yield return Together(camps.Where(c => c.Side == side).Select(Shoot));
            busy = false;
            yield return Wait(0.8);
        }
        foreach (var c in camps)
        {
            bool best = c.Side == edge.Aim;
            Also(Talk(c.Chief, best ? "★★★ كله في النص!" : "☆☆☆ ولا واحدة!", 3.2));
            foreach (var x in c.All) Also(best ? Jump(x, 120, flip: x is Animal) : Shake(x, 0.8, 7, 14));
        }
        yield return Wait(3.4);
        foreach (var shot in stuck) Exit(shot);
        yield return Together(targets.Values.Select(Sink));

        IEnumerator Shoot(Camp c)
        {
            var target = targets[c];
            for (int i = 0; i < 3; i++)
            {
                var from = c.All[i % c.All.Length];
                from.Face = c.Front;
                var (draw, wide, tall, splash) = arms.TryGetValue(from, out var arm) ? (arm.Shot, arm.ShotWide, arm.ShotTall, arm.Splash) : (Draw.Hay, 14, 12, Amber);
                yield return Shake(from, 0.35, 9, 26);
                var shot = Enter(new Actor(wide, tall, 16, draw) { Free = true, Floating = true, Size = 0.8 }, from.X + c.Front * 18, 20, c.Spot);
                // The better army hits the middle. The other hits the edge, and once nothing at all.
                bool best = c.Side == edge.Aim, lost = !best && i == 1;
                double off = best ? (i - 1) * 2.5 : i == 0 ? 13 : -12, high = best ? i % 2 * 3 : i == 0 ? 5 : -7;
                yield return Fly(shot, world.Row(c.Spot, target.X + (lost ? 0 : off)), lost ? 62 : 27 - tall / 2 + high, 0.55, lost ? 0 : 26);
                shot.Angle = 0;
                if (lost)
                {
                    // Over the target, up, and down on its own head.
                    Say(from, "؟", Blue);
                    yield return Fly(shot, world.Row(from), from.Tall, 0.7, 40, 540);
                    Exit(shot);
                    Burst(shot, 8, 70, splash);
                    Say(from, "آخ", Red);
                    yield return Shake(from, 0.4, 12, 32);
                    continue;
                }
                stuck.Add(shot);
                Also(Shake(target, 0.35, 6, 40));
                Burst(shot, 6, 60, splash);
                Say(from, best ? Pick("في النص!", "بوم!") : "قرّبت", best ? Green : Amber);
                if (best) Also(Jump(from, 80));
                yield return Wait(0.45);
            }
        }

        // In step, but for one who goes the other way.
        IEnumerator March(Camp c, Func<bool> go)
        {
            var from = c.All.Select(x => x.X).ToArray();
            var lost = c.All[^1];
            double beat = 0;
            int steps = 0;
            for (double t = 0; go(); t += dt)
            {
                double way = Math.Sin(t * 2.4);
                bool tick = (beat -= dt) < 0;
                if (tick) { beat = 0.42; if (steps++ % 3 == 0) Say(c.Chief, steps % 2 == 1 ? "شمال" : "يمين", Amber); }
                for (int i = 0; i < c.All.Length; i++)
                {
                    var x = c.All[i];
                    double mine = x == lost ? -way : way;
                    x.X = from[i] + mine * 9;
                    x.Face = Math.Sign(Math.Cos(t * 2.4)) * (x == lost ? -1 : 1);
                    x.Moving = true;
                    if (x != lost && tick && !x.InAir) x.Vy = Spring(x, 45);
                }
                if (lost != c.Chief && tick && Chance(25)) Say(lost, "؟", Blue);
                yield return null;
            }
            while (c.All.Any(x => x.InAir)) yield return null;
            for (int i = 0; i < from.Length; i++) (c.All[i].X, c.All[i].Face) = (from[i], c.Front);
        }
    }

    // ---- Spying ----

    IEnumerator Spying()
    {
        const double first = 38, step = 34, desk = 34;
        // A lone animal is always the spy itself, whoever strikes first in the end.
        var side = Cast.Length == 1 ? Side.Left : edge.Spy ?? Side.Left;
        bool caught = edge.First != side;
        Camp[] ours = [.. camps.Where(c => c.Side == side)], theirs = [.. camps.Where(c => c.Side != side)];
        // Where the two armies meet.
        Camp home = side == Side.Left ? ours[^1] : ours[0], goal = side == Side.Left ? theirs[0] : theirs[^1];
        var spy = ours.OrderBy(c => c != home).SelectMany(c => c.All).OfType<Animal>().FirstOrDefault(x => x.Species == Species.Fox)
            ?? (Animal)Pick(home.Others.Length > 0 ? home.Others : home.All);
        home = ours.First(c => c.All.Contains(spy));
        double Length(Camp c) => LengthOf(c, first, step) + desk;

        yield return Each(c => Line(c, Length(c), first, step));
        // They look the other way.
        foreach (var x in goal.All) x.Face = -goal.Front;
        double at = goal.Place(Length(goal), Length(goal)), back = spy.X, way = home.Front;
        var guard = goal.All[^1];
        if (ruse == Ruse.Drone) { yield return ByDrone(); yield break; }

        var table = Enter(new Actor(50, 27, 9, Draw.MapTable), at, -27, goal.Spot);
        Also(Rise(table));
        Also(Talk(home.Chief, home.Chief == spy ? "هجيب خطتهم!" : "هات لنا خطتهم!"));
        yield return Wait(1);
        yield return ruse == Ruse.Box ? UnderBox() : InDisguise();
        if (guard is not Animal) guard.Angle = 0;
        spy.Face = home.Chief == spy ? home.Front : Math.Sign(home.Chief.X - spy.X);
        if (!caught)
        {
            // Everybody sees what it brought.
            var chart = Enter(new Actor(58, 38, 30, Paper) { Free = true, Floating = true }, spy.X, 0, home.Spot);
            chart.Y = Math.Min(spy.Tall + 4, home.Spot.Headroom - 40);
            chart.Art.Put(PlanOf(goal.Side == Side.Left ? edge.Left : edge.Right), 0, 0);
            yield return Grow(chart, 0.05, 1, 0.3);
            yield return Together(home.All.Select(x => Jump(x, 90)));
            yield return Wait(1.6);
            Exit(chart);
            yield return Talk(home.Chief, "إحنا اللي هنضرب الأول!", 2);
        }
        else
        {
            if (table.At == home.Spot || home.Chief != spy) Say(home.Chief, "يا فضيحتنا", Red);
            Also(Shake(spy, 1.6, 10, 26));
            yield return Wait(0.6);
            yield return Talk(goal.Chief, "إحنا اللي هنضرب الأول!", 2);
            Also(Sink(table));
        }

        IEnumerator InDisguise()
        {
            Poof(spy);
            spy.Dress(Draw.Disguise);
            yield return Jump(spy, 100);
            yield return Wait(0.6);
            yield return Sneak(goal.Spot, at - way * 30);
            spy.Face = way;
            // Somebody nearly notices.
            guard.Face = goal.Front;
            Say(guard, "!", Amber);
            yield return Wait(0.3);
            yield return Talk(guard, guard is Animal ? "مين حضرتك؟" : "...؟", 1.3);
            yield return Talk(spy, "أنا عم حسن بتاع الجرايد", 1.6);
            if (!caught)
            {
                guard.Face = -goal.Front;
                Say(guard, "أهلًا", Green);
                yield return Wait(0.7);
                yield return Shake(spy, 0.4, 6, 24);
                spy.Hold(Scroll);
                Say(spy, "هههه", Amber);
                Also(Sink(table));
            }
            else
            {
                foreach (var x in goal.All) x.Face = goal.Front;
                Also(Talk(goal.Chief, "جاسوس!", 1.6));
                yield return Alarm();
                spy.Dress(null);
                yield return Bind();
            }
            yield return Sneak(home.Spot, back);
        }

        // A box that walks. Whenever the guard turns round it is only a box.
        IEnumerator UnderBox()
        {
            var box = Enter(new Carton(), spy.X, 0, home.Spot);
            for (double high = Math.Min(80, home.Spot.Headroom - box.H - 2), t = 0; t < 0.35; t += dt) { box.Y = high * (1 - t / 0.35); yield return null; }
            bool under = true;
            spy.Art.Opacity = 0;
            for (int i = 0; i < 6; i++) Dot(spy.X + R(-26, 18), 3, R(-50, 50), R(4, 20), R(5, 9), Pick("#D3D1C7", "#F1EFE8"), R(0.3, 0.6), at: spy.At);
            Also(Cover());
            yield return Talk(box, "محدش هيشوفني", 1.1);
            if (spy.At != goal.Spot) yield return Ride(spy, goal.Spot, 90);
            double from = spy.X, end = at - way * 34;
            for (int leg = 1; leg <= 3; leg++)
            {
                yield return Sneak(goal.Spot, from + (end - from) * leg / 3, 1.1);
                if (leg == 3) break;
                box.Still = true;
                guard.Face = Math.Sign(box.X - guard.X) is var side && side != 0 ? side : goal.Front;
                Say(guard, "؟", Amber);
                yield return Wait(0.45);
                if (leg == 1) yield return Talk(guard, guard is Animal ? "صندوق؟" : "...؟", 0.8);
                // A shrug.
                Say(guard, guard is Animal ? Pick("عادي", "يلا مش مهم") : "...", Blue);
                yield return Shake(guard, 0.35, 7, 18);
                guard.Face = -goal.Front;
                yield return Wait(0.2);
                box.Still = false;
            }
            if (!caught)
            {
                yield return Shake(box, 0.5, 5, 30);
                Say(box, "هههه", Amber);
                Also(Sink(table));
                yield return Sneak(home.Spot, back, 2.4);
                Off();
                spy.Hold(Scroll);
                Also(Sink(box));
                yield return Jump(spy, 100);
                yield break;
            }
            foreach (var x in goal.All) x.Face = goal.Front;
            Also(Talk(goal.Chief, "الصندوق بيتحرك!", 1.6));
            yield return Alarm();
            Off();
            Also(Away());
            yield return Bind();
            yield return Sneak(home.Spot, back);

            IEnumerator Cover()
            {
                while (under)
                {
                    (box.At, box.X, box.Y, box.Free, box.Moving) = (spy.At, spy.X, spy.Y, spy.Free, spy.Moving);
                    yield return null;
                }
            }

            void Off()
            {
                (under, box.Free, box.Empty, spy.Art.Opacity) = (false, false, true, 1);
                Poof(spy);
            }

            // Over everybody, and gone.
            IEnumerator Away()
            {
                yield return Fly(box, world.Row(box) - way * 70, Math.Min(40, box.At.Headroom - box.H), 0.5, 40, -way * 300);
                for (double t = 0; t < 0.3; t += dt) { box.X -= way * 90 * dt; box.Angle -= way * 500 * dt; box.Art.Opacity = 1 - t / 0.3; yield return null; }
                Exit(box);
            }
        }

        // The spy stays at home and steers.
        IEnumerator ByDrone()
        {
            foreach (var x in goal.All.OfType<Animal>()) x.Dress(Draw.Helmet);
            // A dummy has a bucket for a helmet, and today one more on top. If it keeps it, they sink together.
            var cap = guard is Animal ? null : Enter(new Actor(34, 17, 10, Draw.LooseHelmet) { Floating = true, Size = 0.9 }, guard.X, 0, goal.Spot);
            var drone = Enter(new Drone(kit.Finish), spy.X + way * 40, 0, home.Spot);
            double high = 0, row = world.Row(drone), lean = 0;
            bool flying = true;
            Also(Hum());
            if (cap is not null) { cap.Art.IsHitTestVisible = false; Also(Sit()); }
            spy.Face = way;
            spy.Hold(Draw.Remote);
            Poof(drone);
            Also(Talk(home.Chief, home.Chief == spy ? "هجيب خوذتهم!" : "هات لنا خوذتهم!", 1.5));
            yield return Wait(0.9);
            yield return To(row, 48, 0.7);
            Say(drone, "بزززز", Blue);
            yield return To(world.Row(guard) - way * 6, guard.Tall + 22, Trip(2));

            // Somebody nearly notices.
            Say(drone, "بزززز", Blue);
            yield return Wait(0.35);
            guard.Face = goal.Front;
            Also(To(row - way * 40, guard.Tall + 46, 0.35)); // out of sight, it thinks
            yield return Talk(guard, guard is Animal ? "إيه الزن ده؟" : "...؟", 1.3);
            yield return Talk(guard, guard is Animal ? "ناموسة..." : "...", 0.9);
            guard.Face = -goal.Front;
            yield return Wait(0.3);
            if (!caught)
            {
                yield return To(world.Row(guard), guard.Tall - 10, 0.7);
                yield return Wait(0.25);
                drone.Load = Draw.LooseHelmet;
                if (guard is Animal bare) bare.Dress(null);
                if (cap is not null) { Exit(cap); cap = null; }
                yield return To(row, guard.Tall + 34, 0.45);
                Say(guard, guard is Animal ? "الجو برد؟" : "...؟", Blue);
                Also(Shake(guard, 0.5, 7, 20));
                yield return Wait(0.5);
                yield return To(world.Row(home.Chief), home.Chief.Tall + 24, Trip(2));
                // It fits.
                yield return To(row, home.Chief.Tall - 10, 0.5);
                drone.Load = null;
                (home.Chief as Animal)?.Dress(Draw.Helmet);
                Say(spy, "هههه", Amber);
                Also(To(world.Row(home.Spot, back) + way * 40, 52, 0.6));
                yield return Together(home.All.Select(x => Jump(x, 90)));
                yield return Talk(home.Chief, "إحنا اللي هنضرب الأول!", 2);
            }
            else
            {
                foreach (var x in goal.All) x.Face = goal.Front;
                Also(Talk(goal.Chief, "درون!", 1.3));
                yield return To(row, guard.Tall + 30, 0.3);
                var yarn = Enter(new Actor(15, 15, 33, Draw.Yarn) { Free = true, Floating = true }, guard.X, guard.Tall * 0.6, guard.At);
                yarn.Art.IsHitTestVisible = false;
                Also(Shake(guard, 0.3, 18, 28));
                yield return Fly(yarn, row, drone.Y + 18, 0.4, 16, 540);
                Exit(yarn);
                drone.Tie();
                Burst(drone, 10, 90, Pink);
                Say(drone, "!!", Red);
                lean = 1;
                foreach (var x in goal.All) Say(x, "هاهاها", Green);
                yield return To(row, guard.Tall + 12, 0.6);
                yield return To(world.Row(home.Spot, back) + way * 40, 44, Trip(2.4));
                yield return To(row, 0, 0.35);
                (flying, drone.Angle) = (false, way * 14);
                Poof(drone);
                Say(home.Chief, "يا فضيحتنا", Red);
                Also(Shake(spy, 1.2, 10, 26));
                yield return Wait(0.5);
                yield return Talk(goal.Chief, "إحنا اللي هنضرب الأول!", 2);
            }
            flying = false;
            if (!caught) yield return To(row, 0, 0.4);
            drone.Free = false; // so it sinks behind the island
            Also(Sink(drone));

            // So long that it can be followed with the eyes, however far it is.
            double Trip(double least) => Math.Clamp(Math.Abs(home.Spot.Offset + home.Spot.Middle - goal.Spot.Offset - goal.Spot.Middle) / 800, least, 3.2);

            // Never through the top of the screen.
            IEnumerator Hum()
            {
                for (double t = 0; flying; t += dt)
                {
                    world.MoveTo(drone, row + (lean > 0 ? Math.Sin(t * 13) * 5 : 0));
                    drone.Size = Math.Clamp((drone.At.Headroom - 24) / 90, 0.75, 1);
                    drone.Y = Math.Min(high + (high > 8 ? Math.Sin(t * 8) * 2 : 0), drone.At.Headroom - drone.H * drone.Size - 1);
                    drone.Angle = lean > 0 ? Math.Sin(t * 15) * 20 : lean * 60 + Math.Sin(t * 5) * 3;
                    yield return null;
                }
            }

            IEnumerator To(double there, double y, double seconds)
            {
                double x0 = row, y0 = high;
                for (double t = 0; t < seconds; t += dt)
                {
                    double part = t / seconds, soft = part * part * (3 - 2 * part);
                    (row, high) = (x0 + (there - x0) * soft, y0 + (y - y0) * soft);
                    if (!flying) drone.Y = high;
                    yield return null;
                }
                (row, high) = (there, y);
                if (!flying) drone.Y = high;
            }

            IEnumerator Sit()
            {
                while (cap is { } on) { (on.X, on.Y, on.Angle, on.Face) = (guard.X, guard.Y + guard.Tall - 8, guard.Angle, guard.Face); yield return null; }
            }
        }

        // ---- What the disguise and the box share ----

        IEnumerator Alarm()
        {
            if (guard is not Animal) yield return Topple(guard, goal.Front);
            else yield return Together(goal.All.Select(x => Jump(x, 110)));
        }

        IEnumerator Bind()
        {
            spy.Hold(Draw.Tangle);
            Burst(spy, 10, 90, Pink);
            Say(spy, "!", Red);
            yield return Shake(spy, 0.8, 13, 32);
            foreach (var x in goal.All) Say(x, "هاهاها", Green);
        }

        // Along the platform on tiptoe.
        IEnumerator Sneak(Spot to, double x, double seconds = 3)
        {
            if (spy.At != to) yield return Ride(spy, to, 70);
            double pace = Math.Max(40, Math.Abs(x - spy.X) / seconds);
            for (int walk = ++spy.Walks; walk == spy.Walks && !Go(spy, x, pace * (0.6 + 1.2 * Math.Abs(Math.Sin(clock * 5))));) yield return null;
        }
    }

    /// <summary>A rolled map, in the paw.</summary>
    static void Scroll(Canvas c)
    {
        c.Shape("M 32.6,19.6 L 45.4,1.6 L 51.4,5.8 L 38.6,23.8 Z", "#FFF4DC", "#A8906A");
        c.Line("M 38.4,11 L 45,15.8", "#E24B4A", 2.6);
    }

    // ---- Supplies ----

    IEnumerator Supplies()
    {
        const double pile = 10, wait = 46, step = 30, source = 82;
        double Length(Camp c) => Math.Max(source, LengthOf(c, wait + step, step));
        Helmets();
        yield return Together(camps.SelectMany(c => c.All.Select((x, i) => Move(x, c.Place(wait + step * i, Length(c))))));
        var stacks = camps.ToDictionary(c => c, _ => new List<Actor>());
        foreach (var c in camps) Also(Talk(c.Chief, "شيلوا معايا!", 1.4));
        yield return Each(Stack);
        yield return Wait(0.3);
        foreach (var c in camps)
        {
            bool rich = c.Side == edge.Stock;
            c.Chief.Face = -c.Front;
            Also(Talk(c.Chief, rich ? "ده جبل!" : "هو ده كله؟", 2.6));
            foreach (var x in c.All) Also(rich ? Jump(x, 110) : Shake(x, 0.8, 7, 14));
        }
        yield return Wait(2.8);
        // A few stay beside the outermost islands until the war. See World.Pile.
        foreach (var (camp, end) in new[] { (camps.First(), -1), (camps.Last(), 1) }) Also(Grow(Enter(new Heap(end, camps[0].Spot == camps[^1].Spot), at: camp.Spot), 0.05, Heap.Small, 0.4));
        yield return Together(stacks.Values.SelectMany(s => s).ToList().Select(Sink));

        IEnumerator Stack(Camp c)
        {
            bool rich = c.Side == edge.Stock;
            int loads = Math.Max(4, c.All.Length);
            for (int i = 0; i < loads; i++)
            {
                var who = c.All[i % c.All.Length];
                double place = who.X;
                yield return Move(who, c.Place(source, Length(c)), 85);
                bool bags = i % 2 == 0;
                var load = Enter(bags ? new Actor(38, 21, 16, Draw.Sandbags) : new Actor(24, 20, 16, Draw.Crate), who.X, 0, c.Spot);
                (load.Free, load.Floating) = (true, true);
                bool carried = true;
                Also(Carry());
                yield return Grow(load, 0.1, 1, 0.25);
                yield return Move(who, c.Place(pile + 32, Length(c)), 55);
                carried = false;
                if (!rich && i == 1)
                {
                    // There was food in this one.
                    if (who is Animal hungry)
                    {
                        yield return Fly(load, world.Row(c.Spot, who.X - c.Front * 22), 0, 0.3, 8);
                        Say(who, "ريحته حلوة", Amber);
                        yield return Shake(load, 0.4, 8, 40);
                        Exit(load);
                        yield return Eat(hungry, Enter(hungry.Snack(), load.X, 0, c.Spot));
                    }
                    else yield return Drop(load, who);
                }
                else if (!rich && i == 2) yield return Drop(load, who);
                else
                {
                    var stack = stacks[c];
                    double y = stack.Sum(s => s.H - 2);
                    yield return Fly(load, world.Row(c.Spot, c.Place(pile, Length(c))), y, 0.4, 14);
                    load.Free = false; // behind the animals from now on
                    Panel.SetZIndex(load.Art, 6);
                    stack.Add(load);
                    Also(Shake(load, 0.25, 4, 40));
                    for (int k = 0; k < 4; k++) Dot(load.X + R(-14, 14), y + 2, R(-30, 30), R(5, 20), 4, "#D3D1C7", 0.4, at: c.Spot);
                }
                if (c.All.Length > 1) Also(Move(who, place));

                IEnumerator Carry()
                {
                    while (carried) { (load.X, load.Y) = (who.X, who.Y + who.Tall - 6); yield return null; }
                }
            }
        }

        // It slips and is gone.
        IEnumerator Drop(Actor load, Actor who)
        {
            yield return Fly(load, world.Row(load) + who.Face * 14, 0, 0.35, 10, who.Face * 200);
            Exit(load);
            Burst(load, 10, 80, "#E6C894", "#D9A05A");
            Say(who, "أوبس", Red);
            yield return Shake(who, 0.5, 10, 30);
        }
    }

    // ---- The oath ----

    static readonly string[][] Speeches =
    [
        ["يا أبطال!", "النهارده يومنا!", "والغدا على الخسران!"],
        ["يا رجالة!", "إحنا مش خايفين!", "...أوي يعني!"],
        ["يا وحوش!", "هنكسب هنكسب!", "ونروّح قبل المغرب!"],
    ];

    IEnumerator Oath()
    {
        const double first = 46, step = 34;
        Helmets();
        TakeArms();
        yield return Each(c => Line(c, LengthOf(c, first, step), first, step));
        var crates = new List<Actor>();
        foreach (var c in camps)
        {
            foreach (var x in c.Others) x.Face = -c.Front;
            // In front of the feet while it rises, then under them.
            var crate = Enter(new Actor(24, 20, 9, Draw.Crate) { Size = 1.3 }, c.Chief.X, 0, c.Spot);
            crates.Add(crate);
            Also(Grow(crate, 0.1, 1.3, 0.3));
            c.Chief.Floor = 25;
            Also(Jump(c.Chief, 150));
        }
        yield return Wait(1);
        string[][] words = [.. Speeches.OrderBy(_ => Random.Shared.Next())];
        if (Cast.Length == 1) words = [["يا جيش القش!", "استسلموا بالذوق!", "حد سامعني؟"], ["...", "......", "قش!"]];
        for (int line = 0; line < 3; line++)
            foreach (var side in new[] { Side.Left, Side.Right })
            {
                foreach (var c in camps.Where(c => c.Side == side))
                {
                    Also(Talk(c.Chief, words[(int)side][line], 1.8));
                    Also(Shake(c.Chief, 0.5, 6, 20));
                    foreach (var x in c.Others) Also(After(R(0.7, 1), Jump(x, R(60, 90))));
                }
                yield return Wait(1.9);
            }
        // Weapons up.
        foreach (var x in camps.SelectMany(c => c.All)) x.Face = x.At == camps[0].Spot && camps[0].Half ? -Math.Sign(x.X) : camps.First(c => c.All.Contains(x)).Front;
        for (int i = 0; i < 3; i++)
        {
            foreach (var c in camps) Say(c.Chief, "هيييه!", Pick(Amber, Pink, Green));
            yield return Together(camps.SelectMany(c => c.All).Select(Raise));
        }
        yield return Wait(0.6);
        foreach (var c in camps) c.Chief.Floor = 0;
        yield return Together(crates.Select(Sink));

        IEnumerator Raise(Actor x)
        {
            x.Vy = Spring(x, 85);
            for (double t = 0; t < 0.6; t += dt) { x.Angle = -x.Face * 20 * Math.Sin(Math.PI * t / 0.6); yield return null; }
            x.Angle = 0;
            while (x.InAir) yield return null;
        }
    }
}
