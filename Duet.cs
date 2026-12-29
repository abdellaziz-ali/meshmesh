using System.Collections;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>Scenes that leave the platform: journeys across the screens, and two animals on two screens.</summary>
public class Duet(World world, Pet first, Pet? second) : Director(world)
{
    public record Piece(string Name, bool ForTwo, Func<Duet, IEnumerator> Play);

    public const string Tour = "تنقّل على المنصات";
    public static readonly Piece[] Pieces =
    [
        new(Tour, false, d => d.Travel(d.HopTo)),
        new("العنكبوت الخارق", false, d => d.Spider()),
        new("زيارة", true, d => d.Visit()),
        new("هدايا", true, d => d.Gifts()),
        new("حرب كور التلج", true, d => d.War()),
        new("ماتش تنس", true, d => d.Tennis()),
    ];

    readonly Animal a = first.Animal, b = second?.Animal ?? first.Animal; // b is only used in scenes for two

    public bool Has(Pet p) => p == first || p == second;
    protected override Spot Here => a.At;

    double Way(Actor from, Actor to) => Math.Sign(world.Row(to) - world.Row(from));

    void Greet()
    {
        Tag(a);
        Tag(b);
        double way = Way(a, b);
        (a.Face, b.Face) = (way, -way);
    }

    IEnumerator Both(IEnumerator one, IEnumerator two)
    {
        bool busy = true;
        IEnumerator Marked() { yield return two; busy = false; }
        Also(Marked());
        yield return one;
        while (busy) yield return null;
    }

    // ---- Ways to travel ----

    /// <summary>From one platform to another place over small steps that appear on the way.</summary>
    IEnumerator HopTo(Animal cat, double goal)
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

    IEnumerator SwingTo(Animal cat, double goal)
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

    Actor Web(Animal cat)
    {
        var web = Enter(new Actor(0, 0, 9) { Free = true, Floating = true }, at: cat.At);
        web.Art.Children.Add(new Line { Stroke = Draw.Paint("#B4B2A9"), StrokeThickness = 1.8 });
        web.Art.Children.Add(new Path { Stroke = Draw.Paint("#B4B2A9"), StrokeThickness = 1.2, Data = Geometry.Parse("M -7,0 L 7,0 M 0,0 L -5,6 M 0,0 L 5,6 M 0,0 L 0,7"), RenderTransform = new TranslateTransform() });
        return web;
    }

    void Pull(Actor web, Animal cat, double hand, double x, double anchorX, double anchorY)
    {
        (web.At, web.X, web.Y) = (cat.At, x - cat.At.Offset - cat.At.Middle, cat.Y + hand);
        var line = (Line)web.Art.Children[0];
        (line.X2, line.Y2) = (anchorX - x, web.Y - anchorY);
        var knot = (TranslateTransform)web.Art.Children[1].RenderTransform;
        (knot.X, knot.Y) = (line.X2, line.Y2);
    }

    // ---- One animal ----

    /// <summary>To another screen and stay there; with one screen, to its far end and back.</summary>
    IEnumerator Travel(Func<Animal, double, IEnumerator> by)
    {
        Tag(a);
        yield return Jump(a, 110);
        if (world.Roaming)
        {
            var next = Pick(world.Spots.Where(s => s != a.At).ToArray());
            double way = Math.Sign(next.Offset - a.At.Offset);
            yield return by(a, world.Row(next, -way * next.Reach));
            yield return Walk(a, 0, 50);
        }
        else
        {
            var home = a.At;
            double way = home.Middle < home.Area.Width / 2 ? 1 : -1;
            double far = way > 0 ? home.Offset + home.Area.Width - 60 : home.Offset + 60;
            var ledge = Enter(new Actor(90, 11, 5, Draw.Step) { Free = true, Floating = true }, 0, -11);
            world.MoveTo(ledge, far);
            yield return by(a, far);
            a.Free = true;
            for (int i = 0; i < 3; i++) { a.Face = -a.Face; Say(a, Pick("♪", "♥", "?"), Green); yield return Wait(0.6); }
            a.Face = -way;
            // Leap from the ledge: walking is only for platforms.
            yield return Fly(a, far - way * 70, Math.Max(-30, home.Floor), 0.4, 40);
            a.Free = true;
            yield return by(a, world.Row(home, way * home.Reach));
            Exit(ledge);
        }
        Say(a, "♥", Pink);
        yield return Jump(a, 120, flip: true);
    }

