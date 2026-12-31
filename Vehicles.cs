using System.Collections;
using System.Windows.Controls;

namespace AttendanceIsland;

/// <summary>A vehicle and the soldier in it.</summary>
class Ride(Machine body, Soldier crew)
{
    public readonly Machine Body = body;
    public readonly Soldier Crew = crew;
    public bool Flies => Body is Copter;
    /// <summary>It can be shot at: in the air, or rolling.</summary>
    public bool Out;
    /// <summary>Its crew sits in it and goes where it goes.</summary>
    public bool Manned;
    public int Hits;
    /// <summary>Its height without the swaying, how far it leans, and how hard it still shakes from a hit.</summary>
    public double Y, Lean, Shock;
}

/// <summary>The helicopter and the tank of the massive war: one for each army, once, and never for straw.</summary>
public partial class War
{
    /// <summary>So many hits bring a helicopter down.</summary>
    const int Enough = 2;
    /// <summary>With less room above an island there is no flying over it.</summary>
    const double LeastSky = 78;

    int calling; // generals who still order a vehicle
    int riding; // vehicles on the stage, or ordered
    int waiting; // vehicles that want to shoot: soldiers let them go first

    /// <summary>It had a helicopter, and that was not shot down.</summary>
    bool Flown(Army army) => army.Ride is { Flies: true, Hits: < Enough };

    /// <summary>Both armies order theirs. Neither waits for the other.</summary>
    void Reinforce(Army one, Army two)
    {
        if (!kit.Modern) return;
        var flyer = Kit.Flyer(edge, straw, Random.Shared);
        foreach (var (own, enemy) in new[] { (one, two), (two, one) })
        {
            if (own.General.Animal is null) continue;
            calling++;
            riding++;
            Also(own.Side == flyer && Lowest(one.All.Concat(two.All).Select(s => s.Ground)) >= LeastSky ? Sortie(own, enemy) : Rollout(own, enemy));
        }
    }

    /// <summary>The least room above these islands and those between them.</summary>
    double Lowest(IEnumerable<Spot> islands)
    {
        double from = islands.Min(s => s.Offset), to = islands.Max(s => s.Offset);
        return world.Spots.Where(s => s.Offset >= from && s.Offset <= to).Min(s => s.Headroom);
    }

    /// <summary>The least room on the way from one place to another, also round the ring.</summary>
    double Under(double from, double to)
    {
        double low = Math.Min(from, to), high = Math.Max(from, to), whole = world.Whole;
        return world.Spots.Where(s => new[] { 0, -whole, whole }.Any(turn => s.Offset + turn <= high && s.Offset + s.Area.Width + turn > low)).Select(s => s.Headroom).DefaultIfEmpty(world.Spots.Min(s => s.Headroom)).Min();
    }

    // ---- Who goes along ----

    /// <summary>The general speaks, with a radio in its paw if there is somebody at the other end.</summary>
    IEnumerator Order(Army own, bool radio, params string[] words)
    {
        var general = own.General;
        for (double t = 0; t < 6 && !Ready(general); t += dt) yield return null;
        bool free = Ready(general);
        if (free)
        {
            general.Busy = true;
            general.Body.Walks++;
            if (radio) general.Animal!.Hold(kit.Finish.Radio());
        }
        foreach (var line in words)
        {
            Also(Shake(general.Body, 0.5, 6, 24));
            yield return Talk(general.Body, line, 1.35);
        }
        if (free)
        {
            if (clock >= general.DazedUntil) Rearm(general); else Also(Sober(general));
            general.Busy = false;
        }
        calling--;
    }

    /// <summary>Any soldier but the general, unless that is alone. Null when the war is over first.</summary>
    IEnumerator Board(Army own, Action<Soldier> chosen)
    {
        while (!Over)
        {
            var who = own.All.Where(s => (own.All.Count == 1 || s != own.General) && Ready(s) && !s.Body.InAir).ToArray();
            if (who.Length == 0) { yield return null; continue; }
            var s = Pick(who);
            (s.Busy, s.Away, s.Rides) = (true, true, true);
            s.Turns++; // this is its attack
            s.Body.Walks++;
            s.Body.Face = own.Way;
            s.Animal!.Hold(null);
            chosen(s);
            yield break;
        }
    }

    void Dismiss(Army own, Soldier s)
    {
        (s.Busy, s.Away, s.Rides) = (false, false, false);
        (s.Body.Size, s.Body.Face) = (1, own.Way);
        if (clock >= s.DazedUntil) Rearm(s); else Also(Sober(s));
    }

