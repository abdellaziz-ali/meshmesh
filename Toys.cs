using System.Collections;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>What each kind loves to play with, and what it does in each weather. All of it fits in the animal's own part of the platform.</summary>
public partial class Pet
{
    // Those that suit anybody. The others need a long neck, a trunk or a belly to slide on.
    static readonly Species[] Lent = [Species.Cat, Species.Dog, Species.Squirrel, Species.Mouse, Species.Rabbit, Species.Fox, Species.Panda, Species.Lion, Species.Monkey];

    Action<System.Windows.Controls.Canvas>? weatherWear;
    Sky wornIn;

    string ToyName => cat.Species switch
    {
        Species.Cat => "كورة الصوف", Species.Dog => "العضمة المدفونة", Species.Squirrel => "البندقة المستخبية", Species.Mouse => "قرص الجبنة",
        Species.Rabbit => "الجزرة العملاقة", Species.Fox => "الفراشة", Species.Panda => "عود البامبو", Species.Giraffe => "ورق الشجر",
        Species.Lion => "الطبلة", Species.Penguin => "السمكة والزحليقة", Species.Monkey => "الموزة", _ => "دش المية",
    };

    IEnumerator Toy() => ToyOf(Chance(85) ? cat.Species : Pick(Lent));

    IEnumerator ToyOf(Species owner) => owner switch
    {
        Species.Cat => Yarn(), Species.Dog => Bone(), Species.Squirrel => Acorn(), Species.Mouse => Cheese(), Species.Rabbit => Carrot(), Species.Fox => Butterfly(),
        Species.Panda => Bamboo(), Species.Giraffe => Tree(), Species.Lion => Drum(), Species.Penguin => BellySlide(), Species.Monkey => Banana(), _ => Water(),
    };

    /// <summary>A place in its own part of the platform.</summary>
    double Near(double x) => Math.Clamp(Lane + x, -Reach, Reach);

    IEnumerator Drop(Actor toy)
    {
        while (toy.InAir) yield return null;
        for (int i = 0; i < 4; i++) Dot(toy.X, 3, R(-30, 30), R(5, 25), 3, "#D3D1C7", 0.4);
    }

    /// <summary>Dirt flies while it digs.</summary>
    IEnumerator Dig(double seconds)
    {
        for (double t = 0; t < seconds; t += dt)
        {
            cat.Angle = 8 + Math.Sin(t * 34) * 5;
            if (Chance(50)) Dot(cat.X + cat.Face * 18, 3, -cat.Face * R(10, 70), R(40, 90), R(2.5, 4), Pick("#8A5A2C", "#B07A42"), 0.7, 260);
            yield return null;
        }
        cat.Angle = 0;
    }

    IEnumerator Yarn()
    {
        var ball = Enter(new Actor(15, 15, 16, Draw.Yarn), Near(22), Here.Headroom - 20);
        yield return Drop(ball);
        Say(cat, "!", Amber);
        for (int i = 0; i < 4; i++)
        {
            double way = ball.X > cat.X ? 1 : -1;
            yield return Walk(cat, ball.X - way * 18, 75);
            cat.Face = way;
            Also(Shake(cat, 0.3, 10, 26));
            yield return Jump(ball, 100, ball.X > Lane ? Near(-22) : Near(22), flip: true);
        }
        yield return Jump(cat, 100, ball.X);
        Exit(ball);
        cat.Hold(Draw.Tangle);
        Say(cat, "!", Red);
        for (int i = 0; i < 3; i++) { yield return Shake(cat, 0.6, 12, 32); cat.Face = -cat.Face; yield return Wait(0.3); }
        Say(cat, "?", Blue);
        yield return Wait(0.8);
        yield return Jump(cat, 125, flip: true);
        cat.Hold(null);
        ball = Enter(new Actor(15, 15, 16, Draw.Yarn), cat.X + cat.Face * 22, 20);
        yield return Drop(ball);
        Say(cat, "♥", Pink);
        yield return Wait(1);
        yield return Sink(ball);
    }