    IEnumerator Spider()
    {
        var clothes = a.Outfit;
        Tag(a);
        yield return Shake(a, 0.6, 7, 45);
        Poof(a);
        a.Dress(Draw.SpiderSuit);
        yield return Jump(a, 132, flip: true);
        yield return Wait(0.4);
        if (second is null) yield return Travel(SwingTo);
        else
        {
            var home = a.At;
            double way = Way(a, b);
            yield return SwingTo(a, world.Row(b.At, -way * b.At.Reach));
            yield return Hang(way);
            yield return SwingTo(a, world.Row(home, way * home.Reach));
        }
        yield return Wait(0.5);
        Poof(a);
        a.Dress(clothes);
        yield return Jump(a, 110);
    }

    /// <summary>Upside down on a thread next to the other one's platform.</summary>
    IEnumerator Hang(double way)
    {
        var spot = b.At;
        double x = world.Row(spot, -way * (spot.Width / 2 + 30));
        Tag(b);
        Also(Walk(b, -way * (spot.Reach - 4), 60));
        yield return Fly(a, x, -8, 0.4, 30, -way * 180);
        a.Face = -way; // upside down, so this looks towards the platform
        var web = Web(a);
        for (double t = 0, heart = 1.2; t < 4.2; t += dt)
        {
            a.Y = -8 + Math.Sin(t * 2.4) * 7;
            a.Angle = 180 + Math.Sin(t * 1.7) * 7;
            Pull(web, a, 26, x, x, Math.Min(spot.Headroom, 225));
            if ((heart -= dt) < 0) { heart = 0.9; Say(b, "♥", Pink); Emit(Letters("♥", 13, Pink), a.X + way * 14, a.Y + 14, way * 6, 6, 1.2, 0, a.At); }
            yield return null;
        }
        Exit(web);
        a.Angle = 180;
        yield return Fly(a, world.Row(spot, -way * spot.Reach), 0, 0.45, 40, 180);
        Land(a);
        Say(b, "!", Amber);
        Also(Jump(b, 120));
    }

    // ---- Two animals ----

    IEnumerator Visit()
    {
        Greet();
        Say(a, "♪", Green);
        var home = a.At;
        double way = Way(a, b);
        Also(Walk(b, way * 20, 40));
        yield return HopTo(a, world.Row(b.At, -way * b.At.Reach));
        b.Face = -way;
        Tag(b);
        Tag(a);
        yield return Wait(0.5);
        yield return PlayTogether(way > 0 ? a : b, way > 0 ? b : a);
        Say(b, "باي", Blue);
        yield return HopTo(a, world.Row(home, way * home.Reach));
        Say(a, "♥", Pink);
        yield return Jump(a, 110);
    }

    IEnumerator Gifts()
    {
        Greet();
        yield return Send(a, b);
        yield return Wait(0.4);
        // A thank-you letter flies back.
        double way = Way(b, a);
        b.Face = way;
        var letter = Enter(new Actor(20, 12, 16, Draw.PaperPlane) { Free = true, Floating = true }, b.X + way * 18, 16, b.At);
        Also(Jump(b, 90));
        Also(Walk(a, 0));
        for (int i = 0; i < 3; i++)
        {
            double goal = i == 2 ? world.Row(a) - way * 16 : world.Row(b) + (world.Row(a) - world.Row(b)) * (i + 1) / 3;
            yield return Fly(letter, goal, i == 2 ? 14 : i == 0 ? 30 : -10, 0.8, i == 1 ? 0 : 18);
        }
        Exit(letter);
        a.Face = -way;
        for (int i = 0; i < 4; i++) { Emit(Letters("♥", R(11, 18), Pink), a.X + R(-20, 14), R(26, 44), R(-8, 8), 8, 1.3, 0, a.At); yield return Wait(0.18); }
        yield return Jump(a, 120, flip: true);
        yield return Wait(0.6);
    }

