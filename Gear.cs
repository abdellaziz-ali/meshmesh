using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>
/// Clothes and tools for the 3D animals. What goes round a head or a neck is made by hand.
/// Every other tool is made from its flat drawing: lines become tubes, ovals become balls, and shapes get thick.
/// </summary>
public static class Gear
{
    public enum On { Head, Body, Hand, Under }
    static readonly Dictionary<(Action<Canvas>, Species?), (On, Model3DGroup)> made = [];
    static Vector3D V(double x, double y, double z) => new(x, y, z);

    /// <summary>A paw is raised for it. The dummy and the table stand by themselves.</summary>
    public static bool InPaw(Action<Canvas> tool) => tool != Draw.Board && tool != Draw.Tangle && tool != Draw.HayMan && tool != Draw.MapTable;

    public static (On Where, Model3DGroup Piece) Of(Action<Canvas> draw, Species kind)
    {
        bool fitted = draw == Draw.Shades || draw == Draw.Glasses || draw == Draw.TopHat || draw == Draw.Crown || draw == Draw.ShowerCap || draw == Draw.NightCap || draw == Draw.WoolHat || draw == Draw.PeelHat || draw == Draw.Helmet || draw == Draw.GoldHelmet || draw == Draw.Disguise || draw == Draw.Scarf || draw == Draw.LongScarf;
        var key = (draw, fitted ? kind : (Species?)null);
        return made.TryGetValue(key, out var known) ? known : made[key] = Make(draw, kind);
    }

    static (On, Model3DGroup) Make(Action<Canvas> draw, Species kind)
    {
        // The top of the head. A lion's hair is in between.
        double top = kind == Species.Lion ? 1.98 : 1.77, wide = kind == Species.Lion ? 1.12 : 1;
        if (draw == Draw.TopHat) return (On.Head, TopHat(top));
        if (draw == Draw.Crown) return (On.Head, Crown(top - 0.02));
        if (draw == Draw.Shades) return (On.Head, Shades(kind));
        if (draw == Draw.Glasses) return (On.Head, Glasses(kind));
        if (draw == Draw.ShowerCap) return (On.Head, Cap(top, wide, "#ED93B1", "#F7C3D3", dots: true, pom: false));
        if (draw == Draw.WoolHat) return (On.Head, Cap(top, wide, "#3E9AD0", "#FFFFFF", dots: false, pom: true));
        if (draw == Draw.NightCap) return (On.Head, NightCap(top, wide));
        if (draw == Draw.PeelHat) return (On.Head, Peel(top));
        if (draw == Draw.Helmet) return (On.Head, Helmet(top, wide, "#7DB83C", "#5C8F28", "#FFCF3A"));
        if (draw == Draw.GoldHelmet) return (On.Head, Helmet(top, wide, "#FFC52E", "#D98E12", "#E5383B"));
        if (draw == Draw.Disguise) return (On.Head, Disguise(kind));
        if (draw == Draw.Scarf) return (On.Body, Scarf(1));
        if (draw == Draw.LongScarf) return (On.Body, Scarf(4));
        if (draw == Draw.Umbrella) return (On.Hand, Umbrella());
        if (draw == Draw.Board) return (On.Under, Board());
        return (On.Hand, Thick(draw));
    }

    // ---- For the head ----

    static Matrix3D Place(double x, double y, double z, double lean, double wide = 1)
    {
        var at = Matrix3D.Identity;
        at.Scale(V(wide, 1, wide));
        at.Rotate(new Quaternion(V(0, 0, 1), lean));
        at.Rotate(new Quaternion(V(1, 0, 0), -4));
        at.Translate(V(x, y, z));
        return at;
    }

