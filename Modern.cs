using System.Collections;

namespace AttendanceIsland;

/// <summary>What the modern weapons do, and the surprises that come with them.</summary>
public partial class War
{
    /// <summary>Bullets in one attack of the pistol and of the machine gun.</summary>
    const int Pair = 2, Salvo = 6;
    /// <summary>Whoever stands this close to a bang is thrown over.</summary>
    const double Blast = 60;
    /// <summary>Soot is gone long before everybody makes up.</summary>
    const double Sooty = 1.5;

    /// <summary>The shot that decides the war is on its way. Nobody else begins anything until it lands.</summary>
    bool last;
    /// <summary>One dud in a war is funny.</summary>
    bool dudded;
    readonly HashSet<Soldier> strolling = [];
    /// <summary>Duds and bushes that are still there. No surprise begins before they are gone.</summary>
    int leftovers;
    /// <summary>A surprise is on. Until it is over nothing turns out to be a dud.</summary>
    bool visited;

    /// <summary>Bullets, rockets and explosions. Otherwise food and toys.</summary>
    bool Live => kit.Finish == Finish.Army;
    IEnumerable<Soldier> Everybody => left!.All.Concat(right!.All);
    Army ArmyOf(Soldier s) => left!.All.Contains(s) ? left : right!;

    IEnumerator UseModern(Soldier from, Army own, Army enemy, Mark at)
    {
        Func<Soldier, IEnumerator> hit = s => Thrown(s, own.Way);
        return from.Weapon switch
        {
            Weapon.Pistol when Live => Bullets(from, own, enemy, at, Pair, 0.22),
            Weapon.Pistol => Scatter(from, own, enemy, at, from.Arm, Pair, 26, hit),
            Weapon.Gun when Live => Bullets(from, own, enemy, at, Salvo, 0.09),
            Weapon.Gun => Scatter(from, own, enemy, at, from.Arm, Salvo, 60, hit),
            Weapon.Sniper => Snipe(from, own, enemy, at),
            Weapon.Bazooka => Rocket(from, own, enemy, at),
            _ => Lob(from, own, enemy, at),
        };
    }

    /// <summary>Where the shots leave the weapon, measured like a place on the island.</summary>
    static (double X, double Y) Muzzle(Soldier from, double way)
    {
        // As in the drawings, which are held 1.25 times as big. The flat penguin stands a little further back.
        var (x, y) = from.Weapon switch { Weapon.Pistol => (59.0, 8.6), Weapon.Sniper => (79, 12), Weapon.Gun => (70, 9.6), Weapon.Bazooka => (66, 16), _ => (45, 12) };
        if (!Animal.Solid && from.Animal?.Species == Species.Penguin) x -= 7;
        double ahead = way * (x - 20) * 1.25, up = (28 - y) * 1.25;
        if (from.Body.Angle == 0) return (from.Body.X + ahead, from.Body.Y + up);
        // It leans back to aim, and turns round its middle.
        double half = from.Body.H / 2;
        var (sin, cos) = Math.SinCos(from.Body.Angle * Math.PI / 180);
        return (from.Body.X + ahead * cos + (up - half) * sin, from.Body.Y + half + (up - half) * cos - ahead * sin);
    }

    /// <summary>With a modern weapon: knocked over or dazed in the middle of its attack, which ends there.</summary>
    bool Upset(Soldier from) => from.Weapon != Weapon.Own && clock < from.DazedUntil;

    // ---- What becomes of those who are hit ----

    /// <summary>Head over heels, and back to its place.</summary>
    IEnumerator Thrown(Soldier s, double way)
    {
        if (s.Manning) yield break;
        if (!s.Busy) Skip(s, 0.9); // it does not attack in the middle of its somersault
        yield return Tumble(s.Body, way);
        yield return Regain(s);
    }

    /// <summary>Back to its place, as soon as it has time for it.</summary>
    IEnumerator Regain(Soldier s)
    {
        if (!strolling.Add(s)) yield break; // two walks would pull against each other
        // Its place may lie beyond an island that got narrower.
        while (!Over && Math.Abs(s.Body.X - Math.Clamp(s.Place, -s.Ground.Reach, s.Ground.Reach)) > 4)
        {
            if (!s.Busy && !s.Away && !s.Body.Free && !s.Body.InAir && clock >= s.DazedUntil) yield return Stroll(s, ArmyOf(s));
            yield return null;
        }
        strolling.Remove(s);
    }