    IEnumerator Send(Animal from, Animal to)
    {
        double way = Way(from, to);
        yield return Walk(from, way * 20, 50);
        from.Face = way;
        var parcel = Enter(new Actor(20, 48, 12, Draw.Parcel), from.X + way * 34, -48, from.At);
        yield return Rise(parcel);
        Say(from, "♥", Pink);
        yield return Jump(from, 90);
        Also(Walk(to, 0));
        double start = world.Row(parcel), goal = world.Row(to.At, -way * 34), seconds = Math.Max(3, Math.Abs(goal - start) / 330);
        parcel.Free = parcel.Floating = true;
        for (double t = 0; t < seconds; t += dt)
        {
            double part = t / seconds, ease = part * part * (3 - 2 * part), high = Math.Sin(Math.PI * part);
            world.MoveTo(parcel, start + (goal - start) * ease);
            double drift = Math.Min(24, parcel.At.Headroom - parcel.H - 14);
            parcel.Y = high * (drift + Math.Sin(t * 2.2) * 10);
            parcel.Angle = Math.Sin(t * 1.8) * 8;
            if (t > seconds * 0.6 && !to.InAir && Chance(5)) { to.Vy = Spring(to, 90); to.Face = -way; Say(to, "!", Amber); }
            yield return null;
        }
        to.Face = -way;
        Exit(parcel);
        for (int i = 0; i < 8; i++) Dot(parcel.X, 38, R(-60, 60), R(-40, 60), 3, Red, 0.5, 200, at: to.At);
        var box = Enter(new Actor(20, 17, 12, Draw.Gift), parcel.X, 0, to.At);
        yield return Wait(0.4);
        yield return Shake(box, 0.9, 9, 40);
        Burst(box, 14, 90, Pink, Amber, Green, Blue);
        Exit(box);
        switch (Random.Shared.Next(3))
        {
            case 0:
                yield return Eat(to, Enter(to.Snack(), box.X, 0, to.At));
                break;
            case 1:
                to.Dress(Pick<Action<System.Windows.Controls.Canvas>>(Draw.Crown, Draw.TopHat, Draw.Shades));
                yield return Jump(to, 125, flip: true);
                for (int i = 0; i < 4; i++) { Twinkle(to); yield return Wait(0.2); }
                break;
            default: // It was a joke.
                var glove = Enter(new Actor(26, 22, 16, Draw.Glove), box.X, 0, to.At);
                glove.Face = -Math.Sign(glove.X - to.X);
                Say(to, "!", Red);
                yield return Grow(glove, 0.3, 1.2, 0.12);
                yield return Jump(to, 110, to.X - Math.Sign(glove.X - to.X) * 26, flip: true);
                Say(from, "هههه", Amber);
                Also(Jump(from, 90));
                yield return Sink(glove);
                break;
        }
    }

    IEnumerator War()
    {
        Greet();
        double way = Way(a, b);
        yield return Both(Walk(a, way * (a.At.Reach - 34), 70), Walk(b, -way * (b.At.Reach - 34), 70));
        (a.Face, b.Face) = (way, -way);
        var fortA = Enter(new Actor(26, 17, 14, Draw.Fort), way * (a.At.Reach - 6), -17, a.At);
        var fortB = Enter(new Actor(26, 17, 14, Draw.Fort), -way * (b.At.Reach - 6), -17, b.At);
        yield return Both(Rise(fortA), Rise(fortB));
        Say(a, "!", Red);
        Say(b, "!", Red);

        var lives = new Dictionary<Animal, int> { [a] = a.Lives, [b] = b.Lives };
        var signs = new Dictionary<Animal, Sign> { [a] = Enter(new Sign(""), at: a.At), [b] = Enter(new Sign(""), at: b.At) };
        void Score() { foreach (var (cat, sign) in signs) sign.Text = $"{cat.Name}  {new string('♥', lives[cat])}{new string('♡', cat.Lives - lives[cat])}"; }
        IEnumerator Keep() { while (true) { foreach (var (cat, sign) in signs) Follow(sign, cat); yield return null; } }
        Score();
        Also(Keep());
        yield return Wait(0.6);

        // Both throw at will until one runs out of lives.
        yield return Both(Attack(a, b), Attack(b, a));
        var (winner, loser) = lives[a] > 0 ? (a, b) : (b, a);
        loser.Hold(Draw.WhiteFlag);
        yield return Wait(0.5);
        var clothes = winner.Outfit;
        winner.Dress(Draw.Crown);
        for (int i = 0; i < 2; i++) { Burst(winner, 12, 110, Pink, Amber, Green, Blue); yield return Jump(winner, 130, flip: true); }
        yield return Wait(0.5);
        // No hard feelings.
        loser.Hold(null);
        for (int i = 0; i < 3; i++) { Say(winner, "♥", Pink); yield return Wait(0.3); Say(loser, "♥", Pink); yield return Wait(0.4); }
        Also(Sink(fortA));
        yield return Sink(fortB);
        winner.Dress(clothes);

        IEnumerator Attack(Animal from, Animal to)
        {
            yield return Wait(R(0, 0.5));
            while (lives[a] > 0 && lives[b] > 0)
            {
                yield return Throw(from, to);
                yield return Wait(R(0, 0.3));
            }
        }

        IEnumerator Throw(Animal from, Animal to)
        {
            double aim = Way(from, to);
            bool hit = Chance(75);
            double flight = Math.Clamp(Math.Abs(world.Row(to) - world.Row(from)) / 1700, 0.6, 1.3);
            var (draw, splash) = Pick<(Action<System.Windows.Controls.Canvas>, string)>((Draw.Snowball, "#E6F1FB"), (Draw.Snowball, "#E6F1FB"), (Draw.Tomato, Red), (Draw.Fish, Blue), (Draw.Ball, Pink));
            yield return Shake(from, 0.25, 10, 25);
            Also(Jump(from, 80));
            var shot = Enter(new Actor(12, 12, 16, draw) { Free = true, Floating = true }, from.X + aim * 14, 18, from.At);
            Also(Dodge());
            yield return Fly(shot, world.Row(to) + (hit ? 0 : aim * 60), hit ? 10 : 16, flight, 70, aim * 720);
            Burst(shot, 12, 90, splash, "#FFFFFF");
            Exit(shot);
            if (lives[a] == 0 || lives[b] == 0) yield break; // it is over already
            if (hit)
            {
                lives[to]--;
                Score();
                var ghost = new System.Windows.Controls.Canvas();
                Draw.Ghost(ghost);
                Emit(ghost, to.X - 7, 40, R(-6, 6), 26, 1.3, 0, to.At);
                Say(to, Pick("آخ", "أوف", "!"), Red);
                yield return Shake(to, 0.45, 16, 35);
            }
            else { Say(to, Pick("هاها", "فشلت"), Green); yield return Wait(0.4); }

            IEnumerator Dodge()
            {
                if (hit) yield break;
                yield return Wait(flight - 0.3);
                yield return Jump(to, 118);
            }
        }
    }

