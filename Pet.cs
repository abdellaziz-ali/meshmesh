using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AttendanceIsland;

/// <summary>One animal living its life on one platform.</summary>
public partial class Pet : Director
{
    public readonly Animal Animal;
    /// <summary>What the user chose for it.</summary>
    public readonly PetConfig Choice;
    public readonly Dwelling House;
    public Spot Home { get; private set; }
    /// <summary>Its place among the animals that live here, and how many they are.</summary>
    public int Index { get; private set; }
    public int Mates { get; private set; }
    public readonly (string Name, Func<IEnumerator> Play)[] Scenes;

    Mood mood;
    string? notice; // held up over the head while excited
    int lastScene = -1, outfitScenes;

    public Pet(World world, Animal cat, PetConfig choice, Spot home, int index, int mates) : base(world)
    {
        (Animal, Choice, Home, Index, Mates) = (cat, choice, home, index, mates);
        House = new Dwelling(cat.Species);
        Scenes =
        [
            (ToyName, Toy),
            ("حمّام", Bath), ("لعب مع صاحب", Friend), ("مطاردة الفار", MouseChase), ("تسوّق", Shopping),
            ("صيد سمك", Fishing), ("شغل", Work), ("سكيت بورد", Skate), ("سحر", Magic), ("جيتار", Guitar),
            ("كورة", Football), ("بلالين", Balloons), ("زرع وردة", Garden),
            ("يدخل بيته", () => Indoors(8)),
        ];
        world.Add(cat);
        cat.Art.Cursor = Cursors.Hand;
        cat.Art.MouseLeftButtonUp += (_, _) => Poke();
        House.Art.Cursor = Cursors.Hand;
        House.Art.MouseLeftButtonUp += (_, _) => Knock();
        cat.Art.ContextMenu = House.Art.ContextMenu = home.Island.ContextMenu;
    }

    Animal cat => Animal;
    double Reach => cat.At.Reach;
    bool Alone => Mates == 1;
    /// <summary>The middle of its own part of the platform, and how far it may go to each side.</summary>
    public double Lane => Alone ? 0 : Reach * ((2 * Index + 1.0) / Mates - 1);
    /// <summary>Where its home stands: beside its place, so that both can be seen.</summary>
    public double Door => Alone ? -Reach * 0.62 : Lane - 20;
    double Span => Alone ? Reach : Math.Max(4, Reach / Mates - 14);
    protected override Spot Here => cat.At;

    /// <summary>Nothing moves fast now, so the clock may slow down.</summary>
    public bool Calm { get; private set; }
    /// <summary>Done with its own scene and ready for a joint one.</summary>
    public bool Waiting { get; private set; }

    public void Step(bool wanted)
    {
        if (Advance()) return;
        if (wanted && mood != Mood.Alert) { Waiting = Calm = true; return; }
        Run(Next());
    }

    public void Play(Func<IEnumerator> scene) => Run(scene());
    /// <summary>One frame of what it was asked to play, while a shared scene directs it. False when it is over.</summary>
    public bool Perform() => Advance();

    public void Feel(Mood now, string? text)
    {
        (mood, notice) = (now, text);
        if (cat.Free || mood != Mood.Normal && cat.At != Home) Settle(goHome: true);
        Run(mood == Mood.Normal ? Sit(1) : Excited());
    }

    public void Rest(bool away)
    {
        if (cat.Free) Settle(goHome: true); // it was in the air
        Run(Sit(1));
        cat.Sleeping = away;
        if (away) cat.Y = cat.Vy = 0;
    }

    /// <summary>Back to normal life after a joint scene, wherever it stopped.</summary>
    public void Settle(bool goHome = false)
    {
        bool lost = cat.Free || cat.At != Home && (goHome || !world.Roaming);
        ClearStage();
        if (lost)
        {
            Poof(cat);
            (cat.At, cat.X) = (Home, Lane);
        }
        Land(cat);
        Run(Sit(1));
    }

    void Poke()
    {
        if (cat.Free) return; // on a journey
        Say(cat, cat.Voice, Pink);
        if (world.Busy(this)) return; // a shared scene moves it, and what it holds and wears belongs to that
        Run(Jump(cat, 132, flip: Chance(50)));
        Tag(cat, 1.5);
    }