    IEnumerator Bone()
    {
        var bone = Enter(new Actor(18, 9, 9, Draw.Bone), Near(20), Here.Headroom - 20);
        yield return Drop(bone);
        Say(cat, "♥", Pink);
        yield return Jump(cat, 90);
        yield return Walk(cat, bone.X - 18, 60);
        cat.Face = 1;
        Also(Dig(1.6));
        yield return Wait(0.6);
        for (; bone.Y > -12; bone.Y -= 14 * dt) { bone.Floor = bone.Y - 1; bone.Vy = 0; yield return null; }
        bone.Floating = true;
        yield return Wait(0.6);
        foreach (int way in new[] { -1, 1 }) { cat.Face = way; yield return Wait(0.5); }
        // And then it forgets where.
        yield return Walk(cat, Near(-20), 45);
        for (int i = 0; i < 2; i++) { Say(cat, "?", Blue); cat.Face = -cat.Face; yield return Wait(0.8); }
        cat.Face = 1;
        yield return Dig(1);
        Say(cat, "؟؟", Red);
        yield return Wait(0.9);
        bone.Floating = false;
        bone.Floor = 0;
        yield return Jump(bone, 95, flip: true);
        Say(cat, "!", Amber);
        yield return Jump(cat, 90);
        yield return Walk(cat, bone.X - 24, 80);
        yield return Eat(cat, bone);
    }

    IEnumerator Acorn()
    {
        var acorn = Enter(new Actor(10, 12, 16, Draw.Acorn), Near(18), Here.Headroom - 16);
        yield return Drop(acorn);
        yield return Walk(cat, acorn.X - 20, 70);
        cat.Face = 1;
        for (int i = 0; i < 3; i++) { Also(Jump(cat, 60)); yield return Jump(acorn, 100, flip: true); }
        foreach (int way in new[] { -1, 1, -1, 1 }) { cat.Face = way; yield return Wait(0.35); }
        Say(cat, "ششش", Amber);
        Also(Dig(1));
        yield return Sink(acorn);
        yield return Walk(cat, Near(-20), 60);
        cat.Face = -1;
        Say(cat, "♪", Green);
        yield return Wait(1);
        // Hidden a little too well.
        var tree = Enter(new Actor(26, 34, 8, Draw.Sapling), Near(18));
        yield return Grow(tree, 0.05, 1, 1.6);
        cat.Face = 1;
        Say(cat, "!!", Red);
        yield return Jump(cat, 125);
        for (int i = 0; i < 3; i++) { Also(Shake(tree, 0.4, 5, 30)); var nut = new System.Windows.Controls.Canvas(); Draw.Acorn(nut); Emit(nut, tree.X + R(-14, 6), 28, R(-20, 20), 10, 0.9, 200); yield return Wait(0.45); }
        Say(cat, "♥", Pink);
        yield return Jump(cat, 110, flip: true);
        yield return Sink(tree);
    }

    IEnumerator Cheese()
    {
        double side = cat.X > Lane ? 1 : -1;
        var wheel = Enter(new Actor(22, 22, 9, Draw.CheeseWheel), Near(side * 26), -24);
        yield return Rise(wheel);
        Say(cat, "♥", Pink);
        for (int i = 0; i < 2; i++, side = -side)
        {
            yield return Walk(cat, wheel.X + (wheel.X > Lane ? -1 : 1) * 26, 60);
            // Push it to the other side: walk round it first by leaping over.
            yield return Jump(cat, 140, wheel.X + (wheel.X > Lane ? 24 : -24));
            double goal = wheel.X > Lane ? Near(-10) : Near(10), way = Math.Sign(goal - wheel.X);
            // A long frame may carry it past the goal, and a narrower island may keep it from getting there.
            for (double t = 0; t < 5 && (goal - wheel.X) * way > 1.5; t += dt)
            {
                wheel.X += way * 30 * dt;
                wheel.Angle += way * 160 * dt;
                cat.X = wheel.X - way * 26;
                (cat.Face, cat.Moving) = (way, true);
                yield return null;
            }
        }
        wheel.Angle = 0;
        cat.Face = Math.Sign(wheel.X - cat.X);
        yield return Eat(cat, wheel);
        Say(cat, "شبعت", Green);
        yield return Nap(4);
        cat.Sleeping = false;
    }