    /// <summary>Everybody's sky has room for a few shots only. A vehicle goes before the soldiers. While the shot that decides is on its way it flies on, but holds its fire.</summary>
    IEnumerator Room(Ride ride, Func<IEnumerator> shoot)
    {
        waiting++;
        while ((flying >= Crowd || last) && !Over && ride.Hits < Enough) { Sway(ride); yield return null; }
        waiting--;
        if (Over || ride.Hits >= Enough) yield break; // too late for this one
        flying++;
        Also(shoot());
    }

    // ---- The helicopter ----

    IEnumerator Sortie(Army own, Army enemy)
    {
        yield return Order(own, true, "محتاجين دعم جوي!", "الخط مشغول، برجاء الانتظار");
        Soldier? pilot = null;
        yield return Board(own, s => pilot = s);
        if (pilot is null) { riding--; yield break; }

        var (body, ground, way) = (pilot.Body, pilot.Ground, own.Way);
        var copter = Bring(new Copter(own.Side, kit.Finish), Outside(ground, way), 0, ground);
        var ride = own.Ride = new Ride(copter, pilot);
        copter.Face = way;
        (ride.Y, copter.Size) = Sky(ground.Headroom);
        Also(Jump(body, 90));
        Say(body, "هنا هنا!", Green);
        yield return Cruise(ride, world.Row(body), ride.Y, 1.1, on: ground);
        yield return Cruise(ride, world.Row(body), 3, 0.4);
        while (body.InAir) yield return null;
        Also(Grow(body, 1, copter.Size, 0.3));
        yield return Fly(body, world.Row(body), 16, 0.35, 26);
        Seat(ride);
        if (!Over)
        {
            yield return Cruise(ride, world.Row(copter), Sky(ground.Headroom).Y, 0.5);
            ride.Out = true;
            Say(body, Pick("طيرااان!", "أنا فوق!"), Amber);
            yield return Raids();
        }
        if (ride.Hits < Enough) yield return Reach(world.Row(ground, pilot.Place), over: true);
        ride.Out = false;
        if (ride.Hits >= Enough) yield return Crash(ride);
        else
        {
            yield return Cruise(ride, world.Row(copter), 3, 0.5);
            Alight(ride);
            Also(Grow(body, copter.Size, 1, 0.3));
            yield return Leap(body, ground, pilot.Place);
            Also(Depart());
        }
        Dismiss(own, pilot);
        riding--;

        // Three drops and a turn after each. With several islands of the enemy, one after the other.
        IEnumerator Raids()
        {
            Spot[] islands = [.. enemy.All.Select(s => s.Ground).Distinct().OrderBy(g => way * g.Offset)];
            for (int i = 0; i < 3 && !Over && ride.Hits < Enough; i++)
            {
                var at = Aimed(enemy, pilot, islands[Math.Min(i, islands.Length - 1)]);
                yield return Reach(world.Row(at.Body), over: false);
                if (Over || ride.Hits >= Enough) yield break;
                yield return Room(ride, () => Drop(ride, own, enemy, at));
                if (Over || ride.Hits >= Enough) yield break;
                var spot = copter.At;
                double on = Math.Clamp(copter.X + (copter.Face < 0 ? -1 : 1) * R(90, 140), 80 - spot.Middle, Math.Max(80 - spot.Middle, spot.Area.Width - spot.Middle - 80));
                yield return Cruise(ride, world.Row(spot, on), ride.Y, 0.6);
            }
        }

        // To another place in the sky, as low as the lowest island on the way asks for. An army that has fallen or won comes home fast.
        // With three screens or more it always flies on in the same direction, so that it comes over every one of them on its way round.
        IEnumerator Reach(double row, bool over)
        {
            double here = world.Row(copter), to = Over ? Toward(here, row) : row;
            bool round = !Over && world.Spots.Count > 2 && copter.At != world.SpotAt(row) && world.Spots.Min(s => s.Headroom) >= LeastSky;
            if (round) to = here + way * world.Wrap(way * (row - here));
            double far = Math.Abs(to - here);
            yield return Cruise(ride, to, Sky(Under(here, to)).Y, Over && over ? Math.Clamp(far / 1900, 0.4, 1.1) : Math.Max(Math.Clamp(far / 900, 0.9, 1.8), far / 1100), home: over);
        }

        IEnumerator Depart()
        {
            yield return Cruise(ride, world.Row(copter), Sky(ground.Headroom).Y, 0.4, home: true);
            yield return Cruise(ride, world.Row(ground, Outside(ground, way)), ride.Y, 1.1, on: ground, home: true);
            Remove(copter);
        }
    }

