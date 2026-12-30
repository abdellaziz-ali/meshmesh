using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Skinned = (System.Windows.Media.Media3D.MeshGeometry3D Skin, System.Windows.Media.Media3D.MeshGeometry3D Hull);

namespace AttendanceIsland;

public enum Look3 { Open, Happy, Closed }

/// <summary>One animal in three dimensions. It looks along +Z and stands on the ground at Y 0.</summary>
public class Model
{
    /// <summary>The shape of one kind, and the distance to its head, on which the face is drawn.</summary>
    public record Parts(Skinned Head, Skinned Body, Skinned Front, Skinned Back, Skinned Tail, Skinned? Mane, Func<Vector3D, double> Face);
    /// <summary>Everything one kind in one colour is made of. Shared by all animals that look the same.</summary>
    record Look(Model3DGroup Head, Model3DGroup Face, Model3DGroup Body, Model3DGroup Front, Model3DGroup Back, Model3DGroup Tail, Model3DGroup? Mane, Model3DGroup Open, Model3DGroup Happy, Model3DGroup Closed);
    readonly record struct Tones(string Dark, string Fur, string Light, string Line, string Iris);

    static readonly Dictionary<Species, Parts> shapes = [];
    static readonly Dictionary<(Species, int), Look> looks = [];
    static readonly Dictionary<Species, (Model3DGroup Head, Model3DGroup Body, Model3DGroup Leg)> suits = [];
    static Vector3D V(double x, double y, double z) => new(x, y, z);

    readonly Species kind;
    readonly Look look;
    readonly Model3DGroup head = new(), body = new(), hand = new(), under = new();
    readonly Model3DGroup[] legs = new Model3DGroup[4];
    readonly AxisAngleRotation3D yaw = new(V(0, 1, 0), 0), nod = new(V(1, 0, 0), 0), tilt = new(V(0, 0, 1), 0), wag = new(V(0, 1, 0), 0), curl = new(V(1, 0, 0), 0), aim = new(V(0, 1, 0), 90), sway = new(V(0, 0, 1), 0);
    readonly AxisAngleRotation3D[] swing = new AxisAngleRotation3D[4];
    readonly TranslateTransform3D sink = new(), bob = new();
    readonly ScaleTransform3D breath = new(1, 1, 1, 0, 0.3, -0.3), squash = new(1, 1, 1, 0, 0, -0.25), mane = new(1, 1, 1, 0, 1.27, 0);
    // So that two of a kind do not breathe and blink together.
    readonly double phase = Random.Shared.NextDouble() * 50;
    double turned = 40;
    bool masked, busy;
    readonly Painter painter;
    bool stale, wearing;
    /// <summary>Its picture. The feet are always at the same height in it.</summary>
    public Image View => painter.View;
    public double Height => Size + Extra(kind);
    /// <summary>Pixels of the screen for each unit of the picture.</summary>
    public double Density = 1.25;

    /// <summary>The side of the picture. A giraffe's is higher.</summary>
    public const double Size = 72, Units = 3.15;
    public static double Extra(Species s) => s == Species.Giraffe ? 18 : 0;
    /// <summary>Height of the picture, ears included.</summary>
    public static double Tall(Species s) => s switch
    {
        Species.Giraffe => 84, Species.Rabbit => 74, Species.Lion => 66, Species.Fox => 62, Species.Panda => 57, Species.Penguin or Species.Elephant or Species.Monkey => 55, Species.Dog => 54, Species.Mouse => 55, _ => 60,
    };
    static double Scale(Species s) => s switch { Species.Mouse => 0.9, Species.Squirrel => 0.93, Species.Elephant => 1.05, _ => 1 };
    /// <summary>Where the head sits, compared to the others.</summary>
    public static Vector3D Neck(Species s) => s == Species.Giraffe ? V(0, 0.72, 0.16) : default;
    /// <summary>1 is normal. For a roar.</summary>
    public double Puff { set => mane.ScaleX = mane.ScaleY = value; }