    IEnumerator Carrot()
    {
        yield return Walk(cat, Near(-16), 45);
        cat.Face = 1;
        yield return Dig(0.9);
        var sprout = Enter(new Actor(16, 12, 9, Draw.Sprout), Near(12));
        cat.Hold(Draw.WateringCan);
        Also(Grow(sprout, 0.05, 1, 1.8));
        for (double t = 0; t < 1.8; t += dt) { if (Chance(50)) Dot(cat.X + 24, 18, R(-4, 10), -20, 2.5, "#378ADD", 0.4, 200); yield return null; }
        cat.Hold(null);
        for (int i = 0; i < 3; i++)
        {
            Say(cat, i == 2 ? "هيلا هوب!" : "هووب", Amber);
            for (double t = 0; t < 0.7; t += dt) { cat.Angle = -10 + Math.Sin(t * 40) * 3; sprout.Angle = -cat.Angle; yield return null; }
            (cat.Angle, sprout.Angle) = (0, 0);
            yield return Wait(0.3);
        }
        Exit(sprout);
        var carrot = Enter(new Actor(18, 34, 9, Draw.BigCarrot), sprout.X, -20);
        for (int i = 0; i < 10; i++) Dot(carrot.X, 3, R(-60, 60), R(40, 100), 3.5, Pick("#8A5A2C", "#B07A42"), 0.7, 260);
        Also(Jump(cat, 90, Near(-26)));
        yield return Rise(carrot);
        carrot.Size = 1.15;
        Say(cat, "!!", Red);
        yield return Jump(cat, 125, flip: true);
        yield return Walk(cat, carrot.X - 24, 60);
        yield return Eat(cat, carrot);
    }

    IEnumerator Butterfly()
    {
        var butterfly = Enter(new Actor(14, 11, 20, Draw.Butterfly) { Free = true, Floating = true }, Near(40), 60);
        var wings = (ScaleTransform)butterfly.Art.Children[0].RenderTransform;
        Say(cat, "!", Amber);
        for (double t = 0; t < 8; t += dt)
        {
            bool landing = t > 6;
            double x = landing ? cat.X + cat.Face * 12 : Lane + Math.Sin(t * 1.3) * Math.Min(60, Span), y = landing ? cat.Tall : 44 + Math.Sin(t * 4) * 10;
            butterfly.X += (x - butterfly.X) * Math.Min(1, 5 * dt);
            butterfly.Y += (Math.Min(y, cat.At.Headroom - 14) - butterfly.Y) * Math.Min(1, 5 * dt);
            wings.ScaleX = 0.35 + 0.65 * Math.Abs(Math.Sin(t * (landing ? 3 : 14)));
            if (!landing)
            {
                if (Math.Abs(butterfly.X - cat.X) > 8) Go(cat, Math.Clamp(butterfly.X, Lane - Span, Lane + Span), 50);
                if (!cat.InAir && Chance(4)) cat.Vy = Spring(cat, 100);
            }
            yield return null;
        }
        Say(cat, "♥", Pink);
        yield return Wait(1.2);
        yield return Shake(cat, 0.6, 4, 14);
        Say(cat, "عطس!", Blue);
        Also(Jump(cat, 90));
        for (double t = 0; t < 1.6; t += dt) { butterfly.X += 60 * dt; butterfly.Y += 30 * dt; wings.ScaleX = 0.35 + 0.65 * Math.Abs(Math.Sin(t * 14)); butterfly.Art.Opacity = 1 - t / 1.6; yield return null; }
        Exit(butterfly);
    }

