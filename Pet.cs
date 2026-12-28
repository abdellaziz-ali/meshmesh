using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AttendanceIsland;

public enum Mood { Normal, Alert, Party }

/// <summary>
/// A tiny theatre on the top edge of the island. Every scene is a script (an iterator):
/// "yield return null" waits one frame, "yield return X()" runs script X to its end.
/// </summary>
public class Pet : Canvas
{
    public const double Ground = 52;
    const string Pink = "#ED93B1", Amber = "#EF9F27", Blue = "#85B7EB", Green = "#5DCAA5";

    class Particle { public required UIElement Art; public double X, Y, Vx, Vy, Pull, Life, Age; }

    readonly DispatcherTimer timer = new(DispatcherPriority.Render);
    readonly Cat cat = new("#EF9F27", "#854F0B");
    readonly List<Actor> actors = [];
    readonly List<Particle> particles = [];
    readonly Stack<IEnumerator> script = new();
    readonly List<Stack<IEnumerator>> side = [];
    readonly Func<double> islandWidth;
    readonly (string Name, Func<IEnumerator> Play)[] scenes;

    Mood mood;
    bool away, calm;
    int lastScene = -1, outfitScenes;
    double clock, dt;
    DateTime last = DateTime.UtcNow;

    public Pet(Func<double> islandWidth)
    {
        this.islandWidth = islandWidth;
        scenes =
        [
            ("تستحمى", Bath), ("تلعب مع صاحبها", Friend), ("تطارد الفار", MouseChase), ("تتسوّق", Shopping),
            ("تصطاد سمك", Fishing), ("تشتغل", Work), ("سكيت بورد", Skate),
        ];
        Height = Ground;
        FlowDirection = FlowDirection.LeftToRight;
        ClipToBounds = true; // guests and props rise from behind the island
        Enter(cat);
        cat.Art.Cursor = Cursors.Hand;
        cat.Art.MouseLeftButtonUp += (_, _) => Poke();
        timer.Tick += (_, _) => Step();
        IsVisibleChanged += (_, _) => Wake();
        SizeChanged += (_, _) => Place();
    }

    public IEnumerable<string> SceneNames => scenes.Select(s => s.Name);

    public void Play(int scene)
    {
        lastScene = scene;
        Run(scenes[scene].Play());
    }

    public Mood Mood
    {
        set
        {
            if (mood == value) return;
            mood = value;
            Run(mood == Mood.Normal ? Sit(1) : Excited());
        }
    }

    /// <summary>Nobody at the computer: the cat sleeps and the animation stops completely.</summary>
    public bool Away
    {
        set
        {
            if (away == value) return;
            away = value;
            Run(Sit(1));
            cat.Sleeping = away;
            if (away) cat.Y = cat.Vy = 0;
            Wake();
        }
    }

    void Wake()
    {
        last = DateTime.UtcNow;
        timer.IsEnabled = IsVisible && !away && SystemParameters.ClientAreaAnimation;
        Place();
    }

    void Poke()
    {
        Say(cat, "♥", Pink);
        Run(Jump(cat, 132, flip: Chance(50)));
    }

    // ---- Engine ----

    void Run(IEnumerator next)
    {
        ClearStage();
        script.Clear();
        script.Push(next);
    }