    // The same coats as the flat cats: stripes, fur, light parts, outline, eyes.
    static readonly Tones[] CatCoats =
    [
        new("#D0701C", "#FFAF45", "#FFF6E8", "#6B3410", "#3FA35B"),
        new("#6A7486", "#A9B2C2", "#F7F9FC", "#39404D", "#E3A62F"),
        new("#96683C", "#D3A778", "#FFF2DE", "#4E341A", "#58B26A"),
        new("#D2C5B6", "#FAF5EE", "#FFFFFF", "#766B60", "#4E9BD6"),
    ];

    static Tones Coat(Species s, int variant) => s switch
    {
        Species.Dog => new("#A8652F", "#F3CB93", "#FFF8EC", "#5E361A", "#7A4520"),
        Species.Squirrel => new("#B4551F", "#E88448", "#FFEBD5", "#5E2810", "#6B3A18"),
        Species.Mouse => new("#8B8AA2", "#BFBED0", "#F7F6FC", "#45445A", "#5B4C8A"),
        Species.Rabbit => new("#E9C9C8", "#FCF4F0", "#FFFFFF", "#8C6E70", "#C24A72"),
        Species.Fox => new("#54301F", "#F88A3A", "#FFFFFF", "#5E230C", "#D08E1C"),
        Species.Panda => new("#34343E", "#FFFFFF", "#FFFFFF", "#1E1E26", "#15151B"),
        Species.Giraffe => new("#B8692C", "#FBD470", "#FFF6DC", "#6E4214", "#6B3A18"),
        Species.Lion => new("#A8601C", "#F9C35C", "#FFF1D6", "#5E300C", "#B8651A"),
        Species.Penguin => new("#24324E", "#41567E", "#FFFFFF", "#18233A", "#33518A"),
        Species.Monkey => new("#6C4022", "#9C663E", "#FFDDBB", "#3C200D", "#6B3A18"),
        Species.Elephant => new("#7488A8", "#A6B8D4", "#E6EDF7", "#3E4D66", "#3E5C8A"),
        _ => CatCoats[variant % CatCoats.Length],
    };

    public static Parts ShapeOf(Species s) => shapes.TryGetValue(s, out var p) ? p : shapes[s] = Shapes.Make(s);