    IEnumerator Bamboo()
    {
        double tall = Math.Min(80, Here.Headroom - 6);
        var stalk = Enter(new Actor(12, tall, 8, Draw.Stalk), Near(14), -tall);
        yield return Rise(stalk);
        Say(cat, "♥", Pink);
        yield return Walk(cat, stalk.X - 8, 45);
        cat.Face = 1;
        // Up, and swing until it bends too far.
        double top = Math.Max(4, tall - 52);
        cat.Floating = true;
        for (; cat.Y < top; cat.Y += 26 * dt) { cat.Angle = Math.Sin(clock * 12) * 5; yield return null; }
        double foot = stalk.X;
        for (double t = 0; t < 4; t += dt)
        {
            double bend = Math.Sin(t * 3.4) * Math.Min(12, 4 + t * 3);
            stalk.Angle = bend;
            stalk.X = foot + Math.Sin(bend * Math.PI / 180) * tall / 2; // it bends from the ground
            cat.X = foot - 8 + Math.Sin(bend * Math.PI / 180) * (top + 30);
            cat.Angle = bend * 1.6;
            if (Chance(2)) Say(cat, "هيييه", Green);
            yield return null;
        }
        (stalk.Angle, stalk.X, cat.Floating) = (0, foot, false);
        yield return Jump(cat, 60, Near(-14));
        cat.Face = 1;
        Also(Sink(stalk));
        yield return Eat(cat, Enter(new Actor(18, 9, 15, Draw.Bamboo), cat.X + 26, 30));
    }

    IEnumerator Tree()
    {
        double tall = Math.Min(86, Here.Headroom - 4);
        var tree = Enter(new Actor(38, tall, 8, Draw.Tree), Near(30), -tall);
        yield return Rise(tree);
        Say(cat, "♥", Pink);
        yield return Walk(cat, tree.X - 36, 40);
        cat.Face = 1;
        for (int i = 0; i < 5; i++)
        {
            Also(Shake(tree, 0.4, 2.5, 26));
            yield return Shake(cat, 0.4, 5, 16);
            Say(cat, "نم", Amber);
            for (int k = 0; k < 3; k++) Emit(new System.Windows.Shapes.Ellipse { Width = 6, Height = 3.6, Fill = Draw.Paint(Pick("#6FB03A", "#97C459")) }, tree.X + R(-18, 12), tall - 20, R(-16, 10), -8, 1.8, 10);
            yield return Wait(0.5);
        }
        Say(cat, "♪", Green);
        yield return Wait(0.8);
        yield return Sink(tree);
    }

    IEnumerator Drum()
    {
        var drum = Enter(new Actor(24, 20, 15, Draw.Drum), Near(22), -22);
        yield return Rise(drum);
        yield return Walk(cat, drum.X - 26, 45);
        cat.Face = 1;
        for (double t = 0, beat = 0; t < 5; t += dt)
        {
            cat.Angle = Math.Max(0, Math.Sin(t * 13)) * 11;
            drum.Size = 1 + Math.Max(0, Math.Sin(t * 13)) * 0.07;
            if ((beat -= dt) < 0) { beat = 0.48; Emit(Letters(Pick("دُم", "تك", "♪", "♫"), R(11, 15), Pick(Pink, Amber, Blue, Green)), drum.X + R(-10, 6), 30, R(-20, 20), R(10, 22), 1); }
            yield return null;
        }
        (cat.Angle, drum.Size) = (0, 1);
        // The end of every good concert.
        cat.Puff = 1.25;
        Emit(Letters(cat.Species == Species.Lion ? "زئييير!" : cat.Voice, 16, Amber), cat.X - 20, cat.Tall + 16, 0, 5, 1.4);
        Also(Shake(drum, 0.9, 6, 44));
        yield return Shake(cat, 0.9, 4, 44);
        cat.Puff = 1;
        Say(cat, "♥", Pink);
        yield return Sink(drum);
    }