    static Model3DGroup TopHat(double top)
    {
        var at = Place(0.03, top, 0.05, -8);
        return new Clay()
            .Add(Paints.Plain("#5A50C4", true), Sculpt.Turned(24, (0, 0.5), (0.27, 0.5), (0.29, 0.47), (0.25, 0.05), (0.42, 0.04), (0.44, 0.015), (0.42, -0.01), (0, -0.01)), at)
            .Add(Paints.Plain("#FAC775"), Sculpt.Turned(24, (0.264, 0.17), (0.276, 0.17), (0.268, 0.05), (0.255, 0.05)), at).Done();
    }

    static Model3DGroup Crown(double top)
    {
        // A band whose upper edge goes up and down.
        const int n = 60;
        var band = new MeshGeometry3D();
        for (int i = 0; i <= n; i++)
        {
            double a = 2 * Math.PI * i / n, tooth = 1 - Math.Abs(i % 12 - 6) / 6.0;
            foreach (var (r, y) in new[] { (0.29, 0.0), (0.33 + tooth * 0.03, 0.12 + tooth * 0.2) }) band.Positions.Add(new Point3D(Math.Sin(a) * r, y, Math.Cos(a) * r));
        }
        for (int i = 0; i < n; i++) foreach (int k in new[] { 0, 2, 1, 2, 3, 1 }) band.TriangleIndices.Add(i * 2 + k);
        var at = Place(0, top, 0.05, -5);
        var gold = Paints.Plain("#FFC94F", true);
        var clay = new Clay().Add(gold, band, at);
        for (int i = 0; i < 5; i++)
        {
            double a = 2 * Math.PI * (i * 12 + 6) / n;
            var tip = at.Transform(new Point3D(Math.Sin(a) * 0.36, 0.34, Math.Cos(a) * 0.36));
            clay.Ball(gold, tip.X, tip.Y, tip.Z, 0.045, 0.045, 0.045);
            var gem = at.Transform(new Point3D(Math.Sin(a) * 0.335, 0.12, Math.Cos(a) * 0.335));
            clay.Ball(Paints.Plain(i % 2 == 0 ? "#E24B4A" : "#4E8FE0", true), gem.X, gem.Y, gem.Z, 0.045, 0.045, 0.045);
        }
        return clay.Done();
    }

    static Model3DGroup Shades(Species kind)
    {
        var on = new Skinning(Model.ShapeOf(kind).Face);
        var clay = new Clay();
        var glass = Paints.Plain("#17171F", true);
        foreach (int s in new[] { -1, 1 })
        {
            on.Patch(clay, glass, s * 0.25, 1.33, 0.2, 0.155, 0.075, 0.04);
            on.Patch(clay, Paints.Flat("#8FB8D8"), s * 0.25 - 0.06, 1.39, 0.05, 0.022, 0.118, 0.008, 30);
            clay.Tube(glass, 0.024, 0.024, 1, on.On(s * 0.43, 1.36) + V(0, 0, 0.06), V(s * 0.63, 1.37, 0.12));
        }
        return clay.Tube(glass, 0.026, 0.026, 1, on.On(-0.08, 1.37) + V(0, 0, 0.09), on.On(0.08, 1.37) + V(0, 0, 0.09)).Done();
    }

    static Model3DGroup Glasses(Species kind)
    {
        var on = new Skinning(Model.ShapeOf(kind).Face);
        var clay = new Clay();
        var rim = Paints.Plain("#3B347E", true);
        foreach (int s in new[] { -1, 1 })
        {
            clay.Tube(rim, 0.022, 0.022, 1, [.. Enumerable.Range(0, 21).Select(i => i * Math.PI / 10).Select(a => on.On(s * 0.255 + Math.Cos(a) * 0.185, 1.33 + Math.Sin(a) * 0.19) + V(0, 0, 0.07))]);
            clay.Tube(rim, 0.02, 0.02, 1, on.On(s * 0.43, 1.36) + V(0, 0, 0.06), V(s * 0.63, 1.37, 0.12));
        }
        return clay.Tube(rim, 0.022, 0.022, 1, on.On(-0.07, 1.36) + V(0, 0, 0.09), on.On(0.07, 1.36) + V(0, 0, 0.09)).Done();
    }