    void ClearStage()
    {
        foreach (var a in actors.Where(a => a != cat)) Children.Remove(a.Art);
        actors.RemoveAll(a => a != cat);
        side.Clear();
        cat.Hold(null);
        cat.Floor = cat.Angle = 0;
        cat.Y = Math.Max(0, cat.Y);
        cat.Art.Opacity = 1;
        cat.Sleeping = calm = false;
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

    void Step()
    {
        var now = DateTime.UtcNow;
        dt = Math.Min(0.15, (now - last).TotalSeconds);
        last = now;
        clock += dt;
        foreach (var a in actors) { a.Moving = false; a.Fall(dt); }
        if (!Advance(script)) Run(Next());
        side.RemoveAll(s => !Advance(s));
        timer.Interval = TimeSpan.FromMilliseconds(calm && particles.Count == 0 ? 120 : 33);
        MoveParticles();
        Place();
    }

    void Place()
    {
        double middle = ActualWidth / 2;
        foreach (var a in actors)
        {
            a.X = Math.Clamp(a.X, -Reach - 8, Reach + 8);
            a.Pose(clock);
            SetLeft(a.Art, middle + a.X - a.W / 2);
            SetTop(a.Art, Ground - a.H - a.Y);
        }
    }

    void MoveParticles()
    {
        foreach (var p in particles)
        {
            p.Age += dt;
            p.Vy -= p.Pull * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Art.Opacity = Math.Clamp((p.Life - p.Age) * 3, 0, 1);
            SetLeft(p.Art, ActualWidth / 2 + p.X);
            SetTop(p.Art, Math.Max(-2, Ground - p.Y));
        }
        foreach (var p in particles.Where(p => p.Age > p.Life || p.Y < 0).ToList())
        {
            particles.Remove(p);
            Children.Remove(p.Art);
        }
    }

    // ---- Stage directions ----

    double Reach => Math.Max(10, islandWidth() / 2 - 26);
    static double R(double min, double max) => min + Random.Shared.NextDouble() * (max - min);
    static bool Chance(int percent) => Random.Shared.Next(100) < percent;

    T Enter<T>(T actor, double x = 0, double y = 0) where T : Actor
    {
        (actor.X, actor.Y) = (x, y);
        actors.Add(actor);
        Children.Add(actor.Art);
        return actor;
    }

    void Exit(Actor a) { actors.Remove(a); Children.Remove(a.Art); }

    void Also(IEnumerator background) { var s = new Stack<IEnumerator>(); s.Push(background); side.Add(s); }

    void Emit(UIElement art, double x, double y, double vx, double vy, double life, double pull = 0)
    {
        if (particles.Count > 40) return;
        art.IsHitTestVisible = false;
        SetZIndex(art, 30);
        Children.Add(art);
        particles.Add(new Particle { Art = art, X = x, Y = y, Vx = vx, Vy = vy, Life = life, Pull = pull });
    }

    void Say(Actor who, string text, string color) =>
        Emit(new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Draw.Paint(color) },
            who.X + who.Face * 15 - 4, who.Y + who.H * who.Size + 13, who.Face * 4, 5, 1.3);

    void Dot(double x, double y, double vx, double vy, double size, string color, double life, double pull = 0, bool hollow = false) =>
        Emit(new Ellipse { Width = size, Height = size, Fill = hollow ? null : Draw.Paint(color), Stroke = Draw.Paint(color), StrokeThickness = 1 }, x, y, vx, vy, life, pull);

    IEnumerator Wait(double seconds)
    {
        for (double t = 0; t < seconds; t += dt) yield return null;
    }

    /// <summary>One frame of movement. True when the target is reached.</summary>
    bool Go(Actor a, double target, double speed)
    {
        target = Math.Clamp(target, -Reach, Reach);
        double gap = target - a.X, step = speed * dt;
        if (Math.Abs(gap) <= Math.Max(1, step)) { a.X = target; return true; }
        a.Face = Math.Sign(gap);
        a.X += a.Face * step;
        a.Moving = true;
        return false;
    }

    IEnumerator Walk(Actor a, double target, double speed = 40)
    {
        while (!Go(a, target, speed)) yield return null;
    }

