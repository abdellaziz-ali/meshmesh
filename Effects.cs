using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace AttendanceIsland;

// What modern weapons do to the air around them and to whoever stands there. All of it is a cartoon:
// smoke, soot and somersaults. Every place is measured as in Enter: from the middle of the platform, and up from the ground.
public abstract partial class Act
{
    const string Night = "#2B2725";
    readonly Dictionary<Animal, Stuck> sooty = [];

    // ---- Explosions ----

    /// <summary>A flash, a ball of fire, a ring, and smoke that rises. About a second.</summary>
    /// <param name="size">Width of the ball of fire. The smoke gets half as wide again.</param>
    protected IEnumerator Explode(Spot at, double x, double y, double size)
    {
        const double all = 1.1;
        double r = size / 2, top = Math.Max(r, at.Headroom - Math.Min(y, at.Headroom - r));
        var blast = Scene(at, x, Math.Min(y, at.Headroom - r), 2.4 * r);
        // From back to front. Everything is drawn for a ball of 20 around the middle.
        // The smoke is one cloud with one outline: first the dark edges of all its puffs, then the puffs with their light side. The last one fills the middle.
        var edges = Many(9, i => Piece(blast, Round(20), Night));
        var smoke = Many(9, i => (Shade: Piece(blast, Round(20), "#8E887E"), Light: Piece(blast, Round(20), i % 2 == 0 ? "#D0CCC2" : "#C0BBB0")));
        var ring = Piece(blast, Round(20), null, "#FFE9A8", 2.5);
        var shards = Many(8, i => Piece(blast, Geometry.Parse("M -5,0 L 0,-1.8 L 7,0 L 0,1.8 Z"), Pick("#FFCF3A", "#F47B20", "#4A4642")));
        var fire = Many(7, i => Piece(blast, Round(20), Pick("#E8481C", "#F47B20", "#FFA62B")));
        var star = Piece(blast, Spikes(11, 23, 13), "#FFD23F", "#D9480F", 1.6);
        var core = Piece(blast, Spikes(9, 14, 8), "#FFFFFF");
        var flash = Piece(blast, Round(20), "#FFFFFF");
        double turn = R(0, 360), unit = r / 20;
        double[] far = Many(9, i => i < 8 ? R(0.75, 1.1) : 0), high = Many(9, i => i < 8 ? R(0.4, 1.25) : 0.8), aim = Many(9, i => i * 45 + R(-14, 14));

        for (double t = 0; t < all; t += dt)
        {
            double open = Out(t / 0.3), rise = Part(t, 0.1, all);
            for (int i = 0; i < smoke.Length; i++)
            {
                var (sin, cos) = Math.SinCos(aim[i] * Math.PI / 180);
                // Puff by puff it gets smaller, until nothing is left.
                double wide = unit * (0.25 + 0.35 * open + 0.12 * rise) * (1 - Part(t, 0.5 + i * 0.03, all - 0.05));
                double left = cos * r * far[i] * open * 0.85, up = Math.Min((sin * 0.6 * far[i] * open + rise * high[i] * 1.3) * r, top - wide * 22);
                Set(edges[i], left, up, wide > 0 ? wide + 0.07 : 0);
                Set(smoke[i].Shade, left, up, wide);
                Set(smoke[i].Light, left - wide * 1.8, up + wide * 2.8, wide * 0.84);
            }
            for (int i = 0; i < fire.Length; i++)
            {
                var (sin, cos) = Math.SinCos((aim[i] + 20) * Math.PI / 180);
                double wide = unit * 0.62 * Out(t / 0.1) * (1 - Part(t, 0.16 + i * 0.03, 0.55));
                Set(fire[i], cos * r * 0.52 * open, sin * r * 0.52 * open + rise * r * 0.5, wide);
            }
            Set(star, 0, 0, unit * Pop(t, 0.1) * (1 - Part(t, 0.2, 0.42)), turn + t * 90);
            Set(core, 0, 0, unit * Pop(t, 0.08) * (1 - Part(t, 0.14, 0.34)), turn - t * 120);
            Set(flash, 0, 0, unit * 1.35, fade: 0.95 - Part(t, 0.02, 0.1));
            Set(ring, 0, 0, unit * (0.5 + 1.5 * Out(t / 0.4)), fade: 1 - Part(t, 0.12, 0.4));
            for (int i = 0; i < shards.Length; i++)
            {
                var (sin, cos) = Math.SinCos((aim[i] + 9) * Math.PI / 180);
                double way = r * 2.1 * Out(t / 0.55), fall = 130 * t * t;
                Set(shards[i], cos * way, Math.Min(Math.Abs(sin) * way + r * 0.2 - fall, top - 4), unit * 0.9 * (1 - Part(t, 0.3, 0.65)), -aim[i] + t * 500);
            }
            yield return null;
        }
        Exit(blast);
    }