    /// <summary>Just off the screen, on the side of its own army.</summary>
    static double Outside(Spot at, double way) => way > 0 ? -at.Middle - Copter.Wide / 2 - 5 : at.Area.Width - at.Middle + Copter.Wide / 2 + 5;

    /// <summary>How high it flies and how big it is under a sky like this.</summary>
    static (double Y, double Size) Sky(double headroom)
    {
        double size = Math.Clamp((headroom - 50) / Copter.High, 0.55, 1);
        return (Math.Min(100, headroom - Copter.High * size - 4), size);
    }

    T Bring<T>(T machine, double x, double y, Spot at) where T : Machine
    {
        Enter(machine, x, y, at);
        Enter(machine.Front, x, y, at);
        machine.Carry(null);
        return machine;
    }

    void Remove(Machine machine)
    {
        Exit(machine.Front);
        Exit(machine);
    }

    void Seat(Ride ride)
    {
        ride.Manned = true;
        ride.Body.Carry(ride.Crew.Animal);
    }

    void Alight(Ride ride)
    {
        ride.Manned = false;
        Machine.Release(ride.Crew.Animal!);
    }

    /// <summary>Draws a helicopter where it is, swaying a little.</summary>
    void Sway(Ride ride)
    {
        var m = ride.Body;
        ride.Shock = Math.Max(0, ride.Shock - dt * 1.6);
        // The sky may get lower meanwhile.
        m.Y = Math.Min(ride.Y + Math.Sin(clock * 5) * 1.6 * Math.Min(1, ride.Y / 20), Math.Max(3, m.At.Headroom - Copter.High * m.Size - 2));
        m.Angle = ride.Lean + Math.Sin(clock * 38) * 13 * ride.Shock;
        m.Carry(ride.Manned ? ride.Crew.Animal : null);
    }

    /// <summary>A helicopter flies there, leaning into its way, and turns round for it. Two hits end the flight at once.</summary>
    /// <param name="on">Stay on this screen, even beyond its edge.</param>
    /// <param name="home">Also when the war is decided.</param>
    IEnumerator Cruise(Ride ride, double row, double y, double seconds, Spot? on = null, bool home = false)
    {
        var m = ride.Body;
        double row0 = world.Row(m), y0 = ride.Y, size0 = m.Size, far = row - row0;
        // Under a lower sky it gets smaller, before it is there.
        double size = y < 10 ? size0 : Sky(on?.Headroom ?? Under(row0, row)).Size;
        double look = Math.Abs(far) > 30 ? Math.Sign(far) : m.Face < 0 ? -1 : 1;
        bool decided = Over;
        for (double t = dt; ; t += dt)
        {
            double part = Math.Min(1, t / seconds), climb = Soft(Math.Min(1, part * (Math.Abs(far) > 30 ? 2 : 1)));
            double now = row0 + far * Soft(part);
            if (on is null) MoveTo(m, now); else (m.At, m.X) = (on, now - world.Row(on, 0));
            (ride.Y, m.Size) = (y0 + (y - y0) * climb, size0 + (size - size0) * climb);
            m.Face = look > 0 ? Math.Min(1, m.Face + dt * 7) : Math.Max(-1, m.Face - dt * 7);
            if (Math.Abs(m.Face) < 0.45) m.Face = look * 0.45; // never so narrow that its pilot sticks out
            ride.Lean = Math.Clamp(6 * part * (1 - part) * far / seconds / 45, -13, 13);
            Sway(ride);
            if (part >= 1) break;
            if (ride.Out && (ride.Hits >= Enough || Over && !decided && !home)) yield break;
            yield return null;
        }
        m.Face = look;

        static double Soft(double part) => part * part * (3 - 2 * part);
    }

