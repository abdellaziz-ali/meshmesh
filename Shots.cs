using System.Collections;
using System.Windows.Controls;

namespace AttendanceIsland;

/// <summary>What the weapons do. One attack goes from raising the weapon to its effect.</summary>
public partial class War
{
    /// <summary>What an attack aims at: a soldier, or a fort.</summary>
    readonly record struct Mark(Actor Body, Soldier? Who);

    /// <summary>How a shot travels to a place in the row.</summary>
    delegate IEnumerator Flight(Actor shot, double row, double y);

    static readonly Arm hay = new(_ => { }, Draw.Hay, 14, 12, "#EDB93A");
    static readonly string[] stars = ["★", "✦"];

    IEnumerator Attack(Soldier from, Army own, Army enemy)
    {
        from.Busy = true;
        from.Body.Walks++; // it stops strolling
        from.Body.Face = own.Way;
        while (Crowded(from) || last) yield return null;
        if (clock < from.DazedUntil || Over && kit.Modern) { from.Busy = false; yield break; } // it was hit while it waited, or the war was decided
        if (own.Scared) yield return Recover(from, own);
        else if (own.Peels.Any(p => p.At == from.Body.At)) yield return Slip(from, own);
        else
        {
            from.Turns++;
            flying += Load(from);
            yield return Use(from, own, enemy);
            flying -= Load(from);
            if (!from.Body.Free) from.Body.Face = own.Way; // it may have shot the other way round
        }
        if (clock >= from.DazedUntil) Rearm(from); else Also(Sober(from));
        from.Busy = false;
        // Whoever was pushed away strolls back.
        if (!Over && from.Animal is not null && !from.Body.Free && clock >= from.DazedUntil && Math.Abs(from.Body.X - from.Place) > 4) Also(Stroll(from, own));
    }

    /// <summary>The weapon comes back when the head is clear. After a roar it comes back with everybody's.</summary>
    IEnumerator Sober(Soldier s)
    {
        while (clock < s.DazedUntil) yield return null;
        if (!(left!.All.Contains(s) ? left : right!).Scared) Rearm(s);
        else if (armed) s.Animal?.Hold(null); // the yarn is gone all the same
    }

    IEnumerator Stroll(Soldier s, Army own)
    {
        yield return Walk(s.Body, s.Place, 60);
        if (!s.Busy) s.Body.Face = own.Way;
    }

    IEnumerator Use(Soldier from, Army own, Army enemy)
    {
        var who = Anyone(enemy, from);
        var at = own.Besieging && enemy.Fort is { } fort ? new Mark(fort, null) : new Mark(who.Body, who);
        var arm = from.Arm;
        if (!from.Body.Free && Way(from.Body, at.Body) is not 0 and var way) from.Body.Face = way;
        if (at.Who is not null && Tempting(enemy, from, who) is { } ride) return ShootAt(from, own, enemy, ride);
        if (who.Rides && at.Who is not null) return Lost(from, who); // nobody shoots at a parachute, or at somebody who pushes
        if (from.Body.Face == -own.Way && Chance(40)) Say(from.Body, Pick("من ورا!", "مش هياخدوا بالهم!"), Blue);
        if (from.Animal is null) return Shoot(from, own, enemy, at, arm, Arc(from, at, 1500, 60, 360));
        return from.Weapon switch
        {
            Weapon.Own => UseOwn(from, from.Animal.Species, own, enemy, at),
            _ => UseModern(from, own, enemy, at),
        };
    }