    /// <summary>An egg goes off: a white bang, a yolk, half a shell each way, and feathers that take their time. About 1.6 seconds.</summary>
    protected IEnumerator FeatherBurst(Spot at, double x, double y)
    {
        const double all = 1.6, r = 30;
        y = Math.Min(y, at.Headroom - r);
        double top = at.Headroom - y;
        var burst = Scene(at, x, y, 70);
        var star = Piece(burst, Spikes(12, 24, 15), "#FFFFFF", "#EF9F27", 1.8);
        var yolk = Piece(burst, Geometry.Parse("M -11,1 C -14,-7 -5,-12 1,-9 C 8,-13 14,-5 11,1 C 14,8 5,12 0,9 C -6,13 -13,8 -11,1 Z"), "#FFC928", "#DB8A12", 1.4);
        var shells = Many(2, i => Piece(burst, Geometry.Parse("M -7,3 L -4,-1 L -1.5,2 L 1.5,-1.5 L 4,2 L 7,-1 C 8,8 4,11 0,11 C -4,11 -8,9 -7,3 Z"), "#FFF4E2", "#B79A74", 1.1));
        var feathers = Many(11, i =>
        {
            var one = Piece(burst, Geometry.Parse("M -9,0 C -6,-5 3,-5 9,-1 C 5,4 -4,4 -9,0 Z M -12,1 L 5,-0.6"), Pick("#FFFFFF", "#FFFFFF", "#FFE08A", "#FFC4D6", "#BFE3FF"), "#8A8F98", 0.9);
            return (Art: one, Far: (i - 5) * 11 + R(-6, 6), High: R(18, 62), Beat: R(5, 8), Late: R(0, 6), Size: R(1, 1.5));
        });
        for (double t = 0; t < all; t += dt)
        {
            double open = Out(t / 0.35);
            Set(star, 0, 0, 1.35 * Pop(t, 0.1) * (1 - Part(t, 0.16, 0.36)), t * 80);
            Set(yolk, 0, 0, Pop(t, 0.18) * (1 - Part(t, 0.32, 0.55)), -t * 60);
            for (int i = 0; i < 2; i++)
            {
                int side = i * 2 - 1;
                Set(shells[i], side * 46 * Out(t / 0.8), Math.Min(90 * t - 190 * t * t, top - 10), 1.3, side * t * 420, 1 - Part(t, 0.5, 0.75));
            }
            foreach (var f in feathers)
            {
                double sway = Math.Sin(t * f.Beat + f.Late), down = Math.Max(0, t - 0.25);
                Set(f.Art, f.Far * open + sway * 7 * Math.Min(1, down * 3), Math.Min(f.High * open, top - 8) - down * 26, f.Size * Math.Min(1, 0.3 + t * 6), sway * 32 + f.Late * 20, 1 - Part(t, 1.15, all));
            }
            yield return null;
        }
        Exit(burst);
    }

    // ---- Shots ----

