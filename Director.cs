using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>
/// Runs one script and owns its props. A script is an iterator:
/// "yield return null" waits one frame, "yield return X()" runs script X to its end.
/// </summary>
public abstract class Director(World world)
{
    protected const string Pink = "#ED93B1", Amber = "#EF9F27", Blue = "#85B7EB", Green = "#5DCAA5", Red = "#E24B4A";

    protected readonly World world = world;
    readonly Stack<IEnumerator> script = new();
    readonly List<Stack<IEnumerator>> side = [];
    readonly List<Actor> props = [];
    /// <summary>The own clothes of everybody in a costume.</summary>
    readonly Dictionary<Animal, Action<Canvas>?> own = [];

    protected double dt => world.Dt;
    protected double clock => world.Clock;
    /// <summary>The screen where new props and dots appear.</summary>
    protected abstract Spot Here { get; }

    public void Run(IEnumerator next)
    {
        ClearStage();
        script.Push(next);
    }

    public virtual void ClearStage()
    {
        script.Clear();
        side.Clear();
        foreach (var a in props) world.Remove(a);
        props.Clear();
        foreach (var x in own.Keys.ToList()) OwnClothes(x);
    }

    /// <summary>Clothes for this scene only. However the scene ends, the animal gets its own back.</summary>
    protected void Costume(Animal x, Action<Canvas> draw)
    {
        own.TryAdd(x, x.Outfit);
        x.Dress(draw);
    }

    protected void OwnClothes(Animal x)
    {
        if (own.Remove(x, out var clothes)) x.Dress(clothes);
    }

    public virtual bool Advance()
    {
        bool running = Advance(script);
        side.RemoveAll(s => !Advance(s));
        return running;
    }

    static bool Advance(Stack<IEnumerator> s)
    {
        while (s.Count > 0)
        {
            var top = s.Peek();
            if (!top.MoveNext()) s.Pop();
            else if (top.Current is IEnumerator inner) s.Push(inner);
            else return true;
        }
        return false;
    }

    // ---- Stage directions ----

    protected static double R(double min, double max) => min + Random.Shared.NextDouble() * (max - min);
    protected static bool Chance(int percent) => Random.Shared.Next(100) < percent;
    protected static T Pick<T>(params T[] options) => options[Random.Shared.Next(options.Length)];

    protected T Enter<T>(T actor, double x = 0, double y = 0, Spot? at = null) where T : Actor
    {
        (actor.X, actor.Y, actor.At) = (x, y, at ?? Here);
        props.Add(actor);
        world.Add(actor);
        return actor;
    }

    protected void Exit(Actor a) { props.Remove(a); world.Remove(a); }

    protected void Also(IEnumerator background) { var s = new Stack<IEnumerator>(); s.Push(background); side.Add(s); }

    protected static TextBlock Letters(string text, double size, string color) =>
        new() { Text = text, FontSize = size, FontWeight = FontWeights.Bold, Foreground = Draw.Paint(color), FlowDirection = FlowDirection.RightToLeft };

    protected void Emit(UIElement art, double x, double y, double vx, double vy, double life, double pull = 0, Spot? at = null) =>
        world.Emit(at ?? Here, art, x, y, vx, vy, life, pull);

    protected void Say(Actor who, string text, string color) =>
        world.Speak(who.At, Letters(text, 13, color), who.X + who.Face * 15 - 4, who.Y + who.Tall * who.Size + 13, who.Face * 4, 5, 1.3);

    protected void Dot(double x, double y, double vx, double vy, double size, string color, double life, double pull = 0, bool hollow = false, Spot? at = null) =>
        Emit(new Ellipse { Width = size, Height = size, Fill = hollow ? null : Draw.Paint(color), Stroke = Draw.Paint(color), StrokeThickness = 1 }, x, y, vx, vy, life, pull, at);

    protected void Burst(Actor at, int count, double speed, params string[] colors)
    {
        for (int i = 0; i < count; i++)
            Dot(at.X, at.Y + at.H / 2, R(-speed, speed), R(-speed * 0.3, speed), R(2.5, 5), Pick(colors), R(0.5, 1.1), 220, at: at.At);
    }

    protected void Poof(Actor at)
    {
        for (int i = 0; i < 12; i++) Dot(at.X - 5 + R(-10, 10), at.Y + R(6, 40), R(-35, 35), R(-15, 30), R(6, 13), Pick("#D3D1C7", "#F1EFE8", "#B4B2A9"), R(0.4, 0.8), at: at.At);
    }