    /// <summary>The weapon that belongs to its kind.</summary>
    IEnumerator UseOwn(Soldier from, Species kind, Army own, Army enemy, Mark at)
    {
        var arm = from.Arm;
        bool third = from.Turns % 3 == 0;
        return kind switch
        {
            Species.Cat => Shoot(from, own, enemy, at, arm, Arc(from, at, 1500, 90, 720), hit: Tangle),
            Species.Dog => Boomerang(from, own, enemy, at, arm),
            Species.Squirrel => Scatter(from, own, enemy, at, arm, 3, 60),
            Species.Mouse => Shoot(from, own, enemy, at, arm, Arc(from, at, 1000, 60, 200, 0.9, 1.8), hearts: 2, kick: s => Recoil(s, own)),
            Species.Rabbit => Shoot(from, own, enemy, at, arm, (shot, row, y) => Dive(shot, from, row, y)),
            Species.Fox when third => Smoke(from, own),
            Species.Panda => Shoot(from, own, enemy, at, arm, Arc(from, at, 2800, 0, 0, 0.28, 0.75), thrown: true),
            Species.Giraffe => Shoot(from, own, enemy, at, arm, Arc(from, at, 2200, 14, 0, 0.4, 0.9), archer: true),
            Species.Lion when third => Roar(from, own, enemy),
            Species.Lion => Sword(from, own, enemy, at),
            Species.Penguin => Scatter(from, own, enemy, at, arm, 4, 34),
            Species.Monkey when third => Peels(from, own, enemy),
            Species.Elephant => Jet(from, own, enemy, at, arm),
            _ => Shoot(from, own, enemy, at, arm, Arc(from, at, 1700, 60, 720)),
        };
    }

    // ---- Aiming ----

    /// <summary>Somebody of this army who stands on its own ground, if there is one. Only the two nearest islands: shots do not cross every screen, but they may go round.</summary>
    Soldier Anyone(Army army, Soldier from)
    {
        var near = army.All.Select(s => s.Ground).Distinct().OrderBy(g => world.Apart(g, from.Ground)).Take(2).ToArray();
        var all = army.All.Where(s => near.Contains(s.Ground)).ToArray();
        var there = all.Where(s => !s.Away && !s.Body.Free).ToArray();
        return Pick(there.Length > 0 ? there : all);
    }

    /// <summary>A fort covers the soldiers behind it, but not itself.</summary>
    bool Hits(Army own, Army enemy, Mark at, bool archer = false) =>
        Chance(Campaign.Odds(own.Aim, archer, cover: at.Who is not null && enemy.Fort is not null, smoke: clock < enemy.SmokeUntil));

    /// <summary>A lion with its sword that is not busy knocks back what misses it.</summary>
    bool Parries(Mark at) => at.Who is { Animal.Species: Species.Lion, Weapon: Weapon.Own, Busy: false, Away: false } lion && clock >= lion.DazedUntil;

    /// <summary>Still there when the shot arrives.</summary>
    static bool There(Mark at) => at.Who is not { Away: true } && !at.Body.Free;

    // ---- Shots ----

    Flight Arc(Soldier from, Mark at, double speed, double height, double spin, double least = 0.6, double most = 1.3)
    {
        double seconds = Time(from.Body, at.Body, speed, least, most);
        return (shot, row, y) => Fly(shot, row, y, seconds, height, Math.Sign(Toward(world.Row(shot), row) - world.Row(shot)) * spin);
    }

    /// <summary>Straight up, and down on the target.</summary>
    IEnumerator Dive(Actor shot, Soldier from, double row, double y)
    {
        double way = shot.Face;
        shot.Angle = -90 * way;
        yield return Fly(shot, world.Row(shot), Math.Max(shot.Y + 10, Math.Min(150, shot.At.Headroom - 24)), 0.45);
        double gap = Math.Abs(Toward(world.Row(shot), row) - world.Row(shot));
        shot.Angle = way * Math.Atan2(shot.Y - y, gap) * 180 / Math.PI;
        yield return Fly(shot, row, y, Math.Clamp(gap / 1700, 0.4, 1.1));
    }

    Actor Launch(Soldier from, Arm arm, Mark at)
    {
        double way = Way(from.Body, at.Body);
        var shot = Enter(new Actor(arm.ShotWide, arm.ShotTall, 16, arm.Shot) { Free = true, Floating = true }, from.Body.X + way * 26, from.Body.Y + 19, from.Body.At);
        (shot.Face, shot.Art.IsHitTestVisible) = (way, false);
        if (from.Weapon != Weapon.Own) (shot.X, shot.Y) = Muzzle(from, way);
        if (massive) shot.Size = 1.5;
        return shot;
    }

