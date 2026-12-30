using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace AttendanceIsland;

/// <summary>Turns a shape, given as the distance to its surface, into a smooth skin (surface nets).</summary>
public static class Sculpt
{
    public static double Ball(Vector3D p, double x, double y, double z, double rx, double ry, double rz)
    {
        double a = (p.X - x) / rx, b = (p.Y - y) / ry, c = (p.Z - z) / rz, k = Math.Sqrt(a * a + b * b + c * c);
        double l = Math.Sqrt(a * a / rx / rx + b * b / ry / ry + c * c / rz / rz);
        return l < 1e-9 ? -Math.Min(rx, Math.Min(ry, rz)) : k * (k - 1) / l;
    }
    /// <summary>A stick from a to b that is r1 thick at one end and r2 at the other.</summary>
    public static double Stick(Vector3D p, Vector3D a, Vector3D b, double r1, double r2)
    {
        var ab = b - a;
        double h = Math.Clamp(Vector3D.DotProduct(p - a, ab) / ab.LengthSquared, 0, 1);
        return (p - a - ab * h).Length - (r1 + (r2 - r1) * h);
    }
    /// <summary>Two shapes that melt into each other over the distance k.</summary>
    public static double Melt(double a, double b, double k)
    {
        double h = Math.Max(k - Math.Abs(a - b), 0) / k;
        return Math.Min(a, b) - h * h * k / 4;
    }

    /// <param name="paint">0 dark, 0.5 the fur, 1 the light parts.</param>
    /// <param name="hull">How far the outline stands off.</param>
    public static (MeshGeometry3D Skin, MeshGeometry3D Hull) Mesh(Func<Vector3D, double> shape, Func<Vector3D, double> paint, Vector3D lo, Vector3D hi, double cell, double hull)
    {
        int nx = (int)Math.Ceiling((hi.X - lo.X) / cell) + 1, ny = (int)Math.Ceiling((hi.Y - lo.Y) / cell) + 1, nz = (int)Math.Ceiling((hi.Z - lo.Z) / cell) + 1;
        var v = new float[nx * ny * nz];
        int I(int x, int y, int z) => x + nx * (y + ny * z);
        Vector3D P(double x, double y, double z) => new(lo.X + x * cell, lo.Y + y * cell, lo.Z + z * cell);
        System.Threading.Tasks.Parallel.For(0, nz, z => { for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) v[I(x, y, z)] = (float)shape(P(x, y, z)); });