    /// <summary>Thrown over by a bang, black or sticky for a moment.</summary>
    IEnumerator Blown(Soldier s, double way, string? juice)
    {
        // Nobody makes up with a black face: after the hit that decides there is no soot.
        if (juice is not null) Also(Splat(s.Body, juice));
        else if (Live && !Over && s.Animal is { } x) Also(Soot(x, Sooty));
        yield return Thrown(s, way);
    }

    IEnumerable<Soldier> Near(Spot ground, double x) =>
        Everybody.Where(s => s.Body.At == ground && !s.Away && !s.Manning && !s.Body.Free && s.Body.Art.Opacity > 0.5 && Math.Abs(s.Body.X - x) <= Blast);

    // ---- Bullets ----

    /// <summary>Lines of light, flashes and flying cases. However many arrive, they cost one heart.</summary>
    IEnumerator Bullets(Soldier from, Army own, Army enemy, Mark at, int count, double pause, bool archer = false, bool smoke = false)
    {
        yield return Raise(from, enemy);
        if (Upset(from)) yield break;
        bool good = Hits(own, enemy, at, archer), back = !good && Parries(at);
        double way = Way(from.Body, at.Body), seconds = Time(from.Body, at.Body, smoke ? 6000 : 4200, 0.1, 0.4);
        int lucky = Random.Shared.Next(count), busy = count;
        if (!good && !back) Also(Evade(at));
        for (int i = 0; i < count; i++)
        {
            if (Upset(from)) { busy -= count - i; break; }
            Also(One(i == lucky));
            yield return Wait(pause);
        }
        while (busy > 0) yield return null;
        if (!good && !back && !Upset(from)) yield return Laugh(at);

        IEnumerator One(bool there)
        {
            var body = from.Body;
            var (x, y) = Muzzle(from, way);
            // Nobody stands so close that a line runs back from the muzzle.
            double start = world.Row(body.At, x), ahead = way * (Toward(start, world.Row(at.Body)) - start);
            Flash(body, x, y);
            Case(body, x - way * 32, y);
            if (there && good && Decides(enemy, at, from))
            {
                var bullet = Launch(from, from.Arm, at);
                Trail(bullet);
                yield return Slowly(bullet, at, 14);
                Exit(bullet);
                Land(enemy, at, from, then: s => Thrown(s, way));
            }
            else if (there && (good || back))
            {
                yield return Tracer(body.At, x, y, start + way * Math.Max(14, ahead), at.Body.Y + 16, seconds, smoke);
                if (good) Land(enemy, at, from, then: s => Thrown(s, way));
                else if (There(at)) yield return Strike();
            }
            else
            {
                // Short: it kicks up the ground at their feet. Now and then too high instead.
                // With hardly any ground between them it always goes too high.
                double gap = R(26, 62);
                bool high = count > Pair && Chance(35) || ahead - gap < 40;
                double row = start + way * (high ? Math.Max(0, ahead) + R(120, 170) : ahead - gap);
                yield return Tracer(body.At, x, y, row, high ? at.Body.Tall + R(14, 34) : 2, seconds, smoke);
                if (!high) for (int k = 0; k < 4; k++) Dot((Ring ? world.Wrap(row) : row) - world.Row(at.Body.At, 0) + R(-5, 5), 3, R(-40, 40), R(20, 80), R(3, 6), Pick("#D3D1C7", "#F1EFE8", "#B4B2A9"), R(0.3, 0.6), 220, at: at.Body.At);
            }
            busy--;
        }

        // The sword of the lion is quicker.
        IEnumerator Strike()
        {
            Also(Shake(at.Body, 0.3, 20, 30));
            Say(at.Body, "خد!", Amber);
            yield return Tracer(at.Body.At, at.Body.X - way * 24, 24, world.Row(from.Body), from.Body.Y + 16, seconds, smoke);
            if (Chance(50)) Land(own, new Mark(from.Body, from), at.Who, then: s => Thrown(s, -way)); else Say(from.Body, "يا ساتر!", Green);
        }
    }

    // ---- The sniper ----

    IEnumerator Snipe(Soldier from, Army own, Army enemy, Mark at)
    {
        Rearm(from);
        enemy.ShotAt = true; // they see the light
        yield return Aim(from, enemy, at);
        while (from.Body.InAir && !Over) yield return null; // hit meanwhile: not in the middle of its somersault
        if (Over || Upset(from)) yield break;
        if (at.Who is { Rides: true }) { Say(from.Body, Pick("راح فين؟", "؟"), Blue); yield break; }
        if (Live) yield return Bullets(from, own, enemy, at, 1, 0, archer: true, smoke: true);
        else yield return Shoot(from, own, enemy, at, from.Arm, Arc(from, at, 3600, 0, 0, 0.16, 0.5), archer: true, hit: s => Both(Splat(s.Body, "#E5483F"), Thrown(s, Way(from.Body, s.Body))));
    }