    /// <summary>At home it goes in, or comes out when it is inside.</summary>
    void Knock()
    {
        if (cat.Free || world.Busy(this) || cat.At != Home || mood != Mood.Normal) return;
        if (House.Lived) Poke(); else Run(Indoors(8));
    }

    /// <summary>These two trade places, on one platform or between two.</summary>
    public static void Exchange(Pet a, Pet b)
    {
        (a.Home, a.Index, a.Mates, b.Home, b.Index, b.Mates) = (b.Home, b.Index, b.Mates, a.Home, a.Index, a.Mates);
        foreach (var p in new[] { a, b }) p.Animal.Art.ContextMenu = p.House.Art.ContextMenu = p.Home.Island.ContextMenu;
    }

    public override void ClearStage()
    {
        base.ClearStage();
        House.Lived = false;
        cat.Hold(null);
        cat.Floor = cat.Angle = 0;
        cat.Y = Math.Max(0, cat.Y);
        cat.Art.Opacity = 1;
        cat.Puff = 1;
        cat.Floating = cat.Airborne = cat.Sleeping = Calm = Waiting = false;
    }

    // ---- Everyday life ----

    IEnumerator Next()
    {
        ChangeClothes();
        if (mood != Mood.Normal) return Excited();
        if (!Alone && Math.Abs(cat.X - Lane) > Span + 2) return Walk(cat, Lane, 45);
        if (cat.At == Home && Home.Weather.Now != Sky.Clear && Chance(Alone ? 30 : 22)) return Home.Weather.Now is Sky.Rain or Sky.Storm or Sky.Snow or Sky.Night && Chance(35) ? Indoors(R(8, 14)) : Outside(Home.Weather.Now);
        if (Chance(14)) return Toy();
        // The big scenes need the whole platform. With others around they are shows: see Group.
        if (Alone && Chance(32))
        {
            int pick;
            do pick = Random.Shared.Next(Scenes.Length); while (pick == lastScene);
            lastScene = pick;
            if (outfitScenes > 0 && --outfitScenes == 0) cat.Dress(null);
            return Scenes[pick].Play();
        }
        return Random.Shared.Next(100) switch
        {
            < 25 => Walk(cat, Lane + R(-Span, Span), 34),
            < 40 => Hops(),
            < 50 => Jump(cat, 132, flip: true),
            < 85 => Sit(R(2, 5)),
            _ => cat.At == Home && Chance(60) ? Indoors(R(7, 14)) : Nap(R(6, 12)),
        };
    }

    IEnumerator Excited()
    {
        if (notice is not null) Also(HoldUp(Enter(new Sign(notice, 300))));
        Say(cat, mood == Mood.Alert ? "!" : "♥", mood == Mood.Alert ? Amber : Pink);
        yield return Jump(cat, 125, Math.Clamp(cat.X + R(-40, 40), Lane - Span, Lane + Span), mood == Mood.Party && Chance(50));
        yield return Wait(0.25);
    }

    IEnumerator HoldUp(Actor sign)
    {
        while (true) { Follow(sign, cat); yield return null; }
    }

    IEnumerator Hops()
    {
        double way = cat.X > Lane ? -1 : 1;
        for (int i = 0; i < 3; i++) yield return Jump(cat, R(85, 120), Math.Clamp(cat.X + way * 28, Lane - Span, Lane + Span));
    }

    IEnumerator Sit(double seconds)
    {
        Calm = true;
        yield return Wait(seconds);
    }

    IEnumerator Nap(double seconds)
    {
        cat.Sleeping = Calm = true;
        for (double t = 0; t < seconds; t += 2) { Say(cat, "z", Blue); yield return Wait(2); }
    }