        var skin = new MeshGeometry3D();
        var outer = new MeshGeometry3D();
        var at = new Dictionary<int, int>();
        for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
        {
            Vector3D sum = default;
            int n = 0;
            for (int c = 0; c < 8; c++) for (int axis = 0; axis < 3; axis++)
            {
                if ((c >> axis & 1) == 1) continue;
                int e = c | 1 << axis;
                double a = v[I(x + (c & 1), y + (c >> 1 & 1), z + (c >> 2))], b = v[I(x + (e & 1), y + (e >> 1 & 1), z + (e >> 2))];
                if (a < 0 == b < 0) continue;
                double t = a / (a - b);
                sum += new Vector3D((c & 1) + (axis == 0 ? t : 0), (c >> 1 & 1) + (axis == 1 ? t : 0), (c >> 2) + (axis == 2 ? t : 0));
                n++;
            }
            if (n == 0) continue;
            var p = P(x + sum.X / n, y + sum.Y / n, z + sum.Z / n);
            var normal = Normal(shape, p);
            p -= normal * Math.Clamp(shape(p), -cell / 2, cell / 2);
            at[I(x, y, z)] = skin.Positions.Count;
            skin.Positions.Add((Point3D)p);
            skin.Normals.Add(normal);
            skin.TextureCoordinates.Add(new Point(Math.Clamp(paint(p), 0, 1), 0.5));
            outer.Positions.Add((Point3D)(p + normal * hull));
        }
        int[] step = [1, nx, nx * ny];
        for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
            for (int axis = 0; axis < 3; axis++)
            {
                int i = I(x, y, z), u = step[(axis + 1) % 3], w = step[(axis + 2) % 3];
                bool inside = v[i] < 0;
                if (inside == v[i + step[axis]] < 0) continue;
                int a = at[i - u - w], b = at[i - w], c = at[i], d = at[i - u];
                foreach (int k in inside ? new[] { a, b, c, a, c, d } : [a, c, b, a, d, c]) { skin.TriangleIndices.Add(k); outer.TriangleIndices.Add(k); }
            }
        skin.Freeze();
        outer.Freeze();
        return (skin, outer);
    }

    public static Vector3D Normal(Func<Vector3D, double> shape, Vector3D p)
    {
        const double e = 0.004;
        var n = new Vector3D(shape(p + new Vector3D(e, 0, 0)) - shape(p - new Vector3D(e, 0, 0)), shape(p + new Vector3D(0, e, 0)) - shape(p - new Vector3D(0, e, 0)), shape(p + new Vector3D(0, 0, e)) - shape(p - new Vector3D(0, 0, e)));
        n.Normalize();
        return n;
    }

    /// <summary>Balls and rings used for eyes, noses and hats.</summary>
    public static MeshGeometry3D Turned(int around, params (double R, double Y)[] profile)
    {
        var g = new MeshGeometry3D();
        for (int j = 0; j < profile.Length; j++) for (int i = 0; i <= around; i++)
        {
            double a = 2 * Math.PI * i / around;
            g.Positions.Add(new Point3D(profile[j].R * Math.Cos(a), profile[j].Y, profile[j].R * Math.Sin(a)));
        }
        for (int j = 0; j < profile.Length - 1; j++) for (int i = 0; i < around; i++)
        {
            int p = j * (around + 1) + i, q = p + around + 1;
            foreach (int k in new[] { p, p + 1, q, p + 1, q + 1, q }) g.TriangleIndices.Add(k);
        }
        g.Freeze();
        return g;
    }
    public static readonly MeshGeometry3D Round = Turned(18, [.. Enumerable.Range(0, 11).Select(j => (Math.Sin(Math.PI * j / 10), Math.Cos(Math.PI * j / 10)))]);
}

public enum Look3 { Open, Happy, Closed }

/// <summary>One animal in three dimensions. It looks along +Z and stands on the ground at Y 0.</summary>
public class Model
{
    record Parts((MeshGeometry3D Skin, MeshGeometry3D Hull) Head, (MeshGeometry3D Skin, MeshGeometry3D Hull) Body, (MeshGeometry3D Skin, MeshGeometry3D Hull) Leg, (MeshGeometry3D Skin, MeshGeometry3D Hull) Tail, (MeshGeometry3D Skin, MeshGeometry3D Hull)? Mane, Func<Vector3D, double> Face);

    const string Ink = "#4A2512";
    static readonly Dictionary<Species, Parts> made = [];
    static Vector3D V(double x, double y, double z) => new(x, y, z);

    readonly Species kind;
    readonly Parts parts;
    readonly Model3DGroup head = new(), body = new(), tail = new(), open = new(), happy = new(), closed = new(), hat = new(), shades = new(), all = new();
    readonly Model3DGroup[] legs = new Model3DGroup[4];
    readonly AxisAngleRotation3D yaw = new(V(0, 1, 0), 0), lean = new(V(0, 0, 1), 0), nod = new(V(1, 0, 0), 0), tilt = new(V(0, 0, 1), 0), wag = new(V(0, 1, 0), 0), curl = new(V(1, 0, 0), 0);
    readonly AxisAngleRotation3D[] swing = new AxisAngleRotation3D[4];
    readonly TranslateTransform3D sink = new(), bob = new();
    readonly ScaleTransform3D breath = new(1, 1, 1, 0, 0.3, -0.3), squash = new(1, 1, 1, 0, 0, -0.25);
    public readonly Viewport3D View;
    double turned = 40;

    public static bool Has(Species s) => s is Species.Cat or Species.Panda or Species.Lion;
    public static double Tall(Species s) => s switch { Species.Lion => 66, Species.Panda => 57, _ => 60 };
    public const double Size = 72;
    /// <summary>1 is normal. For a roar.</summary>
    public double Puff { set => mane.ScaleX = mane.ScaleY = value; }
    readonly ScaleTransform3D mane = new(1, 1, 1, 0, 1.27, 0);
    // So that two of a kind do not breathe and blink together.
    readonly double phase = Random.Shared.NextDouble() * 50;

