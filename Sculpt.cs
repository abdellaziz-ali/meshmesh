using System.Windows;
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
    /// <param name="hull">How far the outline stands off. It has one colour, so it needs fewer points.</param>
    public static (MeshGeometry3D Skin, MeshGeometry3D Hull) Mesh(Func<Vector3D, double> shape, Func<Vector3D, double> paint, Vector3D lo, Vector3D hi, double cell, double hull) =>
        (Net(shape, paint, lo, hi, cell, 0).Skin, Net(shape, _ => 0, lo, hi, cell * 1.45, hull).Hull);

    static (MeshGeometry3D Skin, MeshGeometry3D Hull) Net(Func<Vector3D, double> shape, Func<Vector3D, double> paint, Vector3D lo, Vector3D hi, double cell, double hull)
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

/// <summary>Collects small pieces and makes one shape of all that have the same colour, which is far cheaper to draw.</summary>
public class Clay
{
    readonly Dictionary<Material, MeshGeometry3D> shapes = [];
    readonly List<Model3D> whole = [];
    static Vector3D V(double x, double y, double z) => new(x, y, z);

    public Clay Add(Material m, MeshGeometry3D piece, Matrix3D at)
    {
        if (!shapes.TryGetValue(m, out var to)) shapes[m] = to = new MeshGeometry3D();
        int first = to.Positions.Count;
        foreach (var p in piece.Positions) to.Positions.Add(at.Transform(p));
        foreach (int i in piece.TriangleIndices) to.TriangleIndices.Add(first + i);
        return this;
    }

    /// <summary>A shape with its own colours and an outline, which is only seen from behind.</summary>
    public Clay Skin((MeshGeometry3D Skin, MeshGeometry3D Hull) mesh, Material fur, string? line)
    {
        whole.Add(new GeometryModel3D(mesh.Skin, fur));
        if (line is not null) whole.Add(new GeometryModel3D { Geometry = mesh.Hull, BackMaterial = Paints.Flat(line) });
        return this;
    }

    public Clay Ball(Material m, double x, double y, double z, double rx, double ry, double rz) => Add(m, Sculpt.Round, new Matrix3D(rx, 0, 0, 0, 0, ry, 0, 0, 0, 0, rz, 0, x, y, z, 1));

    /// <summary>A tube through the points. It may get thinner, and be flat from front to back.</summary>
    public Clay Tube(Material m, double r0, double r1, double flat, params Vector3D[] points)
    {
        const int round = 8;
        var g = new MeshGeometry3D();
        void Ring(Vector3D at, Vector3D along, double r)
        {
            var side = Vector3D.CrossProduct(along, Math.Abs(along.Z) < 0.9 ? V(0, 0, 1) : V(0, 1, 0));
            side.Normalize();
            var up = Vector3D.CrossProduct(side, along);
            for (int k = 0; k < round; k++)
            {
                double a = 2 * Math.PI * k / round;
                var n = side * Math.Cos(a) + up * Math.Sin(a);
                n.Z *= flat;
                g.Positions.Add((Point3D)(at + n * r));
            }
        }
        for (int i = 0; i < points.Length; i++)
        {
            var along = points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(i - 1, 0)];
            if (along.LengthSquared < 1e-12) along = V(0, 1, 0);
            along.Normalize();
            double r = r0 + (r1 - r0) * i / Math.Max(1, points.Length - 1);
            if (i == 0) { Ring(points[0] - along * r, along, 0.001); Ring(points[0] - along * r * 0.6, along, r * 0.8); }
            Ring(points[i], along, r);
            if (i == points.Length - 1) { Ring(points[i] + along * r * 0.6, along, r * 0.8); Ring(points[i] + along * r, along, 0.001); }
        }
        for (int j = 0; j < g.Positions.Count / round - 1; j++) for (int k = 0; k < round; k++)
        {
            int a = j * round + k, b = j * round + (k + 1) % round, c = a + round, d = b + round;
            foreach (int n in new[] { a, b, c, b, d, c }) g.TriangleIndices.Add(n);
        }
        return Add(m, g, Matrix3D.Identity);
    }

    /// <summary>A ring lying flat round the vertical axis.</summary>
    public Clay Ring(Material m, double x, double y, double z, double radius, double thick, double from = 0, double to = 360) =>
        Tube(m, thick, thick, 1, [.. Enumerable.Range(0, 25).Select(i => (from + (to - from) * i / 24) * Math.PI / 180).Select(a => V(x + Math.Sin(a) * radius, y, z + Math.Cos(a) * radius))]);

    public Model3DGroup Done()
    {
        var g = new Model3DGroup();
        foreach (var w in whole) g.Children.Add(w);
        foreach (var (m, mesh) in shapes) g.Children.Add(new GeometryModel3D(mesh, m) { BackMaterial = m });
        g.Freeze();
        return g;
    }
}

/// <summary>Every colour is made once.</summary>
public static class Paints
{
    static readonly Dictionary<string, Material> made = [];
    static Material Once(string key, Func<Material[]> make)
    {
        if (made.TryGetValue(key, out var m)) return m;
        var group = new MaterialGroup();
        foreach (var part in make()) group.Children.Add(part);
        group.Freeze();
        return made[key] = group;
    }

    public static Material Plain(string color, bool gloss = false) => Once(color + gloss, () => gloss
        ? [new DiffuseMaterial(Draw.Paint(color)), new SpecularMaterial(Draw.Paint("#707070"), 40)] : [new DiffuseMaterial(Draw.Paint(color))]);

    /// <summary>The same in any light.</summary>
    public static Material Flat(string color) => Once("flat" + color, () => [new DiffuseMaterial(Brushes.Black), new EmissiveMaterial(Draw.Paint(color))]);

    /// <summary>Three colours side by side, with a narrow soft step between them.</summary>
    public static Material Strip(string dark, string fur, string light) => Once(dark + fur + light, () =>
    {
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var (c, at) in new[] { (dark, 0.0), (dark, 0.2), (fur, 0.3), (fur, 0.7), (light, 0.8), (light, 1.0) }) brush.GradientStops.Add(new GradientStop(Draw.Rgb(c), at));
        brush.Freeze();
        return [new DiffuseMaterial(brush), new SpecularMaterial(Draw.Paint("#262626"), 14)];
    });
}