    /// <summary>Into its home. Only its eyes can be seen, until it falls asleep.</summary>
    IEnumerator Indoors(double seconds)
    {
        if (cat.At != Home) { yield return Sit(1); yield break; }
        yield return Walk(cat, Door, 40);
        while (cat.InAir) yield return null;
        for (; cat.Art.Opacity > 0; cat.Art.Opacity -= 4 * dt) yield return null;
        cat.Art.Opacity = 0;
        House.Lived = Calm = true;
        double blink = 1.2, snore = seconds * 0.45;
        for (double t = 0; t < seconds; t += dt)
        {
            bool asleep = t > seconds * 0.4 && t < seconds * 0.85;
            blink -= dt;
            House.Shut = asleep || blink < 0.15;
            if (blink < 0) blink = R(1.4, 3.5);
            if (asleep && (snore -= dt) < 0) { snore = 1.8; Emit(Letters("z", 13, Blue), cat.X + 8, 44, 5, 9, 1.4); }
            yield return null;
        }
        House.Lived = Calm = false;
        for (; cat.Art.Opacity < 1; cat.Art.Opacity += 5 * dt) yield return null;
        cat.Art.Opacity = 1;
        yield return Jump(cat, 110, Lane);
        Say(cat, Pick("♪", "♥"), Pick(Green, Pink));
    }

    // ---- Scenes ----

    IEnumerator Bath()
    {
        cat.Dress(null);
        outfitScenes = 0;
        double spot = cat.X > 0 ? -Reach * 0.4 : Reach * 0.4;
        var tub = Enter(new Actor(52, 15, 20, Draw.Tub), spot, -20);
        yield return Rise(tub);
        yield return Walk(cat, spot - Math.Sign(spot - cat.X) * 44, 45);
        cat.Hold(Draw.ShowerCap);
        yield return Wait(0.5);
        cat.Floor = 6;
        yield return Jump(cat, 125, spot);
        for (int i = 0; i < 12; i++) Dot(spot + R(-22, 22), 16, R(-45, 45), R(50, 110), 3, "#378ADD", 1, 300);

        var duck = Enter(new Actor(13, 10, 19, Draw.Duck), spot + 17 * -cat.Face, 10);
        duck.Floor = 10;
        double bubble = 0, note = 1;
        for (double t = 0; t < 6; t += dt)
        {
            cat.Angle = Math.Sin(t * 7) * 6;
            duck.Angle = Math.Sin(t * 3) * 10;
            duck.Y = duck.Floor = 10 + Math.Sin(t * 4) * 1.2;
            if ((bubble -= dt) < 0) { bubble = 0.22; Dot(spot + R(-24, 20), 18, R(-6, 6), R(12, 26), R(3, 8), Blue, R(0.9, 1.6), 0, true); }
            if ((note -= dt) < 0) { note = 1.4; Say(cat, "♪", Pink); }
            yield return null;
        }
        cat.Hold(null);
        cat.Floor = 0;
        yield return Jump(cat, 130, spot + (spot > 0 ? -44 : 44));
        Also(Sink(tub));
        Also(Sink(duck));
        for (double t = 0; t < 1; t += dt)
        {
            cat.Angle = Math.Sin(t * 45) * 9;
            Dot(cat.X, 16, R(-90, 90), R(20, 90), 2.5, "#378ADD", 0.7, 300);
            yield return null;
        }
        cat.Angle = 0;
        for (int i = 0; i < 3; i++) { Twinkle(cat); yield return Wait(0.2); }
        yield return Wait(1);
    }

    IEnumerator Friend()
    {
        double edge = cat.X > 0 ? -Reach : Reach;
        var friend = Enter(new Animal(Pick(Enum.GetValues<Species>()), 3, ""), edge, -30);
        friend.Face = -Math.Sign(edge);
        yield return Rise(friend);
        cat.Face = Math.Sign(edge);
        yield return PlayTogether(cat, friend);
        yield return Walk(friend, Reach, 50);
        yield return Sink(friend);
        yield return Wait(1);
    }