    /// <summary>Straight down on somebody: water, or a bomb.</summary>
    IEnumerator Drop(Ride ride, Army own, Army enemy, Mark at)
    {
        var from = ride.Body;
        var load = Enter(new Actor(18, 24, 15, kit.Finish == Finish.Toy ? Draw.WaterBalloon : Draw.Bomb) { Free = true, Floating = true, Size = 1.15 }, from.X, Math.Max(0, from.Y - 6), from.At); // where it is drawn: a lower sky may hold it down
        load.Art.IsHitTestVisible = false;
        Say(ride.Crew.Body, Pick("خد دي!", "سلامات!"), Amber);
        // From above no fort helps.
        bool good = Chance(Campaign.Odds(own.Aim, archer: false, cover: false, smoke: clock < enemy.SmokeUntil));
        var ground = at.Body.At;
        double x = Math.Clamp(at.Body.X + (good ? 0 : (Chance(50) ? 1 : -1) * R(36, 52)), -ground.Width / 2 + 10, ground.Width / 2 - 10);
        double row0 = world.Row(load), row = Toward(row0, world.Row(ground, x)), y0 = load.Y, y = !good ? 0 : Math.Min(y0, at.Who is null ? 40 : 24);
        double seconds = Math.Clamp(Math.Sqrt(2 * Math.Max(0, y0 - y) / Actor.Gravity), 0.35, 0.8);
        var miss = new Miss();
        if (!good) Also(Dodge(at, load, miss));
        for (double t = dt; ; t += dt)
        {
            double part = Math.Min(1, t / seconds);
            MoveTo(load, row0 + (row - row0) * part);
            load.Y = y0 + (y - y0) * part * part;
            if (part >= 1) break;
            yield return null;
        }
        miss.Landed = true;
        flying--;
        Exit(load);
        Impact(load.At, load.X, y, "#5AB4F0", "#1F5E98");
        if (good) Land(enemy, at, ride.Crew, then: Dirty); else yield return Laugh(at);
    }

    /// <summary>Two hits were enough: the pilot goes home under a parachute, and the helicopter spins down behind the next island.</summary>
    IEnumerator Crash(Ride ride)
    {
        var (m, pilot) = (ride.Body, ride.Crew);
        var (body, ground) = (pilot.Body, pilot.Ground);
        Alight(ride);
        Also(Spin());
        Also(Grow(body, m.Size, 1, 0.3));
        Also(Talk(body, Pick("يا مامااا!", "بنقع!"), 1.3));
        body.Angle = 0;
        double row = Toward(world.Row(body), world.Row(ground, pilot.Place)), far = Math.Abs(row - world.Row(body));
        double high = Math.Clamp(Math.Min(body.At.Headroom, ground.Headroom) - body.Tall - 40, 24, 130);
        // Thrown out, most of the way home.
        yield return Fly(body, row - Math.Sign(row - world.Row(body)) * Math.Min(60, far), Math.Max(high, Math.Min(body.Y, high + 20)), Math.Clamp(far / 1900, 0.4, 1.2), 40, 360);
        yield return Chute(body, ground, pilot.Place);

        IEnumerator Spin()
        {
            var smoke = Trail(m);
            Say(m, "كح كح", Amber);
            double x0 = m.X, x = Math.Clamp(m.X, -m.At.Reach, m.At.Reach), way = m.Face < 0 ? -1 : 1, y0 = m.Y, low = -m.H * m.Size - 20, speed = 60;
            double slide = Math.Max(0.5, Math.Abs(x - x0) / 700), turn = 200;
            bool boom = false;
            for (double t = 0; m.Y > low; t += dt)
            {
                m.X = x0 + (x - x0) * Math.Min(1, t / slide);
                turn = Math.Min(620, turn + 700 * dt);
                m.Angle += way * turn * dt;
                // It sinks behind the island, but only once it is over it.
                if (t < slide) m.Y = y0 + Math.Sin(t * 9) * 5;
                else
                {
                    m.Free = false;
                    m.Y -= (speed += 330 * dt) * dt;
                }
                if (m.Y + m.H / 2 * m.Size < 22 && !boom)
                {
                    boom = true;
                    Exit(smoke);
                    Impact(m.At, m.X, 8, "#F1EFE8", "#B4B2A9");
                }
                m.Carry(null);
                yield return null;
            }
            Remove(m);
        }
    }

    // ---- The tank ----