    /// <summary>A red dot wanders over the enemy and settles on one. It ends when it has rested there long enough; the dot stays until the shot.</summary>
    IEnumerator Aim(Soldier from, Army enemy, Mark at)
    {
        const double leg = 0.4, rest = 0.8;
        var others = enemy.All.Where(s => s.Body != at.Body && s.Ground == at.Body.At && !s.Away && !s.Manning && !s.Body.Free).OrderBy(_ => Random.Shared.Next()).Take(2).Select(s => s.Body);
        Actor[] stops = at.Body is Machine ? [at.Body] : [.. others, at.Body];
        bool settled = false;
        // It climbed into a vehicle meanwhile, or the vehicle is gone.
        bool Gone() => at.Who is { Rides: true } || at.Body is Machine && !Struck(at);
        Also(Shine());
        while (!settled && !Over && !Upset(from) && !Gone()) yield return null;

        IEnumerator Shine()
        {
            var dot = Enter(new Actor(9, 9, 32, Draw.RedDot) { Free = true, Floating = true, Size = 1.35 }, at: at.Body.At);
            dot.Art.IsHitTestVisible = false;
            double row = world.Row(stops[0]) - Way(from.Body, at.Body) * 60, y = stops[0].Y + stops[0].Tall * 0.8, was = world.Row(at.Body);
            double walk = leg * stops.Length, all = walk + rest + 0.3;
            bool seen = false;
            for (double t = 0; t < all && !Over && !Upset(from) && !Gone(); t += dt)
            {
                var on = stops[Math.Min(stops.Length - 1, (int)(t / leg))];
                double calm = t < walk ? 1 : 0.25, pull = Math.Min(1, dt * 11);
                if (on is Machine) row += world.Row(on) - was; // it goes along with it
                was = world.Row(on);
                row += (was + Math.Sin(t * 13) * 9 * calm - row) * pull;
                y += (on.Y + on.Tall * on.Size * 0.42 + Math.Sin(t * 17) * 7 * calm - y) * pull;
                (dot.At, dot.X, dot.Y) = (on.At, row - world.Row(on.At, 0), Math.Clamp(y, 2, on.At.Headroom - 12));
                if (!seen && t > walk) { seen = true; Also(Panic(at)); }
                settled = t > walk + rest;
                yield return null;
            }
            settled = true;
            Exit(dot);
        }
    }

    /// <summary>It has seen the light on its fur.</summary>
    IEnumerator Panic(Mark at)
    {
        if (at.Who is not { } s)
        {
            foreach (var army in new[] { left!, right! }) if (army.Ride is { Out: true } ride && ride.Body == at.Body) Say(ride.Crew.Body, Pick("مش أنا!", "يا ماما!"), Red);
            yield break;
        }
        Say(s.Body, Pick("مش أنا!", "يا ماما!", "أنا؟!"), Red);
        if (s.Busy || s.Body.Free) yield break;
        if (s.Animal is not null && !s.Body.InAir) s.Body.Vy = Spring(s.Body, 70);
        yield return Shake(s.Body, 0.7, 7, 45);
    }

    // ---- Bazooka and grenade ----

    /// <summary>Slow and heavy. It throws over everybody around the place where it lands, and the one who fired it.</summary>
    IEnumerator Rocket(Soldier from, Army own, Army enemy, Mark at)
    {
        yield return Raise(from, enemy);
        if (Upset(from)) yield break;
        bool good = Hits(own, enemy, at), back = !good && Parries(at), dud = Fizzles();
        var shot = Launch(from, from.Arm, at);
        double way = shot.Face, row = world.Row(at.Body) + (good || back ? 0 : way * R(Blast + 8, Blast + 26));
        Actor? smoke = null;
        if (Live)
        {
            Flash(from.Body, shot.X, shot.Y);
            smoke = Trail(shot);
        }
        Also(Recoil(from, own, lean: 62));
        var miss = new Miss();
        if (!good && !back) Also(Dodge(at, shot, miss));
        if (good && !dud && Decides(enemy, at, from, 2)) yield return Slowly(shot, at, 12);
        else if (Live)
        {
            shot.Angle = -way * 12;
            yield return Fly(shot, row, 10, Time(from.Body, at.Body, 1250, 0.8, 1.7), 30, way * 24);
        }
        else yield return Fly(shot, row, 8, Time(from.Body, at.Body, 1100, 0.9, 1.8), 76, way * 540);
        miss.Landed = true;
        if (smoke is not null) Exit(smoke);
        if (dud) { yield return Lie(shot); yield break; }
        if (back && There(at))
        {
            Also(Shake(at.Body, 0.3, 20, 30));
            Say(at.Body, "خد!", Amber);
            yield return Fly(shot, world.Row(from.Body), 12, Time(at.Body, from.Body, 1700, 0.45, 1), 40, -way * 720);
            GoOff(shot, own, new Mark(from.Body, from), at.Who, Chance(50), -way);
            yield break;
        }
        GoOff(shot, enemy, at, from, good, way);
        if (!good) yield return Laugh(at);
    }