    IEnumerator MouseChase()
    {
        double edge = cat.X > 0 ? -Reach : Reach;
        var mouse = Enter(new Actor(20, 12, 12, c => { Draw.Mouse(c); var bite = new Canvas(); Draw.Cheese(bite); c.Put(bite, 18, 3); }), edge, -14);
        mouse.Face = -Math.Sign(edge);
        yield return Rise(mouse);
        cat.Face = Math.Sign(edge);
        yield return Wait(0.6);
        Say(cat, "!", Amber);
        yield return Jump(cat, 90);
        yield return Chase(mouse, cat, 4, 105);

        if (Chance(50))
        {
            // It gets away.
            yield return Sink(mouse);
            yield return Walk(cat, cat.X + cat.Face * 14, 40);
            for (int i = 0; i < 3; i++) { cat.Face = -cat.Face; Say(cat, "?", Blue); yield return Wait(0.7); }
            yield break;
        }
        // It has had enough.
        mouse.Face = Math.Sign(cat.X - mouse.X);
        Say(mouse, "!", "#E24B4A");
        for (; mouse.Size < 2.6; mouse.Size += 2.2 * dt) { mouse.Angle = Math.Sin(clock * 50) * 4; yield return null; }
        mouse.Angle = 0;
        Say(cat, "!", "#E24B4A");
        yield return Jump(cat, 120);
        yield return Chase(cat, mouse, 2, 110);
        for (; mouse.Size > 1; mouse.Size -= 2.5 * dt) yield return null;
        mouse.Size = 1;
        yield return Walk(mouse, cat.X > 0 ? cat.X - 34 : cat.X + 34, 60);
        mouse.Face = Math.Sign(cat.X - mouse.X);
        cat.Face = -mouse.Face;
        for (int i = 0; i < 2; i++) { Say(mouse, "♥", Pink); yield return Wait(0.4); Say(cat, "♥", Pink); yield return Wait(0.6); }
        yield return Sink(mouse);
    }

    IEnumerator Shopping()
    {
        double edge = cat.X > 0 ? -Reach + 4 : Reach - 4;
        var shop = Enter(new Actor(52, 44, 5, Draw.Shop), edge, -46);
        yield return Rise(shop);
        Say(cat, "♪", Green);
        double door = edge + 9;
        yield return Walk(cat, door, 45);
        for (; cat.Art.Opacity > 0; cat.Art.Opacity -= 5 * dt) yield return null;
        for (int i = 0; i < 4; i++)
        {
            Also(Shake(shop, 0.25, 2, 40));
            Emit(new TextBlock { Text = "$", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Draw.Paint("#639922") }, edge + R(-18, 8), 46, R(-5, 5), 10, 0.9);
            yield return Wait(0.55);
        }
        cat.Hold(Draw.Bag);
        cat.Art.Opacity = 1;
        yield return Walk(cat, -Math.Sign(edge) * Reach * 0.4, 38);
        Also(Sink(shop));
        yield return Wait(0.5);
        cat.Hold(null);
        if (Chance(50))
        {
            Action<Canvas> look = Chance(50) ? Draw.Shades : Draw.TopHat;
            cat.Dress(look);
            outfitScenes = 3;
            yield return Jump(cat, 132, flip: true);
            for (int i = 0; i < 3; i++) { Twinkle(cat); cat.Face = -cat.Face; yield return Wait(0.6); }
        }
        else yield return Eat(cat, Enter(cat.Snack(), cat.X + cat.Face * 26));
        yield return Wait(1);
    }

    IEnumerator Fishing()
    {
        double edge = cat.X > 0 ? 1 : -1;
        yield return Walk(cat, edge * (Reach - 22), 42);
        cat.Face = edge;
        cat.Hold(Draw.Rod);
        for (double t = 0; t < R(3, 5); t += 1.3) { Say(cat, "♪", Blue); yield return Wait(1.3); }
        Say(cat, "!", Amber);
        double hook = cat.X + edge * 26;
        for (double t = 0; t < 1.2; t += dt)
        {
            cat.Angle = -edge * 6 + Math.Sin(t * 40) * 4;
            if (Chance(40)) Dot(hook, 1, R(-30, 30), R(40, 90), 2.5, "#378ADD", 0.6, 300);
            yield return null;
        }
        cat.Angle = 0;
        var fish = Enter(new Actor(16, 9, 15, Draw.Fish), hook, 0);
        fish.Face = edge;
        cat.Hold(null);
        yield return Jump(fish, 160, cat.X + edge * 24, flip: true);
        fish.Face = edge;
        yield return Jump(cat, 90);
        yield return Eat(cat, fish);
    }