    /// <summary>The weapon goes up. Now the enemy knows.</summary>
    IEnumerator Raise(Soldier from, Army enemy)
    {
        Rearm(from);
        yield return Shake(from.Body, 0.25, 8, 25);
        enemy.ShotAt = true;
        if (from.Animal is not null && !from.Body.InAir) Also(Jump(from.Body, 70));
    }

    /// <summary>One shot at one target.</summary>
    IEnumerator Shoot(Soldier from, Army own, Army enemy, Mark at, Arm arm, Flight fly, int hearts = 1, bool archer = false, bool thrown = false,
        Func<Soldier, IEnumerator>? hit = null, Func<Soldier, IEnumerator>? kick = null)
    {
        yield return Raise(from, enemy);
        if (Upset(from)) yield break;
        bool good = Hits(own, enemy, at, archer), back = !good && Parries(at);
        var shot = Launch(from, arm, at);
        if (thrown) from.Animal?.Hold(null);
        if (kick is not null) Also(kick(from));
        double way = shot.Face;
        var miss = new Miss();
        if (!good && !back) Also(Dodge(at, shot, miss));
        if (good && Decides(enemy, at, from, hearts)) yield return Slowly(shot, at, 14);
        else yield return fly(shot, world.Row(at.Body) + (good || back ? 0 : way * R(36, 56)), good || back ? 14 : 4);
        miss.Landed = true;
        if (back && There(at)) { yield return KnockBack(shot, from, own, at, arm); yield break; }
        Splash(shot, arm);
        if (good) Land(enemy, at, from, hearts, hit); else yield return Laugh(at);
    }

    void Splash(Actor shot, Arm arm)
    {
        Burst(shot, 7, 80, arm.Splash, "#FFFFFF");
        Exit(shot);
    }

    /// <summary>The effect of a hit on a soldier or on the fort.</summary>
    /// <param name="by">Who hit, null when nobody did. A golden helmet doubles the hearts that this hit costs, once.</param>
    void Land(Army enemy, Mark at, Soldier? by, int hearts = 1, Func<Soldier, IEnumerator>? then = null)
    {
        if (Over) return;
        if (massive && at.Who is not { Rides: true }) Also(Bang(at.Body));
        if (at.Who is null) { Batter(enemy, at.Body); return; }
        if (!There(at)) { Say(at.Body, "هوب!", Green); return; } // it is not there any more
        if (hearts > 0 && by is { Golden: true }) { hearts *= 2; Ungild(by); }
        Hurt(enemy, hearts);
        Also(Ouch(at.Who));
        if (then is not null) Also(then(at.Who));
    }

    IEnumerator Ouch(Soldier s)
    {
        var body = s.Body;
        Say(body, Pick("آخ", "أوف", "آي", "دماغي!"), Red);
        for (int i = 0; i < 3; i++) Emit(Letters(Pick(stars), 12, Amber), body.X + R(-18, 12), body.Y + body.Tall + R(-6, 6), R(-24, 24), 14, 0.9, 0, body.At);
        if (s.Animal is not null) { yield return Shake(body, 0.45, 16, 35); yield break; }
        // A dummy swings back like a spring.
        for (double t = 0; t < 1.2; t += dt) { body.Angle = Math.Sin(t * 13) * 30 * (1 - t / 1.2); yield return null; }
        body.Angle = 0;
    }

    void Batter(Army army, Actor fort)
    {
        if (army.Ride is { } ride && ride.Body == fort) { Strike(ride); return; }
        if (army.Fort != fort) return; // it fell already
        Also(Shake(fort, 0.4, 7, 40));
        if (++army.FortHits < 4) return;
        army.Fort = null;
        Poof(fort);
        Burst(fort, 10, 100, "#E6F1FB", Blue);
        Exit(fort);
        Say(army.General.Body, Pick("الحصن وقع!", "يا نهار!"), Red);
    }

    /// <summary>Set when the shot came down.</summary>
    class Miss { public bool Landed; }

