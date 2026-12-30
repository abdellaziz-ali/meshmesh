using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace AttendanceIsland;

/// <summary>
/// Draws a small 3D scene into a picture. Windows' own 3D needs the graphics card, and see-through windows that use the
/// card take hundreds of megabytes; without the card it needs a whole processor core. This needs neither.
/// </summary>
public class Painter
{
    /// <summary>Points and corners of a shape, ready for drawing.</summary>
    sealed class Mesh
    {
        public required Vector3[] At, Normal;
        public required float[] Tone;
        public required int[] Corners;
    }

    sealed class Paint
    {
        /// <summary>The colours from tone 0 to 1.</summary>
        public Vector3[] Colors = [];
        /// <summary>The same in any light.</summary>
        public bool Even;
        public float Shine, Power, Alpha = 1;
    }

    static readonly Dictionary<MeshGeometry3D, Mesh> meshes = [];
    static readonly Dictionary<Material, Paint> paints = [];
    const int Fine = 2, Tones = 64;

    public readonly Image View = new() { IsHitTestVisible = false, Stretch = Stretch.Fill };
    readonly Model3DGroup scene;
    readonly double units, middle;
    readonly double width, height;
    double left, up, right, density;
    int w, h;
    WriteableBitmap? picture;
    uint[] pixels = [];
    float[] depth = [];
    Vector4[] colors = [];
    static Vector3[] points = new Vector3[8192], lights = new Vector3[8192], shines = new Vector3[8192];

    /// <param name="units">Width of the picture in the units of the scene.</param>
    /// <param name="middle">Height of the point in the middle of the picture.</param>
    public Painter(Model3DGroup scene, double width, double height, double units, double middle)
    {
        (this.scene, this.width, this.height, this.units, this.middle) = (scene, width, height, units, middle);
        Room(false);
    }

    /// <summary>More room round the picture, for a kite or balloons.</summary>
    public void Room(bool more)
    {
        (left, up, right) = more ? (width * 0.55, width * 0.62, width * 0.62) : (0, 0, 0);
        double below = more ? width * 0.2 : 0;
        View.Width = width + left + right;
        View.Height = height + up + below;
        View.Margin = new Thickness(-left, -up, 0, 0);
        w = 0;
    }

    /// <param name="density">Pixels of the screen for each unit of the picture's size.</param>
    public void Draw(double density)
    {
        if (w == 0 || density != this.density)
        {
            this.density = density;
            w = (int)Math.Ceiling(View.Width * density);
            h = (int)Math.Ceiling(View.Height * density);
            picture = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
            RenderOptions.SetBitmapScalingMode(View, BitmapScalingMode.Linear);
            View.Source = picture;
            pixels = new uint[w * h];
            depth = new float[w * h * Fine * Fine];
            colors = new Vector4[w * h * Fine * Fine];
        }
        Array.Fill(depth, float.MaxValue);
        Array.Clear(colors);
        Walk(scene, Matrix4x4.Identity, false);
        Walk(scene, Matrix4x4.Identity, true);
        Shrink();
        picture!.WritePixels(new Int32Rect(0, 0, w, h), pixels, w * 4, 0);
    }

    // ---- The scene ----

    void Walk(Model3D model, Matrix4x4 at, bool glass)
    {
        if (model.Transform is { } t && !ReferenceEquals(t, Transform3D.Identity))
        {
            var m = t.Value;
            if (!m.IsIdentity) at = new Matrix4x4((float)m.M11, (float)m.M12, (float)m.M13, 0, (float)m.M21, (float)m.M22, (float)m.M23, 0, (float)m.M31, (float)m.M32, (float)m.M33, 0, (float)m.OffsetX, (float)m.OffsetY, (float)m.OffsetZ, 1) * at;
        }
        if (model is Model3DGroup g) { foreach (var c in g.Children) Walk(c, at, glass); return; }
        if (model is not GeometryModel3D { Geometry: MeshGeometry3D mesh } shape) return;
        var front = Of(shape.Material);
        var back = Of(shape.BackMaterial);
        if ((front ?? back) is not { } any || any.Alpha < 1 != glass) return;
        Shape(Of(mesh), at, front, back);
    }