    /// <summary>A rocket or a melon has arrived. Two hearts for the one it was meant for, and everybody near it is thrown over.</summary>
    void GoOff(Actor shot, Army army, Mark at, Soldier? by, bool good, double way)
    {
        const string juice = "#F0506A";
        var (ground, x, over) = (shot.At, shot.X, Over);
        Exit(shot);
        if (Live) Also(Explode(ground, x, 12, 84)); else Slices(ground, x);
        // Before the hit is counted: whoever stands near falls over with it.
        var near = Near(ground, x).Where(s => s != at.Who).ToList();
        if (good) Land(army, at, by, hearts: 2, then: s => Blown(s, way, Live ? null : juice));
        if (!over) foreach (var s in near) Also(Blown(s, s.Body.X == x ? way : Math.Sign(s.Body.X - x), Live ? null : juice));
    }

    /// <summary>A melon bursts: slices all over the place.</summary>
    void Slices(Spot ground, double x, double y = 12)
    {
        for (int i = 0; i < 5; i++) Also(Slice((i - 2) * R(26, 44) + R(-8, 8), R(110, 190)));

        IEnumerator Slice(double vx, double vy)
        {
            var slice = Enter(new Actor(15, 10, 17, Draw.MelonSlice) { Free = true, Floating = true }, x, y, ground);
            slice.Art.IsHitTestVisible = false;
            double spin = Math.Sign(vx) * R(300, 700);
            for (double t = 0; t < 1.2; t += dt)
            {
                if (slice.Y > 0 || vy > 0)
                {
                    vy -= Actor.Gravity * dt;
                    slice.X += vx * dt;
                    slice.Y = Math.Clamp(slice.Y + vy * dt, 0, ground.Headroom - 12);
                    slice.Angle += spin * dt;
                }
                slice.Art.Opacity = Math.Min(1, (1.2 - t) * 3);
                yield return null;
            }
            Exit(slice);
        }
    }

    /// <summary>It rolls to the enemy, everybody stares at it, and it goes off. No hearts, but whoever is near loses a turn.</summary>
    IEnumerator Lob(Soldier from, Army own, Army enemy, Mark at)
    {
        yield return Raise(from, enemy);
        if (Upset(from)) yield break;
        bool good = Hits(own, enemy, at), dud = Fizzles();
        var shell = Launch(from, from.Arm, at);
        from.Animal?.Hold(null);
        double way = shell.Face;
        var ground = at.Body.At;
        // Past those it misses, but never off their island.
        double goal = at.Body.X + way * (good ? R(-14, 8) : R(Blast + 14, Blast + 34));
        // An island may get narrower while it flies, rolls or is about to go off. A dud stays where it stopped.
        double On(double x) => Math.Clamp(x, -ground.Reach - 10, ground.Reach + 10);
        goal = On(goal);
        yield return Fly(shell, world.Row(ground, goal - way * R(56, 76)), 0, Time(from.Body, at.Body, 1500, 0.6, 1.3), 70, way * 540);
        shell.Angle = 0;
        if (!good) Also(Evade(at));
        goal = On(goal);
        yield return Fly(shell, world.Row(ground, goal), 0, 0.5, 6, way * 360);
        (shell.Angle, shell.At, shell.X) = (0, ground, goal = On(goal));
        if (dud) { yield return Lie(shell); yield break; }

        // Is it going to…?
        foreach (var s in Everybody.Where(s => s.Ground == ground && !s.Busy).Take(3)) Say(s.Body, "!", Red);
        double size = shell.Size;
        for (double t = 0; t < 0.95 && !Over; t += dt)
        {
            shell.X = goal = On(goal);
            Stare(shell, ground);
            shell.Angle = Math.Sin(t * 50) * 9;
            shell.Size = size * (1 + 0.16 * Math.Abs(Math.Sin(t * t * 14)));
            yield return null;
        }
        Exit(shell);
        if (Over) { Poof(shell); yield break; }
        Also(Live ? Explode(ground, goal, 12, 84) : FeatherBurst(ground, goal, 12));
        if (at.Who is null && good) Land(enemy, at, null);
        foreach (var s in Near(ground, goal).ToList())
        {
            Skip(s, 2.5);
            Say(s.Body, Live ? Pick("إيه ده؟!", "ودني!") : Pick("ريش!", "عطسسس"), Blue);
            Also(Blown(s, s.Body.X == goal ? way : Math.Sign(s.Body.X - goal), null));
        }
        FaceFront(ground);
    }