    public Model(Species kind, int variant, double size = Size)
    {
        this.kind = kind;
        int color = kind == Species.Cat ? variant % CatCoats.Length : 0;
        look = looks.TryGetValue((kind, color), out var known) ? known : looks[(kind, color)] = Build(kind, Coat(kind, color));

        bool upright = kind == Species.Penguin;
        for (int i = 0; i < 4; i++)
        {
            swing[i] = new AxisAngleRotation3D(V(1, 0, 0), 0);
            double side = i % 2 == 0 ? -1 : 1;
            var at = upright ? i < 2 ? V(side * 0.4, 0.42, 0) : V(side * 0.2, 0, 0.06) : V(side * (kind == Species.Elephant ? 0.26 : 0.23), 0, i < 2 ? 0.1 : -0.66);
            var place = new Transform3DGroup { Children = { new RotateTransform3D(swing[i], 0, 0.42, 0) } };
            if (upright && i < 2) place.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(V(0, 0, 1), side * 22), 0, 0.42, 0));
            place.Children.Add(new TranslateTransform3D(at));
            legs[i] = new Model3DGroup { Children = { i < 2 ? look.Front : look.Back }, Transform = place };
        }
        var tail = new Model3DGroup { Children = { look.Tail }, Transform = new Transform3DGroup { Children = { new RotateTransform3D(curl, 0, 0.7, -0.9), new RotateTransform3D(wag, 0, 0.7, -0.9) } } };
        var neck = Neck(kind);
        head.Transform = new Transform3DGroup { Children = { new RotateTransform3D(tilt, 0, 0.95, 0), new RotateTransform3D(nod, 0, 0.95, 0), bob, new TranslateTransform3D(neck) } };
        hair = look.Mane is null ? null : new Model3DGroup { Children = { look.Mane }, Transform = mane };

        var trunk = new Model3DGroup { Children = { body, tail, head }, Transform = new Transform3DGroup { Children = { breath, sink } } };
        var all = new Model3DGroup { Children = { trunk } };
        foreach (var l in legs) all.Children.Add(l);
        double grown = Scale(kind);
        all.Transform = new Transform3DGroup { Children = { squash, new ScaleTransform3D(grown, grown, grown), new RotateTransform3D(yaw, 0, 0, upright ? 0 : -0.2), new RotateTransform3D(sway) } };
        // What it holds is always seen from the side, in front of it, where the flat drawings had it.
        hand.Transform = new Transform3DGroup { Children = { new RotateTransform3D(aim), new TranslateTransform3D(0, 0.08, 0.8) } };

        under.Transform = new RotateTransform3D(aim);

        double extra = Extra(kind) * size / Size, middle = 2.05 + extra / 2 * Units / size;
        painter = new Painter(new Model3DGroup { Children = { all, hand, under } }, size, size + extra, Units, middle);
        Wear(null, null);
        Pose(0, 1, false, false, false, 1);
    }
    readonly Model3DGroup? hair;

    // ---- Moving ----

    Look3 looks3 = (Look3)(-1);
    Model3DGroup? eyes;
    void Show(Look3 now)
    {
        if (now == looks3) return;
        stale = true;
        looks3 = now;
        if (eyes is not null) head.Children.Remove(eyes);
        eyes = masked ? null : now switch { Look3.Happy => look.Happy, Look3.Closed => look.Closed, _ => look.Open };
        if (eyes is not null) head.Children.Add(eyes);
    }

    /// <summary>What it wears for longer, and what it uses during one scene. The same drawings as those of the flat animals.</summary>
    public void Wear(Action<Canvas>? worn, Action<Canvas>? held)
    {
        head.Children.Clear();
        body.Children.Clear();
        hand.Children.Clear();
        under.Children.Clear();
        eyes = null;
        looks3 = (Look3)(-1);
        masked = worn == Draw.SpiderSuit;
        if (hair is not null) head.Children.Add(hair);
        if (masked)
        {
            var suit = suits.TryGetValue(kind, out var known) ? known : suits[kind] = Gear.Suit(kind, ShapeOf(kind));
            head.Children.Add(suit.Head);
            body.Children.Add(suit.Body);
            for (int i = 0; i < 4; i++) legs[i].Children[0] = kind == Species.Penguin ? i < 2 ? look.Front : look.Back : suit.Leg;
        }
        else
        {
            head.Children.Add(look.Head);
            head.Children.Add(look.Face);
            body.Children.Add(look.Body);
            for (int i = 0; i < 4; i++) legs[i].Children[0] = i < 2 ? look.Front : look.Back;
        }
        foreach (var draw in new[] { worn, held })
        {
            if (draw is null || draw == Draw.SpiderSuit) continue;
            var (on, piece) = Gear.Of(draw, kind);
            (on switch { Gear.On.Head => head, Gear.On.Body => body, Gear.On.Under => under, _ => hand }).Children.Add(piece);
        }
        busy = held is not null && hand.Children.Count > 0 && Gear.InPaw(held);
        // A kite or balloons are bigger than the picture.
        bool big = hand.Children.Count + under.Children.Count > 0;
        if (big != wearing) painter.Room(wearing = big);
        stale = true;
        Show(Look3.Open);
    }

    /// <summary>One frame. It turns round through the front when it changes direction, so its face is never lost.</summary>
    public void Pose(double clock, double face, bool moving, bool air, bool asleep, double dt, double? turn = null)
    {
        clock += phase;
        double want = turn ?? face * (moving ? 50 : 32);
        turned += (want - turned) * Math.Min(1, dt * 9);
        yaw.Angle = turned;
        aim.Angle = 90 * Math.Clamp(turned / 28, -1, 1);
        bool upright = kind == Species.Penguin;
        for (int i = 0; i < 4; i++)
        {
            double step = Math.Sin(clock * 13 + (i is 0 or 3 ? 0 : Math.PI));
            swing[i].Angle = upright ? i < 2 ? asleep ? 0 : air ? -70 : moving ? step * 35 : Math.Sin(clock * 2) * 5 : air ? 20 : moving ? step * 22 : 0
                : asleep ? i < 2 ? -78 : 78 : air ? i < 2 ? -48 : 42 : moving ? step * 30 : 0;
        }
        // The paw nearest to us holds the tool.
        if (busy && !asleep) swing[turned > 0 ? 0 : 1].Angle = upright ? -80 : -58;
        sway.Angle = upright && moving ? Math.Sin(clock * 13) * 5 : 0;
        sink.OffsetY = asleep ? upright ? -0.03 : -0.24 : moving ? Math.Abs(Math.Sin(clock * 13)) * 0.05 : 0;
        nod.Angle = asleep ? 16 + Math.Sin(clock * 1.6) * 2 : air ? -10 : Math.Sin(clock * 1.7) * 2.2;
        tilt.Angle = asleep ? 9 : Math.Sin(clock * 0.9) * 4;
        bob.OffsetY = asleep ? upright ? -0.05 : -0.16 : moving ? Math.Sin(clock * 26) * 0.025 : 0;
        breath.ScaleY = 1 + Math.Sin(clock * (asleep ? 1.6 : 2.6)) * (asleep ? 0.03 : 0.012);
        breath.ScaleX = 2 - breath.ScaleY;
        squash.ScaleY = air ? 1.05 : 1;
        wag.Angle = Math.Sin(clock * (kind == Species.Dog && !asleep ? 13 : moving ? 8 : 2.8)) * (asleep ? 3 : kind == Species.Squirrel ? 7 : 20);
        curl.Angle = Math.Sin(clock * 1.9) * 7;
        bool blink = !asleep && !air && clock % 3.4 < 0.14;
        Show(asleep || blink ? Look3.Closed : air ? Look3.Happy : Look3.Open);
        // Breathing is slow, so every second picture is enough for it.
        if (moving || air || busy || Math.Abs(want - turned) > 1 || (skip = !skip)) stale = true;
    }
    bool skip;

    /// <summary>Makes the picture for the last pose.</summary>
    public void Paint()
    {
        if (!stale) return;
        stale = false;
        painter.Draw(Density);
    }

    // ---- Colours and the face ----

    static Look Build(Species kind, Tones coat)
    {
        var parts = ShapeOf(kind);
        var fur = Paints.Strip(coat.Dark, coat.Fur, coat.Light);
        Clay Of(Skinned mesh, Material? other = null, string? line = null) => new Clay().Skin(mesh, other ?? fur, line ?? coat.Line);
        Clay head = Of(parts.Head), face = new(), body = Of(parts.Body), open = new(), happy = new(), closed = new();
        var on = new Skinning(parts.Face);

        bool panda = kind == Species.Panda;
        Material ink = Paints.Flat(panda ? "#15151B" : "#3E2010"), white = Paints.Flat("#FFFFFF"), light = panda ? white : ink, iris = Paints.Plain(coat.Iris, true), pink = Paints.Plain("#FBAFBF");
        foreach (int s in new[] { -1, 1 })
        {
            double x = s * 0.255, y = 1.34;
            // Big eyes: a dark rim, the colour, the pupil, and two lights.
            if (panda)
            {
                on.Patch(open, white, x, y, 0.122, 0.145, 0.014, 0.014);
                on.Patch(open, ink, x, y, 0.088, 0.11, 0.022, 0.014);
                on.Patch(open, white, x + 0.035, y + 0.062, 0.036, 0.042, 0.055, 0.01);
            }
            else
            {
                on.Patch(open, ink, x, y, 0.132, 0.17, 0.022, 0.014);
                on.Patch(open, iris, x, y - 0.03, 0.1, 0.118, 0.032, 0.014);
                on.Patch(open, ink, x, y - 0.005, 0.062, 0.095, 0.042, 0.014);
                on.Patch(open, white, x + 0.035, y + 0.062, 0.048, 0.055, 0.055, 0.01);
                on.Patch(open, white, x - 0.035, y - 0.065, 0.02, 0.022, 0.055, 0.01);
            }
            Vector3D Arc(double a, double up) => V(x + Math.Cos(a) * 0.115, y - (up > 0 ? 0.04 : 0) + Math.Sin(a) * 0.1 * up, 0);
            on.Stroke(happy, light, 0.026, [.. Enumerable.Range(0, 7).Select(i => Arc(Math.PI * i / 6, 1))]);
            on.Stroke(closed, light, 0.024, [.. Enumerable.Range(0, 7).Select(i => Arc(Math.PI * i / 6, -0.7))]);
            if (kind is Species.Dog or Species.Giraffe) foreach (double k in new[] { 0.0, 1 }) on.Stroke(open, ink, 0.018, V(x + s * (0.1 - k * 0.04), y + 0.1 + k * 0.045, 0), V(x + s * (0.165 - k * 0.05), y + 0.15 + k * 0.06, 0));
            on.Patch(face, Paints.Flat("#F9A0A4"), s * 0.42, 1.14, 0.085, 0.05, 0.004, 0.02);
            if (kind is not (Species.Penguin or Species.Elephant))
                on.Stroke(face, ink, 0.017, V(0, 1.115, 0), V(s * 0.035, 1.075, 0), V(s * 0.085, 1.065, 0), V(s * 0.125, 1.095, 0));
            if (kind is Species.Cat or Species.Mouse or Species.Fox)
                foreach (double k in new[] { 0.0, 1 }) face.Tube(ink, 0.0125, 0.0125, 1, V(s * 0.45, 1.13 - k * 0.07, 0.44), V(s * 0.66, 1.15 - k * 0.1, 0.42), V(s * 0.84, 1.18 - k * 0.15, 0.38));
            // Inside the ears.
            switch (kind)
            {
                case Species.Cat: head.Tube(pink, 0.125, 0.025, 0.3, V(s * 0.365, 1.63, 0.165), V(s * 0.42, 1.78, 0.115), V(s * 0.48, 1.93, 0.062)); break;
                case Species.Fox: head.Tube(pink, 0.13, 0.03, 0.3, V(s * 0.385, 1.63, 0.18), V(s * 0.44, 1.78, 0.13), V(s * 0.49, 1.93, 0.085)); break;
                case Species.Squirrel: head.Tube(Paints.Plain("#FFC7A8"), 0.085, 0.02, 0.3, V(s * 0.34, 1.7, 0.115), V(s * 0.385, 1.86, 0.075)); break;
                case Species.Mouse: head.Ball(Paints.Plain("#FFB9CB"), s * 0.57, 1.74, 0.05, 0.22, 0.22, 0.055); break;
                case Species.Monkey: head.Ball(Paints.Plain(coat.Light), s * 0.66, 1.36, 0.05, 0.12, 0.13, 0.055); break;
                case Species.Elephant: head.Ball(Paints.Plain("#F0BFD2"), s * 0.86, 1.31, 0.0, 0.27, 0.32, 0.055); break;
                case Species.Giraffe: head.Tube(Paints.Plain("#FFC7A8"), 0.06, 0.015, 0.3, V(s * 0.6, 1.63, 0.05), V(s * 0.8, 1.69, 0.045)); break;
                case Species.Rabbit when s < 0: head.Tube(Paints.Plain("#FFC3CF"), 0.075, 0.05, 0.3, V(-0.235, 1.85, 0.085), V(-0.28, 2.08, 0.093), V(-0.33, 2.38, 0.07)); break;
                case Species.Rabbit: head.Tube(Paints.Plain("#FFC3CF"), 0.075, 0.05, 0.3, V(0.24, 1.85, 0.083), V(0.31, 2.1, 0.09), V(0.47, 2.25, 0.09), V(0.66, 2.17, 0.07)); break;
                case Species.Panda or Species.Lion: on.Patch(head, Paints.Plain(panda ? "#4C4C58" : "#F7B98C"), s * (panda ? 0.44 : 0.42), panda ? 1.75 : 1.74, 0.1, 0.1, -0.006, 0.02); break;
            }
            if (kind == Species.Elephant) face.Tube(white, 0.062, 0.025, 1, V(s * 0.27, 1.06, 0.45), V(s * 0.3, 0.98, 0.6), V(s * 0.31, 0.97, 0.74));
            if (kind == Species.Giraffe) on.Patch(face, ink, s * 0.07, 1.2, 0.02, 0.028, 0.004, 0.01);
        }

        // The nose, and what each has in front.
        if (kind == Species.Penguin)
        {
            face.Ball(Paints.Plain("#F59A2C", true), 0, 1.2, 0.6, 0.14, 0.06, 0.17);
            face.Ball(Paints.Plain("#D97B14", true), 0, 1.155, 0.58, 0.11, 0.045, 0.13);
        }
        else if (kind is not (Species.Elephant or Species.Giraffe))
        {
            bool dark = kind is Species.Dog or Species.Fox or Species.Panda or Species.Lion or Species.Monkey;
            double big = kind == Species.Dog ? 1.35 : kind is Species.Mouse or Species.Fox ? 1.15 : 1;
            on.Patch(face, Paints.Plain(dark ? "#3A2018" : "#F0708C", true), 0, 1.185, 0.066 * big, 0.045 * big, 0.012, 0.045);
        }
        if (kind is Species.Rabbit or Species.Squirrel or Species.Mouse) on.Patch(face, white, 0, 1.035, 0.042, 0.05, 0.012, 0.02);
        if (kind == Species.Dog)
        {
            on.Patch(face, Paints.Plain("#FF7D98", true), 0, 1.02, 0.055, 0.075, 0.012, 0.025);
            // A bow.
            var bow = Paints.Plain("#FF6FA0", true);
            foreach (int s in new[] { -1, 1 }) head.Ball(bow, -0.3 + s * 0.12, 1.82 + s * 0.02, 0.14, 0.12, 0.1, 0.06);
            head.Ball(Paints.Plain("#E0457B", true), -0.3, 1.82, 0.17, 0.055, 0.055, 0.055);
        }
        if (kind is Species.Cat or Species.Dog)
        {
            // A collar with a bell.
            body.Tube(Paints.Plain(kind == Species.Dog ? "#E0457B" : "#22A98B", true), 0.052, 0.052, 1, [.. Enumerable.Range(0, 25).Select(i => Math.PI * i / 12).Select(a => V(Math.Sin(a) * 0.27, 0.9 - Math.Cos(a) * 0.03, 0.06 + Math.Cos(a) * 0.27))]);
            body.Ball(Paints.Plain("#FFD04A", true), 0, 0.79, 0.38, 0.085, 0.085, 0.085);
        }

        var orange = Paints.Strip("#C8720F", "#F9A236", "#F9A236");
        var tail = kind switch { Species.Mouse => Paints.Strip("#F19AB5", "#F19AB5", "#F19AB5"), _ => null };
        return new(head.Done(), face.Done(), body.Done(), Of(parts.Front).Done(), (kind == Species.Penguin ? Of(parts.Back, orange, "#9A5208") : Of(parts.Back)).Done(), Of(parts.Tail, tail, kind == Species.Mouse ? "#A8506C" : null).Done(),
            parts.Mane is { } m ? Of(m, Paints.Strip("#8A3E14", "#B9601F", "#D98430")).Done() : null, open.Done(), happy.Done(), closed.Done());
    }
}