    static readonly (double, double)[] Dome = [.. Enumerable.Range(0, 9).Select(i => i * Math.PI / 16).Select(a => (Math.Sin(a), Math.Cos(a)))];

    /// <summary>A round cap with a thick edge.</summary>
    static Model3DGroup Cap(double top, double wide, string color, string edge, bool dots, bool pom)
    {
        double low = top - 0.2, r = 0.5 * wide, high = 0.42;
        var clay = new Clay().Add(Paints.Plain(color, dots), Sculpt.Turned(24, [.. Dome.Select(d => (d.Item1 * r, d.Item2 * high))]), Place(0, low, 0.03, 0));
        clay.Ring(Paints.Plain(edge), 0, low, 0.03, r, 0.075);
        if (pom) clay.Ball(Paints.Plain("#FFFFFF"), 0, low + high + 0.07, 0, 0.13, 0.13, 0.13);
        if (dots) for (int i = 0; i < 14; i++)
        {
            double a = i * 2.4, up = 0.25 + i % 3 * 0.24, side = Math.Cos(up * 1.45);
            clay.Ball(Paints.Plain("#FFFFFF"), Math.Sin(a) * r * side, low + Math.Sin(up * 1.45) * high, 0.03 + Math.Cos(a) * r * side, 0.05, 0.05, 0.05);
        }
        return clay.Done();
    }

    /// <summary>A round helmet with a wide edge and a star in front.</summary>
    static Model3DGroup Helmet(double top, double wide, string shell, string rim, string star)
    {
        double low = top - 0.18, r = 0.52 * wide, high = 0.44;
        var clay = new Clay().Add(Paints.Plain(shell, true), Sculpt.Turned(24, [.. Dome.Select(d => (d.Item1 * r, d.Item2 * high))]), Place(0, low, 0.03, 0));
        clay.Add(Paints.Plain(rim, true), Sculpt.Turned(24, (r * 0.96, 0.06), (r + 0.03, 0.05), (r + 0.13, -0.01), (r + 0.13, -0.05), (r * 0.94, -0.04)), Place(0, low, 0.03, 0));
        // The star lies on the slope of the dome.
        const double slope = 0.62;
        var middle = V(0, low + Math.Sin(slope) * high, 0.03 + Math.Cos(slope) * r);
        Vector3D up = V(0, Math.Cos(slope), -Math.Sin(slope)), gold = V(0, 0.02, 0.02);
        for (int i = 0; i < 5; i++)
        {
            double a = i * 2 * Math.PI / 5;
            clay.Tube(Paints.Plain(star, true), 0.062, 0.012, 1, middle + gold, middle + gold + V(Math.Sin(a) * 0.15, 0, 0) + up * (Math.Cos(a) * 0.15));
        }
        return clay.Done();
    }