    /// <summary>Whoever has nothing to do looks at it.</summary>
    void Stare(Actor it, Spot? ground = null)
    {
        foreach (var s in Everybody)
            if (!s.Body.Free && !s.Away && !s.Manning && (ground is null || s.Ground == ground && !s.Busy) && Way(s.Body, it) is not 0 and var way) s.Body.Face = way;
    }

    void FaceFront(Spot ground)
    {
        foreach (var s in Everybody) if (s.Ground == ground && !s.Busy && !s.Away && !s.Manning) s.Body.Face = ArmyOf(s).Way;
    }

    // ---- At something in the sky ----

    /// <summary>It leans back until its weapon points there.</summary>
    IEnumerator LeanTo(Actor body, Actor target)
    {
        double up = target.Y + target.H * target.Size * 0.4 - body.Y - 16, far = Math.Abs(Gap(body, target));
        double angle = -body.Face * Math.Clamp(Math.Atan2(up, far) * 180 / Math.PI * 0.9, 0, 55);
        for (double t = 0; t < 0.15 && !body.Free; t += dt) { body.Angle = angle * Math.Min(1, t / 0.15); yield return null; }
        if (!body.Free) body.Angle = angle;
    }

    /// <summary>One modern shot at the saucer. It counts as one in the air, whatever the weapon.</summary>
    IEnumerator Salute(Soldier from, Actor saucer)
    {
        var body = from.Body;
        yield return LeanTo(body, saucer);
        double way = body.Face, high = saucer.H * saucer.Size * 0.4;
        bool rocket = from.Weapon == Weapon.Bazooka, bang = rocket || from.Weapon == Weapon.Grenade;
        if (Live && !bang)
        {
            var (x, y) = Muzzle(from, way);
            Flash(body, x, y);
            Case(body, x - way * 32, y);
            Also(Down());
            yield return Tracer(body.At, x, y, world.Row(saucer) + R(-22, 22), saucer.Y + high, Time(body, saucer, 4200, 0.12, 0.4), from.Weapon == Weapon.Sniper);
            yield break;
        }
        var shot = Launch(from, from.Arm, new Mark(saucer, null));
        shot.Face = way;
        Actor? smoke = null;
        if (rocket && Live) { Flash(body, shot.X, shot.Y); smoke = Trail(shot); }
        if (from.Weapon == Weapon.Grenade) from.Animal?.Hold(null);
        Also(Down());
        yield return Seek(shot, new Mark(saucer, null), R(-22, 22), 0, Time(body, saucer, 1500, 0.5, 1.2), 24, rocket && Live ? 0 : 360);
        if (smoke is not null) Exit(smoke);
        if (bang) Pop(shot, from.Weapon); else Splash(shot, from.Arm);

        IEnumerator Down()
        {
            yield return Wait(0.25);
            if (!body.Free) body.Angle = 0;
            yield return Wait(0.8);
            Rearm(from);
        }
    }

    /// <summary>A rocket, a melon or a grenade goes off in the air.</summary>
    void Pop(Actor shot, Weapon weapon)
    {
        var (ground, x, y) = (shot.At, shot.X, shot.Y);
        Exit(shot);
        if (Live) Also(Explode(ground, x, Math.Max(12, y), 84));
        else if (weapon == Weapon.Bazooka) Slices(ground, x, y);
        else Also(FeatherBurst(ground, x, Math.Max(12, y)));
    }


    /// <summary>Each modern weapon at a helicopter, wherever it flies meanwhile, or at a tank. However many arrive, they are one hit.</summary>
    IEnumerator Hunt(Soldier from, Army own, Army enemy, Ride ride)
    {
        var (body, target) = (from.Body, ride.Body);
        double Side() => Way(body, target) is not 0 and var way ? way : own.Way;
        body.Face = Side();
        if (from.Weapon == Weapon.Sniper)
        {
            Rearm(from);
            enemy.ShotAt = true;
            yield return Aim(from, enemy, new Mark(target, null));
            while (body.InAir && !Over) yield return null;
        }
        else
            // Straight above it is out of reach: a moment later it is somewhere else.
            for (double t = 0; t < 1 && ride.Out && ride.Flies && !Over && Math.Abs(Gap(body, target)) < 90; t += dt) yield return null;
        body.Face = Side();
        if (!Over && !Upset(from) && ride.Out) yield return Volley(from, own, enemy, ride);
        if (!body.Free) body.Face = own.Way;
    }