    IEnumerator Work()
    {
        cat.Dress(null);
        outfitScenes = 0;
        yield return Walk(cat, -14, 40);
        cat.Face = 1;
        var laptop = Enter(new Actor(20, 13, 15, Draw.Laptop), 18, -15);
        var mug = Enter(new Actor(10, 8, 15, Draw.Mug), 40, -10);
        Also(Rise(mug));
        yield return Rise(laptop);
        cat.Hold(Draw.Glasses);
        double key = 0, steam = 0;
        for (double t = 0; t < 7; t += dt)
        {
            cat.Angle = Math.Sin(t * 22) * 2;
            if ((key -= dt) < 0)
            {
                key = 0.3;
                string[] keys = ["0", "1", "{", "}", ";", "#", "+"];
                Emit(new TextBlock { Text = keys[Random.Shared.Next(keys.Length)], FontSize = 10, Foreground = Draw.Paint("#1D9E75") }, laptop.X + R(-2, 8), 22, R(-8, 8), 14, 0.9);
            }
            if ((steam -= dt) < 0) { steam = 0.5; Dot(mug.X - 3, 12, R(-2, 2), 9, 3, "#B3B3B3", 0.9); }
            yield return null;
        }
        cat.Angle = 0;
        cat.Hold(null);
        yield return Nap(4); // meetings are tiring
        cat.Sleeping = Calm = false;
        Say(cat, "!", Amber);
        yield return Jump(cat, 125);
        Also(Sink(mug));
        yield return Sink(laptop);
    }

    IEnumerator Skate()
    {
        cat.Hold(Draw.Board);
        cat.Floor = cat.Y = 6;
        double way = cat.X > 0 ? -1 : 1;
        for (int i = 0; i < 4; i++, way = -way)
        {
            double goal = way * Reach;
            bool jumped = false;
            while (!Go(cat, goal, 115))
            {
                cat.Moving = false; // the board does the work
                if (!cat.InAir) cat.Angle = -cat.Face * 5;
                if (!cat.InAir && Chance(50)) Dot(cat.X - cat.Face * 16, 3, -cat.Face * 25, 8, 2, "#B3B3B3", 0.4);
                if (!jumped && Math.Abs(cat.X) < 20)
                {
                    jumped = true;
                    yield return Jump(cat, 118, Math.Clamp(cat.X + way * 45, -Reach, Reach), flip: i % 2 == 1);
                }
                yield return null;
            }
        }
        cat.Angle = 0;
        cat.Hold(null);
        cat.Floor = 0;
        Say(cat, "♥", Pink);
        yield return Jump(cat, 110);
    }

    IEnumerator Magic()
    {
        cat.Dress(Draw.TopHat);
        outfitScenes = 1;
        yield return Walk(cat, -30, 45);
        cat.Face = 1;
        cat.Hold(Draw.Wand);
        var hat = Enter(new Actor(26, 18, 15, Draw.MagicHat), 22, -18);
        yield return Rise(hat);
        for (double t = 0; t < 1.2; t += dt)
        {
            cat.Angle = Math.Sin(t * 14) * 7;
            if (Chance(45)) Dot(R(4, 34), R(22, 44), R(-10, 10), R(-30, 5), R(2, 4), Pick(Amber, Pink, Blue, Green), 0.7);
            yield return null;
        }
        cat.Angle = 0;
        Burst(hat, 12, 90, Amber, Pink, Blue);
        // The rabbit comes out of the hat, so it stands behind it.
        var rabbit = Enter(new Actor(20, 26, 12, Draw.Rabbit) { Floating = true }, 22, -8);
        for (; rabbit.Y < 12; rabbit.Y += 45 * dt) yield return null;
        Say(cat, "♪", Green);
        for (double t = 0; t < 1.6; t += dt) { rabbit.Angle = Math.Sin(t * 8) * 9; yield return null; }
        for (; rabbit.Y > -10; rabbit.Y -= 60 * dt) yield return null;
        Exit(rabbit);

        // For the last trick, the magician.
        yield return Shake(cat, 0.4, 8, 40);
        Poof(cat);
        cat.Art.Opacity = 0;
        yield return Wait(1);
        Say(hat, "?", Blue);
        yield return Wait(0.8);
        cat.X = Reach - 6;
        cat.Face = -1;
        Poof(cat);
        cat.Art.Opacity = 1;
        yield return Jump(cat, 125, flip: true);
        for (int i = 0; i < 4; i++) { Twinkle(cat); yield return Wait(0.2); }
        yield return Sink(hat);
    }