    /// <summary>Glasses, eyebrows, a big nose and a moustache.</summary>
    static Model3DGroup Disguise(Species kind)
    {
        var on = new Skinning(Model.ShapeOf(kind).Face);
        var clay = new Clay();
        Material rim = Paints.Plain("#17171F", true), hair = Paints.Plain("#3A2418");
        // On the muzzle, or on what is in front of it.
        double front = kind switch { Species.Penguin => 0.68, Species.Elephant => 0.66, _ => on.On(0, 1.185).Z };
        foreach (int s in new[] { -1, 1 })
        {
            clay.Tube(rim, 0.03, 0.03, 1, [.. Enumerable.Range(0, 21).Select(i => i * Math.PI / 10).Select(a => on.On(s * 0.255 + Math.Cos(a) * 0.19, 1.33 + Math.Sin(a) * 0.19) + V(0, 0, 0.07))]);
            clay.Tube(rim, 0.022, 0.022, 1, on.On(s * 0.43, 1.36) + V(0, 0, 0.06), V(s * 0.63, 1.37, 0.12));
            clay.Tube(hair, 0.055, 0.035, 1, on.On(s * 0.12, 1.57) + V(0, 0, 0.06), on.On(s * 0.27, 1.63) + V(0, 0, 0.06), on.On(s * 0.42, 1.55) + V(0, 0, 0.06));
            clay.Tube(hair, 0.085, 0.02, 1, V(s * 0.03, 1.07, front + 0.05), V(s * 0.16, 1.07, front + 0.03), V(s * 0.3, 1.0, front - 0.02), V(s * 0.42, 1.04, front - 0.06));
        }
        return clay.Tube(rim, 0.026, 0.026, 1, on.On(-0.07, 1.36) + V(0, 0, 0.09), on.On(0.07, 1.36) + V(0, 0, 0.09))
            .Ball(Paints.Plain("#FF9E8A", true), 0, 1.19, front + 0.07, 0.115, 0.13, 0.12).Done();
    }

    static Model3DGroup NightCap(double top, double wide)
    {
        double low = top - 0.2, r = 0.5 * wide;
        var cloth = Paints.Plain("#8C84EA");
        var clay = new Clay().Add(cloth, Sculpt.Turned(24, [.. Dome.Select(d => (d.Item1 * r, d.Item2 * 0.36))]), Place(0, low, 0.03, 0));
        clay.Tube(cloth, 0.34 * wide, 0.05, 1, V(-0.04, low + 0.12, 0), V(-0.1, low + 0.36, -0.02), V(-0.27, low + 0.52, -0.02), V(-0.5, low + 0.46, 0.02), V(-0.68, low + 0.26, 0.06), V(-0.74, low + 0.02, 0.1));
        clay.Ring(Paints.Plain("#DAD8FA"), 0, low, 0.03, r, 0.075);
        clay.Ball(Paints.Plain("#FFE08A"), -0.75, low - 0.08, 0.1, 0.1, 0.1, 0.1);
        foreach (var (a, y) in new[] { (0.3, 0.14), (-0.5, 0.2), (1.3, 0.16), (2.6, 0.16), (4.2, 0.18) }) clay.Ball(Paints.Plain("#FFE08A"), Math.Sin(a) * r * 0.88, low + y, 0.03 + Math.Cos(a) * r * 0.88, 0.04, 0.04, 0.04);
        return clay.Done();
    }

    static Model3DGroup Peel(double top)
    {
        var yellow = Paints.Plain("#FFD84A");
        var clay = new Clay().Tube(yellow, 0.16, 0.05, 1, V(0, top - 0.02, 0.04), V(0, top + 0.12, 0.04), V(0.03, top + 0.32, 0.04)).Ball(Paints.Plain("#7A5A10"), 0.035, top + 0.36, 0.04, 0.045, 0.045, 0.045);
        for (int i = 0; i < 5; i++)
        {
            double a = i * 2 * Math.PI / 5 + 0.3, x = Math.Sin(a), z = Math.Cos(a);
            clay.Tube(yellow, 0.11, 0.03, 1, V(x * 0.08, top + 0.06, 0.04 + z * 0.08), V(x * 0.34, top + 0.02, 0.04 + z * 0.32), V(x * 0.56, top - 0.18, 0.06 + z * 0.5), V(x * 0.7, top - 0.42, 0.06 + z * 0.62));
        }
        return clay.Done();
    }

    // ---- Round the neck ----

