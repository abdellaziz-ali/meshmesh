using System.Collections;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>A scene that several animals share. While it runs, it alone moves them.</summary>
public abstract partial class Act(World world, Pet[] cast) : Director(world)
{
    public Pet[] Cast => cast;
    /// <summary>It involves more than one screen.</summary>
    public virtual bool Trip => false;
    protected override Spot Here => cast[0].Animal.At;

    public bool Has(Pet p) => cast.Contains(p);
    public void Start() => Run(Play());
    protected abstract IEnumerator Play();

    protected double Way(Actor from, Actor to) => Math.Sign(world.Row(to) - world.Row(from));

    protected IEnumerator Both(IEnumerator one, IEnumerator two)
    {
        bool busy = true;
        IEnumerator Marked() { yield return two; busy = false; }
        Also(Marked());
        yield return one;
        while (busy) yield return null;
    }

    protected IEnumerator After(double seconds, IEnumerator then)
    {
        yield return Wait(seconds);
        yield return then;
    }

    /// <summary>What must be read is a sign: small letters may be dropped when many things fly.</summary>
    protected IEnumerator Talk(Actor who, string text, double seconds = 1.7)
    {
        var sign = Enter(new Sign(text), at: who.At);
        double lift = 0;
        for (double t = 0; t < seconds; t += dt)
        {
            (sign.At, sign.X) = (who.At, who.X);
            double top = who.At.Headroom - 1, y = Math.Min(who.Y + who.Tall + 10, top - sign.H);
            sign.Y = Math.Min(y + lift, top - sign.H);
            // Over the score, and it stays up there. Without room for both the score goes away.
            if (World.Above(sign.Place, [.. world.Signs(who.At).Where(s => s != sign && s.Fixed).Select(s => s.Place)], top) is { } free && free > sign.Y) (sign.Y, lift) = (free, free - y);
            yield return null;
        }
        Exit(sign);
    }

    // ---- Several on one platform ----

    /// <summary>Stand in a row, evenly, in the order they are in now.</summary>
    protected IEnumerator Spread(Animal[] all, double middle, double reach)
    {
        var row = all.OrderBy(x => x.X).ToArray();
        double step = row.Length > 1 ? Math.Min(56, 2 * reach / (row.Length - 1)) : 0;
        double Goal(int i) => middle + (i - (row.Length - 1) / 2.0) * step;
        for (bool there = false; !there;)
        {
            there = true;
            for (int i = 0; i < row.Length; i++) there &= Go(row[i], Goal(i), 55);
            yield return null;
        }
        while (row.Any(x => x.InAir)) yield return null;
    }

    /// <summary>To small ledges beside the platform, to watch.</summary>
    protected IEnumerator Aside(IEnumerable<Pet> who)
    {
        const double low = -22;
        foreach (var mates in who.GroupBy(p => p.Animal.At))
        {
            var spot = mates.Key;
            var free = new List<double>();
            for (int j = 0; j < 4; j++)
                foreach (int side in new[] { 1, -1 })
                    if (spot.Middle + side * (spot.Width / 2 + 36 + 58 * j) is var x && x > 30 && x < spot.Area.Width - 30) free.Add(x - spot.Middle);
            foreach (var p in mates.OrderByDescending(p => Math.Abs(p.Animal.X)))
            {
                if (free.Count == 0) break;
                // The nearest ledge on its own side, if there is one.
                double x = free.OrderBy(f => (Math.Sign(f) == Math.Sign(p.Animal.X) ? 0 : 1000) + Math.Abs(f)).First();
                free.Remove(x);
                var ledge = Enter(new Actor(50, 11, 5, Draw.Step) { Free = true, Floating = true }, x, low - 11, spot);
                Also(Grow(ledge, 0.1, 1, 0.2));
                Also(Sit(p.Animal, x));
            }
        }
        yield return Wait(1);

        IEnumerator Sit(Animal animal, double x)
        {
            yield return Wait(R(0, 0.3));
            while (animal.InAir) yield return null;
            yield return Fly(animal, world.Row(animal.At, x), low, 0.5, 40);
            (animal.Floor, animal.Floating, animal.Vy, animal.Angle) = (low, false, 0, 0); // it stands on the ledge
            animal.Face = -Math.Sign(x);
        }
    }

    /// <summary>Everyone to its own part of the platform.</summary>
    protected IEnumerator Back(IEnumerable<Pet> who)
    {
        int busy = 0;
        foreach (var p in who) { busy++; Also(Come(p)); }
        while (busy > 0) yield return null;

        IEnumerator Come(Pet p)
        {
            while (p.Animal.InAir) yield return null;
            if (p.Animal.Free)
            {
                yield return Fly(p.Animal, world.Row(p.Animal.At, p.Lane), 0, 0.5, 44);
                p.Animal.Floor = 0;
                Land(p.Animal);
            }
            else yield return Walk(p.Animal, p.Lane, 60);
            busy--;
        }
    }

