using System.Collections;
using System.Windows.Controls;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>What may happen between the acts of a massive war: an airdrop, or a visit from very far away. Neither decides the war.</summary>
public partial class War
{
    enum Cargo { Aid, Helmet, Hen }

    IEnumerator Interlude(Army one, Army two)
    {
        if ((wish ?? Kit.Between(kit, Random.Shared)) is not { } surprise) yield break;
        // A dud or a bush would stand in the way of it.
        while (leftovers > 0) yield return null;
        visited = true;
        // Whoever is still in the middle of something may finish it, but nobody is waited for long.
        Soldier[] all = [.. one.All, .. two.All];
        for (double t = 0; t < 1.2 && !all.All(Ready); t += dt) yield return null;
        yield return surprise == Surprise.Airdrop ? Airdrop(one, two) : Visit(one, two);
        visited = false;
    }

    /// <summary>The golden helmet did its work, or the battle is over: an ordinary one again.</summary>
    void Ungild(Soldier s)
    {
        if (!s.Golden) return;
        s.Golden = false;
        s.Animal?.Dress(Draw.Helmet);
        if (Over) return;
        Say(s.Body, "دوبل!", Amber);
        for (int i = 0; i < 3; i++) Twinkle(s.Body);
    }

    // ---- The airdrop ----