    IEnumerator Rollout(Army own, Army enemy)
    {
        yield return Order(own, false, Pick("هاتوا الدبابة!", "اطلعي يا دبابة!"));
        Soldier? driver = null;
        yield return Board(own, s => driver = s);
        if (driver is null) { riding--; yield break; }

        var (body, ground, way) = (driver.Body, driver.Ground, own.Way);
        double size = Math.Min(Shared ? 0.8 : 1, (ground.Headroom - 4) / Tank.WithDriver);
        // Never into the other half of an island that both share.
        // The island gets wider and narrower with its panel, so every place is asked for anew.
        double Front() => Shared ? Math.Max(-ground.Reach, -66) : ground.Reach - 50;
        var tank = Bring(new Tank(own.Side, kit.Finish) { Size = size, Face = way }, way * Math.Max(-ground.Reach, Front() - 100), -Tank.High * size - 4, ground);
        var ride = own.Ride = new Ride(tank, driver);
        for (; tank.Y < 0; tank.Y += 110 * dt) { tank.Carry(null); yield return null; }
        tank.Y = 0;
        tank.Carry(null);
        while (body.InAir) yield return null;
        Also(Grow(body, 1, size, 0.4));
        yield return Fly(body, world.Row(tank), 34 * size, 0.45, 40);
        Seat(ride);
        ride.Out = true;
        Say(body, Pick("وسّع يا جدع!", "بيب بيب!"), Amber);
        for (int i = 0; i < 2 && !Over; i++)
        {
            yield return Drive(() => way * Math.Max(-ground.Reach, Front() - 26 * (1 - i)), 80);
            if (Over) break;
            yield return Room(ride, () => Fire(ride, own, enemy));
            if (Over) break;
            yield return Recoil();
            tank.Face = way; // it may have shot the other way round
        }
        tank.Face = way;
        Rolled();
        ride.Out = false;

        // It has had enough.
        var crew = new List<Soldier> { driver };
        tank.Layer(7); // behind its smoke, and behind those who push it
        var smoke = Trail(tank);
        Say(tank, "كح كح", Amber);
        for (double t = 0; t < 0.9 && !Over; t += dt) { tank.Angle = Math.Sin(t * 45) * 2.5; Rolled(); yield return null; }
        tank.Angle = 0;
        Say(body, Pick("عطلت!", "البنزين خلص!"), Red);
        Alight(ride);
        Also(Grow(body, size, 1, 0.3));
        yield return Leap(body, ground, Hands(0));
        foreach (var s in own.All.Where(s => s.Ground == ground && s.Animal is not null && Ready(s) && !s.Body.InAir).Take(Over ? 0 : 2))
        {
            s.Busy = s.Pushes = true;
            crew.Add(s);
            Also(March(s.Body, Hands(crew.Count - 1), 0.5));
        }
        yield return Wait(Over ? 0.1 : 0.55);
        double End() => -way * Math.Max(0, ground.Reach - 18);
        double pace = Math.Max(75, Math.Abs(End() - tank.X) / 2.6), beat = 0;
        var pushed = crew.Select((_, i) => way * Hands(i)).ToArray();
        for (double t = 0; t < 6 && Math.Abs(End() - tank.X) > 1; t += dt)
        {
            double end = End(), before = tank.X;
            tank.X += Math.Clamp(end - tank.X, -1, 1) * Math.Min(Math.Abs(end - tank.X), pace * (Over ? 2 : 1) * dt);
            tank.Angle = Math.Sin(clock * 20) * 0.8;
            Rolled();
            for (int i = 0; i < crew.Count; i++)
            {
                var b = crew[i].Body;
                b.Walks++;
                // Those who had to begin in front of the tank walk slower than it goes, until it is ahead of them.
                pushed[i] = Math.Min(pushed[i] - Math.Abs(tank.X - before) / 2, Behind(i));
                (b.X, b.Face, b.Moving, b.Angle) = (way * pushed[i], -way, true, -way * 9);
            }
            if ((beat -= dt) < 0) { beat = 1.1; Say(Pick(crew.ToArray()).Body, Pick("هيلا هوب!", "زقوا!", "تقيلة أوي"), Green); }
            yield return null;
        }
        Exit(smoke);
        foreach (var s in crew) s.Body.Angle = 0;
        // Over the edge, and out of sight behind the island.
        for (double speed = 30, lean = 0; tank.Y > -Tank.High * size - 30; tank.Y -= (speed += 260 * dt) * dt)
        {
            tank.Angle = -way * (lean = Math.Min(26, lean + 60 * dt));
            Rolled();
            yield return null;
        }
        Remove(tank);
        foreach (var s in crew)
        {
            if (s.Rides) Dismiss(own, s); else s.Busy = s.Pushes = false;
            if (!Over && clock >= s.DazedUntil) Also(Stroll(s, own));
        }
        riding--;

        // Where they push, seen in the direction of their army. On a shared island they begin in their own half.
        double Behind(int i) => way * tank.X + Tank.Wide / 2 * size + 6 + i * 20;
        double Hands(int i) => way * (Shared ? Math.Min(Behind(i), -20 - (2 - i) * 16) : Behind(i));

        void Rolled() => tank.Carry(ride.Manned ? driver.Animal : null);

        IEnumerator Drive(Func<double> goal, double speed)
        {
            for (double t = 0; t < 6 && !Over && Math.Abs(goal() - tank.X) > 1; t += dt)
            {
                tank.X += Math.Clamp(goal() - tank.X, -speed * dt, speed * dt);
                tank.Y = Math.Abs(Math.Sin(clock * 24)) * 1.2;
                Rolled();
                yield return null;
            }
            tank.Y = 0;
            Rolled();
        }

        IEnumerator Recoil()
        {
            for (double t = 0; t < 0.5; t += dt)
            {
                double jolt = Math.Sin(Math.PI * Math.Min(1, t / 0.5));
                tank.Angle = -tank.Face * 5 * jolt;
                tank.X -= tank.Face * (t < 0.2 ? 60 : 0) * dt;
                Rolled();
                yield return null;
            }
            tank.Angle = 0;
            Rolled();
        }
    }