    /// <summary>All the shots of one attack at a vehicle.</summary>
    IEnumerator Volley(Soldier from, Army own, Army enemy, Ride ride)
    {
        yield return Raise(from, enemy);
        if (Upset(from) || !ride.Out) yield break;
        var (body, target, at) = (from.Body, ride.Body, new Mark(ride.Body, null));
        bool sniper = from.Weapon == Weapon.Sniper;
        double Side() => Way(body, target) is not 0 and var way ? way : own.Way;
        if (ride.Flies) yield return LeanTo(body, target);
        bool good = Reached(enemy, ride, sniper ? 80 : 62);
        int count = from.Weapon switch { Weapon.Pistol => Pair, Weapon.Gun => Salvo, _ => 1 }, lucky = Random.Shared.Next(count), busy = count;
        bool fired = false;
        for (int i = 0; i < count; i++)
        {
            if (Upset(from)) { busy -= count - i; break; }
            fired = true;
            Also(from.Weapon is Weapon.Bazooka or Weapon.Grenade ? Big(good) : Live ? Line(good && i == lucky) : Piece(good && i == lucky));
            yield return Wait(Live ? 0.09 : 0.12);
        }
        if ((from.Weapon != Weapon.Bazooka || !fired) && !body.Free) body.Angle = 0; // whoever fires a bazooka falls back by itself
        while (busy > 0) yield return null;
        if (!good && ride.Out) Say(ride.Crew.Body, Pick("هاها", "ولا الهوا"), Green);

        IEnumerator Line(bool hit)
        {
            // Light is so quick that it only has to know where the vehicle will be.
            double row = world.Row(target), y = target.Y;
            yield return null;
            double seconds = Time(body, target, sniper ? 6000 : 4200, 0.1, 0.4), ahead = seconds / Math.Max(dt, 0.001);
            (row, y) = (world.Row(target) + (Toward(row, world.Row(target)) - row) * ahead, target.Y + (target.Y - y) * ahead);
            var (x0, y0) = Muzzle(from, Side());
            Flash(body, x0, y0);
            Case(body, x0 - Side() * 32, y0);
            double high = target.H * target.Size;
            // Those that miss a helicopter pass under it.
            if (hit || !ride.Flies) y += high * R(0.35, 0.5); else (row, y) = (row + Side() * R(80, 120), Math.Max(8, y - R(6, 20)));
            yield return Tracer(body.At, x0, y0, row, y, seconds, sniper);
            if (hit && ride.Out)
            {
                for (int i = 0; i < 5; i++) Dot(target.X, target.Y + high * 0.4, R(-80, 80), R(-20, 80), R(2.5, 4.5), Pick("#FFD23F", "#FFFBE6", "#F47B20"), R(0.3, 0.5), 220, at: target.At);
                Land(enemy, at, from);
            }
            busy--;
        }

        IEnumerator Piece(bool hit)
        {
            var shot = Launch(from, from.Arm, at);
            shot.Face = Side();
            double seconds = sniper ? Time(body, target, 3600, 0.16, 0.5) : Time(body, target, 1500, 0.5, 1.1);
            yield return Seek(shot, at, hit ? 0 : shot.Face * R(60, 90), hit ? 0 : 34, seconds, sniper ? 0 : 24, 480);
            if (hit && ride.Out) { Splash(shot, from.Arm); Land(enemy, at, from); } else yield return Past(shot);
            busy--;
        }

        // A grenade cannot roll up there: it goes off where it arrives.
        IEnumerator Big(bool hit)
        {
            bool rocket = from.Weapon == Weapon.Bazooka;
            var shot = Launch(from, from.Arm, at);
            shot.Face = Side();
            Actor? smoke = null;
            if (rocket)
            {
                if (Live) { Flash(body, shot.X, shot.Y); smoke = Trail(shot); }
                Also(Recoil(from, own, lean: 62));
            }
            else from.Animal?.Hold(null);
            yield return Seek(shot, at, hit ? 0 : shot.Face * R(80, 110), hit ? 0 : 34, Time(body, target, 1200, 0.7, 1.4), 24, rocket && Live ? 0 : 480);
            if (smoke is not null) Exit(smoke);
            if (hit && ride.Out)
            {
                var (ground, x) = (shot.At, shot.X);
                Pop(shot, from.Weapon);
                Land(enemy, at, from);
                // Beside a tank somebody may stand.
                if (!ride.Flies && !Over)
                    foreach (var s in Near(ground, x).ToList())
                    {
                        if (!rocket) Skip(s, 2.5);
                        Also(Blown(s, s.Body.X == x ? own.Way : Math.Sign(s.Body.X - x), Live || !rocket ? null : "#F0506A"));
                    }
            }
            else yield return Past(shot);
            busy--;
        }
    }