    static Model3DGroup Scarf(int loops)
    {
        Material red = Paints.Plain("#D8433B"), white = Paints.Plain("#FFF4DC");
        var clay = new Clay();
        for (int i = 0; i < loops; i++)
        {
            double y = 0.93 + i * 0.2, z = 0.06 + i * 0.025, r = loops > 1 ? 0.25 - i * 0.012 : 0.29;
            clay.Ring(red, 0, y, z, r, 0.095);
            for (int k = 0; k < 8; k++) clay.Ring(white, 0, y, z, r, 0.099, k * 45, k * 45 + 9);
        }
        foreach (int s in new[] { -1, 1 })
        {
            Vector3D a = V(s * 0.1, 0.88, 0.36), b = V(s * 0.17, 0.66, 0.47), c = V(s * 0.21, 0.46 + s * 0.05, 0.47);
            clay.Tube(red, 0.085, 0.1, 0.5, a, b, c);
            clay.Tube(white, 0.099, 0.103, 0.52, b + (c - b) * 0.55, b + (c - b) * 0.75);
        }
        return clay.Done();
    }

    // ---- For the hand, looking from the side: Z is ahead, Y is up ----

    const double Art = Model.Size / Model.Units;
    /// <summary>From the 40x28 drawing of a flat animal.</summary>
    static Vector3D At(double x, double y, double depth = 0) => V(depth, (28 - y) / Art, (x - 20) / Art);

    static Model3DGroup Umbrella()
    {
        var clay = new Clay().Tube(Paints.Plain("#7A5E36"), 0.035, 0.035, 1, At(36, 24), At(29.4, -29));
        Vector3D tip = At(29.6, -27), low = At(31, -10);
        double high = tip.Y - low.Y;
        // Eight panels in two blues.
        for (int k = 0; k < 8; k++)
        {
            var panel = new MeshGeometry3D();
            const int across = 4, down = 6;
            for (int j = 0; j <= down; j++) for (int i = 0; i <= across; i++)
            {
                double a = (k + i / (double)across) * Math.PI / 4, b = j * Math.PI / 2 / down, r = Math.Sin(b) * 1.12, dip = j == down ? Math.Sin(Math.PI * i / across) * 0.13 : 0;
                panel.Positions.Add(new Point3D(Math.Sin(a) * r, low.Y + Math.Cos(b) * high + dip, low.Z + (tip.Z - low.Z) * Math.Cos(b) + Math.Cos(a) * r));
            }
            for (int j = 0; j < down; j++) for (int i = 0; i < across; i++)
            {
                int p = j * (across + 1) + i, q = p + across + 1;
                foreach (int n in new[] { p, q, p + 1, p + 1, q, q + 1 }) panel.TriangleIndices.Add(n);
            }
            clay.Add(Paints.Plain(k % 2 == 0 ? "#4E8FE0" : "#8FC0F4", true), panel, Matrix3D.Identity);
        }
        return clay.Done();
    }

    static Model3DGroup Board()
    {
        var deck = new Clay();
        foreach (double x in new[] { -0.24, -0.12, 0, 0.12, 0.24 }) deck.Tube(Paints.Plain("#7F77DD", true), 0.055, 0.055, 1, At(1, 26, x), At(5, 28.2, x), At(34, 28.2, x), At(38, 26, x));
        foreach (double x in new[] { 9, 30.0 }) foreach (double z in new[] { -0.24, 0.24 }) deck.Ball(Paints.Plain("#3A3A3A", true), z, At(x, 31).Y, At(x, 31).Z, 0.06, 0.095, 0.095);
        return deck.Done();
    }