    /// <summary>A bullet as a line of light, also across islands. It ends when the bullet arrives.</summary>
    /// <param name="row">Where it goes, measured across all screens.</param>
    /// <param name="smoke">It leaves a thin line that fades after it.</param>
    protected IEnumerator Tracer(Spot from, double x, double y, double row, double toY, double seconds, bool smoke)
    {
        double start = world.Row(from, x), way = (row = Toward(start, row)) - start, length = Math.Max(1, new Vector(way, toY - y).Length);
        double low = Math.Min(start, row), high = Math.Max(start, row);
        // Each screen draws its own part.
        double[] turns = Ring ? [0, -world.Whole, world.Whole] : [0];
        var parts = turns.SelectMany(turn => world.Spots.Select(s => (Spot: s, Turn: turn))).Where(p => p.Spot.Offset + p.Turn < high + 1 && p.Spot.Offset + p.Turn + p.Spot.Area.Width > low - 1).Select(p =>
        {
            var (s, turn) = p;
            var part = Enter(new Actor(0, 0, 18) { Free = true, Floating = true }, at: s);
            part.Art.IsHitTestVisible = false;
            Line Streak(string colour, double width)
            {
                var line = new Line { Stroke = Draw.Paint(colour), StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Hidden };
                part.Art.Children.Add(line);
                return line;
            }
            return (Prop: part, Turn: turn, Trace: Streak("#C8DEDCD4", 2.2), Glow: Streak("#B0FF9A1F", 5), Light: Streak("#FFFBE6", 2.2));
        }).ToArray();

        for (double t = 0; t < seconds; t += dt)
        {
            // Long enough to leave no gap between two pictures.
            double head = Math.Min(1, (t + dt) / seconds), tail = Math.Max(0, head - Math.Max(46 / length, 1.2 * dt / seconds));
            foreach (var p in parts)
            {
                Stretch(p.Prop.At, p.Turn, p.Glow, tail, head);
                Stretch(p.Prop.At, p.Turn, p.Light, tail, head);
                if (smoke) Stretch(p.Prop.At, p.Turn, p.Trace, 0, head);
            }
            yield return null;
        }
        foreach (var p in parts)
            if (smoke) Also(Fade(p.Prop, p.Trace, p.Glow, p.Light)); else Exit(p.Prop);

        void Stretch(Spot spot, double turn, Line line, double a, double b)
        {
            // The part of a to b that lies on this screen.
            double left = spot.Offset + turn, right = left + spot.Area.Width;
            if (Math.Abs(way) > 0.01)
            {
                double one = (left - start) / way, two = (right - start) / way;
                (a, b) = (Math.Max(a, Math.Min(one, two)), Math.Min(b, Math.Max(one, two)));
            }
            line.Visibility = a < b ? Visibility.Visible : Visibility.Hidden;
            double X(double part) => start + way * part - turn - world.Row(spot, 0);
            double Y(double part) => -Math.Min(y + (toY - y) * part, spot.Headroom - 3);
            (line.X1, line.Y1, line.X2, line.Y2) = (X(a), Y(a), X(b), Y(b));
        }

        IEnumerator Fade(Actor prop, Line trace, params Line[] gone)
        {
            foreach (var line in gone) line.Visibility = Visibility.Hidden;
            for (double t = 0; t < 0.8; t += dt)
            {
                trace.Opacity = 1 - t / 0.8;
                trace.StrokeThickness = 2.2 + t * 2.5;
                prop.Y = t * 7;
                yield return null;
            }
            Exit(prop);
        }
    }

    /// <summary>Fire at a muzzle, for the blink of an eye, the way the shooter looks.</summary>
    protected void Flash(Actor from, double x, double y)
    {
        Also(Blink(from.At, from.Face));

        IEnumerator Blink(Spot at, double face)
        {
            var fire = Scene(at, x, y, 24);
            var outer = Piece(fire, Geometry.Parse("M -3,-2 L 1,-10 L 5,-5 L 15,-8 L 12,-3 L 25,0 L 12,3 L 15,8 L 5,5 L 1,10 L -3,2 Z"), "#FFB020", "#E2580E", 1.2);
            var inner = Piece(fire, Geometry.Parse("M -2,-1.5 L 5,-3 L 16,0 L 5,3 L -2,1.5 Z"), "#FFFFFF");
            for (double t = 0; t < 0.08; t += dt)
            {
                double size = 1 - t * 3;
                Set(outer, 0, 0, size, mirrored: face < 0);
                Set(inner, 0, 0, size, mirrored: face < 0);
                yield return null;
            }
            Exit(fire);
        }
    }

    /// <summary>An empty case flies out behind the shooter, bounces once and fades.</summary>
    protected void Case(Actor from, double x, double y)
    {
        Also(Drop(from.At, -from.Face * R(28, 60), R(85, 125)));

        IEnumerator Drop(Spot at, double vx, double vy)
        {
            var brass = Enter(new Actor(7, 3.6, 17, Brass) { Free = true, Floating = true }, x, y, at);
            brass.Art.IsHitTestVisible = false;
            double spin = Math.Sign(vx) * R(500, 900);
            bool fell = false;
            for (double t = 0; t < 1; t += dt)
            {
                vy -= Actor.Gravity * dt;
                brass.X += vx * dt;
                brass.Y = Math.Min(brass.Y + vy * dt, at.Headroom - 5);
                // Beside the island there is nothing to land on.
                if (brass.Y < 0 && vy < 0 && y >= 0 && Math.Abs(brass.X) < at.Width / 2)
                {
                    (brass.Y, vy, vx, spin) = (0, fell ? 0 : -vy * 0.4, fell ? 0 : vx * 0.5, fell ? 0 : spin * 0.5);
                    if (fell) brass.Angle = 0;
                    fell = true;
                }
                brass.Angle += spin * dt;
                brass.Art.Opacity = Math.Min(1, (1 - t) * 3);
                yield return null;
            }
            Exit(brass);
        }

        static void Brass(Canvas c)
        {
            c.Box(0, 0, 7, 3.6, "#F2B632", 1).Stroke = Draw.Paint("#8A5A0A");
            c.Box(0, 0, 1.6, 3.6, "#C98A1B");
        }
    }