    protected void Twinkle(Actor at) => Emit(Letters("✦", 11, Amber), at.X + R(-20, 14), at.Y + R(24, 54), 0, 4, 1.2, 0, at.At);

    /// <summary>Show a name over a head for a while.</summary>
    protected void Tag(Animal cat, double seconds = 3) => Also(NameTag(cat, seconds));

    IEnumerator NameTag(Animal cat, double seconds)
    {
        var tag = Enter(new Sign(cat.Name), at: cat.At);
        for (double t = 0; t < seconds; t += dt) { Follow(tag, cat); yield return null; }
        Exit(tag);
    }

    protected static void Follow(Actor sign, Animal cat)
    {
        (sign.At, sign.X, sign.Free) = (cat.At, cat.X, true);
        sign.Y = Math.Min(cat.Y + cat.Tall + 15, cat.At.Headroom - sign.H - 1);
    }

    protected IEnumerator Wait(double seconds)
    {
        for (double t = 0; t < seconds; t += dt) yield return null;
    }

    /// <summary>One frame of movement along a platform. True when the target is reached.</summary>
    protected bool Go(Actor a, double target, double speed)
    {
        target = Math.Clamp(target, -a.At.Reach, a.At.Reach);
        double gap = target - a.X, step = speed * dt;
        if (Math.Abs(gap) <= Math.Max(1, step)) { a.X = target; return true; }
        a.Face = Math.Sign(gap);
        a.X += a.Face * step;
        a.Moving = true;
        return false;
    }

    /// <summary>A new walk replaces one that is still going, or the two would pull in opposite directions for ever.</summary>
    protected IEnumerator Walk(Actor a, double target, double speed = 40)
    {
        int walk = ++a.Walks;
        while (walk == a.Walks && !Go(a, target, speed)) yield return null;
    }

    /// <summary>The jump speed, held back when the platform is close to the top of the screen.</summary>
    protected static double Spring(Actor a, double speed) =>
        Math.Min(speed, Math.Sqrt(2 * Actor.Gravity * Math.Max(4, a.At.Headroom - Math.Max(a.Floor, a.Y) - a.Tall - 14)));

    protected IEnumerator Jump(Actor a, double speed = 105, double to = double.NaN, bool flip = false)
    {
        speed = Spring(a, flip ? speed * 1.45 : speed);
        double from = a.X, airtime = 2 * speed / Actor.Gravity, t = 0;
        if (!double.IsNaN(to) && Math.Abs(to - from) > 1) a.Face = Math.Sign(to - from);
        a.Vy = speed;
        while (a.InAir)
        {
            t += dt;
            double part = Math.Min(1, t / airtime);
            if (!double.IsNaN(to)) a.X = from + (to - from) * part;
            if (flip) a.Angle = a.Face * 360 * part;
            yield return null;
        }
        a.Angle = 0;
    }

    /// <summary>The screens are a ring here: what leaves the last one comes in at the first.</summary>
    protected virtual bool Ring => false;

    /// <summary>A place across all screens, as the shortest way from there leads to it.</summary>
    protected double Toward(double from, double row) => Ring ? world.Nearest(from, row) : row;

    /// <summary>How far it is to the right, or less than 0 to the left.</summary>
    protected double Gap(Actor from, Actor to) => Toward(world.Row(from), world.Row(to)) - world.Row(from);

    protected void MoveTo(Actor a, double row) => world.MoveTo(a, Ring ? world.Wrap(row) : row);

    /// <summary>Travel in an arc to any place on any screen. It hangs in the air until Land.</summary>
    protected IEnumerator Fly(Actor a, double row, double y, double seconds, double height = 0, double spin = 0)
    {
        double x0 = world.Row(a), y0 = a.Y, angle = a.Angle;
        row = Toward(x0, row);
        a.Free = a.Floating = a.Airborne = true;
        if (Math.Abs(row - x0) > 1) a.Face = Math.Sign(row - x0);
        double room = Math.Min(a.At.Headroom, world.SpotAt(Ring ? world.Wrap(row) : row).Headroom) - a.Tall - 10;
        height = Math.Clamp(room - Math.Max(y0, y), 0, height);
        for (double t = dt; ; t += dt)
        {
            double part = Math.Min(1, t / seconds);
            MoveTo(a, x0 + (row - x0) * part);
            a.Y = y0 + (y - y0) * part + 4 * height * part * (1 - part);
            a.Angle = angle + spin * part;
            if (part >= 1) break;
            yield return null;
        }
        a.Airborne = false;
        a.Angle = angle + spin % 360;
    }