    /// <summary>Both stand at their new place: the homes follow in a cloud of dust.</summary>
    protected IEnumerator Settle(Pet one, Pet two)
    {
        foreach (var p in new[] { one, two })
            for (int i = 0; i < 14; i++) Dot(p.Door + R(-30, 24), R(2, 44), R(-30, 30), R(0, 30), R(9, 18), Pick("#D3D1C7", "#F1EFE8", "#B4B2A9"), R(0.5, 0.9), at: p.Home);
        world.Trade(one, two);
        yield return Wait(0.7);
        foreach (var p in new[] { one, two }) { p.Animal.Hold(null); Say(p.Animal, "♥", Pink); Twinkle(p.Animal); }
        yield return Both(Jump(one.Animal, 120, flip: true), Jump(two.Animal, 120, flip: true));
        yield return Wait(0.4);
    }

    /// <summary>Those who watch are not bored.</summary>
    protected IEnumerator Cheer(Animal[] watching)
    {
        while (watching.Length > 0)
        {
            yield return Wait(R(0.7, 2.2));
            var x = Pick(watching);
            if (x.InAir) continue;
            Say(x, Pick("♪", "♥", "برافو", "!", "هيييه"), Pick(Pink, Amber, Green, Blue));
            if (Chance(60)) x.Vy = Spring(x, R(60, 100));
        }
    }

    protected IEnumerator PassBall(Animal[] all)
    {
        var row = all.OrderBy(x => x.X).ToArray();
        var ball = Enter(new Actor(12, 12, 16, Draw.Ball) { Floating = true, Free = true }, row[0].X, row[0].Tall, row[0].At);
        int at = 0, way = 1;
        for (int i = 0; i < 4 + row.Length * 2; i++)
        {
            if (at + way < 0 || at + way >= row.Length) way = -way;
            var (from, to) = (row[at], row[at + way]);
            (from.Face, to.Face) = (way, -way);
            if (!from.InAir) from.Vy = Spring(from, 70);
            double sky = ball.At.Headroom - 14;
            for (double t = 0; t < 0.7; t += dt)
            {
                double part = t / 0.7;
                ball.X = from.X + (to.X - from.X) * part;
                ball.Y = Math.Min(sky, from.Tall + (to.Tall - from.Tall) * part + Math.Sin(Math.PI * part) * 26);
                ball.Angle += way * 420 * dt;
                yield return null;
            }
            at += way;
            if (Chance(25)) Say(row[at], "♥", Pink);
        }
        Burst(ball, 8, 70, Pink);
        Exit(ball);
    }

    protected IEnumerator Dance(Animal[] all, double seconds)
    {
        double note = 0;
        for (double t = 0; t < seconds; t += dt)
        {
            for (int i = 0; i < all.Length; i++)
            {
                all[i].Angle = Math.Sin(t * 8) * 9;
                all[i].Face = Math.Sin(t * 2 + 0.01) > 0 ? 1 : -1;
                if (!all[i].InAir && Math.Sin(t * 8 + i * 1.2) > 0.97) all[i].Vy = Spring(all[i], 75);
            }
            if ((note -= dt) < 0) { note = 0.3; Say(Pick(all), Pick("♪", "♫", "♬"), Pick(Pink, Amber, Blue, Green)); }
            yield return null;
        }
        foreach (var x in all) x.Angle = 0;
        while (all.Any(x => x.InAir)) yield return null;
    }

    // ---- Ways to travel ----