    /// <summary>A snowball as big as a head, or a shell.</summary>
    IEnumerator Fire(Ride ride, Army own, Army enemy)
    {
        var tank = (Tank)ride.Body;
        var at = Aimed(enemy, ride.Crew);
        bool toy = kit.Finish == Finish.Toy, good = Hits(own, enemy, at);
        if (Way(tank, at.Body) is not 0 and var way && way != tank.Face)
        {
            tank.Face = way;
            tank.Carry(ride.Manned ? ride.Crew.Animal : null);
        }
        var (x, y) = tank.On(Tank.MuzzleX, Tank.MuzzleY);
        var shot = Enter(toy ? new Actor(11, 11, 16, Draw.Snowball) { Size = 2.3 } : new Actor(26, 12, 16, Draw.Shell) { Size = 1.25 }, x, y - (toy ? 12 : 7), tank.At);
        (shot.Free, shot.Floating, shot.Face, shot.Art.IsHitTestVisible) = (true, true, tank.Face, false);
        tank.Kick = 1;
        if (toy) for (int i = 0; i < 7; i++) Dot(x, y, tank.Face * R(10, 60), R(-20, 30), R(5, 10), Pick("#FFFFFF", "#D8EAFB"), R(0.3, 0.6), at: tank.At);
        else Flash(tank, x, y);
        Say(ride.Crew.Body, "بووم!", Amber);
        var miss = new Miss();
        if (!good) Also(Dodge(at, shot, miss));
        double aside = good ? 0 : shot.Face * R(38, 56);
        yield return Seek(shot, at, aside, good ? 12 : 2, Time(tank, at.Body, 1500, 0.55, 1.2), 46, toy ? 420 : 0);
        miss.Landed = true;
        flying--;
        Exit(shot);
        Impact(shot.At, shot.X, shot.Y, "#FFFFFF", "#85B7EB");
        if (good && Struck(at)) Land(enemy, at, ride.Crew, then: Dirty); else yield return Laugh(at);
    }

    // ---- Shots at a vehicle ----

    /// <summary>Whom a vehicle shoots at. Somebody in a vehicle is hit only with it.</summary>
    /// <param name="on">Rather somebody on this island.</param>
    Mark Aimed(Army enemy, Soldier from, Spot? on = null)
    {
        var there = enemy.All.Where(s => s.Ground == on && !s.Away && !s.Body.Free).ToArray();
        var who = there.Length > 0 ? Pick(there) : Anyone(enemy, from);
        return enemy.Ride is { Out: true } ride && ride.Crew == who ? new Mark(ride.Body, null) : new Mark(who.Body, who);
    }

    /// <summary>The vehicle that this soldier shoots at instead of somebody on the ground. All of them do when nobody else is left there.</summary>
    Ride? Tempting(Army enemy, Soldier from, Soldier who)
    {
        if (enemy.Ride is not { Out: true } ride) return null;
        if (ride.Crew == who) return ride;
        bool near = world.Apart(ride.Body.At, from.Ground) < 2;
        return near && Chance(ride.Flies ? 55 : 25) ? ride : null;
    }