    IEnumerator BellySlide()
    {
        for (int i = 0; i < 2; i++)
        {
            double way = cat.X > Lane ? -1 : 1, goal = Near(way * Math.Min(Span, 70));
            var fish = Enter(new Actor(16, 9, 15, Draw.Fish), goal, Here.Headroom - 20);
            Say(cat, "!", Amber);
            yield return Drop(fish);
            // Down on the belly, head first.
            cat.Face = way;
            for (double t = 0; t < 0.25; t += dt) { cat.Angle = way * 82 * t / 0.25; yield return null; }
            double speed = 130;
            while (Math.Abs(goal - cat.X) > 20 && Math.Sign(goal - cat.X) == way)
            {
                cat.X += way * speed * dt;
                cat.Angle = way * 82 + Math.Sin(clock * 20) * 3;
                if (Chance(60)) Dot(cat.X - way * 14, 2, -way * R(10, 40), R(5, 25), 3, "#D6ECFA", 0.5);
                yield return null;
            }
            for (double t = 0; t < 0.2; t += dt) { cat.Angle = way * 82 * (1 - t / 0.2); yield return null; }
            cat.Angle = 0;
            if (i == 0) { yield return Jump(fish, 90, cat.X); Exit(fish); Say(cat, "نم", Amber); yield return Wait(0.6); }
            else yield return Eat(cat, fish);
        }
    }

    IEnumerator Banana()
    {
        var banana = Enter(new Actor(18, 12, 15, Draw.Banana), Near(18), Here.Headroom - 16);
        yield return Drop(banana);
        yield return Walk(cat, banana.X - 24, 70);
        cat.Face = 1;
        yield return Eat(cat, banana);
        cat.Hold(Draw.PeelHat);
        Say(cat, "♪", Green);
        for (int i = 0; i < 3; i++)
        {
            yield return Jump(cat, 105, cat.X > Lane ? Near(-20) : Near(20), flip: true);
            yield return Wait(0.2);
        }
        cat.Hold(null);
        var peel = Enter(new Actor(16, 9, 15, Draw.Peel) { Free = true }, cat.X, cat.Tall - 6);
        yield return Jump(peel, 80, cat.X + cat.Face * 26, flip: true);
        Say(cat, "هههه", Amber);
        yield return Wait(0.8);
        peel.Free = false;
        yield return Sink(peel);
    }

    IEnumerator Water()
    {
        var bucket = Enter(new Actor(20, 17, 15, Draw.Bucket), Near(26), -18);
        yield return Rise(bucket);
        yield return Walk(cat, bucket.X - 26, 45);
        cat.Face = 1;
        for (double t = 0; t < 1.2; t += dt) { cat.Angle = 9; if (Chance(20)) Dot(bucket.X, 16, R(-10, 10), R(10, 20), 3, Blue, 0.5, 0, true); yield return null; }
        cat.Angle = -8;
        Say(cat, cat.Voice, Blue);
        for (double t = 0; t < 2.6; t += dt)
        {
            for (int i = 0; i < 2; i++) Dot(cat.X + 24, 36, R(-55, 25), R(70, 130), R(2.5, 4), Pick("#378ADD", "#85B7EB"), 1.1, 230);
            yield return null;
        }
        cat.Angle = 0;
        for (int i = 0; i < 4; i++) { Twinkle(cat); yield return Shake(cat, 0.25, 7, 40); }
        Say(cat, "♥", Pink);
        yield return Sink(bucket);
    }

    // ---- The weather ----

    /// <summary>Clothes for one kind of weather come off when it is over.</summary>
    void Wear(Action<System.Windows.Controls.Canvas> look) { cat.Dress(look); (weatherWear, wornIn, outfitScenes) = (look, Home.Weather.Now, 0); }

    void ChangeClothes()
    {
        if (weatherWear is null || Home.Weather.Now == wornIn) return;
        if (cat.Outfit == weatherWear) cat.Dress(null);
        weatherWear = null;
    }

