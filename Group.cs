using System.Collections;

namespace AttendanceIsland;

/// <summary>Scenes for all the animals that live on one platform.</summary>
public class Group(World world, Pet[] cast, Func<Group, IEnumerator> play) : Act(world, cast)
{
    public record Piece(string Name, int Weight, Func<Pet[], bool> Fits, Func<Group, IEnumerator> Play);

    public const string Moving = "تبديل البيوت";

    static Func<Pet[], bool> Has(params Species[] kinds) => cast => cast.Length > 1 && kinds.Any(k => cast.Any(p => p.Animal.Species == k));
    static readonly Func<Pet[], bool> Any = cast => cast.Length > 1;

    public static readonly Piece[] Pieces =
    [
        new("عرض لوحده", 5, Any, g => g.Star(null)),
        new("مطاردة", 3, Any, g => g.Race()),
        new("تمرير الكورة", 3, Any, g => g.Volley()),
        new(Moving, 2, Any, g => g.Move(null, null)),
        new("نوم جماعي", 2, Any, g => g.Cuddle()),
        new("خناقة على لعبة", 3, Any, g => g.Fight()),
        new("هرم الحيوانات", 3, Any, g => g.Pyramid()),
        new("رقصة جماعية", 3, Any, g => g.Party()),
        new("زئير الأسد", 4, Has(Species.Lion), g => g.Roar()),
        new("زحليقة الزرافة", 4, Has(Species.Giraffe), g => g.Slide()),
        new("دش الفيل", 4, Has(Species.Elephant), g => g.Shower()),
        new("قشرة الموز", 4, Has(Species.Monkey), g => g.Slip()),
    ];

    readonly Animal[] all = [.. cast.Select(p => p.Animal)];

    protected override IEnumerator Play()
    {
        yield return play(this);
        foreach (var x in all) { x.Sleeping = false; x.Angle = 0; }
        yield return Back(Cast);
    }

    Pet The(Species kind) => Cast.First(p => p.Animal.Species == kind);
    Animal[] But(params Animal[] who) => [.. all.Except(who)];

    /// <summary>In a row with weapons and helmets, only to look at. Now and then they turn round. It never ends.</summary>
    public IEnumerator Arms(Weapon weapon, Finish finish)
    {
        for (int i = 0; i < all.Length; i++)
        {
            // Wider apart than they live, so that no weapon lies over a neighbour.
            (all[i].Free, all[i].X) = (true, (i - (all.Length - 1) / 2.0) * 105);
            Costume(all[i], Draw.Helmet);
            all[i].Hold(Armory.Of(weapon, all[i].Species, finish).Weapon);
        }
        for (double face = 1; ; face = -face)
        {
            foreach (var x in all) x.Face = face;
            yield return Wait(6);
        }
    }

    /// <summary>One performs a big scene, the others watch from the side.</summary>
    public IEnumerator Star(Func<IEnumerator>? scene)
    {
        var star = scene is null ? Pick(Cast) : Cast[0];
        yield return Aside(Cast.Where(p => p != star));
        Tag(star.Animal);
        star.Play(scene ?? Pick(star.Scenes).Play);
        Also(Cheer(But(star.Animal)));
        while (star.Perform()) yield return null;
        star.ClearStage();
        foreach (var x in But(star.Animal)) Say(x, "♥", Pink);
        yield return Wait(0.6);
    }

    /// <summary>Two pack their things and trade places. For good, so it is remembered.</summary>
    public IEnumerator Move(Pet? one, Pet? two)
    {
        one ??= Pick(Cast);
        two ??= Pick(Cast.Where(p => p != one).ToArray());
        Animal a = one.Animal, b = two.Animal;
        yield return Aside(Cast.Where(p => p != one && p != two));
        Tag(a);
        Tag(b);
        yield return Both(Walk(a, one.Door, 60), Walk(b, two.Door, 60));
        (a.Face, b.Face) = (Way(a, b), Way(b, a));
        Say(a, "?", Blue);
        yield return Wait(0.6);
        Say(b, "♥", Pink);
        yield return Both(Jump(a, 90), Jump(b, 90));
        a.Hold(Draw.Bundle);
        b.Hold(Draw.Bundle);
        yield return Both(Walk(a, two.Lane, 50), Walk(b, one.Lane, 50));
        yield return Settle(one, two);
    }