    /// <summary>Gives a flat drawing depth.</summary>
    static Model3DGroup Thick(Action<Canvas> draw)
    {
        var canvas = new Canvas { Width = 40, Height = 28 };
        draw(canvas);
        var clay = new Clay();
        var glass = new Clay();
        // Where the front of what was already made is, so that details lie on top of it. They are put on both sides.
        var fronts = new List<(Rect Box, double Front)>();
        foreach (var shape in canvas.Children.OfType<Shape>())
        {
            var matrix = Matrix.Identity;
            if (shape.RenderTransform is { } t) matrix.Append(t.Value);
            double left = Canvas.GetLeft(shape), up = Canvas.GetTop(shape);
            matrix.Translate(double.IsNaN(left) ? 0 : left, double.IsNaN(up) ? 0 : up);
            Geometry form = shape switch
            {
                Path p => p.Data,
                Ellipse e => new EllipseGeometry(new Point(e.Width / 2, e.Height / 2), e.Width / 2, e.Height / 2),
                Rectangle r => new RectangleGeometry(new Rect(0, 0, r.Width, r.Height), r.RadiusX, r.RadiusY),
                _ => Geometry.Empty,
            };
            var lines = form.GetFlattenedPathGeometry(0.08, ToleranceType.Absolute).Figures.Select(f => (f.IsClosed, Points: Points(f).Select(matrix.Transform).ToList())).Where(f => f.Points.Count > 1).ToList();
            if (lines.Count == 0) continue;
            var box = Rect.Empty;
            foreach (var p in lines.SelectMany(l => l.Points)) box.Union(p);
            var middle = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
            double under = fronts.Where(f => f.Box.Contains(middle)).Select(f => f.Front).DefaultIfEmpty(0).Max();
            double[] sides = under > 0 ? [under, -under] : [0];

            var fill = Color(shape.Fill);
            if (fill is { A: 255 } solid)
            {
                double half = Math.Clamp(Math.Min(box.Width, box.Height) / Art * 0.36, 0.02, 0.2);
                if (under > 0) half = Math.Min(half, 0.05);
                string? edge = Color(shape.Stroke)?.ToString();
                if (shape is Ellipse round && shape.RenderTransform.Value.IsIdentity)
                {
                    var c = At(middle.X, middle.Y);
                    double deep = under > 0 ? half : Math.Min(box.Width, box.Height) / 2 / Art;
                    foreach (double d in sides) clay.Ball(Paints.Plain(solid.ToString(), true), c.X + d, c.Y, c.Z, deep, box.Height / 2 / Art, box.Width / 2 / Art);
                    half = deep * 0.9;
                }
                else
                {
                    var outline = lines.Select(l => l.Points.Select(p => new Point((p.X - 20) / Art, (28 - p.Y) / Art)).ToArray()).ToArray();
                    double soft = Math.Min(half * 0.7, 0.05);
                    foreach (double d in sides)
                    {
                        double Body(Vector3D p)
                        {
                            double a = Inside(outline, p.Z, p.Y) + soft, b = Math.Abs(p.X - d) - half + soft;
                            return Math.Min(Math.Max(a, b), 0) + Math.Sqrt(Math.Pow(Math.Max(a, 0), 2) + Math.Pow(Math.Max(b, 0), 2)) - soft;
                        }
                        Vector3D a = At(box.Left, box.Bottom), b = At(box.Right, box.Top);
                        var margin = V(half + 0.12, 0.12, 0.12);
                        double cell = Math.Clamp(Math.Min(box.Width, box.Height) / Art / 6, 0.022, 0.045);
                        clay.Skin(Sculpt.Mesh(Body, _ => 0.5, V(d, a.Y, a.Z) - margin, V(d, b.Y, b.Z) + margin, cell, 0.022), Paints.Strip(solid.ToString(), solid.ToString(), solid.ToString()), edge);
                    }
                }
                fronts.Add((box, under + half));
            }
            else if (fill is { A: > 0 } thin)
                glass.Ball(Paints.Plain(thin.ToString()), 0, At(middle.X, middle.Y).Y, At(middle.X, middle.Y).Z, 0.02, box.Height / 2 / Art, box.Width / 2 / Art);

            if (Color(shape.Stroke) is { } ink && fill is not { A: 255 })
                foreach (var (closed, points) in lines)
                    foreach (double d in sides)
                        clay.Tube(Paints.Plain(ink.ToString(), true), Math.Max(0.014, shape.StrokeThickness / 2 / Art), Math.Max(0.014, shape.StrokeThickness / 2 / Art), 1, [.. (closed ? points.Append(points[0]) : points).Select(p => At(p.X, p.Y, d))]);
        }
        var all = new Model3DGroup { Children = { clay.Done(), glass.Done() } };
        all.Freeze();
        return all;
    }