    /// <summary>From one platform to another place over small steps that appear on the way.</summary>
    protected IEnumerator HopTo(Animal cat, double goal)
    {
        double way = Math.Sign(goal - world.Row(cat));
        yield return Walk(cat, way * cat.At.Reach, 70);
        double from = world.Row(cat);
        int steps = Math.Max(2, (int)Math.Round(Math.Abs(goal - from) / 165));
        Actor? under = null;
        for (int i = 1; i <= steps; i++)
        {
            double x = from + (goal - from) * i / steps, y = 0;
            Actor? next = null;
            if (i < steps)
            {
                // Keep whole steps on one screen.
                var spot = world.SpotAt(x);
                x = Math.Clamp(x, spot.Offset + 40, spot.Offset + spot.Area.Width - 40);
                double low = Math.Max(-90, spot.Floor);
                y = R(low, Math.Max(low + 30, Math.Min(10, spot.Headroom - 90)));
                next = Enter(new Actor(58, 11, 5, Draw.Step) { Free = true, Floating = true }, 0, y - 11);
                world.MoveTo(next, x);
                Also(Grow(next, 0.1, 1, 0.18));
                yield return Wait(0.1);
            }
            Also(Leave(under));
            yield return Fly(cat, x, y, 0.5, 46, Chance(20) ? way * 360 : 0);
            under = next;
            if (next is not null) Also(Dip(next));
            if (Chance(20)) Say(cat, Pick("♪", "♥", "!"), Pick(Pink, Amber, Green));
            yield return Wait(0.06);
        }
        Land(cat);

        IEnumerator Dip(Actor step)
        {
            double y = step.Y, feet = cat.Y - y;
            for (double t = 0; t < 0.2; t += dt)
            {
                step.Y = y - Math.Sin(Math.PI * t / 0.2) * 5;
                if (!cat.Airborne) cat.Y = step.Y + feet;
                yield return null;
            }
            step.Y = y;
        }
        IEnumerator Leave(Actor? step)
        {
            if (step is null) yield break;
            yield return Wait(0.15);
            for (double t = 0; t < 0.4; t += dt) { step.Y -= 160 * dt; step.Art.Opacity = 1 - t / 0.4; yield return null; }
            Exit(step);
        }
    }

    protected IEnumerator SwingTo(Animal cat, double goal)
    {
        double way = Math.Sign(goal - world.Row(cat));
        yield return Walk(cat, way * cat.At.Reach, 90);
        var end = world.SpotAt(goal);
        while (true)
        {
            var spot = cat.At;
            double exit = spot == end ? goal - way * 60 : way > 0 ? spot.Offset + spot.Area.Width - 45 : spot.Offset + 45;
            double gap = (exit - world.Row(cat)) * way;
            if (gap > 130)
            {
                int swings = Math.Max(1, (int)Math.Round(gap / 290));
                for (int i = 0; i < swings; i++) yield return Swing(cat, way, gap / swings);
            }
            if (spot == end) break;
            var next = world.Spots[world.Spots.IndexOf(spot) + (int)way];
            yield return Fly(cat, way > 0 ? next.Offset + 45 : next.Offset + next.Area.Width - 45, cat.Y, 0.25, 14);
        }
        yield return Fly(cat, goal, 0, 0.55, 60, way * 360);
        Land(cat);
        cat.Face = way;
    }

    /// <summary>One swing on a thread: a short leap, then a quarter circle under the anchor.</summary>
    IEnumerator Swing(Animal cat, double way, double width)
    {
        const double hand = 24, open = 0.8;
        double top = Math.Min(cat.At.Headroom, 225), half = width * 0.42, length = half / Math.Sin(open);
        double start = world.Row(cat) + way * width * 0.16;
        yield return Fly(cat, start, Math.Max(top - length * Math.Cos(open) - hand, cat.At.Floor), 0.2, 14);
        var web = Web(cat);
        double anchor = start + way * half;
        cat.Airborne = true;
        for (double t = 0; t < 0.62; t += dt)
        {
            double angle = open * Math.Sin(Math.PI / 3 * (2 * t / 0.62 - 1)) / Math.Sin(Math.PI / 3);
            world.MoveTo(cat, anchor + way * length * Math.Sin(angle));
            cat.Y = Math.Max(top - length * Math.Cos(angle) - hand, cat.At.Floor);
            cat.Angle = -way * angle * 35;
            Pull(web, cat, hand, world.Row(cat), anchor, top);
            yield return null;
        }
        cat.Angle = 0;
        Exit(web);
    }

    protected Actor Web(Animal cat)
    {
        var web = Enter(new Actor(0, 0, 9) { Free = true, Floating = true }, at: cat.At);
        web.Art.Children.Add(new Line { Stroke = Draw.Paint("#B4B2A9"), StrokeThickness = 1.8 });
        web.Art.Children.Add(new Path { Stroke = Draw.Paint("#B4B2A9"), StrokeThickness = 1.2, Data = Geometry.Parse("M -7,0 L 7,0 M 0,0 L -5,6 M 0,0 L 5,6 M 0,0 L 0,7"), RenderTransform = new TranslateTransform() });
        return web;
    }

    protected void Pull(Actor web, Animal cat, double hand, double x, double anchorX, double anchorY)
    {
        (web.At, web.X, web.Y) = (cat.At, x - cat.At.Offset - cat.At.Middle, cat.Y + hand);
        var line = (Line)web.Art.Children[0];
        (line.X2, line.Y2) = (anchorX - x, web.Y - anchorY);
        var knot = (TranslateTransform)web.Art.Children[1].RenderTransform;
        (knot.X, knot.Y) = (line.X2, line.Y2);
    }
}
