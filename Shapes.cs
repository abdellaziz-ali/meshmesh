using System.Windows.Media.Media3D;
using static AttendanceIsland.Sculpt;

namespace AttendanceIsland;

/// <summary>The bodies of the 3D animals, each given as the distance to its surface, with a tone: 0 dark, 0.5 the fur, 1 the light parts.</summary>
static class Shapes
{
    static Vector3D V(double x, double y, double z) => new(x, y, z);
    static double Tone(double x) => Math.Clamp(x, 0, 1);
    /// <summary>Dark within the spot, fur outside. The distance is negative inside.</summary>
    static double Dark(double d) => Math.Clamp(0.25 + d * 6, 0, 0.5);
    static double Light(double d) => Math.Clamp(0.75 - d * 6, 0.5, 1);

    /// <summary>A soft rope through the points, each with its own thickness.</summary>
    static double Rope(Vector3D p, double melt, params (double X, double Y, double Z, double R)[] way)
    {
        double d = 9;
        for (int i = 0; i + 1 < way.Length; i++) d = Melt(d, Stick(p, V(way[i].X, way[i].Y, way[i].Z), V(way[i + 1].X, way[i + 1].Y, way[i + 1].Z), way[i].R, way[i + 1].R), melt);
        return d;
    }

    /// <summary>Distance to the nearest of many scattered points: a giraffe's patches.</summary>
    static double Patches(Vector3D p)
    {
        const double size = 0.3;
        double best = 9, second = 9;
        int cx = (int)Math.Floor(p.X / size), cy = (int)Math.Floor(p.Y / size), cz = (int)Math.Floor(p.Z / size);
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++)
        {
            int x = cx + i, y = cy + j, z = cz + k;
            double Hash(int n) { double h = Math.Sin(x * 127.1 + y * 311.7 + z * 74.7 + n * 53.3) * 43758.5453; return h - Math.Floor(h); }
            double d = (p - V((x + 0.2 + 0.6 * Hash(1)) * size, (y + 0.2 + 0.6 * Hash(2)) * size, (z + 0.2 + 0.6 * Hash(3)) * size)).Length;
            if (d < best) (best, second) = (d, best); else if (d < second) second = d;
        }
        // Dark, except along the borders between two patches.
        return 0.055 - (second - best);
    }

    public static Model.Parts Make(Species s)
    {
        const double cell = 0.052, hull = 0.032;
        bool cat = s == Species.Cat, panda = s == Species.Panda, lion = s == Species.Lion, giraffe = s == Species.Giraffe, penguin = s == Species.Penguin, elephant = s == Species.Elephant;

        // ---- The head ----

        double Skull(Vector3D p)
        {
            var q = V(Math.Abs(p.X), p.Y, p.Z);
            double d = Ball(p, 0, 1.32, 0.08, 0.6, 0.5, 0.5);
            d = Melt(d, Ball(q, 0.27, 1.16, 0.2, 0.3, 0.26, 0.3), 0.2);
            return s switch
            {
                Species.Penguin => d,
                Species.Elephant => Melt(d, Rope(p, 0.05, (0, 1.2, 0.5, 0.17), (0, 1.0, 0.76, 0.145), (0, 0.86, 0.95, 0.125), (0, 0.93, 1.14, 0.105)), 0.12),
                Species.Fox => Melt(d, Stick(p, V(0, 1.14, 0.4), V(0, 1.13, 0.72), 0.19, 0.095), 0.12),
                Species.Dog => Melt(d, Ball(p, 0, 1.12, 0.54, 0.25, 0.17, 0.2), 0.1),
                Species.Giraffe => Melt(d, Ball(p, 0, 1.12, 0.5, 0.29, 0.2, 0.3), 0.14),
                Species.Monkey => Melt(d, Ball(p, 0, 1.11, 0.46, 0.33, 0.2, 0.18), 0.12),
                Species.Mouse => Melt(d, Stick(p, V(0, 1.15, 0.4), V(0, 1.14, 0.62), 0.17, 0.09), 0.14),
                _ => Melt(d, Ball(p, 0, 1.13, 0.5, panda ? 0.23 : 0.2, 0.14, 0.14), 0.12),
            };
        }
        // Ears are flat: thinner from front to back.
        static Vector3D Thin(Vector3D q, double z, double by) => V(q.X, q.Y, z + (q.Z - z) * by);
        double Ears(Vector3D p)
        {
            var q = V(Math.Abs(p.X), p.Y, p.Z);
            switch (s)
            {
                case Species.Cat: return Stick(Thin(q, 0.03, 1.9), V(0.34, 1.56, 0.03), V(0.5, 2.02, 0.03), 0.25, 0.045);
                case Species.Fox: return Stick(Thin(q, 0.03, 1.9), V(0.35, 1.55, 0.03), V(0.53, 2.12, 0.03), 0.27, 0.04);
                case Species.Squirrel: return Stick(Thin(q, 0.03, 1.8), V(0.33, 1.62, 0.03), V(0.43, 2.0, 0.03), 0.17, 0.035);
                case Species.Dog:
                    var e = V(0.6 + (q.X - 0.6) * 1.7, q.Y, q.Z);
                    return Rope(e, 0.05, (0.5, 1.68, 0.02, 0.12), (0.68, 1.42, 0.06, 0.17), (0.7, 1.12, 0.1, 0.19)) * 0.75;
                case Species.Mouse: return Ball(q, 0.56, 1.74, 0, 0.32, 0.32, 0.085);
                case Species.Monkey: return Ball(q, 0.64, 1.36, 0, 0.2, 0.22, 0.09);
                case Species.Elephant: return Melt(Ball(q, 0.83, 1.34, -0.06, 0.4, 0.44, 0.1), Ball(q, 0.72, 1.06, -0.06, 0.24, 0.26, 0.09), 0.1);
                case Species.Giraffe:
                    double horn = Math.Min(Stick(q, V(0.16, 1.7, 0.05), V(0.19, 2.06, 0.03), 0.055, 0.05), Ball(q, 0.19, 2.1, 0.03, 0.09, 0.085, 0.09));
                    return Math.Min(horn, Stick(Thin(q, 0, 1.7), V(0.5, 1.58, 0), V(0.86, 1.71, 0), 0.13, 0.03));
                case Species.Rabbit:
                    var t = Thin(p, 0, 1.7);
                    // One of them is lazy.
                    return Math.Min(Rope(t, 0.05, (-0.2, 1.65, 0, 0.13), (-0.28, 2.05, 0, 0.155), (-0.34, 2.45, 0, 0.1)), Rope(t, 0.05, (0.2, 1.65, 0, 0.13), (0.3, 2.1, 0, 0.15), (0.48, 2.26, 0, 0.145), (0.72, 2.15, 0, 0.09)));
                case Species.Penguin: return 9;
                default: return Ball(q, panda ? 0.44 : 0.42, panda ? 1.75 : 1.73, panda ? 0 : 0.12, panda ? 0.19 : 0.17, panda ? 0.19 : 0.17, 0.12);
            }
        }
        double Head(Vector3D p) => Melt(Skull(p), Ears(p), 0.06);

        double HeadTone(Vector3D p)
        {
            double x = Math.Abs(p.X);
            double muzzle = p.Z < 0.2 ? 0.5 : Math.Clamp(0.75 - 1.1 * (Math.Sqrt(p.X * p.X / 0.115 + Math.Pow(p.Y - 1.03, 2) / 0.05) - 1), 0.5, 1);
            bool ear = Ears(p) < Skull(p);
            // A heart round the eyes and the mouth.
            double heart = Math.Min(Math.Sqrt(Math.Pow(x - 0.21, 2) + Math.Pow((p.Y - 1.36) * 0.9, 2)) - 0.25, Math.Sqrt(p.X * p.X * 0.8 + Math.Pow(p.Y - 1.1, 2)) - 0.3);
            switch (s)
            {
                case Species.Panda:
                    if (ear || p.Y > 1.5 && Ears(p) - Skull(p) < 0.08) return Math.Clamp(0.25 + (Ears(p) - Skull(p)) * 6, 0, 0.5);
                    double a = 0.45, dx = x - 0.255, dy = p.Y - 1.32, u = dx * Math.Cos(a) + dy * Math.Sin(a), w = -dx * Math.Sin(a) + dy * Math.Cos(a);
                    return p.Z < 0.1 ? 0.5 : 0.25 + 0.9 * (Math.Sqrt(u * u / 0.043 + w * w / 0.066) - 1);
                case Species.Cat:
                    // Three marks on the forehead that run over the head, and two on each cheek.
                    double top = p.Y > 1.55 && x < 0.27 ? 0.055 - Math.Min(x, Math.Abs(x - 0.17)) : -1;
                    double cheek = x > 0.42 && p.Z < 0.36 && p.Z > -0.2 && p.Y < 1.5 ? 0.035 - Math.Min(Math.Abs(p.Y - 1.17), Math.Abs(p.Y - 1.32)) : -1;
                    double mark = Math.Max(top, cheek);
                    return mark > -0.05 ? Dark(-mark) : muzzle;
                case Species.Dog:
                    if (ear) return 0;
                    double patch = p.Z < 0 ? 1 : Math.Sqrt(Math.Pow(p.X - 0.29, 2) + Math.Pow((p.Y - 1.4) * 0.85, 2)) - 0.23;
                    return patch < 0.05 ? Dark(patch) : muzzle;
                case Species.Fox:
                    return ear && p.Y > 1.8 ? Dark(1.92 - p.Y) : p.Z < -0.15 ? 0.5 : Light(p.Y - 1.17 - x * 0.18);
                case Species.Squirrel:
                    return p.Y > 1.5 && x < 0.2 && !ear ? Dark(x - 0.07) : muzzle;
                case Species.Monkey: return ear || p.Z < 0.1 ? 0.5 : Light(heart);
                case Species.Penguin: return p.Z < 0.1 ? 0.5 : Light(heart);
                case Species.Giraffe:
                    if (ear && x < 0.32) return Dark(2.03 - p.Y);
                    return ear ? 0.5 : p.Z > 0.3 || p.Y < 1.35 ? muzzle : Dark(Patches(p));
                case Species.Elephant:
                    // Wrinkles on the trunk.
                    return p.Z > 0.66 ? Tone(0.5 - Math.Max(0, 0.016 - Math.Abs((p.Z + p.Y * 0.4) % 0.11 - 0.055)) * 14) : 0.5;
                default: return muzzle;
            }
        }

        // ---- The body ----

        double Trunk(Vector3D p)
        {
            if (penguin) return Melt(Ball(p, 0, 0.56, 0, 0.45, 0.52, 0.4), Ball(p, 0, 0.92, 0.03, 0.36, 0.24, 0.32), 0.25);
            double wide = panda || elephant ? 0.45 : s is Species.Mouse or Species.Squirrel or Species.Rabbit ? 0.41 : 0.39;
            double d = Melt(Ball(p, 0, 0.62, 0.02, 0.36, 0.36, 0.34), Ball(p, 0, 0.6, -0.52, wide, wide, 0.42), 0.3);
            d = Melt(d, Ball(p, 0, 0.95, 0.04, 0.25, 0.2, 0.24), 0.2);
            if (!giraffe) return d;
            d = Melt(d, Stick(p, V(0, 0.8, 0.06), V(0, 1.75, 0.18), 0.26, 0.19), 0.2);
            // The mane down its neck.
            return Melt(d, Stick(p, V(0, 1.05, -0.16), V(0, 1.85, -0.02), 0.07, 0.075), 0.02);
        }
        double Coat(Vector3D p)
        {
            double x = Math.Abs(p.X);
            if (panda) return p.Z > -0.24 ? Dark(-0.14 - p.Z) : 0.5;
            if (penguin) return p.Z < 0 ? 0.5 : Light(Math.Sqrt(p.X * p.X / 0.115 + Math.Pow(p.Y - 0.55, 2) / 0.2) * 0.3 - 0.3);
            double light = Math.Clamp(0.75 + Math.Max((0.4 - p.Y) * 2.4, p.Z > 0 ? 1.6 * (p.Z - 0.2) - x * 1.4 : -1), 0.5, 1);
            if (giraffe) return p.Y > 0.98 && x < 0.09 && p.Z < (p.Y - 1.05) * 0.17 - 0.14 ? 0 : light > 0.6 ? light : Dark(Patches(p));
            if (elephant) return 0.5;
            if (s == Species.Dog) return Math.Min(light, Dark(Math.Sqrt(Math.Pow(p.Z + 0.5, 2) + p.X * p.X * 0.7 + Math.Pow((p.Y - 1.0) * 1.1, 2)) - 0.3) is var saddle && saddle < 0.45 ? saddle : 1);
            double bands = cat && p.Y > 0.62 ? 0.05 - Math.Abs((p.Z + 0.86) % 0.22 - 0.11) : -1;
            return bands > -0.06 && p.Z is < 0 and > -0.86 ? Dark(-bands) : light;
        }

        // ---- Legs ----

        double thick = elephant ? 1.3 : 1;
        double Leg(Vector3D p) => Melt(Stick(p, V(0, 0.42, 0), V(0, 0.14, 0), 0.155 * thick, 0.125 * thick), Ball(p, 0, 0.09, 0.05, 0.155 * thick, 0.095, 0.18 * (elephant ? 1.1 : 1)), 0.08);
        double Paw(Vector3D p) => s switch
        {
            Species.Panda => 0,
            Species.Fox => Dark(p.Y - 0.3),
            Species.Giraffe => p.Y < 0.12 ? Dark(p.Y - 0.08) : 0.5,
            // Toenails.
            Species.Elephant => p.Z > 0.1 && p.Y < 0.16 ? Light(Math.Min(Math.Sqrt(Math.Pow(Math.Abs(p.X) - 0.11, 2) + Math.Pow(p.Y - 0.07, 2)), Math.Sqrt(p.X * p.X + Math.Pow(p.Y - 0.07, 2))) - 0.045) : 0.5,
            _ => Math.Clamp(0.75 + (0.17 - p.Y) * 4, 0.5, 1),
        };
        // A penguin has wings and feet.
        double Wing(Vector3D p) => Ball(p, 0, 0.17, 0, 0.075, 0.33, 0.17);
        double Foot(Vector3D p) => Melt(Ball(p, 0, 0.07, 0.12, 0.17, 0.065, 0.24), Ball(p, 0, 0.12, 0, 0.09, 0.12, 0.09), 0.05);

        // ---- Tails ----

        Vector3D Along(double t) => V(Math.Sin(t * 2.6) * 0.1, 0.7 + t * 0.95 - t * t * 0.1, -0.86 - Math.Sin(t * 2.5) * 0.34);
        (double, double, double, double)[] monkey = [.. Enumerable.Range(0, 19).Select(i => i / 18.0).Select(t => t < 0.4
            ? (0.0, 0.6 + t * 0.6, -0.85 - Math.Sin(t / 0.4 * 1.57) * 0.5, 0.065)
            : (0.0, 1.12 - Math.Cos((t - 0.4) / 0.6 * 6.6) * 0.28 * (1.25 - t), -1.35 + Math.Sin((t - 0.4) / 0.6 * 6.6) * 0.3 * (1.25 - t) * -1, 0.065))];
        double Tail(Vector3D p)
        {
            switch (s)
            {
                case Species.Panda: return Ball(p, 0, 0.68, -0.95, 0.15, 0.14, 0.13);
                case Species.Rabbit: return Ball(p, 0, 0.72, -0.98, 0.19, 0.18, 0.17);
                case Species.Penguin: return Ball(p, 0, 0.2, -0.38, 0.13, 0.08, 0.16);
                case Species.Dog: return Rope(p, 0.02, (0, 0.72, -0.86, 0.1), (0, 0.98, -1.12, 0.1), (0, 1.25, -1.12, 0.09), (0, 1.42, -0.98, 0.07));
                case Species.Squirrel: return Rope(p, 0.12, (0, 0.55, -0.9, 0.15), (0, 0.8, -1.25, 0.26), (0, 1.3, -1.42, 0.33), (0, 1.75, -1.3, 0.3), (0, 1.95, -1.0, 0.17));
                case Species.Fox: return Rope(p, 0.1, (0, 0.62, -0.86, 0.11), (0, 0.66, -1.12, 0.22), (0, 0.9, -1.42, 0.25), (0, 1.25, -1.58, 0.06));
                case Species.Mouse: return Rope(p, 0.01, (0, 0.5, -0.85, 0.055), (0, 0.42, -1.1, 0.052), (0.05, 0.55, -1.32, 0.05), (0.08, 0.8, -1.38, 0.046), (0.04, 0.98, -1.5, 0.04));
                case Species.Monkey: return Rope(p, 0.01, monkey);
                case Species.Giraffe or Species.Elephant: return Rope(p, 0.02, (0, 0.78, -0.86, 0.055), (0, 0.74, -1.06, 0.05), (0, 0.5, -1.14, 0.05), (0, 0.38, -1.14, 0.1), (0, 0.27, -1.13, 0.05));
            }
            double d = 9;
            for (int i = 0; i < 9; i++) d = Math.Min(d, Stick(p, Along(i / 9.0), Along((i + 1) / 9.0), cat ? 0.09 : 0.065, cat ? 0.09 : 0.065));
            return lion ? Melt(d, Ball(p, Along(1).X, Along(1).Y + 0.05, Along(1).Z, 0.15, 0.2, 0.15), 0.06) : d;
        }
        double TailTone(Vector3D p) => s switch
        {
            Species.Rabbit => 1,
            Species.Dog => Light(1.3 - p.Y),
            Species.Fox => Light(1.02 - p.Y + (p.Z + 1.5) * 0.4),
            // A lighter stripe down the middle.
            Species.Squirrel => p.Y > 0.7 ? Light(Math.Abs(p.X) - 0.07) : 0.5,
            Species.Lion => p.Y > 1.42 ? 0 : 0.5,
            Species.Giraffe or Species.Elephant => Dark(p.Y - 0.45),
            Species.Cat => p.Y > 1.42 ? 1 : 0.05 - Math.Abs((p.Y + 0.02) % 0.24 - 0.12) is var b && b > -0.04 ? Dark(-b) : 0.5,
            _ => 0.5,
        };

        // ---- A lion's mane: locks of hair round the face, two rows deep ----

        static double Lock(double angle, double n, double shift) => Math.Abs(Math.Sin(angle * n / 2 + shift));
        double Mane(Vector3D p)
        {
            double x = p.X, y = p.Y - 1.27, angle = Math.Atan2(x, y);
            double front = 0.68 + 0.15 * Lock(angle, 11, 0), back = 0.84 + 0.14 * Lock(angle, 11, Math.PI / 2);
            return Melt(Ball(p, 0, 1.27, 0.02, front, front * 0.97, 0.3), Ball(p, 0, 1.25, -0.24, back, back * 0.98, 0.32), 0.04) * 0.8;
        }
        double ManeTone(Vector3D p)
        {
            // The front row is light, the row behind it dark, and both are darker between the locks.
            double angle = Math.Atan2(p.X, p.Y - 1.27), r = Math.Sqrt(p.X * p.X + Math.Pow(p.Y - 1.27, 2));
            bool first = p.Z > -0.06 && r < 0.68 + 0.15 * Lock(angle, 11, 0) + 0.02;
            return first ? 0.24 + 0.9 * Lock(angle, 11, 0) * Math.Clamp((0.95 - r) * 2.2, 0, 1) : 0.1 + 0.24 * Lock(angle, 11, Math.PI / 2);
        }

        double side = elephant ? 1.35 : s is Species.Mouse or Species.Monkey or Species.Giraffe ? 1 : 0.95;
        var leg = Mesh(penguin ? Wing : Leg, penguin ? _ => 0.5 : Paw, V(-0.36, -0.3, -0.36), V(0.36, 0.72, 0.48), cell, hull);
        bool fine = s is Species.Mouse or Species.Monkey or Species.Giraffe or Species.Elephant;
        return new(
            Mesh(Head, HeadTone, V(-side, 0.6, -0.6), V(side, s == Species.Rabbit ? 2.7 : 2.4, elephant ? 1.4 : 1), 0.042, hull),
            Mesh(Trunk, Coat, V(-0.65, -0.05, -1.15), V(0.65, giraffe ? 2.1 : 1.35, 0.6), cell, hull),
            leg, penguin ? Mesh(Foot, _ => 0.5, V(-0.3, -0.1, -0.3), V(0.3, 0.4, 0.5), cell * 0.8, hull) : leg,
            Mesh(Tail, TailTone, V(-0.5, 0, -1.95), V(0.5, 2.4, penguin ? -0.1 : -0.6), fine ? 0.036 : cell, hull * (fine ? 0.8 : 1)),
            lion ? Mesh(Mane, ManeTone, V(-1.15, 0.1, -0.7), V(1.15, 2.4, 0.5), cell, hull) : null,
            Head);
    }
}