    IEnumerator Race()
    {
        // A cat after a mouse, when there are both.
        var runner = Cast.FirstOrDefault(p => p.Animal.Species == Species.Mouse)?.Animal ?? Pick(all);
        var hunter = But(runner).FirstOrDefault(x => x.Species is Species.Cat or Species.Lion) ?? Pick(But(runner));
        yield return Aside(Cast.Where(p => p.Animal != runner && p.Animal != hunter));
        Also(Cheer(But(runner, hunter)));
        Say(hunter, "!", Amber);
        yield return Jump(hunter, 90);
        yield return Chase(runner, hunter, 4, 105);
        // Caught, and it was only a game.
        yield return Walk(hunter, runner.X - Math.Sign(runner.X - hunter.X) * 34, 90);
        runner.Face = Math.Sign(hunter.X - runner.X);
        for (int i = 0; i < 2; i++) { Say(hunter, "♥", Pink); yield return Wait(0.4); Say(runner, "هههه", Amber); yield return Jump(runner, 80); }
    }

    IEnumerator Volley()
    {
        yield return Spread(all, 0, Here.Reach - 6);
        yield return PassBall(all);
    }

    IEnumerator Cuddle()
    {
        yield return Spread(all, 0, 15 * (all.Length - 1));
        foreach (var x in all) { x.Face = x.X > 0 ? -1 : 1; x.Sleeping = true; }
        for (double t = 0; t < 7; t += 0.9) { Say(Pick(all), Pick("z", "Z", "zz"), Blue); yield return Wait(0.9); }
        // Somebody snores.
        var loud = Pick(all);
        Emit(Letters("خخخخخ", 15, Amber), loud.X - 14, loud.Tall + 16, 0, 5, 1.4, 0, loud.At);
        yield return Wait(0.7);
        foreach (var x in But(loud)) { x.Sleeping = false; Say(x, "!", Red); x.Vy = Spring(x, 90); x.Face = Math.Sign(loud.X - x.X); }
        yield return Wait(1.2);
        loud.Sleeping = false;
        Say(loud, "?", Blue);
        yield return Wait(0.8);
    }

    IEnumerator Fight()
    {
        var one = Pick(all);
        var two = Pick(But(one));
        yield return Aside(Cast.Where(p => p.Animal != one && p.Animal != two));
        if (one.X > two.X) (one, two) = (two, one);
        yield return Both(Walk(one, -30, 60), Walk(two, 30, 60));
        (one.Face, two.Face) = (1, -1);
        var toy = Enter(one.Snack(), 0, 40);
        while (toy.InAir) yield return null;
        Say(one, "!", Red);
        Say(two, "!", Red);
        // Tug of war, then a cloud of dust.
        for (double t = 0; t < 2.4; t += dt)
        {
            double pull = Math.Sin(t * 5) * 9;
            (toy.X, one.X, two.X) = (pull, pull - 28, pull + 28);
            (one.Angle, two.Angle) = (-8 + Math.Sin(t * 30) * 3, 8 - Math.Sin(t * 30) * 3);
            if (Chance(6)) Say(Pick(one, two), Pick("بتاعتي", "هات"), Amber);
            yield return null;
        }
        toy.Art.Opacity = 0;
        for (double t = 0; t < 1.8; t += dt)
        {
            (one.X, two.X) = (Math.Sin(t * 19) * 13, -Math.Sin(t * 23) * 13);
            (one.Angle, two.Angle) = (Math.Sin(t * 31) * 34, Math.Cos(t * 27) * 34);
            Dot(R(-26, 26), R(2, 34), R(-30, 30), R(-10, 30), R(8, 15), Pick("#D3D1C7", "#F1EFE8", "#B4B2A9"), 0.45);
            if (Chance(9)) Emit(Letters(Pick("★", "✦", "!"), 13, Pick(Amber, Red)), R(-30, 20), R(26, 50), R(-30, 30), 20, 0.8);
            yield return null;
        }
        (one.Angle, two.Angle) = (0, 0);
        Also(Walk(two, 34, 90));
        yield return Walk(one, -34, 90);
        yield return Wait(0.4);
        (one.Face, two.Face) = (1, -1);
        // It broke in two: one each.
        toy.Art.Opacity = 1;
        toy.X = -12;
        toy.Size = 0.7;
        var half = Enter(one.Snack(), 12);
        half.Size = 0.7;
        Say(one, "?", Blue);
        yield return Wait(0.7);
        yield return Both(Eat(one, toy), Eat(two, half));
        Say(one, "♥", Pink);
        Say(two, "♥", Pink);
        yield return Wait(0.8);
    }