    /// <summary>A plane drops a crate between the armies. One of each side races for it, and the first one opens it.</summary>
    IEnumerator Airdrop(Army one, Army two)
    {
        const double wide = 128;
        var (at, middle, air) = Between(one, two, wide);
        double goal = world.Row(at, middle);
        // The dice decide who is first. Straw is slow, though.
        var (own, other) = straw || Chance(50) ? (one, two) : (two, one);
        if (Runner(own) is null) (own, other) = (other, own);
        if (Runner(own) is not { Animal: { } winner } first) yield break; // nobody can run now
        var second = Runner(other);
        first.Busy = true;
        if (second is not null) second.Busy = true;

        bool dropped = false;
        Also(Cross());
        Also(Talk(one.General.Body, "بصوا فوق!", 1.4));
        while (!dropped) yield return null;
        var crate = Enter(new Actor(34, 28, 13, c => Draw.Supply(c, kit.Finish)) { Free = true, Floating = true }, middle, Math.Min(150, at.Headroom - 40), at);
        crate.Art.IsHitTestVisible = false;
        Actor? clod = null;
        if (air)
        {
            clod = Enter(new Actor(wide, 11, 5, Draw.Step) { Free = true, Floating = true }, middle, -11, at);
            clod.Art.IsHitTestVisible = false;
            Also(Grow(clod, 0.05, 1, 0.3));
        }
        yield return Descend(crate);
        if (!air) (crate.Free, crate.Floating) = (false, true);

        foreach (var s in new[] { first, second }) if (s is not null) Say(s.Body, "!", Red);
        int running = 0;
        if (second is not null) { running++; Also(Lose()); }
        yield return Race(first, own);
        Say(winner, Pick("بتاعي!", "أنا الأول!"), Amber);
        yield return Shake(crate, 0.5, 9, 34);
        crate.Art.Children.Clear();
        Draw.OpenSupply(crate.Art, kit.Finish);
        Also(Blow());
        yield return Pick(Enum.GetValues<Cargo>()) switch
        {
            Cargo.Aid => Aid(),
            Cargo.Helmet => Gild(),
            _ => Lost(),
        };
        while (running > 0) yield return null;
        Poof(crate);
        Exit(crate);
        if (clod is not null) Also(Fall(clod));
        if (second is null) yield return Home(first, own); else yield return Both(Home(first, own), Home(second, other));

        // An ordinary soldier rather than the general, and one who stands close.
        Soldier? Runner(Army army) => army.All.Where(Ready).OrderBy(s => s == army.General).ThenBy(s => Math.Abs(world.Row(s.Body) - goal)).FirstOrDefault();

        // Over all the screens where they stand, from edge to edge.
        IEnumerator Cross()
        {
            var grounds = one.All.Concat(two.All).Select(s => s.Ground).Append(at).OrderBy(g => g.Offset).ToArray();
            var (west, east) = (grounds[0], grounds[^1]);
            double way = Pick(-1.0, 1), left = west.Offset - 50, right = east.Offset + east.Area.Width + 50;
            var (from, to) = way > 0 ? (left, right) : (right, left);
            double seconds = Math.Clamp((right - left) / 800, 2.6, 3.4);
            var plane = Enter(new Plane(kit.Finish) { Face = way });
            for (double t = 0; t < seconds; t += dt)
            {
                double row = from + (to - from) * t / seconds;
                // It comes and goes behind the edge, not on the screen beside it.
                plane.At = row < west.Offset ? west : row > east.Offset + east.Area.Width ? east : world.SpotAt(row);
                plane.X = row - world.Row(plane.At, 0);
                plane.Size = Math.Clamp(plane.At.Headroom / 150, 0.65, 1.15);
                plane.Y = Math.Min(155, plane.At.Headroom - plane.H * plane.Size - 3) + Math.Sin(t * 5) * 2 - 2;
                plane.Angle = Math.Sin(t * 5) * 3;
                dropped |= (row - goal) * way >= 0;
                yield return null;
            }
            dropped = true;
            Exit(plane);
        }

        // Swinging, under a parachute of its own: the one for animals ends on an island, and this may end between two.
        IEnumerator Descend(Actor load)
        {
            const double tall = 80;
            double high = load.Y, seconds = Math.Clamp(high / 75, 0.9, 1.6);
            var silk = Enter(new Actor(78, tall, 12, c => Draw.CargoChute(c, kit.Finish)) { Free = true, Floating = true }, load.X, load.Y, load.At);
            silk.Art.IsHitTestVisible = false;
            for (double t = 0; t < seconds; t += dt)
            {
                double part = t / seconds, swing = Math.Sin(t * 4.4) * Math.Min(1, (1 - part) * 4);
                (load.X, load.Y, load.Angle) = (middle + swing * 8, high * (1 - part), -swing * 10);
                // Under a low sky the silk is smaller, never cut off. It turns with the crate, and hangs from its lid.
                silk.Size = Math.Clamp((load.At.Headroom - load.Y - load.H - 1) / tall, 0.2, 1) * Math.Min(1, 0.3 + t * 4);
                (silk.X, silk.Y, silk.Angle) = (load.X - swing * 7, load.Y + load.H - 3, load.Angle);
                yield return null;
            }
            (load.X, load.Y, load.Angle) = (middle, 0, 0);
            for (int i = 0; i < 6; i++) Dot(middle + R(-20, 12), 2, R(-50, 50), R(4, 20), R(5, 9), Pick("#D3D1C7", "#F1EFE8"), R(0.3, 0.6), at: at);
            Also(Fold());

            IEnumerator Fold()
            {
                double size = silk.Size, y = silk.Y, x = silk.X;
                for (double t = 0; t < 0.4; t += dt)
                {
                    (silk.Size, silk.Y, silk.X, silk.Angle) = (size * (1 - t), y * (1 - t / 0.4), x + 60 * t, 180 * t);
                    silk.Art.Opacity = Math.Min(1, (0.4 - t) * 5);
                    yield return null;
                }
                Exit(silk);
            }
        }

        // Along its island as far as it goes, and over the gap if there is one.
        IEnumerator Race(Soldier s, Army army)
        {
            var body = s.Body;
            double place = middle - army.Way * 32;
            s.Away = true;
            body.Walks++;
            while (body.InAir) yield return null;
            if (s.Animal is null) Also(Shake(body, 1.6, 9, 24));
            else for (int i = 0; i < 4; i++) Dot(body.X - army.Way * 14, 3, -army.Way * R(20, 60), R(5, 25), R(4, 8), "#D3D1C7", R(0.3, 0.5), at: body.At);
            if (!air && s.Ground == at) yield return March(body, place, 1.1);
            else
            {
                yield return March(body, army.Way * body.At.Reach, 0.7);
                double row = world.Row(at, place);
                yield return Fly(body, row, 0, Math.Clamp(Math.Abs(row - world.Row(body)) / 1500, 0.55, 1.2), 60);
                if (!air) Land(body); // over an island. Between two of them it is held up by the clod
                if (s.Animal is null) body.Floating = true;
            }
            body.Face = army.Way;
        }

        IEnumerator Lose()
        {
            yield return Wait(0.5);
            yield return Race(second!, other);
            Say(second!.Body, Pick("يا خسارة", "استنوني!"), Blue);
            running--;
        }

        IEnumerator Home(Soldier s, Army army)
        {
            var body = s.Body;
            if (!body.Free && body.At == s.Ground) yield return March(body, s.Place, 0.9); else yield return Leap(body, s.Ground, s.Place);
            if (s.Animal is null) body.Floating = true;
            body.Face = army.Way;
            s.Busy = s.Away = false;
        }

        IEnumerator Blow()
        {
            var lid = Enter(new Actor(36, 7, 28, c => Draw.SupplyLid(c, kit.Finish)) { Free = true, Floating = true }, middle, 24, at);
            lid.Art.IsHitTestVisible = false;
            Burst(crate, 10, 100, Amber, Pink, Green, Blue);
            for (double t = 0; t < 0.7; t += dt)
            {
                (lid.X, lid.Y, lid.Angle) = (middle + 80 * t, Math.Min(24 + 190 * t - 270 * t * t, at.Headroom - 12), t * 500);
                lid.Art.Opacity = Math.Min(1, (0.7 - t) * 5);
                yield return null;
            }
            Exit(lid);
        }

        IEnumerator Fall(Actor step)
        {
            yield return Wait(0.25);
            for (double t = 0; t < 0.4; t += dt) { step.Y -= 150 * dt; step.Art.Opacity = 1 - t / 0.4; yield return null; }
            Exit(step);
        }

        // Out of the crate and up over it.
        IEnumerator Out(Actor thing, double high)
        {
            for (double t = 0; t < 0.45; t += dt)
            {
                (thing.Y, thing.Size) = (6 + (high - 6) * t / 0.45, 0.4 + 0.9 * t / 0.45);
                yield return null;
            }
            (thing.Y, thing.Size) = (high, 1.3);
        }

        IEnumerator Aid()
        {
            var box = Enter(new Actor(28, 22, 26, Draw.FirstAid) { Free = true, Floating = true }, middle, 6, at);
            box.Art.IsHitTestVisible = false;
            yield return Out(box, Math.Min(34, at.Headroom - 32));
            if (own.Hearts >= own.Full) { yield return Talk(winner, "إحنا زي الفل!", 1.4); Exit(box); yield break; }
            Also(Talk(winner, "علبة إسعاف!", 1.4));
            yield return Wait(0.3);
            // The heart flies to where the hearts are counted.
            var general = own.General.Body;
            var heart = Enter(new Actor(22, 20, 32, Heart) { Free = true, Floating = true, Size = 1.3 }, middle, box.Y + 8, at);
            heart.Art.IsHitTestVisible = false;
            yield return Fly(heart, world.Row(general), general.Tall, Time(heart, general, 1100, 0.7, 1.2), 40);
            Exit(heart);
            own.Hearts++;
            Count(own);
            Say(general, "♥ +1", Pink);
            for (int i = 0; i < 3; i++) Twinkle(general);
            Exit(box);
            yield return Wait(0.4);
        }

        IEnumerator Gild()
        {
            var helmet = Enter(new Actor(34, 17, 28, Draw.LooseGoldHelmet) { Free = true, Floating = true }, middle, 6, at);
            helmet.Art.IsHitTestVisible = false;
            yield return Out(helmet, Math.Min(46, at.Headroom - 26));
            for (int i = 0; i < 5; i++) { Twinkle(helmet); yield return Wait(0.1); }
            Also(Grow(helmet, 1.3, 1, 0.35));
            yield return Fly(helmet, world.Row(winner), winner.Tall - 15, 0.4, 14);
            Exit(helmet);
            winner.Dress(Draw.GoldHelmet);
            first.Golden = true;
            Burst(winner, 10, 90, Amber, "#FFE36A");
            Also(Rejoice(winner));
            yield return Talk(winner, Pick("دهب!", "ضربتي بضربتين!"), 1.3);
        }

        // On a clod it hangs in the script's hands, so gravity would not bring it down.
        IEnumerator Rejoice(Actor a)
        {
            if (!a.Free) { yield return Jump(a, 100); yield break; }
            double high = Math.Min(14, Math.Max(2, a.At.Headroom - a.Tall - 14));
            for (double t = 0; t < 0.45; t += dt) { a.Y = high * Math.Sin(Math.PI * t / 0.45); yield return null; }
            a.Y = 0;
        }

        IEnumerator Lost()
        {
            var hen = Enter(new Hen { Flaps = true }, middle, 6, at);
            yield return Out(hen, 24);
            (hen.Flaps, hen.Size) = (false, 1.2);
            Also(Talk(hen, "كاك؟", 1.3));
            for (int i = 0; i < 3; i++) { hen.Face = -hen.Face; yield return Wait(0.4); }
            Say(winner, "؟", Blue);
            if (second is not null) Say(second.Body, "؟؟", Blue);
            yield return Wait(0.3);
            // Away from the winner. It walks to the end of what there is to stand on, and flutters off.
            double way = own.Way, end = air ? middle + way * wide / 2 : way * at.Width / 2;
            hen.Face = way;
            hen.Flaps = true;
            for (double t = 0; t < 0.3; t += dt) { (hen.X, hen.Y) = (hen.X + way * 70 * dt, 24 * (1 - t / 0.3)); yield return null; }
            (hen.Y, hen.Flaps) = (0, false);
            Also(Talk(winner, "فرخة؟!", 1.2));
            double pace = Math.Max(75, Math.Abs(end - hen.X) / 1.2);
            for (; (end - hen.X) * way > 0; hen.X += way * pace * dt) { hen.Moving = true; yield return null; }
            hen.Flaps = true;
            Also(Flutter());

            IEnumerator Flutter()
            {
                for (double t = 0; t < 1.2; t += dt)
                {
                    hen.X += way * 60 * dt;
                    hen.Y = Math.Max(at.Floor, Math.Min(at.Headroom - hen.H * hen.Size - 2, 24 * Math.Sin(t * 5) - 25 * t * t));
                    hen.Art.Opacity = Math.Min(1, (1.2 - t) * 3);
                    yield return null;
                }
                Exit(hen);
            }
        }
    }