    /// <summary>Out of the way at the last moment.</summary>
    IEnumerator Dodge(Mark at, Actor shot, Miss miss)
    {
        if (at.Who is null) yield break;
        while (!miss.Landed && Math.Abs(Gap(shot, at.Body)) > 90) yield return null;
        yield return Evade(at);
    }

    IEnumerator Evade(Mark at)
    {
        var body = at.Body;
        if (at.Who is null || body.Free || body.InAir) yield break;
        if (at.Who.Animal is not null) { yield return Jump(body, 118); yield break; }
        for (double t = 0; t < 0.6; t += dt) { body.Angle = body.Face * -34 * Math.Sin(Math.PI * t / 0.6); yield return null; }
        body.Angle = 0;
    }

    IEnumerator Laugh(Mark at)
    {
        if (at.Who is null || Over) yield break;
        Say(at.Body, Pick("هاها", "فشلت", "ولا الهوا"), Green);
        yield return Wait(0.35);
    }

    /// <summary>The lion strikes the shot back to where it came from.</summary>
    IEnumerator KnockBack(Actor shot, Soldier from, Army own, Mark lion, Arm arm)
    {
        Also(Shake(lion.Body, 0.3, 20, 30));
        Say(lion.Body, "خد!", Amber);
        yield return Fly(shot, world.Row(from.Body), 14, Time(lion.Body, from.Body, 1900, 0.45, 1), 40, -shot.Face * 720);
        Splash(shot, arm);
        if (Chance(50)) Land(own, new Mark(from.Body, from), lion.Who); else Say(from.Body, "يا ساتر!", Green);
    }

    /// <summary>Several small ones, and one heart in all.</summary>
    IEnumerator Scatter(Soldier from, Army own, Army enemy, Mark at, Arm arm, int count, double height, Func<Soldier, IEnumerator>? hit = null)
    {
        yield return Raise(from, enemy);
        bool good = Hits(own, enemy, at), back = !good && Parries(at);
        bool eats = from is { Weapon: Weapon.Own, Animal.Species: Species.Penguin } && !back && at.Who?.Animal is not null && Chance(25);
        int lucky = Random.Shared.Next(count), busy = count;
        var fly = Arc(from, at, 1700, height, 360);
        var miss = new Miss();
        for (int i = 0; i < count; i++) Also(One(i));
        while (busy > 0) yield return null;
        if (!good && !back && !eats && !Upset(from)) yield return Laugh(at);

        IEnumerator One(int i)
        {
            yield return Wait(i * 0.12);
            if (Upset(from)) { busy--; yield break; }
            var shot = Launch(from, arm, at);
            shot.Size *= 0.85;
            if (i == 0 && !good && !back && !eats) Also(Dodge(at, shot, miss));
            bool there = i == lucky;
            double beside = there && (good || back || eats) ? 0 : shot.Face * (i - (count - 1) / 2.0 + (good || back || eats ? 0 : 2.4)) * 19;
            if (there && good && Decides(enemy, at, from)) yield return Slowly(shot, at, 14);
            else yield return fly(shot, world.Row(at.Body) + beside, there && (good || back || eats) ? 14 : 3);
            miss.Landed = true;
            if (there && back && !There(at)) back = false;
            if (there && back) yield return KnockBack(shot, from, own, at, arm);
            else
            {
                for (int k = 0; k < 3; k++) Dot(shot.X, shot.Y + 5, R(-60, 60), R(0, 70), R(2.5, 4.5), arm.Splash, 0.6, 220, at: shot.At);
                Exit(shot);
                if (there && good) Land(enemy, at, from, then: hit);
                if (there && eats) Also(Snack(at.Who!));
            }
            busy--;
        }
    }

    /// <summary>It would rather eat than fight.</summary>
    IEnumerator Snack(Soldier s)
    {
        if (Over || s.Body.Free || s.Away) yield break;
        Skip(s, 2);
        var fish = Enter(new Actor(16, 9, 17, Draw.Fish) { Floating = true }, s.Body.X + s.Body.Face * 24, 8, s.Body.At);
        for (int i = 0; i < 3 && !s.Away && !s.Body.Free; i++)
        {
            Say(s.Body, "نم", Amber);
            yield return Wait(0.5);
            fish.Size -= 0.25;
        }
        Exit(fish);
    }

