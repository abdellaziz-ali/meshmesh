using System.Collections;

namespace AttendanceIsland;

/// <summary>Scenes that leave the platform: journeys across the screens, and the animals of two neighbouring screens.</summary>
public class Duet(World world, Pet[] cast, bool two, Duet.Piece piece) : Act(world, cast)
{
    public record Piece(string Name, bool ForTwo, Func<Duet, IEnumerator> Play);

    public const string Tour = "تنقّل على المنصات", VisitName = "زيارة", Moving = "تبديل المنصات";
    public static readonly Piece[] Pieces =
    [
        new(Tour, false, d => d.Travel(d.HopTo)),
        new("العنكبوت الخارق", false, d => d.Spider()),
        new(VisitName, true, d => d.Visit()),
        new(Moving, true, d => d.Move()),
        new("هدايا", true, d => d.Gifts()),
        new("حرب كور التلج", true, d => d.War()),
        new("ماتش تنس", true, d => d.Tennis()),
    ];

    readonly Animal a = cast[0].Animal, b = cast[two ? 1 : 0].Animal; // b is only used in scenes for two
    readonly Pet[] crowd = cast[(two ? 2 : 1)..];

    public override bool Trip => true;

    /// <summary>The others make room, watch, and come back.</summary>
    protected override IEnumerator Play()
    {
        if (piece.Name is not ("زيارة" or "حرب كور التلج")) yield return Aside(crowd);
        yield return piece.Play(this);
        yield return Back(Cast.Where(p => p.Animal.At == p.Home));
    }

    void Greet()
    {
        Tag(a);
        Tag(b);
        double way = Way(a, b);
        (a.Face, b.Face) = (way, -way);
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
        if (!two) yield return Travel(SwingTo);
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

    /// <summary>They meet half way, each with a bundle, and stay at the other's platform.</summary>
    IEnumerator Move()
    {
        Greet();
        Say(a, "?", Blue);
        yield return Wait(0.8);
        Say(b, "♥", Pink);
        yield return Both(Jump(a, 100), Jump(b, 100));
        a.Hold(Draw.Bundle);
        b.Hold(Draw.Bundle);
        double way = Way(a, b), there = world.Row(b.At, -way * b.At.Reach), here = world.Row(a.At, way * a.At.Reach);
        yield return Both(HopTo(a, there), After(0.4, HopTo(b, here)));
        yield return Settle(Cast[0], Cast[1]);
    }

    IEnumerator Visit()
    {
        // Sometimes a friend comes along.
        var friend = Chance(50) ? crowd.FirstOrDefault(p => p.Home == Cast[0].Home) : null;
        var hosts = Cast.Where(p => p.Home == Cast[1].Home).ToArray();
        Greet();
        Say(a, "♪", Green);
        var home = a.At;
        double way = Way(a, b);
        Also(Spread([.. hosts.Select(p => p.Animal)], way * 20, b.At.Reach - 20));
        double door = world.Row(b.At, -way * b.At.Reach), back = world.Row(home, way * home.Reach);
        if (friend is null) yield return HopTo(a, door);
        else yield return Both(HopTo(a, door), After(1.6, HopTo(friend.Animal, door)));
        b.Face = -way;
        Tag(b);
        Tag(a);
        yield return Wait(0.5);
        Animal[] all = [a, .. friend is null ? [] : new[] { friend.Animal }, .. hosts.Select(p => p.Animal)];
        if (all.Length == 2) yield return PlayTogether(way > 0 ? a : b, way > 0 ? b : a);
        else
        {
            yield return Spread(all, 0, b.At.Reach - 6);
            yield return PassBall(all);
            yield return Dance(all, 3);
        }
        foreach (var p in hosts) Say(p.Animal, "باي", Blue);
        if (friend is null) yield return HopTo(a, back);
        else yield return Both(HopTo(a, back), After(1.6, HopTo(friend.Animal, back)));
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

    /// <summary>Everyone on one platform against everyone on the other. A team shares its lives.</summary>
    IEnumerator War()
    {
        Greet();
        double way = Way(a, b);
        Animal[] Team(Animal captain, Pet pet) => [captain, .. crowd.Where(p => p.Home == pet.Home).Select(p => p.Animal)];
        Animal[] ours = Team(a, Cast[0]), theirs = Team(b, Cast[1]);
        IEnumerator Line(Animal[] team, double side)
        {
            double room = team[0].At.Reach * 2 - 34, step = team.Length > 1 ? Math.Min(44, room / (team.Length - 1)) : 0;
            for (int i = 1; i < team.Length; i++) Also(Walk(team[i], side * (team[0].At.Reach - 34 - step * i), 70));
            yield return Walk(team[0], side * (team[0].At.Reach - 34), 70);
            yield return Wait(0.5);
            foreach (var x in team) x.Face = side;
        }
        yield return Both(Line(ours, way), Line(theirs, -way));
        var fortA = Enter(new Actor(26, 17, 14, Draw.Fort), way * (a.At.Reach - 6), -17, a.At);
        var fortB = Enter(new Actor(26, 17, 14, Draw.Fort), -way * (b.At.Reach - 6), -17, b.At);
        yield return Both(Rise(fortA), Rise(fortB));
        Say(a, "!", Red);
        Say(b, "!", Red);

        int Full(Animal[] team) => Math.Min(9, team[0].Lives + 2 * (team.Length - 1));
        var lives = new Dictionary<Animal[], int> { [ours] = Full(ours), [theirs] = Full(theirs) };
        var signs = new Dictionary<Animal[], Sign> { [ours] = Enter(new Sign(""), at: a.At), [theirs] = Enter(new Sign(""), at: b.At) };
        void Score() { foreach (var (team, sign) in signs) sign.Text = $"{team[0].Name}{(team.Length > 1 ? " وفريقه" : "")}  {new string('♥', lives[team])}{new string('♡', Full(team) - lives[team])}"; }
        IEnumerator Keep() { while (true) { foreach (var (team, sign) in signs) Follow(sign, team[0]); yield return null; } }
        Score();
        Also(Keep());
        yield return Wait(0.6);

        // Both throw at will until one runs out of lives.
        yield return Both(Attack(ours, theirs), Attack(theirs, ours));
        var (winners, losers) = lives[ours] > 0 ? (ours, theirs) : (theirs, ours);
        losers[0].Hold(Draw.WhiteFlag);
        yield return Wait(0.5);
        var clothes = winners[0].Outfit;
        winners[0].Dress(Draw.Crown);
        for (int i = 0; i < 2; i++)
        {
            Burst(winners[0], 12, 110, Pink, Amber, Green, Blue);
            foreach (var x in winners[1..]) Also(Jump(x, 110));
            yield return Jump(winners[0], 130, flip: true);
        }
        yield return Wait(0.5);
        // No hard feelings.
        losers[0].Hold(null);
        for (int i = 0; i < 3; i++) { Say(Pick(winners), "♥", Pink); yield return Wait(0.3); Say(Pick(losers), "♥", Pink); yield return Wait(0.4); }
        Also(Sink(fortA));
        yield return Sink(fortB);
        winners[0].Dress(clothes);

        IEnumerator Attack(Animal[] from, Animal[] to)
        {
            yield return Wait(R(0, 0.5));
            while (lives[ours] > 0 && lives[theirs] > 0)
            {
                yield return Throw(Pick(from), to);
                yield return Wait(R(0, 0.3));
            }
        }

        IEnumerator Throw(Animal from, Animal[] team)
        {
            var to = Pick(team);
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
            if (lives[ours] == 0 || lives[theirs] == 0) yield break; // it is over already
            if (hit)
            {
                lives[team]--;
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