    static Mesh Of(MeshGeometry3D g)
    {
        if (meshes.TryGetValue(g, out var known)) return known;
        var at = g.Positions.Select(p => new Vector3((float)p.X, (float)p.Y, (float)p.Z)).ToArray();
        int[] corners = [.. g.TriangleIndices];
        var normal = new Vector3[at.Length];
        if (g.Normals.Count == at.Length) for (int i = 0; i < at.Length; i++) normal[i] = new Vector3((float)g.Normals[i].X, (float)g.Normals[i].Y, (float)g.Normals[i].Z);
        else
        {
            for (int i = 0; i < corners.Length; i += 3)
            {
                int a = corners[i], b = corners[i + 1], c = corners[i + 2];
                var n = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
                normal[a] += n; normal[b] += n; normal[c] += n;
            }
            for (int i = 0; i < normal.Length; i++) normal[i] = normal[i].LengthSquared() > 1e-16f ? Vector3.Normalize(normal[i]) : Vector3.UnitY;
        }
        var tone = new float[at.Length];
        if (g.TextureCoordinates.Count == at.Length) for (int i = 0; i < tone.Length; i++) tone[i] = (float)g.TextureCoordinates[i].X * (Tones - 1);
        return meshes[g] = new Mesh { At = at, Normal = normal, Tone = tone, Corners = corners };
    }

    static Paint? Of(Material? m)
    {
        if (m is null) return null;
        if (paints.TryGetValue(m, out var known)) return known;
        var paint = new Paint();
        foreach (var part in m is MaterialGroup g ? g.Children : [m])
            switch (part)
            {
                case EmissiveMaterial { Brush: SolidColorBrush b }: (paint.Colors, paint.Even) = ([V(b.Color)], true); break;
                case SpecularMaterial { Brush: SolidColorBrush b } s: (paint.Shine, paint.Power) = (b.Color.R / 255f, (float)s.SpecularPower); break;
                case DiffuseMaterial { Brush: SolidColorBrush b }: (paint.Colors, paint.Alpha) = ([V(b.Color)], b.Color.A / 255f); break;
                case DiffuseMaterial { Brush: GradientBrush b }:
                    var stops = b.GradientStops.OrderBy(s => s.Offset).ToArray();
                    paint.Colors = [.. Enumerable.Range(0, Tones).Select(i => i / (double)(Tones - 1)).Select(x =>
                    {
                        var a = stops.Last(s => s.Offset <= x);
                        var c = stops.FirstOrDefault(s => s.Offset > x) ?? a;
                        return Vector3.Lerp(V(a.Color), V(c.Color), c == a ? 0 : (float)((x - a.Offset) / (c.Offset - a.Offset)));
                    })];
                    break;
            }
        return paints[m] = paint;
        static Vector3 V(Color c) => new(c.R / 255f, c.G / 255f, c.B / 255f);
    }

    // ---- One shape ----

    static readonly Vector3 Around = new(150 / 255f, 146 / 255f, 156 / 255f), Sun = new(125 / 255f, 120 / 255f, 108 / 255f), Sky = new(34 / 255f, 40 / 255f, 54 / 255f);
    static readonly Vector3 ToSun = Vector3.Normalize(new(0.45f, 1, 0.75f)), ToSky = Vector3.Normalize(new(-0.9f, -0.1f, 0.5f));
    // We look a little down.
    static readonly Vector3 Ahead = Vector3.Normalize(new(0, -0.1f, -1)), Upward = Vector3.Normalize(new(0, 1, -0.1f));
    static readonly Vector3 HalfSun = Vector3.Normalize(ToSun - Ahead), HalfSky = Vector3.Normalize(ToSky - Ahead);