    void Skip(Soldier s, double seconds) => s.DazedUntil = Math.Max(s.DazedUntil, clock + seconds);

    // ---- What makes each weapon different ----

    IEnumerator Tangle(Soldier s)
    {
        Skip(s, 2);
        if (s.Animal is not null)
        {
            s.Animal.Hold(Draw.Tangle);
            yield return Sober(s);
            yield break;
        }
        var yarn = Enter(new Actor(40, 28, 11, Draw.Tangle) { Floating = true }, s.Body.X, 4, s.Body.At);
        for (double t = 0; t < 2; t += dt) { yarn.Angle = s.Body.Angle; yield return null; }
        Exit(yarn);
    }

    /// <summary>The cannon throws its mouse back. There it sits for a moment, and then it strolls to its place again.</summary>
    /// <param name="lean">How far it falls back.</param>
    IEnumerator Recoil(Soldier s, Army own, double lean = 24)
    {
        var body = s.Body;
        double way = -body.Face;
        Skip(s, 1.5);
        Say(body, "بووم!", Amber);
        for (int i = 0; i < 6; i++) Dot(body.X - way * 26, 20, -way * R(5, 40), R(0, 25), R(6, 11), Pick("#F1EFE8", "#D3D1C7"), R(0.4, 0.7), at: body.At);
        for (double t = 0; t < 0.9; t += dt)
        {
            if (t < 0.25) body.X = Math.Clamp(body.X + way * 80 * dt, -body.At.Reach, body.At.Reach);
            if (!body.InAir) body.Angle = way * lean;
            yield return null;
        }
        body.Angle = 0;
        // Still inside the skipped time: a mouse alone shoots again right after it, and would drift away shot by shot.
        if (!Over && !body.Free && Math.Abs(body.X - s.Place) > 4) yield return Stroll(s, own);
    }

    /// <summary>Out and back to the paw. It has a second chance on the way back.</summary>
    IEnumerator Boomerang(Soldier from, Army own, Army enemy, Mark at, Arm arm)
    {
        yield return Raise(from, enemy);
        bool good = Hits(own, enemy, at), back = !good && Parries(at);
        double seconds = Time(from.Body, at.Body, 1700, 0.55, 1.1);
        var shot = Launch(from, arm, at);
        from.Animal!.Hold(null);
        double way = shot.Face;
        var miss = new Miss();
        if (!good && !back) Also(Dodge(at, shot, miss));
        if (good && Decides(enemy, at, from)) yield return Slowly(shot, at, 16);
        else yield return Fly(shot, world.Row(at.Body) + (good || back ? 0 : way * 44), good || back ? 16 : 34, seconds, 26, way * 720);
        miss.Landed = true;
        if (back && There(at)) { yield return KnockBack(shot, from, own, at, arm); yield break; }
        if (good) Land(enemy, at, from);
        else
        {
            Say(at.Body, at.Who is null ? "؟" : "فشلت", Green);
            if (Chance(30) && clock >= enemy.SmokeUntil)
            {
                yield return Fly(shot, world.Row(at.Body), 20, 0.25, 6, -way * 360);
                Land(enemy, at, from);
            }
        }
        yield return Fly(shot, world.Row(from.Body) + way * 14, 18, seconds, 40, -way * 720);
        Exit(shot);
    }

    /// <summary>A cloud over everybody of its own army.</summary>
    IEnumerator Smoke(Soldier from, Army own)
    {
        const double lasts = 3;
        Rearm(from);
        yield return Shake(from.Body, 0.3, 10, 25);
        Say(from.Body, "اختفوا!", Blue);
        own.SmokeUntil = clock + lasts;
        foreach (var s in own.All.Where(s => !s.Rides)) foreach (int side in new[] { -1, 1 }) Also(Cloud(s, side));
        yield return Wait(0.8);

        IEnumerator Cloud(Soldier s, int side)
        {
            var cloud = Enter(new Actor(52, 40, 30, Puff) { Free = true, Floating = true, Face = side }, s.Body.X + side * 14, side > 0 ? 4 : -2, s.Body.At);
            cloud.Art.IsHitTestVisible = false;
            for (double t = 0; t < lasts; t += dt)
            {
                cloud.Size = Math.Min(1, 0.3 + t * 3) * (1 + Math.Sin(t * 3 + side) * 0.05);
                cloud.Art.Opacity = Math.Min(0.88, (lasts - t) * 2);
                cloud.X = s.Body.X + side * (14 + t * 2);
                cloud.At = s.Body.At;
                yield return null;
            }
            Exit(cloud);
        }
    }