    // The same coats as the flat cats: stripes, fur, light parts, outline, eyes.
    static readonly (string Dark, string Fur, string Light, string Line, string Iris)[] CatCoats =
    [
        ("#D0701C", "#FFAF45", "#FFF6E8", "#6B3410", "#3FA35B"),
        ("#6A7486", "#A9B2C2", "#F7F9FC", "#39404D", "#E3A62F"),
        ("#96683C", "#D3A778", "#FFF2DE", "#4E341A", "#58B26A"),
        ("#D2C5B6", "#FAF5EE", "#FFFFFF", "#766B60", "#4E9BD6"),
    ];
    readonly (string Dark, string Fur, string Light, string Line, string Iris) coat;

    public Model(Species kind, int variant, double size = Size)
    {
        this.kind = kind;
        parts = made.TryGetValue(kind, out var p) ? p : made[kind] = Shape(kind);
        coat = kind switch
        {
            Species.Panda => ("#34343E", "#FFFFFF", "#FFFFFF", "#1E1E26", "#15151B"),
            Species.Lion => ("#A8601C", "#F9C35C", "#FFF1D6", "#5E300C", "#B8651A"),
            _ => CatCoats[variant % CatCoats.Length],
        };
        var fur = Strip(coat.Dark, coat.Fur, coat.Light);
        string line = coat.Line;

        Skin(body, parts.Body, fur, line);
        for (int i = 0; i < 4; i++)
        {
            legs[i] = new Model3DGroup();
            Skin(legs[i], parts.Leg, fur, line);
            swing[i] = new AxisAngleRotation3D(V(1, 0, 0), 0);
            double x = i % 2 == 0 ? -0.23 : 0.23, z = i < 2 ? 0.1 : -0.66;
            legs[i].Transform = new Transform3DGroup { Children = { new RotateTransform3D(swing[i], 0, 0.42, 0), new TranslateTransform3D(x, 0, z) } };
        }
        Skin(tail, parts.Tail, fur, line);
        tail.Transform = new Transform3DGroup { Children = { new RotateTransform3D(curl, 0, 0.7, -0.9), new RotateTransform3D(wag, 0, 0.7, -0.9) } };
        if (parts.Mane is { } hair)
        {
            var around = new Model3DGroup { Transform = mane };
            Skin(around, hair, Strip("#8A3E14", "#B9601F", "#D98430"), line);
            head.Children.Add(around);
        }
        Skin(head, parts.Head, fur, line);
        Face();
        Clothes();
        head.Transform = new Transform3DGroup { Children = { new RotateTransform3D(tilt, 0, 0.95, 0), new RotateTransform3D(nod, 0, 0.95, 0), bob } };

        var trunk = new Model3DGroup { Children = { body, tail, head }, Transform = new Transform3DGroup { Children = { breath, sink } } };
        all.Children.Add(trunk);
        foreach (var l in legs) all.Children.Add(l);
        all.Transform = new Transform3DGroup { Children = { squash, new RotateTransform3D(yaw, 0, 0, -0.2), new RotateTransform3D(lean, 0, 1, 0) } };

        var scene = new Model3DGroup();
        scene.Children.Add(new AmbientLight(Color.FromRgb(150, 146, 156)));
        scene.Children.Add(new DirectionalLight(Color.FromRgb(125, 120, 108), V(-0.45, -1, -0.75)));
        scene.Children.Add(new DirectionalLight(Color.FromRgb(34, 40, 54), V(0.9, 0.1, -0.5)));
        scene.Children.Add(all);
        View = new Viewport3D
        {
            Width = size, Height = size, IsHitTestVisible = false,
            // The feet stay at the same height in the picture, whatever the size.
            Camera = new OrthographicCamera(new Point3D(0, 2.05, 9), V(0, -0.1, -1), V(0, 1, 0), 3.15) { NearPlaneDistance = 1, FarPlaneDistance = 20 },
            Children = { new ModelVisual3D { Content = scene } },
        };
        Show(Look3.Open);
        Pose(0, 1, false, false, false, 1);
    }

    // ---- Moving ----

    public Look3 Looks { get; private set; }
    public void Show(Look3 look)
    {
        Looks = look;
        foreach (var (g, l) in new[] { (open, Look3.Open), (happy, Look3.Happy), (closed, Look3.Closed) })
        {
            if (look == l && !head.Children.Contains(g)) head.Children.Add(g);
            if (look != l) head.Children.Remove(g);
        }
    }
    public void Wear(bool withHat, bool withShades)
    {
        head.Children.Remove(hat);
        head.Children.Remove(shades);
        if (withHat) head.Children.Add(hat);
        if (withShades) head.Children.Add(shades);
    }