    IEnumerator Pyramid()
    {
        // The lightest looking one goes up, as far as the screen allows.
        var top = all.OrderBy(x => x.Tall).ThenBy(x => x.Species is Species.Elephant or Species.Lion ? 1 : 0).First();
        var below = But(top);
        yield return Spread(below, 0, 19 * (below.Length - 1));
        double middle = below.Length % 2 == 1 ? below.OrderBy(x => Math.Abs(x.X)).First().X : 0;
        var under = below.OrderBy(x => Math.Abs(x.X - middle)).First();
        double up = Math.Min(under.Tall - 10, Here.Headroom - top.Tall - 2);
        foreach (var x in below) x.Face = 1;
        yield return Fly(top, world.Row(Here, middle), up, 0.7, 30);
        top.Face = 1;
        Say(top, "♪", Green);
        for (double t = 0, wild = 1; t < 4; t += dt, wild += dt * 0.5)
        {
            top.Angle = Math.Sin(t * 5) * 4 * wild;
            top.X = middle + Math.Sin(t * 5) * 1.6 * wild;
            foreach (var x in below) x.Angle = Math.Sin(t * 5 + x.X) * 1.5 * wild;
            if (Chance(3)) Twinkle(top);
            yield return null;
        }
        Say(top, "!", Red);
        foreach (var x in below) x.Angle = 0;
        yield return Fly(top, world.Row(Here, Math.Clamp(middle + 40, -Here.Reach, Here.Reach)), 0, 0.5, 20, 360);
        Land(top);
        for (int i = 0; i < 10; i++) Dot(top.X + R(-14, 14), 3, R(-40, 40), R(5, 30), R(5, 9), Pick("#D3D1C7", "#F1EFE8"), 0.6);
        foreach (var x in below) { Say(x, Pick("هههه", "♥"), Pick(Amber, Pink)); x.Vy = Spring(x, 80); }
        yield return Shake(top, 0.5, 10, 30);
        yield return Wait(0.5);
    }

    IEnumerator Party()
    {
        yield return Spread(all, 0, Here.Reach - 6);
        var lamp = Enter(new Actor(18, 18, 22, Draw.DiscoBall) { Free = true, Floating = true }, 0, Here.Headroom);
        double hang = Math.Min(Here.Headroom - 20, 96);
        for (; lamp.Y > hang; lamp.Y -= 60 * dt) yield return null;
        Also(Lights());
        yield return Dance(all, 6);
        foreach (var x in all) Also(Jump(x, 125, flip: true));
        yield return Wait(1.2);
        for (; lamp.Y < Here.Headroom; lamp.Y += 80 * dt) yield return null;
        Exit(lamp);

        IEnumerator Lights() { for (double t = 0; t < 6; t += 0.12) { Dot(R(-Here.Reach, Here.Reach), R(4, 56), 0, 0, R(5, 9), "#99" + Pick(Pink, Amber, Blue, Green)[1..], 0.5); yield return Wait(0.12); } }
    }

    // ---- When somebody special lives here ----

    IEnumerator Roar()
    {
        var lion = The(Species.Lion).Animal;
        yield return Walk(lion, 0, 45);
        lion.Face = 1;
        yield return Shake(lion, 0.7, 5, 20);
        Also(Grow(lion, 1, 1.18, 0.25));
        lion.Puff = 1.25;
        Emit(Letters("زئيييير!", 20, Amber), -34, lion.Tall + 20, 0, 5, 1.6);
        foreach (var x in But(lion)) { x.Face = Math.Sign(lion.X - x.X); Say(x, "!", Red); Also(Hide(x)); }
        for (double t = 0; t < 1.5; t += dt)
        {
            lion.Angle = Math.Sin(t * 50) * 3;
            if (Chance(40)) Dot(lion.X + 24, 30, R(30, 90), R(-15, 25), 3, "#D3D1C7", 0.6);
            yield return null;
        }
        lion.Angle = 0;
        lion.Puff = 1;
        yield return Grow(lion, 1.18, 1, 0.3);
        yield return Wait(0.6);
        // He only wanted to say good morning.
        lion.Face = -1;
        Say(lion, "?", Blue);
        yield return Wait(1.4);
        Say(lion, "♥", Pink);
        yield return Wait(2);

        IEnumerator Hide(Animal x)
        {
            yield return Wait(0.35);
            x.Floating = true;
            for (; x.Y > -34; x.Y -= 150 * dt) yield return null;
            yield return Wait(R(2, 3)); // only the ears show
            for (; x.Y < 0; x.Y += 50 * dt) yield return null;
            Land(x);
            Say(x, "♥", Pink);
        }
    }