    /// <summary>One shot at a helicopter, wherever it flies meanwhile, or at a tank, where it is wasted.</summary>
    IEnumerator ShootAt(Soldier from, Army own, Army enemy, Ride ride)
    {
        var at = new Mark(ride.Body, null);
        if (from is { Weapon: Weapon.Own, Animal.Species: Species.Lion })
        {
            // A sword is no use against what flies.
            if (!ride.Flies) { yield return Sword(from, own, enemy, at); yield break; }
            yield return Raise(from, enemy);
            for (int i = 0; i < 2; i++) { Say(from.Body, i == 0 ? "انزل هنا!" : "عالية أوي!", Red); yield return Jump(from.Body, 150); }
            yield break;
        }
        if (from.Weapon != Weapon.Own) { yield return Hunt(from, own, enemy, ride); yield break; }
        yield return Raise(from, enemy);
        // One alone in the air is everybody's target, so each of them hits less often.
        bool good = Reached(enemy, ride);
        var shot = Launch(from, from.Arm, at);
        if (from is { Weapon: Weapon.Own, Animal.Species: Species.Dog or Species.Panda }) from.Animal.Hold(null); // it threw what it had
        double way = shot.Face;
        yield return Seek(shot, at, good ? 0 : way * R(60, 90), good ? 0 : 34, Time(from.Body, ride.Body, 1500, 0.5, 1.1), 24, 480);
        if (good && ride.Out) { Splash(shot, from.Arm); Land(enemy, at, from); yield break; }
        yield return Past(shot);
        if (ride.Out) Say(ride.Crew.Body, Pick("هاها", "ولا الهوا"), Green);
    }

    /// <summary>A tank cannot be missed.</summary>
    static bool Reached(Army enemy, Ride ride, int odds = 62) => !ride.Flies || Chance(enemy.All.Count == 1 ? 28 : odds);

    /// <summary>Beside its target, and gone.</summary>
    IEnumerator Past(Actor shot)
    {
        for (double t = 0; t < 0.4; t += dt)
        {
            shot.X += shot.Face * 260 * dt;
            shot.Y = Math.Max(0, Math.Min(shot.Y + (60 - 500 * t) * dt, shot.At.Headroom - shot.H * shot.Size - 2));
            shot.Art.Opacity = 1 - t / 0.4;
            yield return null;
        }
        Exit(shot);
    }

    /// <summary>The only enemy is climbing in, floating home or pushing its tank: they let it be for a moment.</summary>
    IEnumerator Lost(Soldier from, Soldier who)
    {
        Say(from.Body, who.Body.Free ? Pick("راح فين؟", "؟") : Pick("هو بيعمل إيه؟", "استنوا يخلص!"), Blue);
        yield return Shake(from.Body, 0.6, 7, 14);
    }

    /// <summary>It is a soldier, or a vehicle that is still out.</summary>
    bool Struck(Mark at) => at.Who is not null || new[] { left, right }.Any(a => a?.Ride is { Out: true } ride && ride.Body == at.Body);

    /// <summary>In an arc to something that may move on the way. Without spin its nose points where it flies.</summary>
    /// <param name="aside">So far beside it.</param>
    /// <param name="up">So far above the ground, or above the middle of a vehicle.</param>
    IEnumerator Seek(Actor shot, Mark at, double aside, double up, double seconds, double height, double spin)
    {
        double row0 = world.Row(shot), y0 = shot.Y, was = world.Row(at.Body), row = Toward(row0, was) + aside;
        for (double t = dt; ; t += dt)
        {
            double part = Math.Min(1, t / seconds), y = up, x1 = world.Row(shot), y1 = shot.Y;
            if (at.Who is null)
            {
                // It may leave the last screen meanwhile and come in at the first.
                double now = world.Row(at.Body), moved = now - was;
                if (Ring && Math.Abs(moved) > world.Whole / 2) moved -= Math.Sign(moved) * world.Whole;
                (row, was) = (row + moved, now);
                y = at.Body.Y + at.Body.H * at.Body.Size * 0.4 + up;
            }
            MoveTo(shot, row0 + (row - row0) * part);
            shot.Y = Math.Min(shot.At.Headroom - shot.H * shot.Size - 3, y0 + (y - y0) * part + 4 * height * part * (1 - part));
            if (spin != 0) shot.Angle += shot.Face * spin * dt;
            else shot.Angle = -shot.Face * Math.Atan2(shot.Y - y1, Math.Max(1, Math.Abs(world.Row(shot) - x1))) * 180 / Math.PI;
            if (part >= 1) break;
            yield return null;
        }
    }