    /// <summary>One frame. It turns round through the front when it changes direction, so its face is never lost.</summary>
    public void Pose(double clock, double face, bool moving, bool air, bool asleep, double dt, double? look = null)
    {
        clock += phase;
        double want = look ?? face * (moving ? 50 : 32);
        turned += (want - turned) * Math.Min(1, dt * 9);
        yaw.Angle = turned;
        for (int i = 0; i < 4; i++) swing[i].Angle = asleep ? i < 2 ? -78 : 78 : air ? i < 2 ? -48 : 42 : moving ? Math.Sin(clock * 13 + (i is 0 or 3 ? 0 : Math.PI)) * 30 : 0;
        sink.OffsetY = asleep ? -0.24 : moving ? Math.Abs(Math.Sin(clock * 13)) * 0.05 : 0;
        nod.Angle = asleep ? 16 + Math.Sin(clock * 1.6) * 2 : air ? -10 : Math.Sin(clock * 1.7) * 2.2;
        tilt.Angle = asleep ? 9 : Math.Sin(clock * 0.9) * 4;
        bob.OffsetY = asleep ? -0.16 : moving ? Math.Sin(clock * 26) * 0.025 : 0;
        breath.ScaleY = 1 + Math.Sin(clock * (asleep ? 1.6 : 2.6)) * (asleep ? 0.03 : 0.012);
        breath.ScaleX = 2 - breath.ScaleY;
        squash.ScaleY = air ? 1.05 : 1;
        wag.Angle = Math.Sin(clock * (moving ? 8 : 2.8)) * (asleep ? 3 : 20);
        curl.Angle = Math.Sin(clock * 1.9) * 7;
        bool blink = !asleep && !air && clock % 3.4 < 0.14;
        Show(asleep || blink ? Look3.Closed : air ? Look3.Happy : Look3.Open);
    }

    // ---- Colours ----