    IEnumerator Slide()
    {
        var giraffe = The(Species.Giraffe).Animal;
        yield return Walk(giraffe, 0, 45);
        giraffe.Face = 1;
        foreach (var x in But(giraffe).Concat(But(giraffe)))
        {
            // Up behind her, and down along the neck.
            yield return Walk(x, -44, 85);
            double up = Math.Min(giraffe.Tall - 12, Here.Headroom - x.Tall - 2);
            yield return Fly(x, world.Row(Here, 14), up, 0.6, 24);
            Say(x, "هيييه", Green);
            for (double t = 0; t < 0.6; t += dt)
            {
                double part = t / 0.6;
                (x.X, x.Y, x.Angle) = (14 - 50 * part, up * (1 - part * part), -24);
                yield return null;
            }
            Land(x);
            for (int i = 0; i < 5; i++) Dot(x.X, 2, R(-40, 10), R(5, 25), 4, "#D3D1C7", 0.5);
            Also(Walk(x, -Here.Reach + 10 * Array.IndexOf(all, x), 85));
        }
        Say(giraffe, "♥", Pink);
        yield return Wait(0.6);
    }

    IEnumerator Shower()
    {
        var elephant = The(Species.Elephant).Animal;
        yield return Walk(elephant, -Here.Reach + 10, 45);
        elephant.Face = 1;
        yield return Shake(elephant, 0.8, 4, 14);
        Say(elephant, "♪", Blue);
        for (double t = 0; t < 4; t += dt)
        {
            for (int i = 0; i < 2; i++) Dot(elephant.X + 26, 30, R(40, 190), R(60, 110), R(2.5, 4), Pick("#378ADD", "#85B7EB"), 1.1, 230);
            foreach (var x in But(elephant))
            {
                x.Angle = Math.Sin(t * 26 + x.X) * 6;
                if (!x.InAir && Chance(4)) { x.Vy = Spring(x, 80); Say(x, x.Species == Species.Cat ? "لا!" : Pick("♥", "♪"), x.Species == Species.Cat ? Red : Pink); }
            }
            yield return null;
        }
        // And everyone shakes it off.
        for (double t = 0; t < 0.9; t += dt)
        {
            foreach (var x in But(elephant)) { x.Angle = Math.Sin(t * 45) * 9; Dot(x.X, 18, R(-90, 90), R(20, 90), 2.5, "#378ADD", 0.5, 300); }
            yield return null;
        }
        foreach (var x in all) x.Angle = 0;
        yield return Wait(0.5);
    }

    IEnumerator Slip()
    {
        var monkey = The(Species.Monkey).Animal;
        var victim = Pick(But(monkey));
        yield return Aside(Cast.Where(p => p.Animal != monkey && p.Animal != victim));
        Also(Walk(victim, Here.Reach, 60));
        yield return Walk(monkey, -24, 60);
        monkey.Face = 1;
        yield return Eat(monkey, Enter(new Actor(18, 12, 15, Draw.Banana), 2));
        var peel = Enter(new Actor(16, 9, 15, Draw.Peel), monkey.X + 14, 20);
        yield return Jump(peel, 60, 14);
        Also(Walk(monkey, -Here.Reach + 4, 60));
        yield return Wait(0.8);
        monkey.Face = 1;
        Say(monkey, "♪", Green);
        yield return Walk(victim, 18, 75);
        Say(victim, "!", Red);
        Also(Jump(peel, 90, -20));
        yield return Fly(victim, world.Row(Here, -22), 0, 0.9, 26, -720);
        Land(victim);
        for (int i = 0; i < 6; i++) Emit(Letters("★", 11, Amber), victim.X + R(-16, 12), R(30, 48), R(-20, 20), 10, 0.9);
        Say(monkey, "هههه", Amber);
        yield return Jump(monkey, 110, flip: true);
        yield return Shake(victim, 0.6, 9, 22);
        Say(victim, "هههه", Amber);
        yield return Wait(0.8);
        yield return Sink(peel);
    }
}