    static void Puff(Canvas c)
    {
        foreach (var (x, y, d, color) in new[] { (0.0, 14.0, 26.0, "#D3D1C7"), (26, 14, 26, "#D3D1C7"), (10, 0, 28, "#F1EFE8"), (14, 14, 26, "#E4E2D9") }) c.Oval(x, y, d, d, color);
    }

    IEnumerator Sword(Soldier from, Army own, Army enemy, Mark at)
    {
        yield return Raise(from, enemy);
        while (from.Body.InAir) yield return null;
        yield return Sally(from, own, enemy, at, Hits(own, enemy, at));
    }

    /// <summary>Over to the enemy, one blow, and home.</summary>
    /// <param name="jet">With a jetpack.</param>
    IEnumerator Sally(Soldier from, Army own, Army enemy, Mark at, bool good, bool jet = false)
    {
        var body = from.Body;
        enemy.ShotAt = true;
        from.Away = true;
        var ground = at.Who?.Ground ?? at.Body.At;
        yield return Cross(ground, at.Body.X - own.Way * 26);
        body.Face = own.Way;
        Also(Shake(body, 0.35, 24, 28));
        if (!good) Also(Duck());
        yield return Wait(0.2);
        if (good)
        {
            Say(body, Pick("هوبا!", "خد دي!"), Amber);
            Land(enemy, at, from);
        }
        else if (!Over) Say(at.Body, at.Who is null ? "؟" : "ماجتش", Green);
        yield return Wait(0.3);
        yield return Cross(from.Ground, from.Place);
        body.Face = own.Way;
        from.Away = false;

        IEnumerator Cross(Spot to, double x) => jet ? Soar(body, to, x) : Leap(body, to, x);

        IEnumerator Duck()
        {
            if (at.Who?.Animal is null || at.Body.InAir) yield break;
            yield return Jump(at.Body, 110);
        }
    }

    /// <summary>The whole enemy army drops what it holds and loses its next turn.</summary>
    IEnumerator Roar(Soldier from, Army own, Army enemy)
    {
        var lion = from.Animal!;
        Rearm(from);
        yield return Shake(lion, 0.4, 5, 20);
        Also(Grow(lion, 1, 1.18, 0.2));
        lion.Puff = 1.25;
        Also(Talk(lion, "زئيييير!", 1.6));
        enemy.Scared = true;
        foreach (var s in enemy.All)
        {
            Say(s.Body, "!", Red);
            if (s.Body.Free) continue;
            s.Animal?.Hold(null);
            if (s.Animal is null) Also(Shake(s.Body, 0.8, 14, 40));
            else if (!s.Body.InAir) Also(Jump(s.Body, 100));
        }
        yield return Shake(lion, 1, 3, 50);
        lion.Puff = 1;
        yield return Grow(lion, 1.18, 1, 0.2);
    }

    /// <summary>The turn that a roar cost.</summary>
    IEnumerator Recover(Soldier from, Army own)
    {
        Say(from.Body, Pick("سلاحي فين؟", "ماما!"), Blue);
        yield return Shake(from.Body, 1.2, 5, 40);
        own.Scared = false;
        foreach (var s in own.All) if (clock >= s.DazedUntil) Rearm(s);
    }