    protected static void Land(Actor a)
    {
        a.Free = a.Floating = a.Airborne = false;
        a.Y = a.Vy = a.Angle = 0;
    }

    protected IEnumerator Rise(Actor a, double to = 0)
    {
        for (a.Y = -a.Tall * a.Size; a.Y < to; a.Y += 90 * dt) yield return null;
        a.Y = to;
    }

    protected IEnumerator Sink(Actor a)
    {
        for (; a.Y > -a.Tall * a.Size - 8; a.Y -= 90 * dt) yield return null;
        Exit(a);
    }

    protected IEnumerator Shake(Actor a, double seconds, double degrees, double speed)
    {
        for (double t = 0; t < seconds; t += dt) { a.Angle = Math.Sin(t * speed) * degrees; yield return null; }
        a.Angle = 0;
    }

    protected IEnumerator Grow(Actor a, double from, double to, double seconds)
    {
        for (double t = 0; t < seconds; t += dt) { a.Size = from + (to - from) * t / seconds; yield return null; }
        a.Size = to;
    }

    // ---- Shared by solo and joint scenes ----

    protected IEnumerator Eat(Animal cat, Actor food)
    {
        Say(cat, "♥", Pink);
        yield return Wait(0.6);
        for (int bite = 0; bite < 4; bite++)
        {
            yield return Shake(cat, 0.35, 8, 18);
            food.Size -= 0.22;
            food.X -= Math.Sign(food.X - cat.X) * 1.5;
            for (int i = 0; i < 2; i++) Dot(food.X, 6, R(-25, 25), R(20, 50), 2, Blue, 0.5, 200, at: food.At);
            Say(cat, "نم", Amber);
            yield return Wait(0.35);
        }
        Exit(food);
    }

    /// <summary>Two cats on the same platform: tag, then catch, then hearts.</summary>
    protected IEnumerator PlayTogether(Animal cat, Animal friend)
    {
        Say(friend, "!", Amber);
        Say(cat, "♥", Pink);
        yield return Jump(cat, 100);
        yield return Chase(friend, cat, 3, 80);

        // Catch: each one heads the ball back to the other.
        Also(Walk(friend, 38, 60));
        yield return Walk(cat, -38, 60);
        yield return Wait(0.5);
        (cat.Face, friend.Face) = (1, -1);
        var ball = Enter(new Actor(10, 10, 15, Draw.Ball) { Floating = true }, -22, 12, cat.At);
        for (int i = 0; i < 6; i++)
        {
            double from = i % 2 == 0 ? -22 : 22;
            Also(Jump(i % 2 == 0 ? cat : friend, 70));
            for (double t = 0; t < 0.75; t += dt)
            {
                ball.X = from - 2 * from * (t / 0.75);
                ball.Y = 12 + Math.Sin(Math.PI * t / 0.75) * 22;
                ball.Angle += 400 * dt * Math.Sign(-from);
                yield return null;
            }
        }
        Exit(ball);
        Also(Walk(friend, 22, 40));
        yield return Walk(cat, -22, 40);
        yield return Wait(0.2);
        (cat.Face, friend.Face) = (1, -1);
        for (int i = 0; i < 3; i++) { Say(i % 2 == 0 ? cat : friend, "♥", Pink); yield return Wait(0.6); }
    }

    /// <summary>The runner goes edge to edge and leaps over the hunter on every turn.</summary>
    protected IEnumerator Chase(Actor runner, Actor hunter, int laps, double speed)
    {
        for (int i = 0; i < laps; i++)
        {
            double goal = runner.X > 0 ? -runner.At.Reach : runner.At.Reach;
            for (double t = 0; t < 6 && !Go(runner, goal, speed); t += dt)
            {
                double gap = hunter.X - runner.X;
                if (!runner.InAir && Math.Sign(gap) == runner.Face && Math.Abs(gap) < 40) runner.Vy = Spring(runner, 160);
                if (Math.Abs(gap) > 34) Go(hunter, runner.X, speed * 0.75);
                if (!hunter.InAir && Chance(2)) hunter.Vy = 80;
                yield return null;
            }
        }
        while (runner.InAir || hunter.InAir) yield return null;
    }
}