    IEnumerator Jump(Actor a, double speed = 105, double to = double.NaN, bool flip = false)
    {
        double from = a.X, airtime = 2 * speed / 420, t = 0;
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

    IEnumerator Rise(Actor a, double to = 0)
    {
        for (a.Y = -a.H * a.Size; a.Y < to; a.Y += 90 * dt) yield return null;
        a.Y = to;
    }

    IEnumerator Sink(Actor a)
    {
        for (; a.Y > -a.H * a.Size - 8; a.Y -= 90 * dt) yield return null;
        Exit(a);
    }

    IEnumerator Shake(Actor a, double seconds, double degrees, double speed)
    {
        for (double t = 0; t < seconds; t += dt) { a.Angle = Math.Sin(t * speed) * degrees; yield return null; }
        a.Angle = 0;
    }

    // ---- Everyday life ----

    IEnumerator Next()
    {
        if (mood != Mood.Normal) return Excited();
        if (Chance(35))
        {
            int pick;
            do pick = Random.Shared.Next(scenes.Length); while (pick == lastScene);
            lastScene = pick;
            if (outfitScenes > 0 && --outfitScenes == 0) cat.Dress(null);
            return scenes[pick].Play();
        }
        return Random.Shared.Next(100) switch
        {
            < 25 => Walk(cat, R(-Reach, Reach), 34),
            < 40 => Hops(),
            < 50 => Jump(cat, 132, flip: true),
            < 85 => Sit(R(2, 5)),
            _ => Nap(R(6, 12)),
        };
    }

    IEnumerator Excited()
    {
        Say(cat, mood == Mood.Alert ? "!" : "♥", mood == Mood.Alert ? Amber : Pink);
        yield return Jump(cat, 125, Math.Clamp(cat.X + R(-40, 40), -Reach, Reach), mood == Mood.Party && Chance(50));
        yield return Wait(0.25);
    }

    IEnumerator Hops()
    {
        double way = cat.X > 0 ? -1 : 1;
        for (int i = 0; i < 3; i++) yield return Jump(cat, R(85, 120), Math.Clamp(cat.X + way * 28, -Reach, Reach));
    }

    IEnumerator Sit(double seconds)
    {
        calm = true;
        yield return Wait(seconds);
    }

    IEnumerator Nap(double seconds)
    {
        cat.Sleeping = calm = true;
        for (double t = 0; t < seconds; t += 2) { Say(cat, "z", Blue); yield return Wait(2); }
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
        for (int i = 0; i < 3; i++) { Emit(Spark(), cat.X + R(-20, 14), R(18, 40), 0, 4, 1.2); yield return Wait(0.2); }
        yield return Wait(1);
    }

    static UIElement Spark() => new TextBlock { Text = "✦", FontSize = 11, Foreground = Draw.Paint("#EF9F27") };

    IEnumerator Friend()
    {
        double edge = cat.X > 0 ? -Reach : Reach;
        var friend = Enter(new Cat("#878787", "#444444"), edge, -30);
        friend.Face = -Math.Sign(edge);
        yield return Rise(friend);
        cat.Face = Math.Sign(edge);
        Say(friend, "!", Amber);
        Say(cat, "♥", Pink);
        yield return Jump(cat, 100);
        yield return Chase(friend, cat, 3, 80);

        // Catch: each one heads the ball back to the other.
        Also(Walk(friend, 38, 60));
        yield return Walk(cat, -38, 60);
        yield return Wait(0.5);
        (cat.Face, friend.Face) = (1, -1);
        var ball = Enter(new Actor(10, 10, 15, Draw.Ball), -22, 12);
        ball.Floor = 60; // moved by hand, not by gravity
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
        Also(Walk(friend, 15, 40));
        yield return Walk(cat, -15, 40);
        yield return Wait(0.2);
        (cat.Face, friend.Face) = (1, -1);
        for (int i = 0; i < 3; i++) { Say(i % 2 == 0 ? cat : friend, "♥", Pink); yield return Wait(0.6); }
        yield return Walk(friend, Reach, 50);
        yield return Sink(friend);
        yield return Wait(1);
    }

    /// <summary>The runner goes edge to edge and leaps over the hunter on every turn.</summary>
    IEnumerator Chase(Actor runner, Actor hunter, int laps, double speed)
    {
        for (int i = 0; i < laps; i++)
        {
            double goal = runner.X > 0 ? -Reach : Reach;
            for (double t = 0; t < 6 && !Go(runner, goal, speed); t += dt)
            {
                double gap = hunter.X - runner.X;
                if (!runner.InAir && Math.Sign(gap) == runner.Face && Math.Abs(gap) < 34) runner.Vy = 135;
                if (Math.Abs(gap) > 26) Go(hunter, runner.X, speed * 0.75);
                if (!hunter.InAir && Chance(2)) hunter.Vy = 80;
                yield return null;
            }
        }
        while (runner.InAir || hunter.InAir) yield return null;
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
            for (int i = 0; i < 3; i++) { Emit(Spark(), cat.X + R(-20, 14), R(24, 44), 0, 4, 1.2); cat.Face = -cat.Face; yield return Wait(0.6); }
        }
        else yield return Eat(Enter(new Actor(16, 9, 15, Draw.Fish), cat.X + cat.Face * 26));
        yield return Wait(1);
    }

    IEnumerator Eat(Actor food)
    {
        Say(cat, "♥", Pink);
        yield return Wait(0.6);
        for (int bite = 0; bite < 4; bite++)
        {
            yield return Shake(cat, 0.35, 8, 18);
            food.Size -= 0.22;
            food.X -= Math.Sign(food.X - cat.X) * 1.5;
            for (int i = 0; i < 2; i++) Dot(food.X, 6, R(-25, 25), R(20, 50), 2, Blue, 0.5, 200);
            Say(cat, "نم", Amber);
            yield return Wait(0.35);
        }
        Exit(food);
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
        yield return Eat(fish);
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
        cat.Sleeping = calm = false;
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
}