    /// <summary>Smoke behind a rocket or a damaged helicopter, until that leaves the stage or the smoke itself is sent off.</summary>
    protected Actor Trail(Actor behind)
    {
        var source = Enter(new Actor(12, 12, 9, c => Puffy(c, "#B4B0A6")) { Free = true, Floating = true }, at: behind.At);
        source.Art.IsHitTestVisible = false;
        Follow();
        Also(Smoke());
        return source;

        // At its tail, wherever its nose points.
        void Follow()
        {
            var (sin, cos) = Math.SinCos(behind.Angle * Math.PI / 180);
            double half = behind.W / 2 * behind.Size * behind.Face;
            (source.At, source.X, source.Y) = (behind.At, behind.X - cos * half, behind.Y + behind.H / 2 * behind.Size + sin * half - 6);
        }

        IEnumerator Smoke()
        {
            double next = 0, row = world.Row(source), y = source.Y;
            for (double t = 0; ; t += dt)
            {
                yield return null;
                if (source.Art.Parent is null || behind.Art.Parent is null) break;
                double x0 = row, y0 = y;
                Follow();
                (row, y) = (world.Row(source), source.Y);
                if (Ring && Math.Abs(row - x0) > world.Whole / 2) x0 = row; // it came in at the other side
                source.Size = 0.8 + Math.Sin(t * 40) * 0.2;
                // A fast one leaves several puffs in one picture, evenly along its way.
                double step = Math.Min(2, Math.Max(dt * 14, new Vector(row - x0, y - y0).Length / 11));
                for (next -= step; next < 0; next++) Also(Wisp(row + (row - x0) * next / step, y + (y - y0) * next / step));
            }
            Exit(source);
        }

        IEnumerator Wisp(double row, double y)
        {
            string colour = Pick("#B4B0A6", "#C6C2B8", "#D8D5CC");
            var puff = Enter(new Actor(12, 12, 8, c => Puffy(c, colour)) { Free = true, Floating = true });
            puff.Art.IsHitTestVisible = false;
            world.MoveTo(puff, row);
            double life = R(0.5, 0.75), drift = R(-6, 6), low = Math.Abs(puff.X) < puff.At.Width / 2 ? 0 : -1000;
            for (double t = 0; t < life; t += dt)
            {
                double part = t / life;
                puff.Size = 0.75 + part * 0.8;
                puff.X += drift * dt;
                puff.Y = Math.Max(low, Math.Min(y + 20 * t, puff.At.Headroom - 12 * puff.Size));
                puff.Art.Opacity = Math.Min(0.9, (1 - part) * 2);
                yield return null;
            }
            Exit(puff);
        }

        static void Puffy(Canvas c, string colour)
        {
            c.Oval(0, 0, 12, 12, "#77726A", flat: true);
            c.Oval(0.4, 0.2, 9.8, 9.6, colour, flat: true);
        }
    }

    // ---- What becomes of those who are hit ----