    // ---- The dud ----

    /// <summary>One rocket or grenade in ten, once in a war, and never when the next hit decides.</summary>
    bool Fizzles()
    {
        if (dudded || visited || sudden || last || Over || !Chance(10)) return false;
        leftovers++;
        return dudded = true;
    }

    /// <summary>It lies there. Everybody creeps closer. Then it opens, and a small flag comes out.</summary>
    IEnumerator Lie(Actor shell)
    {
        var ground = shell.At;
        double x = Math.Clamp(shell.X, -ground.Reach, ground.Reach);
        yield return Fly(shell, world.Row(ground, x), 0, 0.35, 16);
        (shell.Angle, shell.At, shell.X) = (0, ground, x);
        var crowd = Everybody.Where(s => s.Ground == ground && !s.Away && Ready(s)).OrderBy(s => Math.Abs(s.Body.X - x)).ToArray();
        foreach (var s in crowd)
        {
            s.Busy = true;
            s.Body.Walks++;
            s.Animal?.Hold(null); // paws free, and nothing hides what lies there
        }
        if (crowd.Length > 0) Say(crowd[0].Body, "؟", Blue);

        // Each stops behind the one before it.
        var places = crowd.GroupBy(s => s.Body.X < x).SelectMany(g => g.Select((s, i) => (Who: s, Goal: x + (g.Key ? -1 : 1) * (30 + i * 22)))).ToArray();
        for (double t = 0; t < 2.4 && !Over; t += dt)
        {
            foreach (var (s, goal) in places)
            {
                if (s.Body.Free || s.Body.InAir) continue;
                bool closer = (goal - s.Body.X) * (x - s.Body.X) > 0; // never back
                // A few steps, a stop, a few steps.
                if (s.Animal is not null && closer && Math.Sin(t * 6 + goal) > -0.3) Go(s.Body, goal, 38);
                if (Way(s.Body, shell) is not 0 and var way) s.Body.Face = way;
            }
            yield return null;
        }
        if (!Over)
        {
            var flag = Enter(new Actor(34, 36, 17, Draw.BoomFlag) { Free = true, Floating = true }, x + 12, 8, ground);
            flag.Art.IsHitTestVisible = false;
            foreach (var s in crowd)
            {
                Say(s.Body, Pick("بوم؟!", "هههه", "يا راجل!"), Amber);
                if (s.Animal is null) Also(Shake(s.Body, 0.5, 12, 30)); else if (!s.Body.InAir && !s.Body.Free) s.Body.Vy = Spring(s.Body, 100);
            }
            yield return Grow(flag, 0.1, 1.25, 0.15);
            for (double t = 0; t < 1.3 && !Over; t += dt) { flag.Angle = Math.Sin(t * 9) * 5; yield return null; }
            Exit(flag);
        }
        Poof(shell);
        Exit(shell);
        leftovers--;
        foreach (var s in crowd)
        {
            s.Busy = false;
            Rearm(s);
            if (Over) continue;
            s.Body.Face = ArmyOf(s).Way;
            Also(Regain(s));
        }
    }

    // ---- The last shot ----

    /// <summary>This hit is the end of a massive war, and nothing can come between.</summary>
    bool Decides(Army enemy, Mark at, Soldier by, int hearts = 1) =>
        massive && kit.Modern && finale && !Over && !last && !(straw && enemy == left) && (sudden || enemy.Hearts <= (by.Golden ? 2 * hearts : hearts))
        // A lion that raises its sword may be gone when the shot arrives.
        && There(at) && at.Who is { } who && who is not { Busy: true, Weapon: Weapon.Own, Animal.Species: Species.Lion };

    /// <summary>So slow that every head follows it. Whatever else is in the air does not decide any more.</summary>
    IEnumerator Slowly(Actor shot, Mark at, double y)
    {
        const double seconds = 2.2;
        last = true;
        Also(Talk(at.Body, "لأ لأ لأ!", seconds - 0.2));
        double from = world.Row(shot), y0 = shot.Y, way = shot.Face;
        for (double t = 0; t < seconds; t += dt)
        {
            double part = t / seconds;
            MoveTo(shot, from + (Toward(from, world.Row(at.Body)) - from) * part);
            shot.Y = y0 + (y - y0) * part + 4 * Math.Min(26, Math.Max(0, shot.At.Headroom - 40)) * part * (1 - part);
            shot.Angle = way * (part * 2 - 1) * 14;
            Stare(shot);
            yield return null;
        }
        last = false;
    }