    IEnumerator Outside(Sky sky) => sky switch
    {
        Sky.Sun => Chance(50) ? Sunbathe() : Hot(),
        Sky.Rain => cat.Species == Species.Cat ? Hide() : Chance(50) ? Puddles() : UnderUmbrella(),
        Sky.Storm => Chance(60) ? Hide() : UnderUmbrella(),
        Sky.Snow => cat.Species == Species.Penguin && Chance(60) ? BellySlide() : Chance(35) ? Snowman() : Chance(50) ? CatchFlakes() : Cold(),
        Sky.Wind => Chance(50) ? FlyKite() : LostHat(),
        Sky.Night => Chance(45) ? Goodnight() : Stars(),
        _ => Colours(),
    };

    IEnumerator Sunbathe()
    {
        double tall = Math.Min(78, Here.Headroom - 6);
        var parasol = Enter(new Actor(66, tall, 6, Draw.Parasol), Near(8), -tall);
        yield return Rise(parasol);
        yield return Walk(cat, parasol.X - 8, 35);
        Wear(Draw.Shades);
        Say(cat, "آه", Green);
        yield return Nap(7);
        cat.Sleeping = Calm = false;
        yield return Sink(parasol);
    }

    IEnumerator Hot()
    {
        Say(cat, "حر!", Red);
        Wear(Draw.Shades);
        cat.Hold(Draw.Fan);
        for (double t = 0; t < 5; t += dt)
        {
            cat.Angle = Math.Sin(t * 12) * 4;
            if (Chance(6)) Dot(cat.X - cat.Face * 6, cat.Tall - 4, R(-20, 20), R(5, 20), 3, "#85B7EB", 0.8, 120);
            yield return null;
        }
        cat.Angle = 0;
        cat.Hold(null);
    }

    IEnumerator Hide()
    {
        Say(cat, cat.Species == Species.Cat ? "لا! مية" : "!", Red);
        yield return Jump(cat, 80);
        cat.Floating = true;
        for (; cat.Y > -36; cat.Y -= 140 * dt) yield return null;
        for (int i = 0; i < 3; i++)
        {
            yield return Wait(R(1, 2));
            for (; cat.Y < -20; cat.Y += 40 * dt) yield return null; // a look outside
            cat.Face = -cat.Face;
            yield return Wait(0.6);
            for (; cat.Y > -36; cat.Y -= 80 * dt) yield return null;
        }
        for (; cat.Y < 0; cat.Y += 60 * dt) yield return null;
        (cat.Y, cat.Vy, cat.Floating) = (0, 0, false);
        yield return Shake(cat, 0.6, 8, 45);
    }

    IEnumerator Puddles()
    {
        for (int i = 0; i < 4; i++)
        {
            yield return Jump(cat, 105, cat.X > Lane ? Near(-R(8, 30)) : Near(R(8, 30)));
            for (int k = 0; k < 9; k++) Dot(cat.X + R(-12, 12), 2, R(-70, 70), R(30, 90), R(2, 4), Pick("#378ADD", "#85B7EB"), 0.7, 260);
            Say(cat, Pick("♪", "طش!"), Blue);
            yield return Wait(0.25);
        }
    }

    IEnumerator UnderUmbrella()
    {
        cat.Hold(Draw.Umbrella);
        for (int i = 0; i < 3; i++) { yield return Walk(cat, cat.X > Lane ? Near(-Span) : Near(Span), 24); yield return Wait(R(0.6, 1.6)); }
        if (Chance(40)) { Say(cat, "♪", Blue); yield return Jump(cat, 100, flip: true); }
        cat.Hold(null);
    }

    IEnumerator Cold()
    {
        Wear(cat.Species == Species.Giraffe ? Draw.LongScarf : Chance(50) ? Draw.Scarf : Draw.WoolHat);
        Say(cat, "بررر", Blue);
        yield return Shake(cat, 1.4, 3, 60);
        Dot(cat.X + cat.Face * 16, 24, cat.Face * 14, 8, 7, "#E6F1FB", 1);
        yield return Hops();
    }