    /// <summary>A place between the armies: the middle of an island they share, or halfway between the two at the front. There it needs a clod to land on.</summary>
    (Spot At, double X, bool Air) Between(Army one, Army two, double wide)
    {
        var (left, right) = (one.General.Ground, two.General.Ground);
        if (left == right) return (left, 0, false);
        double row = (world.Row(left, left.Width / 2) + world.Row(right, -right.Width / 2)) / 2;
        var at = world.SpotAt(row);
        // Whole on one screen.
        double x = Math.Clamp(row - at.Offset, wide / 2 + 6, at.Area.Width - wide / 2 - 6) - at.Middle;
        // An island may lie there too. Then that is where it lands.
        bool air = Math.Abs(x) > at.Width / 2 + wide / 2;
        return (at, air ? x : Math.Clamp(x, -Math.Max(0, at.Reach - 32), Math.Max(0, at.Reach - 32)), air);
    }

    // ---- The flying saucer ----

    /// <summary>It borrows a general's helmet. For once both armies agree.</summary>
    IEnumerator Visit(Army one, Army two)
    {
        // Either general, unless only one of them has a clear head. Straw is never asked.
        Army[] hosts = [];
        for (double t = 0; t < 1.5; t += dt)
        {
            hosts = [.. new[] { one, two }.Where(a => a.General.Animal is not null && Ready(a.General))];
            if (hosts.Length > 0) break;
            yield return null;
        }
        if (hosts.Length == 0) yield break;
        var host = Pick(hosts);
        var guest = host == one ? two : one;
        var x = host.General.Animal!;
        // Everybody stands still and looks.
        Soldier[] all = [.. host.All.Concat(guest.All).Where(Ready)];
        foreach (var s in all) { s.Busy = true; s.Body.Walks++; }
        while (all.Any(s => s.Body.InAir)) yield return null;

        var at = x.At;
        double size = Math.Clamp((at.Headroom - x.Tall - 8) / 48, 0.6, 1.1);
        var saucer = Enter(new FlyingSaucer(), at: at);
        double high = Math.Min(at.Headroom - saucer.H * size - 3, x.Tall + 66), side = Pick(-1, 1), jolt = 0;
        bool here = true, open = true;
        // The score would hide the helmet on its way up.
        Sign[] hidden = [.. scores.Values.SelectMany(s => s).Where(s => s.At == at)];
        foreach (var score in hidden) score.Art.Opacity = 0;

        // From far away, small at first, in a curve.
        for (double t = 0; t < 1.3; t += dt)
        {
            double left = Math.Pow(1 - t / 1.3, 2);
            saucer.Size = size * (1 - 0.85 * left);
            (saucer.X, saucer.Y) = (x.X + side * 240 * left + Math.Sin(t * 9) * 14 * left, Math.Min(high + 40 * left, at.Headroom - saucer.H * saucer.Size - 3));
            saucer.Angle = side * 14 * left;
            saucer.Art.Opacity = Math.Min(1, t * 4);
            yield return null;
        }
        Also(Hover());
        Say(x, "؟", Blue);
        yield return Wait(0.3);

        // The light goes on, and the helmet goes up.
        var beam = Enter(new Actor(76, high + 10 * size, 25, c => Beam(c, 34 * size)) { Free = true, Floating = true }, x.X, 0, at);
        beam.Art.IsHitTestVisible = false;
        Also(Glow());
        Also(Aside("خوذتي!!", 1.2));
        double head = x.Tall - 15, top = Math.Max(head, high - 9);
        x.Dress(clothes[x]);
        var helmet = Enter(new Actor(34, 17, 27, Draw.LooseHelmet) { Free = true, Floating = true }, x.X, head, at);
        helmet.Art.IsHitTestVisible = false;
        for (double t = 0; t < 1.4; t += dt)
        {
            double part = t / 1.4;
            (helmet.Y, helmet.Angle, helmet.X) = (head + (top - head) * part, Math.Sin(t * 7) * 16, x.X + Math.Sin(t * 5) * 4);
            yield return null;
        }
        (helmet.Y, helmet.X) = (top, x.X);

        // Silence. The two generals look at each other.
        var judge = guest.General.Body;
        x.Face = Way(x, judge);
        judge.Face = Way(judge, x);
        yield return Wait(0.5);
        Say(x, "...", Amber);
        yield return Wait(0.5);
        Say(judge, "...", Amber);
        yield return Wait(0.7);
        Also(Aside("اضربوه!", 1));
        yield return Wait(0.25);
        Also(Talk(judge, "معاكم!", 1));

        // One from each army in turn, never more than may be in the air.
        Soldier[] guns = [.. host.All.Select((s, i) => (s, i)).Concat(guest.All.Select((s, i) => (s, i))).OrderBy(p => p.i).Select(p => p.s).Where(all.Contains).Take(Crowd - flying)];
        int shooting = guns.Length;
        flying += guns.Length;
        for (int i = 0; i < guns.Length; i++) Also(Fire(guns[i], i * 0.08));
        while (shooting > 0) yield return null;

        // It lets go.
        Say(saucer, "!!", Red);
        open = false;
        Also(Leave());
        yield return Fly(helmet, world.Row(x), head, 0.5, 8, 360);
        Exit(helmet);
        x.Dress(Draw.Helmet);
        foreach (var score in hidden) score.Art.Opacity = 1;
        yield return Shake(x, 0.35, 12, 34);
        yield return Talk(x, "كنا فين؟", 1.2);
        yield return Talk(judge, Pick("في الحرب!", "آه، الحرب!"), 0.9);
        foreach (var army in new[] { host, guest }) army.General.Body.Face = army.Way;
        foreach (var s in all) s.Busy = false;

        // Beside the light, so that the helmet and the saucer stay in sight.
        IEnumerator Aside(string text, double seconds)
        {
            var sign = Enter(new Sign(text), x.X + (x.X > 0 ? -72 : 72), Math.Min(x.Tall + 10, at.Headroom - 18), at);
            yield return Wait(seconds);
            Exit(sign);
        }

        IEnumerator Hover()
        {
            for (double t = 0; here; t += dt)
            {
                jolt = Math.Max(0, jolt - 2.2 * dt);
                saucer.X = x.X + Math.Sin(t * 2.4) * 5 + Math.Sin(t * 40) * jolt * 5;
                saucer.Y = Math.Min(high + Math.Sin(t * 3.1) * 2.5, at.Headroom - saucer.H * size - 1);
                saucer.Angle = Math.Sin(t * 2.4) * 3 + Math.Sin(t * 26) * jolt * 16;
                yield return null;
            }
        }

        IEnumerator Glow()
        {
            for (double t = 0; open; t += dt) { beam.Art.Opacity = Math.Min(1, t * 4) * (0.8 + Math.Sin(t * 14) * 0.15); yield return null; }
            for (double t = 0; t < 0.2; t += dt) { beam.Art.Opacity = 0.8 * (1 - t / 0.2); yield return null; }
            Exit(beam);
        }

        IEnumerator Fire(Soldier s, double wait)
        {
            yield return Wait(wait);
            Rearm(s);
            var mark = new Mark(saucer, null);
            s.Body.Face = Way(s.Body, saucer) is var way && way != 0 ? way : s.Body.Face;
            yield return Shake(s.Body, 0.2, 8, 30);
            if (s.Weapon != Weapon.Own) { yield return Salute(s, saucer); Hit(); yield break; }
            var shot = Launch(s, s.Arm, mark);
            shot.Art.IsHitTestVisible = false;
            yield return Fly(shot, world.Row(saucer) + R(-22, 22), saucer.Y + 14 * size, Time(s.Body, saucer, 1500, 0.5, 1.2), 24, shot.Face * 360);
            Splash(shot, s.Arm);
            Hit();
        }

        void Hit()
        {
            Also(Bang(saucer));
            jolt = Math.Min(1.4, jolt + 0.7);
            flying--;
            shooting--;
        }

        // Up and away, not quite straight, and smaller and smaller.
        IEnumerator Leave()
        {
            here = false;
            Trail(saucer);
            double from = saucer.X, y = saucer.Y;
            for (double t = 0; t < 1.7; t += dt)
            {
                double part = t / 1.7;
                saucer.Size = size * (1 - 0.88 * part);
                saucer.X = from - side * (250 * part * part - Math.Sin(t * 9) * 16);
                saucer.Y = Math.Min(y + 50 * part + Math.Sin(t * 11) * 6, at.Headroom - saucer.H * saucer.Size - 2);
                saucer.Angle = Math.Sin(t * 10) * 22;
                saucer.Art.Opacity = Math.Min(1, (1.7 - t) * 3);
                yield return null;
            }
            Exit(saucer);
        }

        static void Beam(Canvas c, double narrow)
        {
            double middle = c.Width / 2;
            string Cone(double top, double bottom) => FormattableString.Invariant($"M {middle - top / 2},0 L {middle + top / 2},0 L {middle + bottom / 2},{c.Height} L {middle - bottom / 2},{c.Height} Z");
            c.Shape(Cone(narrow, c.Width), "#58C8FFB0");
            c.Shape(Cone(narrow * 0.5, c.Width * 0.55), "#48FFFFD8");
        }
    }
}