    // ---- The bush ----

    /// <summary>The sniper of an ambush sits in a bush. It takes a step whenever nobody looks.</summary>
    IEnumerator Lurk(Soldier s, Army own)
    {
        var body = s.Body;
        body.Walks++;
        while (body.InAir) yield return null;
        leftovers++;
        var bush = Enter(new Bush { Floating = true, Face = own.Way }, body.X, 0, body.At);
        for (double t = 0; t < 0.3 && own.Hidden; t += dt)
        {
            bush.Size = 0.1 + 0.9 * t / 0.3;
            body.Art.Opacity = 1 - t / 0.3;
            yield return null;
        }
        bush.Size = 1;
        double blink = R(0.5, 1), step = 1, goal = body.X;
        if (own.Hidden) body.Art.Opacity = 0;
        for (int steps = 0; own.Hidden; blink -= dt, step -= dt)
        {
            // Left, right, nobody? Now.
            bush.Look = step > 0.7 ? 0 : step > 0.35 ? -1 : 1;
            bush.Shut = blink < 0.13;
            if (blink < 0) blink = R(0.6, 1.6);
            if (step < 0) (step, goal) = (1.3, ++steps > 2 ? goal : goal + own.Way * 15);
            bool moves = !Go(body, goal, 70);
            (bush.X, bush.Y, bush.Angle) = (body.X, moves ? 4 : 0, moves ? own.Way * 7 : 0);
            yield return null;
        }
        body.Art.Opacity = 1;
        for (int i = 0; i < 9; i++) Dot(bush.X + R(-22, 22), R(8, 40), R(-70, 70), R(20, 90), R(4, 7), Pick("#5FA035", "#74B843", "#4E8C2C"), R(0.5, 0.9), 200, at: bush.At);
        Exit(bush);
        leftovers--;
        Also(Regain(s)); // when it has shot
    }

    // ---- The jetpack ----

    /// <summary>To any island with a jetpack. It always ends on the ground.</summary>
    /// <param name="broken">It sputters, and comes down head over heels.</param>
    IEnumerator Soar(Actor a, Spot to, double x, bool broken = false)
    {
        a.Walks++;
        while (a.InAir && !a.Free) yield return null;
        var pack = new Jetpack(a, kit.Finish);
        Enter(pack, a.X, a.Y, a.At);
        bool on = true, sputters = false;
        Also(Burn());
        yield return Wait(0.3);
        double Goal() => Math.Clamp(x, -to.Reach, to.Reach);
        double from = world.Row(a), goal = Toward(from, world.Row(to, Goal())), way = Math.Sign(goal - from), seconds = Math.Clamp(Math.Abs(goal - from) / 1500, 0.8, 1.6);
        // It may have come in at the other side by then.
        double On(double part) => Ring ? world.Wrap(from + (goal - from) * part) : from + (goal - from) * part;
        if (broken)
        {
            // Up, down a little, and the rest of the way without it.
            double high = Math.Max(0, world.Spots.Min(s => s.Headroom) - a.Tall - 14);
            a.Angle = 0;
            yield return Fly(a, from + (goal - from) * 0.55, Math.Min(46, high), seconds * 0.6, 16);
            sputters = true;
            Say(a, "بف... بف...", Amber);
            yield return Fly(a, On(0.75), Math.Min(18, high), 0.35, 8);
            yield return Fly(a, On(1), 0, 0.55, 40, way * 360);
        }
        else
        {
            a.Angle = way * 14;
            yield return Fly(a, goal, 0, seconds, 100);
        }
        (a.At, a.X) = (to, Goal());
        Land(a);
        on = false;

        IEnumerator Burn()
        {
            double puff = 0;
            for (double t = 0; on; t += dt)
            {
                pack.Follow();
                pack.Power = sputters ? Chance(35) ? R(0.3, 0.9) : 0 : Math.Min(1, t * 4);
                if ((puff -= dt) < 0)
                {
                    puff = sputters ? 0.05 : 0.08;
                    // Down to the ground at most: below it is the text of the island.
                    double life = R(0.3, 0.6), size = R(5, 9), low = Math.Max(0, a.Y - size);
                    Dot(a.X - a.Face * 21 + R(-6, 2), a.Y + size, R(-20, 20), -Math.Min(R(20, 50), low / life), size, sputters ? Pick("#5C5852", "#8E8980") : Pick("#F1EFE8", "#D3D1C7"), life, at: a.At);
                }
                yield return null;
            }
            Exit(pack);
        }
    }
}