    /// <summary>Something soft on a face. It slides off within a second.</summary>
    protected IEnumerator Splat(Actor on, string colour)
    {
        var spot = Enter(new Stuck(on), on.X, on.Y, on.At);
        // Fruit, plainly: seeds, and a leaf that came along.
        var blobs = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var (x, y, r) in new[] { (0.0, 0.0, 9.0), (-9, -4, 3.6), (-5, -9, 3), (3, -10, 3.7), (9, -6, 2.8), (10, 1, 3.6), (6, 8, 3.2), (-1, 9.6, 3.6), (-8, 6, 3.4), (14.5, -9, 1.3), (-14, 8, 1.4), (13, 8, 1.1) })
            blobs.Children.Add(new EllipseGeometry(new Point(x, y), r, r));
        var pulp = Piece(spot, blobs, colour);
        var seeds = Piece(spot, Geometry.Parse("M -4,-3 L -3,-1.6 M 4,-4 L 3.2,-2.6 M -2,3 L -1.2,1.8 M 3,1.4 L 4,2.6"), null, "#FFF0A8", 1.8);
        var leaf = Piece(spot, Geometry.Parse("M 3,-6 C 4,-11 9,-13 13,-11 C 12,-6 8,-4 3,-6 Z M 4,-6.4 L 10,-9.6"), "#6DB33F", "#3C6B1C", 0.7);
        const double all = 1;
        for (double t = 0; t < all && spot.Follow(); t += dt)
        {
            var at = spot.OnFace(0, 1.27);
            // It sticks for a moment, then gives way.
            double slide = Math.Pow(Part(t, 0.3, all), 2) * 17, size = Pop(t, 0.12), gone = 1 - Part(t, 0.8, all);
            foreach (var piece in new[] { pulp, seeds, leaf })
                (piece.RenderTransform, piece.Opacity) = (new MatrixTransform(size * (1 - slide * 0.012), 0, 0, size * (1 + slide * 0.03), at.X, at.Y + slide), gone);
            yield return null;
        }
        Exit(spot);
    }

    /// <summary>Smoky patches on the face, singed hair that still smokes, and a cough. It wears off, and leaves with the scene in any case.</summary>
    protected IEnumerator Soot(Animal x, double seconds)
    {
        // A second bang makes nobody dirtier: the new soot takes the place of the old.
        if (sooty.Remove(x, out var old)) Exit(old);
        var mask = sooty[x] = Enter(new Stuck(x), x.X, x.Y, x.At);
        // Forehead, cheeks, nose and chin. Its own eyes and mouth stay free, and blink as always.
        (double X, double Y, double Wide, double Tall)[] places = [(0.06, 1.66, 7.4, 3), (-0.36, 1.06, 4.4, 2.9), (0.36, 1.05, 4.6, 3.1), (0.03, 1.27, 1.7, 1.2), (-0.04, 0.95, 3, 1.4)];
        var patches = places.Select(p =>
        {
            double[] edge = Many(18, i => i % 2 == 0 ? R(0.98, 1.24) : R(0.72, 0.9));
            return (p.X, p.Y, Layers: new (Path Art, double Strength)[]
            {
                (Piece(mask, Blot(edge, 0, 0, p.Wide * 1.25, p.Tall * 1.3), "#73685E"), 0.5),
                (Piece(mask, Blot(edge, 0, 0, p.Wide, p.Tall), "#4F4842"), 0.88),
                (Piece(mask, Blot(edge, -p.Wide * 0.25, -p.Tall * 0.3, p.Wide * 0.42, p.Tall * 0.32), "#A39B90"), 0.75),
            });
        }).ToArray();
        var hair = Piece(mask, Geometry.Parse("M -3,1 L -5,-3 L -3.4,-4 L -5.4,-7.5 M 0,1 L 0.8,-4 L -0.8,-5 L 0.6,-9 M 3,1 L 5.4,-2.6 L 4.2,-4 L 7,-6.6"), null, "#4F4842", 1.3);
        var curls = Many(2, i => Piece(mask, Geometry.Empty, null, i == 0 ? "#B9B2A8" : "#8C857B", 1.7));
        double top = Animal.Solid ? 1.8 : 1.68, cough = 0.45;
        for (double t = 0; t < seconds && sooty.GetValueOrDefault(x) == mask && mask.Follow(); t += dt)
        {
            if (t > cough && t < seconds - 0.9)
            {
                Also(Talk(x, "كح كح", 0.8));
                for (int i = 0; i < 4; i++) Dot(x.X + x.Face * 12, x.Y + x.Tall * 0.5, x.Face * R(10, 45), R(4, 26), R(4, 8), Pick("#5C5852", "#8E8980"), R(0.4, 0.8), at: x.At);
                cough = t + R(1.3, 1.8);
            }
            double left = Math.Min(1, (seconds - t) * 3); // it comes off at the end
            foreach (var p in patches)
            {
                // Narrower where the face turns away.
                var at = mask.OnFace(p.X, p.Y);
                double seen = Math.Clamp((mask.OnFace(p.X + 0.1, p.Y).X - mask.OnFace(p.X - 0.1, p.Y).X) / 4.4, 0.35, 1);
                foreach (var (art, strength) in p.Layers) (art.RenderTransform, art.Opacity) = (new MatrixTransform(seen, 0, 0, 1, at.X, at.Y), strength * left);
            }
            var crown = mask.OnFace(0.05, top);
            hair.RenderTransform = new TranslateTransform(crown.X, crown.Y);
            hair.Opacity = x.Outfit is null ? left : 0; // not through a helmet
            for (int i = 0; i < 2; i++)
            {
                curls[i].Data = Curl(crown + new Vector(i * 11 - 6, -4), t * 5 + i * 2);
                curls[i].Opacity = 0.8 * left;
            }
            yield return null;
        }
        if (sooty.GetValueOrDefault(x) == mask) sooty.Remove(x);
        Exit(mask);

        // Smoke that winds its way up.
        static Geometry Curl(Point from, double turn) => Shape(false, Many(9, i => new Point(from.X + Math.Sin(i * 0.9 - turn) * i * 0.32, from.Y - i * 1.7)));

        static Geometry Blot(double[] edge, double x, double y, double wide, double tall) => Shape(true, edge.Select((far, i) =>
        {
            var (sin, cos) = Math.SinCos(i * 2 * Math.PI / edge.Length);
            return new Point(x + cos * wide * far, y + sin * tall * far);
        }).ToArray());

        // Through the middles between the points, so there are no sharp corners.
        static Geometry Shape(bool closed, Point[] points)
        {
            Point Between(int i) => points[i] + (points[(i + 1) % points.Length] - points[i]) / 2;
            var shape = new StreamGeometry();
            using (var pen = shape.Open())
            {
                pen.BeginFigure(closed ? Between(points.Length - 1) : points[0], closed, closed);
                for (int i = 0; i < points.Length - (closed ? 0 : 1); i++) pen.QuadraticBezierTo(points[i], Between(i), true, true);
            }
            shape.Freeze();
            return shape;
        }
    }

    /// <summary>Thrown back in a somersault. It lands on its feet, on its own island, and sees stars.</summary>
    /// <param name="way">1 to the right, -1 to the left.</param>
    protected IEnumerator Tumble(Actor a, double way)
    {
        way = way < 0 ? -1 : 1;
        a.Walks++; // wherever it was going, not any more
        while (a.InAir && !a.Free) yield return null;
        if (a.Free) yield break; // its script holds it in the air
        double from = a.X, to = Math.Clamp(from + way * R(38, 52), -a.At.Reach, a.At.Reach);
        if (a.Y < a.Floor) yield break; // a straw dummy that is not out of the ground yet, or on its way back into it
        // Head down it needs less room than standing, so it may go higher than in a jump, and its head stays out of the ground.
        double speed = Math.Sqrt(2 * Actor.Gravity * Math.Clamp((a.At.Headroom - a.Tall - 12) / 0.55, 4, Math.Max(36, a.Tall - 28))), airtime = 2 * speed / Actor.Gravity;
        // Gravity does not move a dummy, so that is done here. In steps, because it may be sent into the ground meanwhile.
        bool stiff = a.Floating;
        double up = 0;
        if (stiff) a.Airborne = true; else a.Vy = speed;
        for (double t = 0; ;)
        {
            yield return null;
            t += dt;
            if (a.Free) { a.Angle = 0; yield break; }
            double part = Math.Min(1, t / airtime);
            if (stiff)
            {
                double now = speed * airtime * part * (1 - part);
                (a.Y, up) = (a.Y + now - up, now);
                if (part >= 1) a.Airborne = false;
            }
            if (!a.InAir) break;
            a.Face = -way; // it looks at what hit it
            a.X = from + (to - from) * part;
            a.Angle = way * 360 * part;
        }
        (a.X, a.Angle) = (to, 0);
        if (stiff && Math.Abs(a.Y - a.Floor) < 0.01) a.Y = a.Floor; // the steps do not add up to exactly nothing
        if (a.Y < a.Floor) yield break; // it is leaving
        for (int i = 0; i < 6; i++) Dot(a.X + R(-16, 10), 2, R(-50, 50), R(4, 22), R(5, 9), Pick("#D3D1C7", "#F1EFE8"), R(0.3, 0.55), at: a.At);
        for (int i = 0; i < 3; i++) Twinkle(a);
        yield return Shake(a, 0.45, 9, 26);
    }

    /// <summary>Down from where it is now under a parachute, swinging, to a place on an island. It lands on its feet.</summary>
    protected IEnumerator Chute(Actor a, Spot to, double x)
    {
        const double wide = 68, tall = 74;
        double from = world.Row(a), high = a.Y, goal = Toward(from, world.Row(to, Math.Clamp(x, -to.Reach, to.Reach)));
        a.Walks++;
        double seconds = Math.Clamp(high / 62, 1, 2.3), late = R(0, 1) < 0.5 ? 0 : Math.PI;
        (a.Free, a.Floating, a.Airborne, a.Vy) = (true, true, true, 0);
        var silk = Enter(new Actor(wide, tall, 9, Canopy) { Free = true, Floating = true }, a.X, a.Y, a.At);
        silk.Art.IsHitTestVisible = false;
        for (double t = 0; ; t += dt)
        {
            double part = Math.Min(1, t / seconds), calm = Math.Min(1, (1 - part) * 4);
            double swing = Math.Sin(t * 4.2 + late) * calm;
            MoveTo(a, from + (goal - from) * part + swing * 9);
            a.Y = high * (1 - part);
            a.Angle = -swing * 15;
            Hang(Math.Min(1, 0.25 + t * 4));
            if (part >= 1) break;
            yield return null;
        }
        MoveTo(a, goal);
        Land(a);
        Also(Collapse(Chance(50) ? 1 : -1));
        for (int i = 0; i < 4; i++) Dot(a.X + R(-14, 8), 2, R(-40, 40), R(4, 16), R(4, 8), "#F1EFE8", R(0.3, 0.5), at: a.At);

        // Over its head, tied to its shoulders. Under a low sky the parachute is smaller, never cut off.
        void Hang(double open)
        {
            double shoulders = a.Y + a.Tall * 0.45, room = a.At.Headroom - shoulders - 2;
            silk.Size = Math.Clamp(room / tall, 0.45, 1) * open;
            var (sin, cos) = Math.SinCos(a.Angle * Math.PI / 180);
            // An actor turns round its middle, and this one hangs from its lowest point.
            (silk.At, silk.Angle) = (a.At, a.Angle);
            (silk.X, silk.Y) = (a.X + sin * tall / 2, shoulders + (cos - 1) * tall / 2);
        }

        IEnumerator Collapse(int side)
        {
            double y = silk.Y, size = silk.Size, x0 = silk.X;
            for (double t = 0; t < 0.45; t += dt)
            {
                double part = t / 0.45;
                (silk.X, silk.Y) = (x0 + side * 26 * part, y * (1 - part));
                (silk.Angle, silk.Size) = (side * 75 * part, size * (1 - 0.45 * part));
                silk.Art.Opacity = Math.Min(1, (1 - part) * 2);
                yield return null;
            }
            Exit(silk);
        }

        static void Canopy(Canvas c)
        {
            c.Line("M 2,24 L 34,74 M 23,26 L 34,74 M 45,26 L 34,74 M 66,24 L 34,74", "#6B665F", 1);
            c.Shape("M 1,25 C 1,-7 67,-7 67,25 C 62,20 50,20 45,26 C 40,21 28,21 23,26 C 18,20 6,20 1,25 Z", "#F05A4F", "#8E2A22");
            c.Shape("M 23,26 C 22,10 28,1.4 34,1 C 40,1.4 46,10 45,26 C 40,21 28,21 23,26 Z", "#FFFFFF", "#8E2A22");
        }
    }

    // ---- How they are drawn ----

    /// <summary>An empty prop whose pieces are placed around one point. It never covers what is written on the island.</summary>
    Actor Scene(Spot at, double x, double y, double reach)
    {
        var scene = Enter(new Actor(0, 0, 29) { Free = true, Floating = true }, x, y, at);
        scene.Art.IsHitTestVisible = false;
        const double far = 1000;
        double edge = at.Width / 2;
        if (y < reach && Math.Abs(x) < edge + reach)
        {
            var clip = new StreamGeometry();
            using (var pen = clip.Open())
            {
                // Everything but the island and what is under it.
                pen.BeginFigure(new Point(-far, -far), true, true);
                pen.PolyLineTo([new(far, -far), new(far, far), new(edge - x, far), new(edge - x, y), new(-edge - x, y), new(-edge - x, far), new(-far, far)], false, false);
            }
            clip.Freeze();
            scene.Art.Clip = clip;
        }
        return scene;
    }

    static Path Piece(Actor on, Geometry shape, string? fill, string? stroke = null, double thick = 1)
    {
        var piece = new Path { Data = shape, Fill = fill is null ? null : Draw.Paint(fill), Stroke = stroke is null ? null : Draw.Paint(stroke), StrokeThickness = thick, StrokeLineJoin = PenLineJoin.Round };
        on.Art.Children.Add(piece);
        return piece;
    }

    /// <summary>Place a piece, x to the right and y up from the middle of its scene.</summary>
    static void Set(Path piece, double x, double y, double size, double angle = 0, double fade = 1, bool mirrored = false)
    {
        piece.Visibility = size > 0.01 && fade > 0.01 ? Visibility.Visible : Visibility.Hidden;
        if (piece.Visibility != Visibility.Visible) return;
        var at = Matrix.Identity;
        at.Scale(mirrored ? -size : size, size);
        at.Rotate(angle);
        at.Translate(x, -y);
        piece.RenderTransform = new MatrixTransform(at);
        piece.Opacity = Math.Min(1, fade);
    }

    static Geometry Round(double radius) => new EllipseGeometry(new Point(), radius, radius);

    static Geometry Spikes(int count, double far, double near) => Geometry.Parse("M " + string.Join(" L ", Enumerable.Range(0, count * 2).Select(i =>
    {
        var (sin, cos) = Math.SinCos(i * Math.PI / count);
        double r = i % 2 == 0 ? far * R(0.85, 1.12) : near;
        return FormattableString.Invariant($"{sin * r:0.#},{-cos * r:0.#}");
    })) + " Z");

    static T[] Many<T>(int count, Func<int, T> make) => [.. Enumerable.Range(0, count).Select(make)];

    /// <summary>How much of the time between two moments is over, from 0 to 1.</summary>
    static double Part(double t, double from, double to) => Math.Clamp((t - from) / (to - from), 0, 1);
    /// <summary>Fast at first, then slower.</summary>
    static double Out(double part) => 1 - Math.Pow(1 - Math.Clamp(part, 0, 1), 3);
    /// <summary>Big at once, a little too big, and back.</summary>
    static double Pop(double t, double seconds) => t < seconds ? 0.45 + 0.75 * t / seconds : 1.2 - 0.2 * Part(t, seconds, seconds * 2);

    /// <summary>Sticks to somebody and makes every move with it. Drawn in the space of the one who wears it.</summary>
    class Stuck : Actor
    {
        // The picture of the animals in 3D: its scale, and how much it is seen from above.
        const double Unit = Model.Size / Model.Units, Up = 0.995, Down = 0.0995;
        readonly Actor who;
        readonly Species kind;
        readonly bool solid;
        bool seen;
        readonly Dictionary<(double, double), Vector3D> skin = [];
        double turned, last;

        public Stuck(Actor who) : base(who.W, who.H, Panel.GetZIndex(who.Art) + 1)
        {
            this.who = who;
            solid = Animal.Solid && who is Animal;
            kind = (who as Animal)?.Species ?? default;
            turned = who.Face * 32;
            Floating = true;
            Free = who.Free;
            Art.IsHitTestVisible = false;
            Art.RenderTransform = who.Art.RenderTransform; // the same one: it turns, grows and stretches with it
        }

        /// <summary>Stay on the same screen and in the same layer. False when the other has left.</summary>
        public bool Follow()
        {
            (At, Free) = (who.At, who.Free);
            // Somebody who entered a moment ago has no place in the picture yet.
            seen |= who.Art.Parent is not null;
            return !seen || who.Art.Parent is not null;
        }

        public override void Pose(double clock)
        {
            // After everybody has moved, so it never trails behind.
            (X, Y) = (who.X, who.Y);
            Art.Opacity = At == who.At ? who.Art.Opacity : 0;
            // A 3D animal turns its head round slowly, and so does what is on it.
            turned += (who.Face * (who.Moving ? 50 : 32) - turned) * Math.Min(1, Math.Clamp(clock - last, 0, 0.1) * 9);
            last = clock;
        }

        /// <summary>A place on its face: x to its left from the nose, y the height, both as on the 3D heads.</summary>
        public Point OnFace(double x, double y)
        {
            if (who is not Animal) return new(W / 2 + x * 15, H * 0.3 - (y - 1.27) * 20);
            if (!solid) return new(29 + (1.2 + x * 15.5) * 1.36 - (kind == Species.Penguin ? 7 : 0), 18 + (9.6 + (1.34 - y) * 20 - 18) * 1.36 - (kind == Species.Giraffe ? 17 : 0));
            if (!skin.TryGetValue((x, y), out var p))
            {
                p = new Skinning(Model.ShapeOf(kind).Face).On(x, y);
                skin[(x, y)] = p = new(p.X, p.Y, Math.Max(0, p.Z));
            }
            double grown = kind switch { Species.Mouse => 0.9, Species.Squirrel => 0.93, Species.Elephant => 1.05, _ => 1 }; // as in Model
            if (who.InAir) p.Y += p.Z * 0.17; // it looks up
            p = (p + Model.Neck(kind)) * grown;
            double back = kind == Species.Penguin ? 0 : -0.2, extra = Model.Extra(kind);
            var (sin, cos) = Math.SinCos(turned * Math.PI / 180);
            double side = p.X * cos + (p.Z - back) * sin, near = back + (p.Z - back) * cos - p.X * sin;
            return new(W / 2 + side * Unit, Model.Size / 2 - 34.3 - extra - ((p.Y - 2.05) * Up + (9 - near) * Down) * Unit + extra * (1 + Up) / 2);
        }
    }
}