    IEnumerator Guitar()
    {
        yield return Walk(cat, 0, 45);
        cat.Face = 1;
        var left = Enter(new Actor(18, 26, 6, Draw.Speaker), -58, -26);
        var right = Enter(new Actor(18, 26, 6, Draw.Speaker), 58, -26);
        Also(Rise(left));
        yield return Rise(right);
        var clothes = cat.Outfit;
        cat.Dress(Draw.Shades);
        cat.Hold(Draw.Guitar);
        var fan = Enter(new Actor(20, 12, 15, Draw.Mouse), -34, -12);
        yield return Rise(fan);
        double note = 0;
        for (double t = 0; t < 7; t += dt)
        {
            double beat = Math.Abs(Math.Sin(t * 7));
            cat.Angle = Math.Sin(t * 7) * 8;
            left.Size = right.Size = 1 + beat * 0.08;
            if (!fan.InAir) { fan.Vy = 60; fan.Face = -fan.Face; }
            if (!cat.InAir && Chance(1)) cat.Vy = Spring(cat, 120);
            if ((note -= dt) < 0)
            {
                note = 0.28;
                var speaker = Pick(cat, left, right);
                Emit(Letters(Pick("♪", "♫", "♬"), R(11, 17), Pick(Pink, Amber, Blue, Green)), speaker.X + R(-8, 8), speaker.H + 10, R(-25, 25), R(10, 24), 1.1);
            }
            yield return null;
        }
        cat.Angle = 0;
        Say(fan, "♥", Pink);
        yield return Jump(cat, 132, flip: true);
        cat.Hold(null);
        cat.Dress(clothes);
        Also(Sink(left));
        Also(Sink(right));
        yield return Sink(fan);
    }

    IEnumerator Football()
    {
        double way = cat.X > 0 ? -1 : 1;
        var goal = Enter(new Actor(26, 34, 5, Draw.Goal), way * (Reach - 2), -34);
        goal.Face = way;
        yield return Rise(goal);
        for (int shot = 0; shot < 3; shot++)
        {
            yield return Walk(cat, -way * (Reach - 10), 60);
            cat.Face = way;
            var ball = Enter(new Actor(10, 10, 15, Draw.Football), cat.X + way * 40, 30);
            while (ball.InAir) yield return null;
            bool scores = shot != 1;
            yield return Walk(cat, ball.X - way * 18, 110);
            double from = ball.X;
            for (double t = 0; t < 0.5; t += dt)
            {
                ball.X = from + (goal.X - (scores ? 0 : way * 14) - from) * t / 0.5;
                ball.Y = 4 * 24 * t / 0.5 * (1 - t / 0.5) + (scores ? 6 : 30) * t / 0.5;
                ball.Floor = ball.Y;
                ball.Angle += way * 700 * dt;
                yield return null;
            }
            if (scores)
            {
                Also(Shake(goal, 0.4, 5, 40));
                Emit(Letters("جووول!", 14, Green), -20, 58, 0, 4, 1.4);
                Burst(ball, 12, 100, Pink, Amber, Green, Blue);
                ball.Floor = 0;
                yield return Jump(cat, 125, flip: true);
            }
            else
            {
                // Off the bar and onto the cat's head.
                Also(Shake(goal, 0.3, 4, 40));
                yield return Jump(ball, 60, cat.X);
                Say(cat, "آخ", Red);
                yield return Shake(cat, 0.5, 12, 30);
            }
            Exit(ball);
        }
        yield return Sink(goal);
    }