    void Shape(Mesh mesh, Matrix4x4 at, Paint? front, Paint? back)
    {
        int n = mesh.At.Length;
        if (points.Length < n) (points, lights, shines) = (new Vector3[n * 2], new Vector3[n * 2], new Vector3[n * 2]);
        float k = (float)(width / units * density * Fine), ox = (float)((left + width / 2) * density * Fine), oy = (float)((up + height / 2) * density * Fine), eye = (float)middle;
        var one = front ?? back!;
        bool even = one.Even;
        // Normals only need the turn, not the size.
        for (int i = 0; i < n; i++)
        {
            var p = Vector3.Transform(mesh.At[i], at);
            p.Y -= eye;
            p.Z -= 9;
            points[i] = new Vector3(ox + p.X * k, oy - Vector3.Dot(p, Upward) * k, Vector3.Dot(p, Ahead));
        }
        if (!even)
            for (int i = 0; i < n; i++)
            {
                var v = Vector3.Normalize(Vector3.TransformNormal(mesh.Normal[i], at));
                // The inside of a hat is lit like its outside.
                if (front is not null && back is not null && Vector3.Dot(v, Ahead) > 0.3f) v = -v;
                lights[i] = Around + Sun * Math.Max(0, Vector3.Dot(v, ToSun)) + Sky * Math.Max(0, Vector3.Dot(v, ToSky));
                shines[i] = default;
                if (one.Shine > 0)
                {
                    float a = Vector3.Dot(v, HalfSun);
                    if (a > 0.7f) shines[i] = Sun * (one.Shine * MathF.Pow(a, one.Power));
                }
            }

        int wide = w * Fine, high = h * Fine;
        var corners = mesh.Corners;
        var tone = mesh.Tone;
        for (int i = 0; i < corners.Length; i += 3)
        {
            int ia = corners[i], ib = corners[i + 1], ic = corners[i + 2];
            Vector3 a = points[ia], b = points[ib], c = points[ic];
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            // Counter-clockwise is the front; the picture's Y goes down.
            var paint = area < 0 ? front : back;
            if (paint is null || area == 0) continue;
            int x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) - 0.5f)), x1 = Math.Min(wide - 1, (int)MathF.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) - 0.5f));
            int y0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - 0.5f)), y1 = Math.Min(high - 1, (int)MathF.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) - 0.5f));
            if (x0 > x1 || y0 > y1) continue;

            float f = 1 / area;
            // How the shares of the corners change from pixel to pixel.
            float bx = (c.Y - a.Y) * f, by = -(c.X - a.X) * f, cx = -(b.Y - a.Y) * f, cy = (b.X - a.X) * f;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - a.Y, dx = x0 + 0.5f - a.X;
                float sb = dx * bx + dy * by, sc = dx * cx + dy * cy;
                int at1 = y * wide + x0;
                for (int x = x0; x <= x1; x++, at1++, sb += bx, sc += cx)
                {
                    float sa = 1 - sb - sc;
                    if (sa < 0 || sb < 0 || sc < 0) continue;
                    float z = sa * a.Z + sb * b.Z + sc * c.Z;
                    if (z >= depth[at1]) continue;
                    var color = paint.Colors.Length == 1 ? paint.Colors[0] : paint.Colors[Math.Clamp((int)(sa * tone[ia] + sb * tone[ib] + sc * tone[ic] + 0.5f), 0, Tones - 1)];
                    if (!even) color = Vector3.Min(Vector3.One, color * (sa * lights[ia] + sb * lights[ib] + sc * lights[ic]) + (sa * shines[ia] + sb * shines[ib] + sc * shines[ic]));
                    if (paint.Alpha < 1) colors[at1] = new Vector4(color * paint.Alpha, paint.Alpha) + colors[at1] * (1 - paint.Alpha);
                    else colors[at1] = new Vector4(color, 1);
                    depth[at1] = z;
                }
            }
        }
    }

    /// <summary>Four fine points make one pixel, which gives smooth edges.</summary>
    void Shrink()
    {
        int wide = w * Fine;
        for (int y = 0; y < h; y++)
        {
            int a = y * Fine * wide, b = a + wide, to = y * w;
            for (int x = 0; x < w; x++, a += 2, b += 2)
            {
                var c = (colors[a] + colors[a + 1] + colors[b] + colors[b + 1]) * (255f / 4);
                pixels[to + x] = c.W < 0.5f ? 0 : (uint)(c.W + 0.5f) << 24 | (uint)(c.X + 0.5f) << 16 | (uint)(c.Y + 0.5f) << 8 | (uint)(c.Z + 0.5f);
            }
        }
    }
}