    static IEnumerable<Point> Points(PathFigure f)
    {
        yield return f.StartPoint;
        foreach (var s in f.Segments)
            if (s is PolyLineSegment many) foreach (var p in many.Points) yield return p;
            else if (s is LineSegment one) yield return one.Point;
    }

    static Color? Color(Brush? b) => b switch { SolidColorBrush s => s.Color, GradientBrush g => g.GradientStops[1].Color, _ => null };

    /// <summary>Distance to the edge of a shape. Negative inside.</summary>
    static double Inside(Point[][] outline, double x, double y)
    {
        double best = 1e9;
        bool inside = false;
        foreach (var o in outline)
            for (int i = 0, j = o.Length - 1; i < o.Length; j = i++)
            {
                double ax = o[j].X, ay = o[j].Y, bx = o[i].X, by = o[i].Y, dx = bx - ax, dy = by - ay, l = dx * dx + dy * dy;
                double t = l < 1e-12 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / l, 0, 1), ex = ax + dx * t - x, ey = ay + dy * t - y;
                best = Math.Min(best, ex * ex + ey * ey);
                if (by > y != ay > y && x < (ax - bx) * (y - by) / (ay - by) + bx) inside = !inside;
            }
        return inside ? -Math.Sqrt(best) : Math.Sqrt(best);
    }

    // ---- The spider ----

    /// <summary>The same bodies, painted red and blue with a web.</summary>
    public static (Model3DGroup, Model3DGroup, Model3DGroup) Suit(Species kind, Model.Parts parts)
    {
        var cloth = Paints.Strip("#7D1518", "#EB4044", "#2A74C8");
        const string line = "#5A1013";
        static double Web(double x) => Math.Abs(x - Math.Round(x));
        (MeshGeometry3D, MeshGeometry3D) Paint((MeshGeometry3D Skin, MeshGeometry3D Hull) mesh, Func<Point3D, double> tone)
        {
            var g = new MeshGeometry3D { Positions = mesh.Skin.Positions, Normals = mesh.Skin.Normals, TriangleIndices = mesh.Skin.TriangleIndices, TextureCoordinates = new PointCollection(mesh.Skin.Positions.Select(p => new Point(tone(p), 0.5))) };
            g.Freeze();
            return (g, mesh.Hull);
        }
        double Mask(Point3D p)
        {
            double x = p.X, y = p.Y - 1.2, r = Math.Sqrt(x * x + y * y);
            return p.Z > 0 && (Web(Math.Atan2(x, y) / Math.PI * 6) * r < 0.035 || Web(r / 0.17) < 0.09) ? 0.22 : 0.5;
        }
        double Shirt(Point3D p) => p.Y < 0.55 ? 1 : Web(p.Z / 0.17) < 0.09 || Web(p.X / 0.17) < 0.09 ? 0.22 : 0.5;
        var head = new Clay().Skin(Paint(parts.Head, Mask), cloth, line);
        var on = new Skinning(parts.Face);
        foreach (int s in new[] { -1, 1 })
        {
            on.Patch(head, Paints.Flat("#1A1A1A"), s * 0.25, 1.34, 0.2, 0.155, 0.014, 0.02, s * 24);
            on.Patch(head, Paints.Flat("#FFFFFF"), s * 0.25, 1.34, 0.16, 0.115, 0.028, 0.02, s * 24);
        }
        return (head.Done(), new Clay().Skin(Paint(parts.Body, Shirt), cloth, line).Done(), new Clay().Skin(Paint(parts.Front, p => p.Y < 0.2 ? 0.5 : 1), cloth, line).Done());
    }
}