    IEnumerator CatchFlakes()
    {
        for (int i = 0; i < 3; i++)
        {
            var flake = Enter(new Actor(8, 8, 20, c => c.Put(Letters("❄", 11, "#85B7EB"), 0, -3)) { Free = true, Floating = true }, cat.X + R(-10, 10), cat.At.Headroom - 12);
            while (flake.Y > cat.Tall) { flake.Y -= 34 * dt; flake.X += Math.Sin(clock * 4) * 12 * dt; cat.Angle = -6; if (Math.Abs(flake.X - cat.X) > 6) Go(cat, flake.X, 30); yield return null; }
            Exit(flake);
            cat.Angle = 0;
            Say(cat, "نم", Blue);
            yield return Wait(0.4);
        }
    }

    IEnumerator Snowman()
    {
        yield return Walk(cat, Near(-18), 45);
        cat.Face = 1;
        var man = Enter(new Actor(28, 42, 8, Draw.Snowman), Near(18));
        Also(Grow(man, 0.05, 1, 3));
        for (double t = 0; t < 3; t += dt) { cat.Angle = 5 + Math.Sin(t * 14) * 5; if (Chance(30)) Dot(man.X + R(-12, 12), 4, R(-30, 30), R(10, 40), 3.5, "#FFFFFF", 0.6, 120); yield return null; }
        cat.Angle = 0;
        Say(cat, "♥", Pink);
        yield return Jump(cat, 110, flip: true);
        yield return Wait(2);
        // It bows back.
        yield return Shake(man, 0.8, 7, 9);
        Say(cat, "!!", Red);
        yield return Jump(cat, 125);
        yield return Wait(0.8);
        yield return Sink(man);
    }

    IEnumerator FlyKite()
    {
        cat.Face = 1;
        cat.Hold(Draw.Kite);
        for (double t = 0; t < 6; t += dt)
        {
            cat.Angle = Math.Sin(t * 2.4) * 6;
            if (Chance(1)) Say(cat, "♪", Green);
            yield return null;
        }
        cat.Angle = 0;
        cat.Hold(null);
    }

    IEnumerator LostHat()
    {
        cat.Dress(null);
        outfitScenes = 0;
        cat.Hold(Draw.TopHat);
        yield return Walk(cat, Near(-Span), 30);
        yield return Shake(cat, 0.7, 3, 30);
        cat.Hold(null);
        var hat = Enter(new Actor(20, 14, 22, c => { var art = new System.Windows.Controls.Canvas(); Draw.TopHat(art); c.Put(art, -20, 9); }) { Free = true, Floating = true }, cat.X + 6, cat.Tall);
        Say(cat, "!", Red);
        cat.Face = 1;
        for (double t = 0; t < 3; t += dt)
        {
            hat.X += 58 * dt;
            hat.Y = Math.Min(cat.Tall + 8 + Math.Sin(t * 5) * 9, cat.At.Headroom - 16);
            hat.Angle += 200 * dt;
            hat.Art.Opacity = Math.Min(1, 3 - t);
            Go(cat, Near(Span), 60);
            if (!cat.InAir && Chance(4)) cat.Vy = Spring(cat, 100);
            yield return null;
        }
        Exit(hat);
        Say(cat, "طاقيتي!", Red);
        yield return Wait(1);
    }

    IEnumerator Goodnight()
    {
        Wear(Draw.NightCap);
        Say(cat, "ياااه", Blue);
        yield return Shake(cat, 0.8, 5, 8);
        yield return Nap(R(12, 20));
    }

    IEnumerator Stars()
    {
        cat.Hold(Draw.Lantern);
        for (double t = 0; t < 6; t += dt)
        {
            cat.Angle = -5;
            if (Chance(6)) Dot(cat.X + R(-34, 34), R(14, 60), R(-8, 8), R(-4, 8), 2.5, "#FFE08A", 1.6);
            if (Chance(1)) Say(cat, "✦", Amber);
            yield return null;
        }
        cat.Angle = 0;
        cat.Hold(null);
    }

    IEnumerator Colours()
    {
        Say(cat, "الله!", Pink);
        for (int i = 0; i < 2; i++) { Burst(cat, 12, 90, Red, Amber, "#97C459", Blue, "#AFA9EC"); yield return Jump(cat, 125, flip: i == 1); }
        yield return Wait(1);
    }
}