    /// <summary>A helicopter shakes, and comes down the second time. A tank does not care.</summary>
    void Strike(Ride ride)
    {
        if (!ride.Out) return;
        var pilot = ride.Crew.Body;
        if (!ride.Flies)
        {
            Say(ride.Body, "طن!", Blue);
            Say(pilot, Pick("ولا خدش!", "حد خبط؟"), Green);
            return;
        }
        ride.Shock = 1;
        if (++ride.Hits < Enough) Say(pilot, Pick("إيه ده!", "بالراحة!"), Red);
    }

    /// <summary>Water, snow or smoke where something big comes down.</summary>
    void Impact(Spot at, double x, double y, string fill, string line)
    {
        if (kit.Finish == Finish.Army) Also(Explode(at, x, Math.Max(12, y), 62)); else Also(Splosh());

        IEnumerator Splosh()
        {
            var splash = Enter(new Actor(72, 44, 28, c => Draw.Splosh(c, fill, line)) { Free = true, Floating = true }, x, Math.Max(0, y - 14), at);
            splash.Art.IsHitTestVisible = false;
            for (int i = 0; i < 8; i++) Dot(x, y + 12, R(-90, 90), R(20, 110), R(3, 6), fill, R(0.4, 0.8), 260, at: at);
            for (double t = 0; t < 0.55; t += dt)
            {
                splash.Size = Math.Min(1, 0.35 + t * 6);
                splash.Art.Opacity = Math.Min(1, (0.55 - t) * 4);
                yield return null;
            }
            Exit(splash);
        }
    }

    /// <summary>What a bomb or a shell leaves on somebody. The soot is gone long before they make up.</summary>
    IEnumerator Dirty(Soldier s)
    {
        if (s.Animal is not { } x) yield break;
        if (kit.Finish == Finish.Army) yield return Soot(x, 2.4); else Say(x, Pick("اتبليت!", "ساقعة!"), Blue);
    }

    /// <summary>A truce: the vehicle goes, and whoever sat in it will find its way home.</summary>
    void Abandon(Ride ride)
    {
        if (ride.Body.Art.Parent is not null) Poof(ride.Body);
        if (ride.Crew.Body.Airborne) ride.Crew.Body.Free = true;
    }

    /// <summary>It is still up there, with or without its helicopter.</summary>
    bool Aloft(Animal x) => x.Free && x.Y > 30 && new[] { left, right }.Any(a => a?.Ride is { Flies: true } ride && ride.Crew.Rides && ride.Crew.Animal == x);

    // ---- The parade ----

    /// <summary>The helicopter of the winners crosses every screen over their parade and pulls a banner. Its pilot marches below, so a duck flies it.</summary>
    IEnumerator FlyPast(Army winners)
    {
        yield return Wait(1.2);
        var camps = winners.All.Select(s => s.Ground).ToArray();
        var spots = world.Spots.Count > 2 && world.Spots.Min(s => s.Headroom) >= LeastSky ? [.. world.Spots] : world.Spots.Where(s => s.Offset >= camps.Min(c => c.Offset) && s.Offset <= camps.Max(c => c.Offset)).ToArray();
        double way = winners.Way, tail = Copter.Wide / 2 + 190, low = spots[0].Offset, high = spots[^1].Offset + spots[^1].Area.Width;
        var (y, size) = Sky(spots.Min(s => s.Headroom));
        var copter = Bring(new Copter(winners.Side, kit.Finish, alone: true) { Size = size, Face = way }, 0, y, spots[0]);
        var cloth = Enter(new Actor(150, 26, 9, c => Draw.Streamer(c, winners.Side, "إحنا الأبطال!", way)) { Free = true, Floating = true, Size = size }, 0, y, spots[0]);
        cloth.Art.IsHitTestVisible = false;
        double length = high - low + tail + Copter.Wide / 2, speed = length / (4 + 2 * spots.Length);
        for (double done = 0; done < length; done += speed * dt)
        {
            double row = way > 0 ? low - Copter.Wide / 2 + done : high + Copter.Wide / 2 - done;
            Put(copter, row, y + Math.Sin(clock * 3) * 2);
            copter.Angle = way * 4;
            copter.Carry(null);
            Put(cloth, row - way * size * 184, y + 40 * size + Math.Sin(clock * 3 - 1) * 3);
            cloth.Angle = Math.Sin(clock * 4) * 2;
            yield return null;
        }
        Exit(cloth);
        Remove(copter);

        // Beyond the last screen it stays with the last island, out of sight.
        void Put(Actor a, double row, double high)
        {
            a.At = spots.LastOrDefault(s => row >= s.Offset) ?? spots[0];
            (a.X, a.Y) = (row - world.Row(a.At, 0), high);
        }
    }
}