    IEnumerator Tennis()
    {
        Greet();
        double way = Way(a, b);
        yield return Both(Walk(a, way * a.At.Reach * 0.5, 60), Walk(b, -way * b.At.Reach * 0.5, 60));
        (a.Face, b.Face) = (way, -way);
        a.Hold(Draw.Racket);
        b.Hold(Draw.Racket);
        var points = new Dictionary<Animal, int> { [a] = 0, [b] = 0 };
        var signs = new Dictionary<Animal, Sign> { [a] = Enter(new Sign(""), at: a.At), [b] = Enter(new Sign(""), at: b.At) };
        void Score() { foreach (var (cat, sign) in signs) sign.Text = $"{cat.Name}  {points[cat]}"; }
        IEnumerator Keep() { while (true) { foreach (var (cat, sign) in signs) Follow(sign, cat); yield return null; } }
        Score();
        Also(Keep());

        var (server, other) = (a, b);
        while (points.Values.Max() < 2)
        {
            var ball = Enter(new Actor(8, 8, 16, Draw.TennisBall) { Free = true, Floating = true }, server.X + server.Face * 20, 16, server.At);
            yield return Fly(ball, world.Row(ball), 34, 0.3);
            var (hitter, receiver) = (server, other);
            for (int shot = 0; ; shot++)
            {
                bool miss = shot > 0 && Chance(38);
                double aim = Way(hitter, receiver), distance = Math.Abs(world.Row(receiver) - world.Row(hitter));
                Also(Shake(hitter, 0.25, 14, 25));
                if (!hitter.InAir) hitter.Vy = Spring(hitter, 70);
                yield return Fly(ball, world.Row(receiver) + (miss ? aim * 30 : -aim * 20), miss ? 2 : 18, Math.Clamp(distance / 1700, 0.6, 1.5), 60, aim * 360);
                if (miss)
                {
                    points[hitter]++;
                    Score();
                    Say(receiver, "!", Red);
                    Burst(ball, 5, 50, "#C0DD97");
                    Exit(ball);
                    Say(hitter, "♪", Green);
                    yield return Jump(hitter, 115);
                    break;
                }
                (hitter, receiver) = (receiver, hitter);
            }
            (server, other) = (other, server);
            yield return Wait(0.3);
        }
        var winner = points[a] > points[b] ? a : b;
        a.Hold(null);
        b.Hold(null);
        winner.Hold(Draw.Cup);
        for (int i = 0; i < 2; i++) { Burst(winner, 12, 110, Pink, Amber, Green, Blue); yield return Jump(winner, 125); }
        yield return Wait(1);
    }
}