    IEnumerator Balloons()
    {
        yield return Walk(cat, 0, 45);
        Say(cat, "♪", Pink);
        cat.Hold(Draw.Balloons);
        yield return Wait(0.6);
        var spot = cat.At;
        // Out over the wider side of the screen and back again.
        double way = spot.Middle < spot.Area.Width / 2 ? 1 : -1;
        double room = (way > 0 ? spot.Area.Width - spot.Middle : spot.Middle) - 50, far = Math.Min(620, room);
        // Up when there is sky above, otherwise down in front of the screen.
        double sky = spot.Headroom - 80, height = sky > 40 ? Math.Min(110, sky) : Math.Max(-75, spot.Floor);
        cat.Free = cat.Floating = cat.Airborne = true;
        const double trip = 13;
        for (double t = 0; t < trip; t += dt)
        {
            double part = t / trip, out_ = Math.Sin(Math.PI * part), x = way * far * out_;
            if (Math.Abs(x - cat.X) > 0.3) cat.Face = Math.Sign(x - cat.X);
            cat.X = x;
            cat.Y = Math.Min(1, out_ * 3) * (height + Math.Sin(t * 1.9) * 9);
            cat.Angle = Math.Sin(t * 1.5) * 9;
            if (Chance(2)) Say(cat, Pick("♪", "♥"), Pick(Pink, Blue));
            yield return null;
        }
        Land(cat);
        cat.Hold(null);
        for (int i = 0; i < 14; i++) Dot(cat.X + R(-14, 14), 46, R(-70, 70), R(-50, 60), 3, Pick(Red, Amber, Blue), 0.6, 200);
        Say(cat, "!", Amber);
        yield return Jump(cat, 90);
    }

    IEnumerator Garden()
    {
        yield return Walk(cat, -26, 45);
        cat.Face = 1;
        var pot = Enter(new Actor(18, 13, 15, Draw.Pot), 22, -13);
        yield return Rise(pot);
        cat.Hold(Draw.WateringCan);
        var flower = Enter(new Actor(20, 34, 14, Draw.Flower), 22, 10);
        flower.Floor = 10;
        flower.Size = 0.05;
        Also(Grow(flower, 0.05, 1, 4));
        for (double t = 0; t < 4; t += dt)
        {
            cat.Angle = 5 + Math.Sin(t * 3) * 3;
            if (Chance(55)) Dot(R(14, 20), 20, R(-6, 10), -20, 2.5, "#378ADD", 0.4, 200);
            yield return null;
        }
        cat.Angle = 0;
        cat.Hold(null);
        Say(cat, "♥", Pink);
        var butterfly = Enter(new Actor(14, 11, 20, Draw.Butterfly) { Free = true, Floating = true }, Reach + 60, 50);
        for (double t = 0; t < 4; t += dt)
        {
            double near = Math.Min(1, t / 1.5);
            butterfly.X = (Reach + 60) * (1 - near) + 22 + Math.Sin(t * 3) * 26 * near;
            butterfly.Y = Math.Min(36 + Math.Sin(t * 5) * 7, cat.At.Headroom - 14);
            butterfly.Art.Opacity = near;
            ((System.Windows.Media.ScaleTransform)butterfly.Art.Children[0].RenderTransform).ScaleX = 0.35 + 0.65 * Math.Abs(Math.Sin(t * 14));
            if (t > 1.5 && !cat.InAir && Chance(6)) cat.Vy = Spring(cat, 100);
            yield return null;
        }
        Exit(butterfly);
        yield return Walk(cat, 2, 30);
        yield return Shake(cat, 0.8, 4, 12); // sniff
        Emit(Letters("عطسسس!", 13, Blue), -30, 56, 0, 4, 1.2);
        for (int i = 0; i < 10; i++) Dot(18, 14, R(30, 110), R(-10, 40), 2.5, Blue, 0.6, 120);
        for (int i = 0; i < 8; i++) Dot(22, 38, R(10, 90), R(0, 60), 5, Pink, 1.2, 90); // petals
        Exit(flower);
        yield return Jump(cat, 90, -30);
        cat.Face = 1;
        for (int i = 0; i < 2; i++) { Say(cat, "?", Blue); yield return Wait(0.7); }
        yield return Sink(pot);
    }
}