    /// <summary>Three colours side by side, with a narrow soft step between them.</summary>
    static Material Strip(string dark, string fur, string light)
    {
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var (c, at) in new[] { (dark, 0.0), (dark, 0.2), (fur, 0.3), (fur, 0.7), (light, 0.8), (light, 1.0) }) brush.GradientStops.Add(new GradientStop(Draw.Rgb(c), at));
        brush.Freeze();
        var shine = Draw.Paint("#262626");
        var m = new MaterialGroup { Children = { new DiffuseMaterial(brush), new SpecularMaterial(shine, 14) } };
        m.Freeze();
        return m;
    }

    static Material Plain(string color, bool gloss = false)
    {
        var m = new MaterialGroup { Children = { new DiffuseMaterial(Draw.Paint(color)) } };
        if (gloss) m.Children.Add(new SpecularMaterial(Draw.Paint("#707070"), 40));
        m.Freeze();
        return m;
    }

    /// <summary>The same in any light.</summary>
    static Material Flat(string color)
    {
        var m = new MaterialGroup { Children = { new DiffuseMaterial(Brushes.Black), new EmissiveMaterial(Draw.Paint(color)) } };
        m.Freeze();
        return m;
    }

    static void Skin(Model3DGroup to, (MeshGeometry3D Skin, MeshGeometry3D Hull) mesh, Material fur, string line)
    {
        to.Children.Add(new GeometryModel3D(mesh.Skin, fur));
        // Seen only from behind, so it shows as a line round the shape.
        to.Children.Add(new GeometryModel3D { Geometry = mesh.Hull, BackMaterial = Flat(line) });
    }

    // ---- Shapes ----

    static Parts Shape(Species s)
    {
        const double cell = 0.045, hull = 0.032;
        bool cat = s == Species.Cat, panda = s == Species.Panda, lion = s == Species.Lion;

        double Skull(Vector3D p)
        {
            var q = V(Math.Abs(p.X), p.Y, p.Z);
            double d = Sculpt.Ball(p, 0, 1.32, 0.08, 0.6, 0.5, 0.5);
            d = Sculpt.Melt(d, Sculpt.Ball(q, 0.27, 1.16, 0.2, 0.3, 0.26, 0.3), 0.2);
            return Sculpt.Melt(d, Sculpt.Ball(p, 0, 1.13, 0.5, panda ? 0.23 : 0.2, 0.14, 0.14), 0.12);
        }
        double Head(Vector3D p)
        {
            var q = V(Math.Abs(p.X), p.Y, p.Z);
            if (cat)
            {
                // Flat ears: thinner from front to back.
                var e = V(q.X, q.Y, 0.03 + (q.Z - 0.03) * 1.9);
                return Sculpt.Melt(Skull(p), Sculpt.Stick(e, V(0.34, 1.56, 0.03), V(0.5, 2.02, 0.03), 0.25, 0.045), 0.1);
            }
            double r = panda ? 0.19 : 0.17;
            return Sculpt.Melt(Skull(p), Sculpt.Ball(q, panda ? 0.44 : 0.42, panda ? 1.75 : 1.73, panda ? 0.0 : 0.12, r, r, 0.12), 0.05);
        }
        double Tone(Vector3D p)
        {
            double x = Math.Abs(p.X);
            if (panda)
            {
                double ear = Sculpt.Ball(V(x, p.Y, p.Z), 0.44, 1.75, 0, 0.19, 0.19, 0.12), skull = Skull(p);
                if (p.Y > 1.5 && ear - skull < 0.08) return Math.Clamp(0.25 + (ear - skull) * 6, 0, 0.5);
                double a = 0.45, dx = x - 0.255, dy = p.Y - 1.32, u = dx * Math.Cos(a) + dy * Math.Sin(a), w = -dx * Math.Sin(a) + dy * Math.Cos(a);
                return p.Z < 0.1 ? 0.5 : 0.25 + 0.9 * (Math.Sqrt(u * u / 0.043 + w * w / 0.066) - 1);
            }
            double light = p.Z < 0.2 ? 0.5 : 0.75 - 1.1 * (Math.Sqrt(p.X * p.X / 0.115 + Math.Pow(p.Y - 1.03, 2) / 0.05) - 1);
            if (!cat) return Math.Clamp(light, 0.5, 1);
            // Three marks on the forehead that run over the head, and two on each cheek.
            double top = p.Y > 1.55 && x < 0.27 ? 0.055 - Math.Min(x, Math.Abs(x - 0.17)) : -1;
            double cheek = x > 0.42 && p.Z < 0.36 && p.Z > -0.2 && p.Y < 1.5 ? 0.035 - Math.Min(Math.Abs(p.Y - 1.17), Math.Abs(p.Y - 1.32)) : -1;
            double mark = Math.Max(top, cheek);
            return mark > -0.05 ? Math.Clamp(0.25 - mark * 6, 0, 0.5) : Math.Clamp(light, 0.5, 1);
        }
        double Trunk(Vector3D p)
        {
            double d = Sculpt.Melt(Sculpt.Ball(p, 0, 0.62, 0.02, 0.36, 0.36, 0.34), Sculpt.Ball(p, 0, 0.6, -0.52, panda ? 0.45 : 0.39, panda ? 0.45 : 0.4, 0.42), 0.3);
            return Sculpt.Melt(d, Sculpt.Ball(p, 0, 0.95, 0.04, 0.25, 0.2, 0.24), 0.2);
        }
        double Coat(Vector3D p)
        {
            if (panda) return p.Z > -0.24 ? Math.Clamp(0.25 + (-0.14 - p.Z) * 3, 0, 0.5) : 0.5;
            double light = 0.75 + Math.Max((0.4 - p.Y) * 2.4, p.Z > 0 ? 1.6 * (p.Z - 0.2) - Math.Abs(p.X) * 1.4 : -1);
            double bands = cat && p.Y > 0.62 ? 0.05 - Math.Abs((p.Z + 0.86) % 0.22 - 0.11) : -1;
            return bands > -0.06 && p.Z is < 0 and > -0.86 ? Math.Clamp(0.25 - bands * 6, 0, 0.5) : Math.Clamp(light, 0.5, 1);
        }
        double Leg(Vector3D p) => Sculpt.Melt(Sculpt.Stick(p, V(0, 0.42, 0), V(0, 0.14, 0), 0.155, 0.125), Sculpt.Ball(p, 0, 0.09, 0.05, 0.155, 0.095, 0.18), 0.08);
        double Paw(Vector3D p) => panda ? 0 : Math.Clamp(0.75 + (0.17 - p.Y) * 4, 0.5, 1);
        Vector3D Along(double t) => V(Math.Sin(t * 2.6) * 0.1, 0.7 + t * 0.95 - t * t * 0.1, -0.86 - Math.Sin(t * 2.5) * 0.34);
        double Tail(Vector3D p)
        {
            if (panda) return Sculpt.Ball(p, 0, 0.68, -0.95, 0.15, 0.14, 0.13);
            double d = 9;
            for (int i = 0; i < 9; i++) d = Math.Min(d, Sculpt.Stick(p, Along(i / 9.0), Along((i + 1) / 9.0), cat ? 0.09 : 0.065, cat ? 0.09 : 0.065));
            return lion ? Sculpt.Melt(d, Sculpt.Ball(p, Along(1).X, Along(1).Y + 0.05, Along(1).Z, 0.15, 0.2, 0.15), 0.06) : d;
        }
        double TailTone(Vector3D p) => panda ? 0.5 : lion ? (p.Y > 1.42 ? 0 : 0.5) : p.Y > 1.42 ? 1 : 0.05 - Math.Abs((p.Y + 0.02) % 0.24 - 0.12) is var b && b > -0.04 ? Math.Clamp(0.25 - b * 6, 0, 0.5) : 0.5;

        // Locks of hair round the face, two rows deep.
        static double Lock(double angle, double n, double shift) => Math.Abs(Math.Sin(angle * n / 2 + shift));
        double Mane(Vector3D p)
        {
            double x = p.X, y = p.Y - 1.27, angle = Math.Atan2(x, y);
            double front = 0.68 + 0.15 * Lock(angle, 11, 0), back = 0.84 + 0.14 * Lock(angle, 11, Math.PI / 2);
            return Sculpt.Melt(Sculpt.Ball(p, 0, 1.27, 0.02, front, front * 0.97, 0.3), Sculpt.Ball(p, 0, 1.25, -0.24, back, back * 0.98, 0.32), 0.04) * 0.8;
        }
        double ManeTone(Vector3D p)
        {
            // The front row is light, the row behind it dark, and both are darker between the locks.
            double angle = Math.Atan2(p.X, p.Y - 1.27), r = Math.Sqrt(p.X * p.X + Math.Pow(p.Y - 1.27, 2));
            bool first = p.Z > -0.06 && r < 0.68 + 0.15 * Lock(angle, 11, 0) + 0.02;
            return first ? 0.24 + 0.9 * Lock(angle, 11, 0) * Math.Clamp((0.95 - r) * 2.2, 0, 1) : 0.1 + 0.24 * Lock(angle, 11, Math.PI / 2);
        }

        return new(
            Sculpt.Mesh(Head, Tone, V(-0.8, 0.75, -0.6), V(0.8, 2.25, 0.8), cell * 0.8, hull),
            Sculpt.Mesh(Trunk, Coat, V(-0.6, 0.05, -1.1), V(0.6, 1.3, 0.55), cell, hull),
            Sculpt.Mesh(Leg, Paw, V(-0.3, -0.1, -0.3), V(0.3, 0.7, 0.4), cell, hull),
            Sculpt.Mesh(Tail, TailTone, V(-0.4, 0.4, -1.5), V(0.4, 2, -0.6), cell * 0.9, hull),
            lion ? Sculpt.Mesh(Mane, ManeTone, V(-1.15, 0.1, -0.7), V(1.15, 2.4, 0.5), cell, hull) : null,
            Head);
    }

    // ---- The face ----

    /// <summary>Where the face is at this height and side.</summary>
    Vector3D On(double x, double y)
    {
        double z = 0.95;
        for (int i = 0; i < 40; i++) { double d = parts.Face(V(x, y, z)); if (d < 0.0015) break; z -= Math.Max(0.002, d * 0.8); }
        return V(x, y, z);
    }

    /// <summary>A flat oval that follows the face.</summary>
    void Patch(Model3DGroup to, Material m, double x, double y, double rx, double ry, double lift, double thick = 0.03, double turn = 0)
    {
        var p = On(x, y);
        var n = Sculpt.Normal(parts.Face, p);
        p += n * lift;
        var t = new Transform3DGroup();
        t.Children.Add(new ScaleTransform3D(rx, ry, thick));
        t.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(V(0, 0, 1), turn)));
        t.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(V(1, 0, 0), -Math.Asin(n.Y) * 180 / Math.PI)));
        t.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(V(0, 1, 0), Math.Atan2(n.X, n.Z) * 180 / Math.PI)));
        t.Children.Add(new TranslateTransform3D(p));
        to.Children.Add(new GeometryModel3D(Sculpt.Round, m) { Transform = t });
    }

    /// <summary>A line drawn on the face, or through the air. It may get thinner, and be flat.</summary>
    void Stroke(Model3DGroup to, Material m, double r, bool onFace, params Vector3D[] way) => Tube(to, m, r, r, 1, onFace, way);

    void Tube(Model3DGroup to, Material m, double r0, double r1, double flat, bool onFace, params Vector3D[] way)
    {
        const int round = 8;
        var points = new List<Vector3D>();
        for (int i = 0; i + 1 < way.Length; i++) for (int k = 0; k < 4; k++) points.Add(way[i] + (way[i + 1] - way[i]) * k / 4.0);
        points.Add(way[^1]);
        if (onFace) for (int i = 0; i < points.Count; i++) points[i] = On(points[i].X, points[i].Y) + V(0, 0, r0 * 0.4);
        var g = new MeshGeometry3D();
        void Ring(Vector3D at, Vector3D along, double r)
        {
            var side = Vector3D.CrossProduct(along, Math.Abs(along.Z) < 0.9 ? V(0, 0, 1) : V(0, 1, 0));
            side.Normalize();
            var up = Vector3D.CrossProduct(side, along);
            for (int k = 0; k <= round; k++)
            {
                double a = 2 * Math.PI * k / round;
                var n = side * Math.Cos(a) + up * Math.Sin(a);
                n.Z *= flat;
                g.Positions.Add((Point3D)(at + n * r));
            }
        }
        for (int i = 0; i < points.Count; i++)
        {
            var along = points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)];
            along.Normalize();
            double r = r0 + (r1 - r0) * i / (points.Count - 1);
            if (i == 0) { Ring(points[0] - along * r, along, 0.001); Ring(points[0] - along * r * 0.6, along, r * 0.8); }
            Ring(points[i], along, r);
            if (i == points.Count - 1) { Ring(points[i] + along * r * 0.6, along, r * 0.8); Ring(points[i] + along * r, along, 0.001); }
        }
        for (int j = 0; j < g.Positions.Count / (round + 1) - 1; j++) for (int k = 0; k < round; k++)
        {
            int p = j * (round + 1) + k, q = p + round + 1;
            foreach (int n in new[] { p, p + 1, q, p + 1, q + 1, q }) g.TriangleIndices.Add(n);
        }
        g.Freeze();
        to.Children.Add(new GeometryModel3D(g, m) { BackMaterial = m });
    }

    void Face()
    {
        bool cat = kind == Species.Cat, panda = kind == Species.Panda;
        Material ink = Flat(panda ? "#15151B" : Ink), white = Flat("#FFFFFF"), light = Flat(panda ? "#FFFFFF" : Ink), blush = Flat("#F9A0A4"), iris = Plain(coat.Iris, true);
        foreach (int s in new[] { -1, 1 })
        {
            double x = s * 0.255, y = 1.34;
            // Big eyes: a dark rim, the colour, the pupil, and two lights.
            if (panda) Patch(open, white, x, y, 0.122, 0.145, 0.014, 0.014);
            Patch(open, ink, x, y, panda ? 0.088 : 0.132, panda ? 0.11 : 0.17, 0.022, 0.014);
            if (!panda) Patch(open, iris, x, y - 0.03, 0.1, 0.118, 0.032, 0.014);
            if (!panda) Patch(open, ink, x, y - 0.005, 0.062, 0.095, 0.042, 0.014);
            Patch(open, white, x + 0.035, y + 0.062, panda ? 0.036 : 0.048, panda ? 0.042 : 0.055, 0.055, 0.01);
            if (!panda) Patch(open, white, x - 0.035, y - 0.065, 0.02, 0.022, 0.055, 0.01);
            Vector3D Arc(double a, double up) => V(x + Math.Cos(a) * 0.115, y - (up > 0 ? 0.04 : 0) + Math.Sin(a) * 0.1 * up, 0);
            Stroke(happy, light, 0.026, true, [.. Enumerable.Range(0, 7).Select(i => Arc(Math.PI * i / 6, 1))]);
            Stroke(closed, light, 0.024, true, [.. Enumerable.Range(0, 7).Select(i => Arc(Math.PI * i / 6, -0.7))]);
            Patch(head, blush, s * 0.42, 1.14, 0.085, 0.05, 0.004, 0.02);
            // The smile.
            Stroke(head, ink, 0.017, true, V(0, 1.115, 0), V(s * 0.035, 1.075, 0), V(s * 0.085, 1.065, 0), V(s * 0.125, 1.095, 0));
            if (cat)
            {
                Tube(head, Plain("#FBAFBF"), 0.125, 0.025, 0.3, false, V(s * 0.365, 1.63, 0.165), V(s * 0.48, 1.93, 0.062));
                foreach (double k in new[] { 0.0, 1 }) Stroke(head, ink, 0.0125, false, V(s * 0.45, 1.13 - k * 0.07, 0.44), V(s * 0.66, 1.15 - k * 0.1, 0.42), V(s * 0.84, 1.18 - k * 0.15, 0.38));
            }
            else Patch(head, Plain(panda ? "#4C4C58" : "#F7B98C"), s * (panda ? 0.44 : 0.42), panda ? 1.75 : 1.74, 0.1, 0.1, -0.006, 0.02);
        }
        Patch(head, Plain(cat ? "#F0708C" : "#3A2018", true), 0, 1.185, 0.066, 0.045, 0.012, 0.045);
        if (cat)
        {
            // A collar with a bell.
            Stroke(body, Plain("#22A98B", true), 0.052, false, [.. Enumerable.Range(0, 17).Select(i => V(Math.Sin(Math.PI * i / 8) * 0.27, 0.9 - Math.Cos(Math.PI * i / 8) * 0.03, 0.06 + Math.Cos(Math.PI * i / 8) * 0.27))]);
            body.Children.Add(new GeometryModel3D(Sculpt.Round, Plain("#FFD04A", true)) { Transform = new MatrixTransform3D(new Matrix3D(0.085, 0, 0, 0, 0, 0.085, 0, 0, 0, 0, 0.085, 0, 0, 0.79, 0.38, 1)) });
        }
    }

    /// <summary>A hat and sunglasses, to show that what the animals wear can be fitted.</summary>
    void Clothes()
    {
        var felt = Plain("#2B2B36", true);
        var top = Sculpt.Turned(28, (0, 0.5), (0.27, 0.5), (0.29, 0.47), (0.25, 0.05), (0.42, 0.04), (0.44, 0.015), (0.42, -0.01), (0, -0.01));
        var band = Sculpt.Turned(28, (0.262, 0.16), (0.272, 0.16), (0.264, 0.05), (0.25, 0.05));
        var place = new Transform3DGroup { Children = { new RotateTransform3D(new AxisAngleRotation3D(V(0, 0, 1), -8)), new RotateTransform3D(new AxisAngleRotation3D(V(1, 0, 0), -4)), new TranslateTransform3D(0.03, kind == Species.Lion ? 2.0 : 1.79, 0.05) } };
        hat.Children.Add(new GeometryModel3D(top, felt) { BackMaterial = felt, Transform = place });
        hat.Children.Add(new GeometryModel3D(band, Plain("#E2554A")) { BackMaterial = Plain("#E2554A"), Transform = place });
        var glass = Plain("#17171F", true);
        foreach (int s in new[] { -1, 1 })
        {
            Patch(shades, glass, s * 0.25, 1.33, 0.2, 0.155, 0.075, 0.04);
            Patch(shades, Flat("#8FB8D8"), s * 0.25 - 0.06, 1.39, 0.05, 0.022, 0.118, 0.008, 30);
            Stroke(shades, glass, 0.024, false, On(s * 0.43, 1.36) + V(0, 0, 0.06), V(s * 0.63, 1.37, 0.12));
        }
        Stroke(shades, glass, 0.026, false, On(-0.08, 1.37) + V(0, 0, 0.09), On(0.08, 1.37) + V(0, 0, 0.09));
    }
}