    /// <summary>On the ground before the enemy. They wait for whoever takes a step.</summary>
    IEnumerator Peels(Soldier from, Army own, Army enemy)
    {
        Rearm(from);
        yield return Shake(from.Body, 0.3, 10, 25);
        Say(from.Body, "اتفضلوا موز", Amber);
        var target = Anyone(enemy, from);
        double seconds = Time(from.Body, target.Body, 1700, 0.6, 1.2);
        int busy = 2;
        for (int i = 0; i < 2; i++) Also(One(i));
        while (busy > 0) yield return null;

        IEnumerator One(int i)
        {
            yield return Wait(i * 0.15);
            var peel = Enter(new Actor(16, 9, 15, Draw.Peel) { Free = true, Floating = true }, from.Body.X + own.Way * 26, 20, from.Body.At);
            yield return Leap(peel, target.Ground, target.Place - own.Way * (24 + i * 13));
            peel.Floating = true;
            enemy.Peels.Add(peel);
            busy--;
        }
    }

    /// <summary>The turn that a peel cost.</summary>
    IEnumerator Slip(Soldier from, Army own)
    {
        var body = from.Body;
        var peel = own.Peels.Where(p => p.At == body.At).MinBy(p => Math.Abs(p.X - body.X))!;
        if (from.Animal is not null)
        {
            yield return March(body, peel.X, 0.7);
            while (body.InAir) yield return null;
        }
        foreach (var p in own.Peels.Where(p => p.At == body.At).ToList()) { own.Peels.Remove(p); Exit(p); }
        double way = body.Face;
        Say(body, "زحلقة!", Red);
        if (from.Animal is not null) yield return Jump(body, 90, Math.Clamp(body.X - way * 16, -body.At.Reach, body.At.Reach), flip: true);
        body.Face = way;
        for (int i = 0; i < 4; i++) Emit(Letters(Pick(stars), 11, Amber), body.X + R(-16, 12), R(30, 48), R(-20, 20), 10, 0.9, 0, body.At);
        for (double t = 0; t < 0.9; t += dt) { body.Angle = -way * 70 * Math.Min(1, (0.9 - t) * 4); yield return null; }
        body.Angle = 0;
    }

    /// <summary>A second of water. The target is washed back, but never off its island.</summary>
    IEnumerator Jet(Soldier from, Army own, Army enemy, Mark at, Arm arm)
    {
        yield return Raise(from, enemy);
        while (from.Body.InAir) yield return null;
        bool good = Hits(own, enemy, at);
        var fly = Arc(from, at, 1900, 22, 0, 0.4, 0.9);
        double way = Way(from.Body, at.Body), next = 0, wet = 0;
        // Never more than a few drops in the air when many shoot: bigger ones, further apart.
        double pace = massive ? Math.Max(0.08, Time(from.Body, at.Body, 1900, 0.4, 0.9) / (JetLoad - 1)) : 0.08;
        bool arrived = false;
        var miss = new Miss();
        for (double t = 0; t < 1 || !arrived; t += dt)
        {
            from.Body.Angle = -way * 5 + Math.Sin(t * 40) * 2;
            if (t < 1 && (next -= dt) < 0) { next = pace; Also(Drop(t == 0)); }
            Push();
            yield return null;
        }
        from.Body.Angle = 0;
        if (good) Land(enemy, at, from); else yield return Laugh(at);
        while (wet > 0 && Washes() && !Over) { Push(); yield return null; }

        bool Washes() => good && arrived && wet < 15 && at.Who?.Animal is not null && There(at);

        void Push()
        {
            if (!Washes()) return;
            double step = Math.Min(15 - wet, 22 * dt);
            wet += step;
            at.Body.X = Math.Clamp(at.Body.X + way * step, -at.Body.At.Reach, at.Body.At.Reach);
        }

        IEnumerator Drop(bool first)
        {
            var drop = Launch(from, arm, at);
            if (first && !good) Also(Dodge(at, drop, miss));
            yield return fly(drop, world.Row(at.Body) + (good ? R(-5, 5) : way * R(30, 50)), good ? R(10, 24) : 2);
            miss.Landed = arrived = true;
            if (Chance(50)) Dot(drop.X, drop.Y, -way * R(10, 60), R(10, 60), 3, arm.Splash, 0.5, 220, at: drop.At);
            Exit(drop);
        }
    }
}