/// <summary>Puts things on the surface of a head.</summary>
public class Skinning(Func<Vector3D, double> face)
{
    static Vector3D V(double x, double y, double z) => new(x, y, z);

    /// <summary>Where the face is at this height and side.</summary>
    public Vector3D On(double x, double y)
    {
        double z = 1.4;
        for (int i = 0; i < 60; i++) { double d = face(V(x, y, z)); if (d < 0.0015) break; z -= Math.Max(0.002, d * 0.8); }
        return V(x, y, z);
    }

    /// <summary>A flat oval that follows the face.</summary>
    public void Patch(Clay to, Material m, double x, double y, double rx, double ry, double lift, double thick = 0.03, double turn = 0)
    {
        var p = On(x, y);
        var n = Sculpt.Normal(face, p);
        p += n * lift;
        var at = Matrix3D.Identity;
        at.Scale(V(rx, ry, thick));
        at.Rotate(new Quaternion(V(0, 0, 1), turn));
        at.Rotate(new Quaternion(V(1, 0, 0), -Math.Asin(Math.Clamp(n.Y, -1, 1)) * 180 / Math.PI));
        at.Rotate(new Quaternion(V(0, 1, 0), Math.Atan2(n.X, n.Z) * 180 / Math.PI));
        at.Translate(p);
        to.Add(m, Sculpt.Round, at);
    }

    /// <summary>A line drawn on the face.</summary>
    public void Stroke(Clay to, Material m, double r, params Vector3D[] way)
    {
        var points = new List<Vector3D>();
        for (int i = 0; i + 1 < way.Length; i++) for (int k = 0; k < 2; k++) points.Add(way[i] + (way[i + 1] - way[i]) * k / 2.0);
        points.Add(way[^1]);
        to.Tube(m, r, r, 1, [.. points.Select(p => On(p.X, p.Y) + V(0, 0, r * 0.4))]);
    }
}
