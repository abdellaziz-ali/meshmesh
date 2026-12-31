using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>Anything standing on the stage. X is measured from the middle, Y is height above the ground.</summary>
public class Actor
{
    public readonly Canvas Art;
    public readonly double W, H;
    public double X, Y, Vy, Floor, Face = 1, Angle, Size = 1;
    public bool Moving, Sleeping;
    /// <summary>How many walks it was sent on. Only the last one moves it.</summary>
    public int Walks;
    /// <summary>The screen it is on. Set when it enters the stage.</summary>
    public Spot At = null!;
    /// <summary>In front of everything and not tied to the platform.</summary>
    public bool Free;
    /// <summary>Moved by its script, not by gravity.</summary>
    public bool Floating;
    public bool Airborne;
    public const double Gravity = 420;
    protected readonly ScaleTransform Scale;
    readonly RotateTransform spin;

    public Actor(double w, double h, int z, Action<Canvas>? draw = null)
    {
        (W, H) = (w, h);
        Art = new Canvas { Width = w, Height = h };
        Panel.SetZIndex(Art, z);
        Scale = new ScaleTransform(1, 1, w / 2, h);
        spin = new RotateTransform(0, w / 2, h / 2);
        Art.RenderTransform = new TransformGroup { Children = { Scale, spin } };
        draw?.Invoke(Art);
    }

    /// <summary>Height of the picture, ears included.</summary>
    public virtual double Tall => H;

    public bool InAir => Airborne || !Floating && (Vy != 0 || Y > Floor);

    public void Fall(double dt)
    {
        if (Floating || !InAir) return;
        Y += Vy * dt;
        Vy -= Gravity * dt;
        if (Vy < 0 && Y <= Floor) { Y = Floor; Vy = 0; }
    }

    public virtual void Pose(double clock)
    {
        Scale.ScaleX = Face * Size;
        Scale.ScaleY = Size;
        spin.Angle = Angle;
    }
}

/// <summary>
/// Everyone has the same build, facing right in 40x28, so hats and tools fit them all.
/// The head is drawn in the same space and then enlarged around the chin.
/// </summary>
public class Animal : Actor
{
    record Coat(string Light, string Fur, string Shade, string Line, string Cream, string Iris);

    static readonly Coat[] CatCoats =
    [
        new("#FFD595", "#F8A83C", "#DB7C20", "#874611", "#FFF4E2", "#58B26A"),
        new("#D3D8E2", "#A0A9B8", "#727C8D", "#424956", "#F4F6F9", "#E3A62F"),
        new("#EBCDA5", "#CB9E6E", "#9E7044", "#593A1F", "#FFF2DE", "#58B26A"),
        new("#FFFFFF", "#F4EFE8", "#D6CCC0", "#8A7F73", "#FFFFFF", "#4E9BD6"),
    ];

    const double Zoom = 1.25, HeadZoom = 1.36;
    readonly RotateTransform tail = new(0, 10, 20), nod = new(0, 29, 18), leftEar = new(0, 24, 5), rightEar = new(0, 24, 5);
    readonly RotateTransform[] legs = new RotateTransform[4];
    readonly TranslateTransform crouch = new(), bob = new();
    readonly ScaleTransform breath = new(1, 1, 18, 25);
    readonly Canvas body, head, heldBody = new(), heldHead = new(), wornBody = new(), wornHead = new();
    readonly Canvas open = new(), closed = new(), happy = new();
    readonly Ellipse shadow = new() { Width = 28, Height = 4, Fill = Draw.Paint("#2A000000") };
    readonly Coat coat;
    double blinkAt = 2, twitchAt = 3;

    /// <summary>Show the animals in 3D.</summary>
    public static bool Solid;
    readonly Model? model;
    double posed;

    public readonly string Name;
    public readonly Species Species;

    public Animal(Species species, int variant, string name) : base(40, 28, 10)
    {
        (Species, Name) = (species, name);
        coat = species switch
        {
            Species.Dog => new("#FFE7C4", "#F0C48A", "#CF9656", "#6E4220", "#FFF8EC", "#7A4520"),
            Species.Squirrel => new("#F9AE78", "#DB7840", "#AD5020", "#5E2810", "#FFEBD5", "#6B3A18"),
            Species.Mouse => new("#E4E3EE", "#B9B8CA", "#8B8AA2", "#4B4A60", "#F7F6FC", "#4B3F72"),
            Species.Rabbit => new("#FFFFFF", "#FAF1EE", "#E3D0CC", "#97797A", "#FFFFFF", "#C24A72"),
            Species.Fox => new("#FFB277", "#F47F32", "#C8551B", "#5E230C", "#FFFFFF", "#D08E1C"),
            Species.Panda => new("#FFFFFF", "#F8F6F2", "#D8D3CB", "#3B3B45", "#FFFFFF", "#5C4030"),
            Species.Giraffe => new("#FFE9A8", "#F8CE68", "#DDA23C", "#7A4A18", "#FFF6DC", "#6B3A18"),
            Species.Lion => new("#FFE0A0", "#F5BC55", "#D58F2B", "#7A4310", "#FFF3DC", "#B8701A"),
            Species.Penguin => new("#5F7396", "#384B6E", "#24324E", "#18233A", "#FFFFFF", "#33518A"),
            Species.Monkey => new("#B98258", "#925E38", "#6C4022", "#43240F", "#FFDDBB", "#6B3A18"),
            Species.Elephant => new("#C9D6EA", "#9DB0CC", "#7488A8", "#46566F", "#E6EDF7", "#3E5C8A"),
            _ => CatCoats[variant % CatCoats.Length],
        };
        // Black and brown parts of the animals that have them.
        var dark = species == Species.Fox ? new Coat("#6E4334", "#4E2C22", "#331A13", "#331A13", "", "")
            : species == Species.Panda ? new Coat("#62626F", "#41414C", "#2A2A33", "#24242B", "", "")
            : species == Species.Dog ? new Coat("#C07C46", "#9C5D2E", "#75401B", "#5C3115", "", "") : coat;

        Art.Put(shadow, 6, 26);
        if (Solid)
        {
            head = body = new Canvas();
            model = new Model(species, variant);
            shadow.Width = 34;
            Canvas.SetLeft(shadow, 3);
            // The 3D picture itself does not feel the mouse.
            Art.Put(new Rectangle { Width = 40, Height = 44, Fill = Brushes.Transparent }, 0, -16);
            Art.Put(model.View, W / 2 - Model.Size / 2, -34.3 - Model.Extra(species));
            return;
        }
        body = new Canvas { RenderTransform = crouch };
        if (Upright) crouch.X = -7; // it stands under its own head

        Tail();
        double[] legX = [8.5, 13.5, 22, 27];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = new RotateTransform(0, 2.75, 2);
            if (Upright)
            {
                if (i > 1) continue;
                legs[i] = new RotateTransform(0, 4, -3);
                var foot = new Canvas { RenderTransform = legs[i] };
                foot.Oval(0, 0, 8.5, 4, "#F59A2C").Stroke = Draw.Paint("#A85A0C");
                Art.Put(foot, i == 0 ? 14.5 : 23, 24.6);
                continue;
            }
            var leg = new Canvas { RenderTransform = legs[i] };
            bool dipped = species is Species.Fox or Species.Panda, far = i % 2 == 1;
            var fur = dipped ? dark : coat;
            leg.Put(new Rectangle { Width = 5.5, Height = 9.5, RadiusX = 2.7, RadiusY = 2.7, Fill = far ? Draw.Paint(fur.Shade) : Fur(fur), Stroke = Draw.Paint(fur.Line), StrokeThickness = 0.8 }, 0, 0);
            if (!dipped && !far) leg.Put(new Rectangle { Width = 4.1, Height = 2.7, RadiusX = 1.3, RadiusY = 1.3, Fill = Draw.Paint(coat.Cream) }, 0.7, 6.1);
            Art.Put(leg, legX[i], 18.5);
        }

        var trunk = new Canvas { RenderTransform = breath };
        body.Children.Add(trunk);
        if (Upright)
        {
            Blob(trunk, "M 20.5,13 C 18.4,20 19.6,26.4 24,27 L 35,27 C 39.4,26.4 40.6,20 38.5,13 Z", coat);
            trunk.Shape("M 24.4,14 C 22.6,20 23.4,25.8 26,26.4 L 34.6,26.4 C 37.4,25.8 38,20 36.4,14 Z", coat.Cream);
            Blob(trunk, "M 21,15 C 16.4,18 15.6,22.6 17.4,24.6 C 20.4,23.6 22.6,20 23,16.4 Z", coat);
            wornBody.RenderTransform = new MatrixTransform(0.74, 0, 0, 1, 15, 1);
        }
        else
        {
            Blob(trunk, "M 7,19 C 6,12 13,10 20,11 C 28,11 32,14 32,19 C 32,24 27,26 19,26 C 11,26 7.5,24 7,19 Z", coat);
            trunk.Shape("M 11,23.5 C 14,20 26,20 29,22 C 27,25 23,25.4 19,25.4 C 15,25.4 12.5,25 11,23.5 Z", coat.Cream).Opacity = 0.9;
        }
        if (species == Species.Giraffe)
        {
            // The mane, the neck, and the patches on both.
            trunk.Line("M 24.4,-1 C 24,6 22.6,10 20.4,12.6", "#8A4A1C", 3.4);
            Blob(trunk, "M 21,17 C 24.4,11 25,4 25,-3 L 33.4,-3 C 33.6,5 33.4,12 31.6,18 C 28,20.4 23,20 21,17 Z", coat);
            trunk.Shape("M 26,3.6 L 29,2.8 L 30,6 L 27,7.4 Z M 30.6,8.6 L 32.8,7.8 L 32.6,11.8 L 30.6,12 Z M 25.4,10 L 28.6,9.4 L 29,13 L 25.6,14 Z M 10,14.6 L 13.6,12.6 L 15.4,15.8 L 11.4,17.8 Z M 17,12.6 L 21,12.4 L 21.4,16 L 18,16.8 Z M 14.8,18.6 L 18.8,18.4 L 18.4,21.2 L 15,21 Z M 23,17.6 L 27,17.2 L 26.4,20.4 L 23,20.4 Z", "#B8692C");
        }
        if (species == Species.Panda) Blob(trunk, "M 21,11 C 29,11 32,14 32,19 C 32,23 29,25.4 23,25.8 C 25,21 24,15 21,11 Z", dark);
        if (species == Species.Dog) Blob(trunk, "M 9,14 C 12,11 17,11 18,13 C 18,17 11,18.5 8,17.5 Z", dark, outline: false);
        if (species == Species.Cat) trunk.Line("M 10,13.5 C 11,15 11,16.5 10.5,18 M 13.5,12 C 14.5,14 14.5,15.5 14,17 M 17,11.6 C 18,13 18,14.5 17.6,16", coat.Shade, 1.7);
        body.Children.Add(wornBody);
        if (species is Species.Cat or Species.Dog)
        {
            string collar = species == Species.Dog ? "#E0457B" : "#1D9E75";
            body.Line("M 20,17.5 C 24,21.5 31,21.5 35,18", collar, 2.6);
            body.Oval(26.7, 19.6, 4.2, 4.2, "#FFCF4A").Stroke = Draw.Paint("#A8690E");
            body.Line("M 28.8,21.8 L 28.8,23.2", "#7A4A08", 0.7);
        }

        head = new Canvas { RenderTransform = new TransformGroup { Children = { new ScaleTransform(HeadZoom, HeadZoom, 29, 18), nod, bob, new TranslateTransform(0, species == Species.Giraffe ? -17 : 0) } } };
        Head(dark);
        head.Children.Add(wornHead);
        head.Children.Add(heldHead);
        body.Children.Add(head);
        body.Children.Add(heldBody);
        Art.Children.Add(body);
    }

    static Brush Fur(Coat c)
    {
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.38, 0.18), Center = new Point(0.45, 0.35), RadiusX = 0.75, RadiusY = 0.8,
            GradientStops = { new(Draw.Rgb(c.Light), 0), new(Draw.Rgb(c.Fur), 0.55), new(Draw.Rgb(c.Shade), 1) },
        };
        brush.Freeze();
        return brush;
    }

    static Path Blob(Canvas on, string data, Coat c, bool outline = true) =>
        on.Put(new Path { Data = Geometry.Parse(data), Fill = Fur(c), Stroke = outline ? Draw.Paint(c.Line) : null, StrokeThickness = 0.8, StrokeLineJoin = PenLineJoin.Round }, 0, 0);

    void Tail()
    {
        var art = new Canvas { RenderTransform = tail };
        body.Children.Add(art);
        void Rope(string path, double width, string color) { art.Line(path, coat.Line, width + 1.6); art.Line(path, color, width); }
        switch (Species)
        {
            case Species.Dog:
                Rope("M 10,18 C 4,17 1,11 4,5", 4.6, coat.Fur);
                art.Line("M 3,9 C 2.8,7.5 3.2,6.3 4,5", coat.Cream, 3.4);
                break;
            case Species.Squirrel:
                Blob(art, "M 12,24 C 0,28 -11,19 -9,6 C -8,-5 4,-11 9,-4 C 12,1 7,5 4,3 C 2,8 5,13 10,14 C 13,16 14,22 12,24 Z", coat);
                art.Shape("M 7,22 C -1,22 -6,15 -5.5,7 C -5,1 0,-4 4,-4.5 C -1,1 -2,9 1,14 C 3,17 6,18 8,19 Z", "#FFC08F").Opacity = 0.75;
                break;
            case Species.Mouse:
                Rope("M 9,21 C 0,25 0,14 -7,17 C -10,18.5 -11,15 -9,13", 1.5, "#F19AB5");
                break;
            case Species.Rabbit:
                art.Oval(1.5, 13, 9.5, 9.5, "#FFFFFF").Stroke = Draw.Paint(coat.Line);
                break;
            case Species.Fox:
                Blob(art, "M 11,22 C 2,28 -9,24 -13,13 C -14,9 -12,5 -10,3 C -7,8 0,9 5,12 C 9,14 12,18 11,22 Z", coat);
                art.Shape("M -12.6,13.5 C -13.6,9 -12,5.4 -10,3.4 C -8.5,6 -6,7.6 -3.4,8.8 C -4,10.5 -6,10.3 -6.6,12.2 C -8.6,11.6 -10.5,12.4 -12.6,13.5 Z", "#FFFFFF");
                break;
            case Species.Panda:
                art.Oval(4, 14.5, 6.5, 6.5, "#41414C");
                break;
            case Species.Penguin:
                break;
            case Species.Monkey:
                Rope("M 10,20 C 0,23 -6,16 -4,8 C -3,2 4,2 4,7 C 4,10 0,11 -0.6,8", 2.8, coat.Fur);
                break;
            case Species.Lion or Species.Giraffe or Species.Elephant:
                Rope("M 10,16 C 4,17 1,20 1,24", 1.8, coat.Fur);
                Blob(art, "M 1,21.6 C 4,23.6 3.4,27 0.6,28.4 C -2,26.6 -2,23.4 1,21.6 Z", Species == Species.Lion ? Mane : new Coat(coat.Shade, coat.Line, coat.Line, coat.Line, "", ""));
                break;
            default:
                const string cat = "M 10,20 C 1,22 -4,14 0,9 C 3,5 3,2 0,0";
                Rope(cat, 4.4, coat.Fur);
                art.Line("M -2.6,13.6 L 0.6,12.4 M -0.6,7.2 L 2.6,8.6 M 2.4,18 L 3.4,15.4", coat.Shade, 1.5);
                art.Line("M 1.6,2 C 1.2,1.1 0.7,0.5 0,0", coat.Cream, 3.4);
                break;
        }
    }

    static readonly Coat Mane = new("#D98B4A", "#B0612A", "#7E3E14", "#5A2A0C", "", "");
    /// <summary>Stands on two feet, under its head.</summary>
    bool Upright => Species == Species.Penguin;

    void Head(Coat dark)
    {
        if (Species == Species.Lion)
        {
            var hair = new Canvas { RenderTransform = mane };
            var edge = new System.Text.StringBuilder("M 43.5,10.5");
            for (int i = 1; i <= 12; i++)
            {
                double end = i * Math.PI / 6, middle = end - Math.PI / 12;
                edge.Append(FormattableString.Invariant($" Q {29.5 + 18 * Math.Cos(middle):0.##},{10.5 + 16.5 * Math.Sin(middle):0.##} {29.5 + 14 * Math.Cos(end):0.##},{10.5 + 12.5 * Math.Sin(end):0.##}"));
            }
            Blob(hair, edge + " Z", Mane);
            head.Children.Add(hair);
        }
        if (Species != Species.Dog) Ears(dark);
        Blob(head, "M 19.6,11 C 19.4,5.5 23.5,2.6 29.5,2.6 C 35.5,2.6 39.6,5.5 39.4,11 C 39.2,15.8 35,18.4 29.5,18.4 C 24,18.4 19.8,15.8 19.6,11 Z", coat);
        switch (Species)
        {
            case Species.Cat:
                head.Line("M 29.5,3.4 L 29.5,6 M 27,3.8 L 27.4,5.6 M 32,3.8 L 31.6,5.6 M 20.3,9.6 L 22,10 M 38.7,9.6 L 37,10", coat.Shade, 1.2);
                break;
            case Species.Dog:
                head.Shape("M 31.5,4.2 C 36,3.6 38.6,7 38.2,11 C 36.5,13.6 32.4,13 31.6,9.5 Z", "#C07C46").Opacity = 0.75;
                break;
            case Species.Squirrel:
                head.Shape("M 27,3.2 C 28,6 28,7 28.6,9 L 31.4,9 C 32,7 32,6 33,3.2 C 31,2.6 29,2.6 27,3.2 Z", "#FFC08F").Opacity = 0.6;
                break;
            case Species.Fox:
                head.Shape("M 19.8,10.6 C 23,9.8 27,11 29,14 L 32.4,14 C 33.6,11 36.6,9.8 39.2,10.6 C 39.2,15.6 35,18 29.5,18 C 24,18 19.9,15.6 19.8,10.6 Z", "#FFFFFF");
                break;
            case Species.Panda:
                head.Shape("M 23.6,8.4 C 25,5.8 29,6.4 29.4,9 C 29.6,12 27,14.4 24.4,13.8 C 22.4,13 22.6,10 23.6,8.4 Z M 38,8.4 C 36.6,5.8 32.8,6.4 32.4,9 C 32.2,12 34.8,14.4 37.2,13.8 C 39,13 38.8,10 38,8.4 Z", "#41414C");
                break;
        }
        if (Species == Species.Monkey) head.Shape("M 29.5,6.2 C 27,3.6 22,5 22,10 C 21.6,15.4 25,17.8 29.8,17.8 C 34.8,17.8 37.8,15.4 37.4,10 C 37.2,5 32,3.6 29.5,6.2 Z", coat.Cream);
        if (Species == Species.Penguin) head.Shape("M 29.5,6.4 C 26.6,3.2 21.6,5.4 21.8,10.4 C 22,15.4 25,17.9 29.5,17.9 C 34,17.9 37,15.4 37.2,10.4 C 37.4,5.4 32.4,3.2 29.5,6.4 Z", coat.Cream);
        if (Species == Species.Giraffe) head.Shape("M 23,3.9 L 26,3 L 26.4,5.4 L 23.6,6 Z M 33.4,3 L 36.4,4.2 L 35.4,6 L 33,5.4 Z", "#B8692C");
        // Muzzle, cheeks, mouth, nose.
        if (Species is not (Species.Fox or Species.Penguin or Species.Elephant)) head.Oval(26.6, 11.7, 8.8, 5.8, coat.Cream).Opacity = 0.95;
        foreach (var x in new[] { 21.3, 35.6 }) head.Put(new Ellipse { Width = 3.4, Height = 2, Fill = Draw.Paint("#80FF7F9C") }, x, 12.8);
        if (Species == Species.Dog)
        {
            head.Shape("M 29.8,14.9 L 32.2,14.9 C 32.6,17.6 29.4,17.6 29.8,14.9 Z", "#FF7D98", "#B8385A");
            Ears(dark);
        }
        if (Species is Species.Rabbit or Species.Squirrel or Species.Mouse) head.Box(30.2, 14.9, 1.7, 1.7, "#FFFFFF", 0.4).Stroke = Draw.Paint("#99" + coat.Line[1..]);
        if (Species == Species.Penguin)
        {
            head.Shape("M 27.4,12.2 C 29.6,11 32.4,11 34.2,12.4 C 33.6,14.6 31.8,15.8 30.8,15.8 C 29.6,15.8 28,14.4 27.4,12.2 Z", "#F59A2C", "#A85A0C");
            head.Line("M 27.8,12.8 C 29.8,13.8 32,13.8 33.8,12.9", "#A85A0C", 0.5);
        }
        else if (Species == Species.Elephant)
        {
            head.Line("M 27.6,15.6 C 28.4,16.8 30,17 31,16.4", coat.Line, 0.75);
            head.Shape("M 33.6,14.6 L 35.8,14.4 C 36,16.4 35.8,17.8 37,19 C 34.8,18.6 33.6,16.8 33.6,14.6 Z", "#FFFFFF", coat.Line);
            const string nose = "M 31,12.6 C 32.4,17 38,18.4 40.6,14.6 C 41.8,12.8 42,10.6 44,9.6";
            head.Line(nose, coat.Line, 5.4);
            head.Line(nose, coat.Fur, 3.9);
            head.Line("M 34.4,14.8 L 33.4,17 M 37.2,15 L 37.4,17.4 M 39.4,13.4 L 41.4,14.8", coat.Shade, 0.7);
        }
        else head.Line("M 28.8,14.3 C 29.2,15.6 30.8,15.6 31,14.3 C 31.2,15.6 32.8,15.6 33.2,14.3", coat.Line, 0.75);
        if (Species is not (Species.Penguin or Species.Elephant)) head.Shape("M 29.6,12.5 C 30.3,12 31.7,12 32.4,12.5 C 32.4,13.5 31.4,14.2 31,14.3 C 30.6,14.2 29.6,13.5 29.6,12.5 Z",
            Species is Species.Dog or Species.Fox or Species.Panda or Species.Lion or Species.Monkey ? "#33211B" : "#E8668A");
        if (Species is Species.Cat or Species.Mouse or Species.Fox or Species.Lion)
            head.Line("M 24.6,13.6 L 18.6,12.8 M 24.6,14.8 L 19,15.6 M 37,13.6 L 41.8,12.8 M 37,14.8 L 41.4,15.6", "#99" + coat.Line[1..], 0.45);

        string ink = Species == Species.Panda ? "#FFFFFF" : "#2B1B14";
        foreach (var x in new[] { 24.7, 33.0 })
        {
            open.Put(new Ellipse
            {
                Width = 3.9, Height = 5, Stroke = Species == Species.Panda ? Brushes.White : null, StrokeThickness = 0.5,
                Fill = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1), GradientStops = { new(Draw.Rgb("#1E1210"), 0.35), new(Draw.Rgb(coat.Iris), 1) } },
            }, x, 7.1);
            open.Oval(x + 0.55, 7.7, 1.6, 1.8, "#FFFFFF", flat: true);
            open.Oval(x + 2.3, 10.2, 0.8, 0.8, "#FFFFFF", flat: true);
            closed.Line($"M {x},9.8 C {x + 1},11.2 {x + 2.9},11.2 {x + 3.9},9.8", ink, 0.9);
            happy.Line($"M {x},10.6 C {x + 1},8 {x + 2.9},8 {x + 3.9},10.6", ink, 1.1);
        }
        if (Species is Species.Dog or Species.Giraffe) open.Line("M 24.6,8 L 23.5,7 M 25.4,7.2 L 24.7,6 M 36.9,8 L 38,7 M 36.1,7.2 L 36.8,6", "#2B1B14", 0.6); // lashes
        foreach (var eyes in new[] { open, closed, happy }) head.Children.Add(eyes);
        if (Species == Species.Dog)
        {
            head.Shape("M 24,3.6 C 20.6,0.4 19,2 19.6,5.6 C 20.6,7.4 22.6,6.4 24,3.6 Z M 24,3.6 C 27.2,0 29,1.6 28.4,5 C 27.2,6.8 25.4,6 24,3.6 Z", "#FF6FA0", "#A82B5C");
            head.Oval(22.7, 2.4, 2.6, 2.6, "#E0457B").Stroke = Draw.Paint("#A82B5C");
        }
    }

    /// <summary>One ear, drawn twice: the right one is its mirror image.</summary>
    void Ears(Coat dark)
    {
        if (Species == Species.Penguin) return;
        foreach (var turn in new[] { leftEar, rightEar })
        {
            var ear = new Canvas { RenderTransform = turn };
            switch (Species)
            {
                case Species.Dog:
                    Blob(ear, "M 23.6,3.8 C 18.6,2.8 15.8,8 16.4,14 C 16.8,17.6 21,17.6 22,13.6 C 22.6,10.6 23.4,7.4 24.6,5 Z", dark);
                    break;
                case Species.Squirrel:
                    Blob(ear, "M 20.8,8 C 19.4,3 20.4,-1.4 22.6,-4.4 C 25.6,-2.2 27.4,1 27.6,4 Z", coat);
                    ear.Shape("M 22,5.6 C 21.4,2.6 21.9,0.4 23,-1.4 C 24.7,0.4 25.6,2.4 25.7,4 Z", "#FFC7A8");
                    ear.Line("M 22.6,-4 L 21.8,-6.6 M 22.6,-4 L 23.4,-6.4", coat.Line, 0.8);
                    break;
                case Species.Mouse:
                    ear.Put(new Ellipse { Width = 11.5, Height = 11.5, Fill = Fur(coat), Stroke = Draw.Paint(coat.Line), StrokeThickness = 0.8 }, 15.4, -4.6);
                    ear.Oval(17.4, -2.5, 7.4, 7.4, "#FFB9CB");
                    break;
                case Species.Rabbit:
                    Blob(ear, "M 22.6,5.4 C 19.4,0 18.8,-8 21.4,-10 C 25,-10.6 27.4,-3 27.4,4 Z", coat);
                    ear.Shape("M 23.4,3.4 C 21.4,-1 21,-6.4 22.4,-7.8 C 24.4,-7.6 25.8,-2 25.9,2.8 Z", "#FFC3CF");
                    break;
                case Species.Panda:
                    ear.Put(new Ellipse { Width = 8.4, Height = 8.4, Fill = Fur(dark), Stroke = Draw.Paint(dark.Line), StrokeThickness = 0.8 }, 18.2, -0.8);
                    break;
                case Species.Lion:
                    ear.Put(new Ellipse { Width = 8, Height = 8, Fill = Fur(coat), Stroke = Draw.Paint(coat.Line), StrokeThickness = 0.8 }, 18.4, -0.6);
                    ear.Oval(20.2, 1.2, 4.4, 4.4, "#FFD9B0");
                    break;
                case Species.Monkey:
                    ear.Put(new Ellipse { Width = 8.6, Height = 9, Fill = Fur(coat), Stroke = Draw.Paint(coat.Line), StrokeThickness = 0.8 }, 14, 5.4);
                    ear.Oval(15.8, 7.4, 4.8, 5.2, coat.Cream);
                    break;
                case Species.Elephant:
                    Blob(ear, "M 22.6,5 C 17,-0.6 10.6,1.6 10.4,8.6 C 10.4,15 14.6,19.4 18.6,17.4 C 21,16 21.6,13 22.4,11 Z", coat);
                    ear.Shape("M 20.6,6.6 C 17,3 12.8,4.2 12.7,8.8 C 12.7,13 15.4,16 17.8,14.8 C 19.4,14 20,11.6 20.6,10.2 Z", "#F6BFD0").Opacity = 0.8;
                    break;
                case Species.Giraffe:
                    ear.Line("M 25.8,4 L 25,-2", coat.Line, 3.2);
                    ear.Line("M 25.8,4 L 25,-2", coat.Fur, 1.9);
                    ear.Oval(23.2, -4.4, 3.8, 3.8, "#8A4A1C");
                    Blob(ear, "M 21.8,7.4 C 18,7.6 15,5.4 14.4,2.4 C 18,1.6 21.8,3 23.4,5 Z", coat);
                    ear.Shape("M 20.8,6.2 C 18.4,6 16.6,4.8 16,3.4 C 18.4,3.2 20.6,4 21.8,5 Z", "#FFC7A8");
                    break;
                default: // cat and fox
                    double tip = Species == Species.Fox ? -4.4 : -2.6;
                    Blob(ear, FormattableString.Invariant($"M 20.2,8.6 C 19,4 19.4,0 20.8,{tip} C 24,{tip + 1} 27,1.4 28,4 Z"), coat);
                    ear.Shape("M 21.6,6.4 C 21,3.6 21.2,1.6 21.9,0 C 23.8,0.8 25.4,2.4 26,4 Z", "#FFB3C0");
                    if (Species == Species.Fox) ear.Shape("M 20.1,-0.6 L 20.8,-4.4 C 22.8,-3.8 24.6,-2.6 26,-0.8 C 24,-1.6 22,-1.6 20.1,-0.6 Z", "#4E2C22");
                    break;
            }
            head.Children.Add(turn == leftEar ? ear : new Canvas { RenderTransform = new ScaleTransform(-1, 1, 29.5, 0), Children = { ear } });
        }
    }

    public override double Tall => model is not null ? Model.Tall(Species) : Species == Species.Giraffe ? 68 : 45;

    /// <summary>1 is normal. For a roar.</summary>
    public double Puff { set { mane.ScaleX = mane.ScaleY = value; if (model is not null) model.Puff = value; } }
    readonly ScaleTransform mane = new(1, 1, 29.5, 10.5);

    /// <summary>A cat has seven, as everybody knows.</summary>
    public int Lives => Species == Species.Cat ? 7 : 5;

    public string Voice => Species switch
    {
        Species.Dog => "هوهو",
        Species.Squirrel => "تشك تشك",
        Species.Mouse => "سيك سيك",
        Species.Cat => "مياو",
        Species.Lion => "جرررر",
        Species.Monkey => "أوو أوو آه",
        Species.Elephant => "تووووت",
        Species.Penguin => "نوت نوت",
        _ => "♥",
    };

    public Actor Snack() => Species switch
    {
        Species.Dog => new Actor(18, 9, 15, Draw.Bone),
        Species.Squirrel => new Actor(10, 12, 15, Draw.Acorn),
        Species.Mouse => new Actor(11, 8, 15, Draw.Cheese),
        Species.Rabbit => new Actor(18, 8, 15, Draw.Carrot),
        Species.Panda => new Actor(18, 9, 15, Draw.Bamboo),
        Species.Giraffe => new Actor(18, 12, 15, Draw.Leaves),
        Species.Lion => new Actor(18, 11, 15, Draw.Meat),
        Species.Monkey => new Actor(18, 12, 15, Draw.Banana),
        Species.Elephant => new Actor(16, 13, 15, Draw.Melon),
        _ => new Actor(16, 9, 15, Draw.Fish),
    };

    /// <summary>Something used during one scene (rod, bag, shower cap).</summary>
    public void Hold(Action<Canvas>? draw)
    {
        held = draw;
        if (model is null) Put(draw, heldBody, heldHead); else model.Wear(Outfit, held);
    }
    Action<Canvas>? held;

    /// <summary>Something kept after the scene ends (new sunglasses).</summary>
    public void Dress(Action<Canvas>? draw)
    {
        Outfit = draw;
        if (model is not null) { model.Wear(Outfit, held); return; }
        Put(draw, wornBody, wornHead);
        if (draw == Draw.SpiderSuit) Draw.SpiderMask(wornHead);
    }

    static readonly Action<Canvas>[] ForHead = [Draw.ShowerCap, Draw.TopHat, Draw.Crown, Draw.Shades, Draw.Glasses, Draw.NightCap, Draw.WoolHat, Draw.PeelHat, Draw.Helmet, Draw.GoldHelmet, Draw.Disguise];

    static void Put(Action<Canvas>? draw, Canvas onBody, Canvas onHead)
    {
        onBody.Children.Clear();
        onHead.Children.Clear();
        draw?.Invoke(ForHead.Contains(draw) ? onHead : onBody);
    }

    public Action<Canvas>? Outfit { get; private set; }

    public override void Pose(double clock)
    {
        base.Pose(clock);
        double stretch = InAir ? 1 + Math.Min(0.12, Math.Abs(Vy) / 900) : 1;
        Scale.ScaleX = Face * Size * Zoom / stretch;
        Scale.ScaleY = Size * Zoom * stretch;
        shadow.Opacity = InAir ? 0 : 1;
        if (model is not null)
        {
            // It turns round by itself, so its picture is never mirrored.
            Scale.ScaleX = Math.Abs(Scale.ScaleX);
            // Indoors there is nothing to draw.
            model.Pose(clock, Face, Moving, InAir, Sleeping, Math.Clamp(clock - posed, 0, 0.1));
            posed = clock;
            bool seen = Art.Opacity > 0.01;
            model.View.Visibility = seen ? Visibility.Visible : Visibility.Hidden;
            if (!seen) return;
            model.Density = Zoom * At.Scale * VisualTreeHelper.GetDpi(Art).DpiScaleX;
            model.Paint();
            return;
        }
        double step = Math.Sin(clock * 16), swing = InAir ? 38 : Moving ? step * 30 : 0;
        for (int i = 0; i < 4; i++) legs[i].Angle = i is 0 or 3 ? swing : -swing;
        crouch.Y = Sleeping ? 4.5 : Moving && !InAir ? -Math.Abs(step) : 0;
        breath.ScaleY = 1 + Math.Sin(clock * (Sleeping ? 2 : 3.2)) * 0.025;
        bob.Y = Sleeping ? 2.5 + Math.Sin(clock * 2) * 0.5 : Math.Sin(clock * 3.2 - 0.6) * 0.5;
        nod.Angle = Sleeping ? 7 : InAir ? -5 : Moving ? step * 2 : Math.Sin(clock * 0.9) * 3;
        tail.Angle = Species == Species.Squirrel ? Math.Sin(clock * 4) * 4
            : Sleeping ? 18 : Math.Sin(clock * (Species == Species.Dog ? 14 : Moving ? 10 : 4)) * 14;

        if (clock > blinkAt + 0.16) blinkAt = clock + 1.5 + Random.Shared.NextDouble() * 3;
        if (clock > twitchAt + 0.3) twitchAt = clock + 2 + Random.Shared.NextDouble() * 5;
        double flick = clock > twitchAt ? Math.Sin((clock - twitchAt) * 42) * 7 : 0;
        leftEar.Angle = flick + (InAir ? -8 : 0);
        rightEar.Angle = InAir ? -8 : Species == Species.Rabbit ? -14 : 0; // one lazy ear
        bool shut = Sleeping || clock > blinkAt;
        Show(happy, InAir && !Sleeping);
        Show(closed, shut && !(InAir && !Sleeping));
        Show(open, !shut && !InAir);

        static void Show(Canvas eyes, bool on) => eyes.Visibility = on ? Visibility.Visible : Visibility.Hidden;
    }
}

/// <summary>A name or a score floating over a cat.</summary>
public class Sign : Actor
{
    readonly TextBlock text = new() { Foreground = Brushes.White, FontSize = 11, FlowDirection = FlowDirection.RightToLeft, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center };

    readonly Border pill;

    public Sign(string words, double width = 170) : base(width, 17, 40)
    {
        Floating = Free = true;
        Art.IsHitTestVisible = false;
        pill = new Border { Background = Draw.Paint("#CC000000"), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 0, 8, 1), HorizontalAlignment = HorizontalAlignment.Center, Child = text };
        Art.Children.Add(new Grid { Width = width, Height = 17, Children = { pill } });
        Text = words;
    }

    public string Text { set { text.Text = value; text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); } }

    /// <summary>It keeps its place, and what is said gives way to it.</summary>
    public bool Fixed;
    /// <summary>A thin line around it in the colour of its army.</summary>
    public Brush Edge { set => (pill.BorderBrush, pill.BorderThickness) = (value, new Thickness(1.3)); }
    /// <summary>Hidden for a while by its own scene.</summary>
    public bool Veiled;
    /// <summary>How wide the dark part is that can be seen.</summary>
    double Seen => Math.Min(W, text.DesiredSize.Width + 16) * Size;
    /// <summary>Where it is on its platform: from the middle, and up from the ground.</summary>
    public Rect Place => new(X - Seen / 2, Y, Seen, H * Size);
}

public static partial class Draw
{
    public static Color Rgb(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>Soft light from above, so props match the animals.</summary>
    static Brush Lit(string hex)
    {
        var c = Rgb(hex);
        Color Mix(byte to, double part) => Color.FromArgb(c.A, (byte)(c.R + (to - c.R) * part), (byte)(c.G + (to - c.G) * part), (byte)(c.B + (to - c.B) * part));
        var brush = new LinearGradientBrush(new GradientStopCollection { new(Mix(255, 0.3), 0), new(c, 0.45), new(Mix(0, 0.14), 1) }, 90);
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush Paint(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public static T Put<T>(this Canvas c, T child, double left, double top) where T : UIElement
    {
        Canvas.SetLeft(child, left);
        Canvas.SetTop(child, top);
        c.Children.Add(child);
        return child;
    }

    public static Ellipse Oval(this Canvas c, double x, double y, double w, double h, string fill, bool flat = false) =>
        c.Put(new Ellipse { Width = w, Height = h, Fill = flat || w < 4 ? Paint(fill) : Lit(fill), StrokeThickness = 0.8 }, x, y);

    public static Rectangle Box(this Canvas c, double x, double y, double w, double h, string fill, double round = 0) =>
        c.Put(new Rectangle { Width = w, Height = h, Fill = Lit(fill), StrokeThickness = 0.8, RadiusX = round, RadiusY = round }, x, y);

    public static Path Shape(this Canvas c, string data, string fill, string? stroke = null) =>
        c.Put(new Path { Data = Geometry.Parse(data), Fill = Lit(fill), Stroke = stroke is null ? null : Paint(stroke), StrokeThickness = 0.8, StrokeLineJoin = PenLineJoin.Round }, 0, 0);

    public static Path Line(this Canvas c, string data, string color, double width) =>
        c.Put(new Path { Data = Geometry.Parse(data), Stroke = Paint(color), StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, 0, 0);

    // ---- Props. Those drawn on a cat use the cat's 40x28 space, facing right. ----

    public static void Tub(Canvas c)
    {
        foreach (var (x, y, d) in new[] { (4, -3, 9), (11, -5, 9), (31, -5, 10), (38, -3, 9) }) c.Oval(x, y, d, d, "#FFFFFF").Stroke = Paint("#B5D4F4");
        c.Shape("M 2,3 L 50,3 C 50,12 46,15 40,15 L 12,15 C 6,15 2,12 2,3 Z", "#E6F1FB", "#378ADD");
        c.Box(0, 2, 52, 3, "#85B7EB", 1.5);
    }

    public static void Duck(Canvas c)
    {
        c.Oval(0, 4, 10, 6, "#FAC775");
        c.Oval(5, 0, 6, 6, "#FAC775");
        c.Shape("M 10,2 L 13,3.5 L 10,5 Z", "#D85A30");
        c.Oval(7.5, 1.5, 1.4, 1.4, "#2C1A02");
    }

    public static void ShowerCap(Canvas c)
    {
        c.Shape("M 20,6 C 19,-5 40,-5 39,6 Z", "#ED93B1", "#993556");
        c.Oval(24, 0, 2.5, 2.5, "#FFFFFF");
        c.Oval(29, -1, 2.5, 2.5, "#FFFFFF");
        c.Oval(34, 1, 2.5, 2.5, "#FFFFFF");
    }

    public static void Shop(Canvas c)
    {
        c.Box(3, 12, 46, 32, "#F5C4B3");
        c.Box(29, 23, 13, 21, "#712B13", 1);
        c.Oval(38, 33, 2, 2, "#FAC775");
        c.Box(8, 23, 16, 11, "#E6F1FB", 1);
        c.Shape("M 11,28.5 C 13,25 17,25 19,28.5 L 21.5,26 L 21.5,31 L 19,28.5 C 17,32 13,32 11,28.5 Z", "#378ADD");
        for (int i = 0; i < 5; i++) c.Shape($"M {1 + i * 10},9 L {11 + i * 10},9 L {11 + i * 10},16 A 5,4 0 0 1 {1 + i * 10},16 Z", i % 2 == 0 ? "#E24B4A" : "#FFFFFF", "#A32D2D");
        c.Box(14, 1, 24, 8, "#A32D2D", 2);
        c.Put(new TextBlock { Text = "SHOP", FontSize = 7, FontWeight = FontWeights.Bold, Foreground = Brushes.White }, 16, -0.5);
    }

    /// <summary>Everything it owns, on a stick over the shoulder.</summary>
    public static void Bundle(Canvas c)
    {
        c.Line("M 27,22 L 6,5", "#7A4A18", 1.8);
        c.Oval(-3, 3, 14, 13, "#E2554A").Stroke = Paint("#7C1F1A");
        c.Shape("M 4,5 L 1,-1 L 6,2 L 10,-1 L 8,5 Z", "#E2554A", "#7C1F1A");
        foreach (var (x, y) in new[] { (0, 8), (5, 6), (4, 11), (8, 10) }) c.Oval(x, y, 1.8, 1.8, "#FFFFFF", true);
    }

    public static void Bag(Canvas c)
    {
        c.Line("M 32,17 C 32,12 38,12 38,17", "#854F0B", 1.2);
        c.Box(30, 16, 10, 10, "#9FE1CB", 1);
        c.Line("M 33,21 L 37,21", "#0F6E56", 1.4);
    }

    public static void Fish(Canvas c)
    {
        c.Shape("M 11,4.5 L 16,0.5 L 16,8.5 Z", "#378ADD");
        c.Oval(0, 1, 13, 7, "#85B7EB");
        c.Oval(2.5, 3, 1.6, 1.6, "#042C53");
    }

    public static void Shades(Canvas c)
    {
        c.Line("M 20,8 L 39,8", "#111111", 1.2);
        c.Box(23.2, 7, 7, 5.4, "#111111", 2);
        c.Box(31.5, 7, 7, 5.4, "#111111", 2);
        c.Line("M 24.8,9 L 26,8.5 M 33.1,9 L 34.3,8.5", "#FFFFFF", 0.8);
    }

    public static void TopHat(Canvas c)
    {
        c.Box(20, 2, 19, 2.6, "#3C3489", 1.3);
        c.Box(24, -8, 11, 11, "#534AB7", 1);
        c.Box(24, -1, 11, 2.2, "#FAC775");
    }

    public static void Glasses(Canvas c)
    {
        foreach (var x in new[] { 22.9, 31.2 }) c.Put(new Ellipse { Width = 7.5, Height = 7.5, Fill = Paint("#33FFFFFF"), Stroke = Paint("#26215C"), StrokeThickness = 0.8 }, x, 5.9);
    }

    public static void Rod(Canvas c)
    {
        c.Line("M 27,20 L 46,0", "#854F0B", 1.8);
        c.Line("M 46,0 L 46,40", "#878787", 0.8);
        c.Oval(44, 22, 4, 4, "#E24B4A");
    }

    public static void Laptop(Canvas c)
    {
        c.Line("M 1,12 L 14,12 L 19,1", "#878787", 2.4);
        c.Line("M 13,10 L 17,2", "#85B7EB", 1.4);
    }

    public static void Mug(Canvas c)
    {
        c.Put(new Ellipse { Width = 5, Height = 5, Stroke = Paint("#D85A30"), StrokeThickness = 1.2 }, 5, 1.5);
        c.Box(0, 0, 7, 8, "#D85A30", 1.5);
    }

    public static void Board(Canvas c)
    {
        c.Line("M 4,27.5 L 7,29 L 32,29 L 35,27.5", "#7F77DD", 2.2);
        c.Oval(8, 30, 4, 4, "#444444");
        c.Oval(27, 30, 4, 4, "#444444");
    }

    public static void Mouse(Canvas c)
    {
        c.Line("M 4,9 C -3,9 0,3 -4,3", "#D4537E", 1.3);
        c.Oval(2, 3, 16, 9, "#B3B3B3");
        c.Oval(9, -1, 7, 7, "#878787");
        c.Oval(10.5, 0.5, 4, 4, "#F4C0D1");
        c.Oval(15, 5, 1.8, 2, "#111111");
        c.Oval(17.5, 7, 2, 2, "#D4537E");
    }

    public static void Cheese(Canvas c)
    {
        c.Shape("M 0,8 L 11,8 L 11,3 L 3,0 Z", "#FAC775", "#BA7517");
        c.Oval(4, 4, 2, 2, "#BA7517");
        c.Oval(7.5, 5, 1.6, 1.6, "#BA7517");
    }

    public static void Ball(Canvas c)
    {
        c.Oval(0, 0, 10, 10, "#D4537E");
        c.Line("M 1.5,4 C 4,2 6,8 8.5,6 M 4,1.5 C 3,4 7,6 6,8.5", "#F4C0D1", 1);
    }

    public static void Step(Canvas c)
    {
        double w = c.Width;
        // A small clod of grass.
        c.Shape(FormattableString.Invariant($"M 1,4 L {w - 1},4 C {w - 3},9 {w * 0.7},10 {w * 0.62},15 L {w * 0.5},12 L {w * 0.36},16 C {w * 0.3},10 4,9 1,4 Z"), "#A0703F", "#3E2614");
        c.Box(0, 0, w, 6, "#8CCB5E", 3).Stroke = Paint("#4C7A2C");
    }

    public static void SpiderSuit(Canvas c)
    {
        c.Shape("M 7,19 C 6,12 13,10 20,11 C 28,11 32,14 32,19 C 32,24 27,26 19,26 C 11,26 7.5,24 7,19 Z", "#1F6FC0", "#123F70");
        c.Shape("M 7.4,17 C 8,11.6 14,10.4 20,11 C 28,11 32,14 32,18.4 C 24,20.6 14,20.6 7.4,17 Z", "#E5383B", "#7D1518");
        c.Line("M 12,11.4 C 11,14 11,17 12,19 M 16.5,10.8 C 15.8,14 15.8,17 16.4,19.8", "#7D1518", 0.5);
    }

    /// <summary>In the enlarged space of the head.</summary>
    public static void SpiderMask(Canvas c)
    {
        c.Shape("M 19.6,11 C 19.4,5.5 23.5,2.6 29.5,2.6 C 35.5,2.6 39.6,5.5 39.4,11 C 39.2,15.8 35,18.4 29.5,18.4 C 24,18.4 19.8,15.8 19.6,11 Z", "#E5383B", "#7D1518");
        c.Line("M 30.5,11.5 L 30.5,2.8 M 30.5,11.5 L 30.5,18.2 M 30.5,11.5 L 20,8 M 30.5,11.5 L 39.2,8 M 30.5,11.5 L 21.5,15.6 M 30.5,11.5 L 38,15.4 M 30.5,11.5 L 24.4,3.8 M 30.5,11.5 L 36,4 M 26.6,10.2 C 27.4,8.6 28.8,7.8 30.5,7.6 C 32.2,7.8 33.6,8.6 34.4,10.2 M 26.8,13.2 C 27.8,14.6 29,15.4 30.5,15.5 C 32,15.4 33.2,14.6 34.2,13.2", "#7D1518", 0.45);
        c.Shape("M 23,7.4 C 26,7.6 28.8,9.4 29.2,11.6 C 27.4,13.6 23.6,12.8 23,7.4 Z M 38,7.4 C 35,7.6 32.2,9.4 31.8,11.6 C 33.6,13.6 37.4,12.8 38,7.4 Z", "#FFFFFF", "#1A1A1A");
    }

    public static void Gift(Canvas c)
    {
        c.Box(1, 5, 18, 12, "#7F77DD", 1);
        c.Box(0, 3, 20, 4, "#534AB7", 1);
        c.Box(8.5, 3, 3, 14, "#FAC775");
        c.Line("M 10,3 C 5,-3 3,2 10,3 C 17,2 15,-3 10,3", "#FAC775", 1.4);
    }

    public static void Parcel(Canvas c)
    {
        c.Line("M 10,33 L 4,14 M 10,33 L 10,12 M 10,33 L 17,14", "#878787", 0.8);
        c.Oval(-2, 2, 11, 13, "#85B7EB");
        c.Oval(12, 2, 11, 13, "#5DCAA5");
        c.Oval(5, 0, 11, 13, "#E24B4A");
        c.Oval(7, 2, 3, 4, "#F09595");
        var box = new Canvas();
        Gift(box);
        c.Put(box, 0, 31);
    }

    public static void PaperPlane(Canvas c)
    {
        c.Shape("M 0,2 L 20,6 L 0,11 L 4,6.5 Z", "#FFFFFF", "#B5D4F4");
        c.Line("M 4,6.5 L 19,6", "#B5D4F4", 0.8);
        c.Shape("M 6,5 C 6,3.5 8,3.5 8,5 C 8,3.5 10,3.5 10,5 C 10,6.5 8,7 8,8 C 8,7 6,6.5 6,5 Z", "#ED93B1");
    }

    public static void Glove(Canvas c)
    {
        c.Line("M 0,20 L 4,14 L 7,19 L 11,13", "#878787", 1.6);
        c.Oval(9, 2, 16, 14, "#E24B4A");
        c.Oval(8, 8, 8, 7, "#A32D2D");
    }

    public static void Fort(Canvas c)
    {
        foreach (var (x, y) in new[] { (0, 9), (9, 9), (18, 9), (4, 1), (13, 1) }) c.Box(x, y, 8.5, 7.5, "#E6F1FB", 2).Stroke = Paint("#85B7EB");
    }

    public static void Snowball(Canvas c)
    {
        c.Oval(0, 0, 11, 11, "#FFFFFF").Stroke = Paint("#85B7EB");
        c.Oval(6, 5, 3, 3, "#B5D4F4");
    }

    public static void Tomato(Canvas c)
    {
        c.Oval(0, 1, 12, 11, "#E24B4A");
        c.Shape("M 6,3 L 2,1 L 5,1 L 6,-1 L 7,1 L 10,1 Z", "#639922");
    }

    public static void WhiteFlag(Canvas c)
    {
        c.Line("M 36,24 L 36,-4", "#854F0B", 1.6);
        c.Shape("M 36,-4 C 41,-7 45,-1 51,-4 L 51,6 C 45,9 41,3 36,6 Z", "#FFFFFF", "#878787");
    }

    public static void Crown(Canvas c)
    {
        c.Shape("M 23,4 L 22,-5 L 26,-1 L 29.5,-7 L 33,-1 L 37,-5 L 36,4 Z", "#FAC775", "#BA7517");
        c.Oval(28.3, -1, 2.6, 2.6, "#E24B4A");
    }

    public static void Racket(Canvas c)
    {
        c.Line("M 32,22 L 38,14", "#854F0B", 2);
        c.Put(new Ellipse { Width = 11, Height = 14, Stroke = Paint("#D85A30"), StrokeThickness = 1.6, Fill = Paint("#66FFFFFF"), RenderTransform = new RotateTransform(30, 5.5, 7) }, 36, 2);
    }

    public static void TennisBall(Canvas c)
    {
        c.Oval(0, 0, 8, 8, "#C0DD97").Stroke = Paint("#639922");
        c.Line("M 1.5,1.5 C 4,3 4,5 1.5,6.5", "#FFFFFF", 0.8);
    }

    public static void Cup(Canvas c)
    {
        c.Line("M 33,4 C 28,3 29,10 35,10 M 43,4 C 48,3 47,10 41,10", "#BA7517", 1.3);
        c.Shape("M 33,1 L 43,1 C 43,9 41,12 39.5,12 L 39.5,16 L 42,18 L 34,18 L 36.5,16 L 36.5,12 C 35,12 33,9 33,1 Z", "#FAC775", "#BA7517");
    }

    public static void Wand(Canvas c)
    {
        c.Line("M 33,20 L 44,10", "#111111", 2);
        c.Line("M 43,11 L 45,9", "#FFFFFF", 2.2);
    }

    public static void MagicHat(Canvas c)
    {
        c.Shape("M 4,3 L 22,3 L 20,18 L 6,18 Z", "#534AB7", "#26215C");
        c.Box(5, 13, 16, 3, "#FAC775");
        c.Box(0, 0, 26, 4, "#3C3489", 2);
    }

    public static void Rabbit(Canvas c)
    {
        foreach (var x in new[] { 4.5, 10.5 }) { c.Oval(x, 0, 5, 13, "#F1EFE8"); c.Oval(x + 1.3, 2, 2.4, 9, "#F4C0D1"); }
        c.Oval(3, 9, 14, 12, "#F1EFE8");
        c.Oval(4, 18, 12, 10, "#F1EFE8");
        c.Oval(6.5, 13, 2, 2.6, "#2C1A02");
        c.Oval(11.5, 13, 2, 2.6, "#2C1A02");
        c.Oval(9, 16, 2.4, 1.8, "#D4537E");
    }

    public static void Speaker(Canvas c)
    {
        c.Box(0, 0, 18, 26, "#2C2C2A", 2).Stroke = Paint("#5F5E5A");
        c.Oval(5.5, 2.5, 7, 7, "#888780");
        c.Oval(3, 11, 12, 12, "#888780");
        c.Oval(6.5, 14.5, 5, 5, "#2C2C2A");
    }

    public static void Guitar(Canvas c)
    {
        c.Line("M 25,20 L 43,9", "#633806", 2.4);
        c.Line("M 42,9.6 L 46,7", "#111111", 3.4);
        c.Oval(12, 16, 11, 11, "#D85A30");
        c.Oval(19, 14.5, 9, 9, "#D85A30");
        c.Oval(18, 17.5, 4.5, 4.5, "#4A1B0C");
        c.Line("M 18,21 L 43,9", "#F1EFE8", 0.6);
    }

    public static void Goal(Canvas c)
    {
        c.Line("M 5,8 L 25,30 M 5,16 L 20,33 M 5,24 L 13,33 M 12,3 L 25,18 M 12,33 L 25,20 M 5,20 L 20,4 M 5,31 L 25,9", "#B4B2A9", 0.6);
        c.Line("M 4,33 L 4,2 L 17,2 L 25,33", "#A32D2D", 3.2);
        c.Line("M 4,33 L 4,2 L 17,2 L 25,33", "#FFFFFF", 1.4);
    }

    public static void Football(Canvas c)
    {
        c.Oval(0, 0, 10, 10, "#FFFFFF").Stroke = Paint("#444441");
        c.Shape("M 5,3 L 7.2,4.6 L 6.4,7 L 3.6,7 L 2.8,4.6 Z", "#2C2C2A");
    }

    public static void Balloons(Canvas c)
    {
        c.Line("M 30,16 L 20,-14 M 30,16 L 30,-18 M 30,16 L 41,-14", "#878787", 0.8);
        c.Oval(12, -30, 14, 17, "#85B7EB");
        c.Oval(35, -30, 14, 17, "#FAC775");
        c.Oval(23, -36, 15, 19, "#E24B4A");
        c.Oval(26, -33, 4, 5, "#F09595");
    }

    public static void Pot(Canvas c)
    {
        c.Shape("M 2,3 L 16,3 L 14,13 L 4,13 Z", "#D85A30");
        c.Box(0, 0, 18, 4, "#993C1D", 1);
    }

    public static void WateringCan(Canvas c)
    {
        c.Line("M 38,19 L 45,14", "#0F6E56", 2);
        c.Box(30, 15, 9, 9, "#1D9E75", 1.5);
        c.Line("M 32,15 C 32,10 38,10 38,15", "#0F6E56", 1.4);
    }

    public static void Flower(Canvas c)
    {
        c.Line("M 10,34 C 8,26 12,20 10,12", "#639922", 2);
        c.Shape("M 10,26 C 4,26 2,21 2,20 C 7,19 10,22 10,26 Z M 10,23 C 15,23 18,18 18,17 C 13,16 10,19 10,23 Z", "#97C459");
        foreach (var (x, y) in new[] { (6.5, 0), (12, 4), (10, 10), (3, 10), (1, 4) }) c.Oval(x, y, 7.5, 7.5, "#ED93B1");
        c.Oval(6.8, 5.5, 6.5, 6.5, "#FAC775");
    }

    public static void Butterfly(Canvas c)
    {
        var wings = new Canvas { RenderTransform = new ScaleTransform(1, 1, 7, 5) };
        foreach (var x in new[] { 0.0, 7.5 }) { wings.Oval(x, 0, 6.5, 6.5, "#AFA9EC"); wings.Oval(x + 0.8, 5.5, 5, 5, "#D4537E"); }
        c.Children.Add(wings);
        c.Line("M 7,2 L 7,10 M 7,2 L 5,-1 M 7,2 L 9,-1", "#26215C", 1.2);
    }

    public static void Bone(Canvas c)
    {
        foreach (var (x, y) in new[] { (0.0, 0.0), (0.0, 4.0), (13.0, 0.0), (13.0, 4.0) }) c.Oval(x, y, 5, 5, "#F1EFE8").Stroke = Paint("#B4B2A9");
        c.Box(3, 2.5, 12, 4, "#F1EFE8");
    }

    public static void Acorn(Canvas c)
    {
        c.Shape("M 1,4 L 9,4 C 9,9 6,11 5,12 C 4,11 1,9 1,4 Z", "#BA7517");
        c.Shape("M 0,5 C 0,0 10,0 10,5 Z", "#633806");
        c.Line("M 5,1 L 5.5,-1", "#633806", 1.4);
    }

    public static void Carrot(Canvas c)
    {
        c.Line("M 13,4 L 18,0 M 13,4 L 18,4 M 13,4 L 17,8", "#639922", 1.6);
        c.Shape("M 0,5 L 12,1 C 15,2 15,7 12,8 Z", "#EF7F27", "#993C1D");
    }

    public static void Bamboo(Canvas c)
    {
        c.Line("M 1,7 L 17,3", "#639922", 3.4);
        c.Line("M 6,3.8 L 7,7.4 M 11.5,2.6 L 12.5,6", "#27500A", 0.9);
        c.Shape("M 12,3 C 12,-1 16,-2 18,-1 C 17,2 15,3 12,3 Z", "#97C459");
    }

    public static void Leaves(Canvas c)
    {
        c.Line("M 1,10 C 6,9 11,7 16,3", "#854F0B", 1.4);
        foreach (var (x, y) in new[] { (1.0, 3.0), (6.0, 0.0), (11.0, -1.0), (7.0, 7.0), (12.0, 4.0) }) c.Oval(x, y, 6.5, 5, "#7DB83C").Stroke = Paint("#3B6D11");
    }

    public static void Meat(Canvas c)
    {
        c.Line("M 1,10 L 6,6", "#F1EFE8", 3.4);
        c.Shape("M 4,6 C 4,0 12,-2 16,2 C 19,6 15,11 10,10.6 C 6.6,10.4 4,9 4,6 Z", "#C8643C", "#7A2E12");
        c.Line("M 9,3 C 11,2 13,2.4 14,4", "#F0A07A", 1.2);
    }

    public static void Banana(Canvas c)
    {
        c.Shape("M 1,1 C 2,9 9,12.6 17,9.6 L 17.6,7.6 C 12,8.4 6.6,6 4,0.4 Z", "#FFD84A", "#A87A08");
        c.Line("M 2.2,0.8 L 1.6,-1 M 17.4,8.6 L 18.4,8.4", "#6B4A08", 1.5);
    }

    public static void Peel(Canvas c)
    {
        c.Shape("M 8,0 C 6.4,3 2,4 0,8.6 C 3,9 6,7 7.4,5 C 7.4,7 8,8 9,9 C 10,8 10,6.6 9.6,5 C 11,7 13.6,8.6 16,8 C 14,4 10,3.4 8,0 Z", "#FFD84A", "#A87A08");
    }

    /// <summary>A peel worn as a hat.</summary>
    public static void PeelHat(Canvas c) => c.Shape("M 29.5,-6 C 27,-1 21,0 18.6,7 C 23,7 26,5 28,3 L 29.5,7 L 31.4,3 C 33,5 37,7 40.6,6.6 C 38,0 32,-1 29.5,-6 Z", "#FFD84A", "#A87A08");

    public static void Melon(Canvas c)
    {
        c.Shape("M 0,3 L 16,3 C 15.4,9.6 12,13 8,13 C 4,13 0.6,9.6 0,3 Z", "#3E9A3A", "#1F5A1E");
        c.Shape("M 1.8,3 L 14.2,3 C 13.6,8 11,11 8,11 C 5,11 2.4,8 1.8,3 Z", "#F2526A");
        foreach (var (x, y) in new[] { (5.0, 5.0), (8.0, 7.0), (10.6, 5.0) }) c.Oval(x, y, 1.1, 1.7, "#2C1A02");
    }

    public static void Yarn(Canvas c)
    {
        c.Oval(0, 0, 15, 15, "#E8578A").Stroke = Paint("#98264E");
        c.Line("M 2,5 C 6,3 10,5 13,10 M 1.4,8.6 C 5,7 9,9 11,13 M 5,1.4 C 9,2 12,5 14,8 M 3,12 C 5,10 7,11 8,14", "#FBC3D6", 1);
    }

    /// <summary>Wrapped in its own yarn.</summary>
    public static void Tangle(Canvas c) =>
        c.Line("M 6,20 C 12,8 20,28 26,12 C 30,4 36,20 38,10 M 8,14 C 14,28 22,8 30,24 M 16,8 C 14,18 20,26 24,27 M 28,8 C 24,16 34,20 40,16 M 6,22 C 0,26 -4,20 -8,27", "#E8578A", 1.3);

    public static void Sapling(Canvas c)
    {
        c.Line("M 13,34 C 12.4,26 13.4,20 13,12", "#7A4A18", 3);
        foreach (var (x, y, d) in new[] { (0.0, 8.0, 14.0), (12.0, 8.0, 14.0), (5.0, 0.0, 16.0) }) c.Oval(x, y, d, d, "#6FB03A").Stroke = Paint("#3B6D11");
        c.Oval(8, 6, 3, 3.4, "#BA7517");
        c.Oval(17, 12, 3, 3.4, "#BA7517");
    }

    public static void CheeseWheel(Canvas c)
    {
        c.Oval(0, 0, 22, 22, "#FFCB4A").Stroke = Paint("#B27A10");
        foreach (var (x, y, d) in new[] { (4.0, 5.0, 4.0), (12.0, 3.6, 3.0), (13.0, 11.0, 5.0), (6.0, 13.0, 4.0) }) c.Oval(x, y, d, d, "#D9981E");
    }

    public static void Sprout(Canvas c)
    {
        c.Line("M 8,12 C 8,7 4,5 1,3 M 8,12 C 8,6 8,3 8,0 M 8,12 C 8,7 12,5 15,3", "#639922", 2.4);
    }

    /// <summary>Upright, leaves on top.</summary>
    public static void BigCarrot(Canvas c)
    {
        c.Line("M 9,10 C 9,5 5,3 2,1 M 9,10 L 9,-2 M 9,10 C 9,5 13,3 16,1", "#639922", 2.4);
        c.Shape("M 2,11 C 4,7.6 14,7.6 16,11 C 15.6,20 11,31 9,34 C 7,31 2.4,20 2,11 Z", "#EF7F27", "#993C1D");
        c.Line("M 4,15 L 8,16 M 13.4,18 L 10,19 M 6,23 L 9,23.6", "#B8521A", 0.9);
    }

    public static void Stalk(Canvas c)
    {
        double h = c.Height;
        c.Box(3, 0, 6, h, "#7DB83C", 2).Stroke = Paint("#3B6D11");
        for (double y = 12; y < h; y += 14) c.Line(FormattableString.Invariant($"M 2.6,{y} L 9.4,{y}"), "#27500A", 1.3);
        c.Shape("M 9,8 C 13,1 19,1 22,3 C 19,8 14,10 9,8 Z M 3,20 C -2,13 -8,13 -11,15 C -8,20 -2,22 3,20 Z", "#97C459", "#3B6D11");
    }

    public static void Tree(Canvas c)
    {
        double h = c.Height;
        c.Shape(FormattableString.Invariant($"M 15,{h} C 17,{h - 18} 16,30 17,18 L 23,18 C 23,32 23,{h - 18} 26,{h} Z"), "#8A5A2C", "#4A2A0C");
        foreach (var (x, y, w) in new[] { (-4.0, 8.0, 24.0), (18.0, 8.0, 24.0), (4.0, -2.0, 30.0), (8.0, 12.0, 22.0) }) c.Oval(x, y, w, 17, "#6FB03A").Stroke = Paint("#3B6D11");
        c.Line("M 6,9 C 9,5 13,5 15,8 M 24,16 C 27,13 31,13 33,16", "#A9D86A", 1.4);
    }

    public static void Drum(Canvas c)
    {
        c.Shape("M 0,4 L 24,4 L 22,20 L 2,20 Z", "#D8433B", "#7D1518");
        c.Line("M 1,5 L 6,19 L 11,5 L 16,19 L 21,5 L 23,14", "#FFE08A", 1);
        c.Oval(0, 0, 24, 8, "#FFF4DC").Stroke = Paint("#A8690E");
    }

    public static void Bucket(Canvas c)
    {
        c.Line("M 2,4 C 4,-6 16,-6 18,4", "#5F6E7E", 1);
        c.Shape("M 0,3 L 20,3 L 17,17 L 3,17 Z", "#8FA3B8", "#46566F");
        c.Oval(0.6, 0.6, 18.8, 5, "#4FA3E0").Stroke = Paint("#46566F");
    }

    public static void DiscoBall(Canvas c)
    {
        c.Line("M 9,0 L 9,-60", "#878787", 0.8);
        c.Oval(0, 0, 18, 18, "#C9D6EA").Stroke = Paint("#46566F");
        foreach (var (x, y, color) in new[] { (4, 3, "#ED93B1"), (9, 3, "#FFFFFF"), (3, 8, "#85B7EB"), (8, 8, "#FAC775"), (13, 8, "#5DCAA5"), (5, 13, "#FFFFFF"), (10, 13, "#AFA9EC") }) c.Box(x, y, 3.4, 3.4, color);
    }

    // ---- For the weather ----

    public static void Umbrella(Canvas c)
    {
        c.Line("M 36,24 L 30,-19", "#5F4A2A", 1.6);
        c.Shape("M 3,-9 C 6,-29 48,-34 55,-13 C 51,-16 46,-16 42,-11.4 C 37,-15.4 32,-15 28,-10.4 C 23,-14.4 17,-14 14,-9 C 10,-12 6,-12 3,-9 Z", "#4E8FE0", "#1F4E8A");
        c.Line("M 30,-26 C 26,-22 27,-15 28,-10.4 M 30,-26 C 38,-23 41,-16 42,-11.4 M 30,-26 C 20,-24 15,-16 14,-9 M 29.6,-27 L 29.2,-29.6", "#1F4E8A", 0.8);
    }

    public static void Parasol(Canvas c)
    {
        double h = c.Height;
        c.Line(FormattableString.Invariant($"M 33,8 L 33,{h}"), "#8A5A2C", 2);
        for (int i = 0; i < 6; i++) c.Shape(FormattableString.Invariant($"M 33,0 Q {i * 11 + 2},4 {i * 11},19 L {i * 11 + 11},19 Q {i * 11 + 10},4 33,0 Z"), i % 2 == 0 ? "#F2706A" : "#FFF4DC", "#A83A36");
        c.Oval(31, -3, 4, 4, "#FFCF4A");
    }

    public static void Fan(Canvas c)
    {
        c.Line("M 36,24 L 40,14", "#8A5A2C", 2);
        c.Shape("M 40,15 L 32,4 C 36,-1 48,-1 52,6 Z", "#8FD0E8", "#2C7A98");
        c.Line("M 40,15 L 36,2 M 40,15 L 42,0.6 M 40,15 L 47,2.4", "#2C7A98", 0.7);
    }

    public static void Scarf(Canvas c)
    {
        c.Line("M 21,16.6 C 24,21 32,21 36.4,17", "#D8433B", 4.4);
        c.Line("M 24,19.6 C 21,22 21,25 19.4,28", "#D8433B", 4);
        c.Line("M 24.4,17.6 L 23.6,20.6 M 29,18.6 L 29,21.6 M 33.4,17.6 L 34.2,20.4 M 19,25 L 22.4,25.8", "#FFF4DC", 1.1);
    }

    /// <summary>For a neck that needs one.</summary>
    public static void LongScarf(Canvas c)
    {
        foreach (var y in new[] { 3, 7.4, 11.8, 16.2 }) { c.Line(FormattableString.Invariant($"M 24.4,{y} C 27,{y + 2.4} 31,{y + 2.4} 34,{y}"), "#D8433B", 4); c.Line(FormattableString.Invariant($"M 27,{y} L 26.6,{y + 2.6} M 31.4,{y} L 31.8,{y + 2.6}"), "#FFF4DC", 1.1); }
        c.Line("M 25,17 C 20,20 20,25 17,29", "#D8433B", 4.2);
    }

    public static void WoolHat(Canvas c)
    {
        c.Shape("M 20.6,5 C 21,-6 38,-6 38.6,5 Z", "#3E9AD0", "#1F4E8A");
        c.Box(19.4, 3, 20.4, 4, "#FFFFFF", 2).Stroke = Paint("#A8C8E8");
        c.Oval(26.8, -7.6, 5.4, 5.4, "#FFFFFF").Stroke = Paint("#A8C8E8");
    }

    public static void NightCap(Canvas c)
    {
        c.Shape("M 20.6,5 C 20,-5 32,-9 40,-3 C 45,0 46,5 45,9 C 41,5 38,3.4 38.4,5 Z", "#7F77DD", "#3C3489");
        c.Box(19.4, 3, 20.4, 3.6, "#CECBF6", 1.8);
        c.Oval(43, 8, 4.6, 4.6, "#FFE08A");
        c.Oval(26, -2, 1.8, 1.8, "#FFE08A");
        c.Oval(33, -3.4, 1.8, 1.8, "#FFE08A");
    }

    public static void Snowman(Canvas c)
    {
        c.Line("M 6,20 L -2,13 M 22,20 L 30,13", "#6B4320", 1.6);
        c.Oval(2, 20, 24, 22, "#FFFFFF").Stroke = Paint("#A8C8E8");
        c.Oval(5.5, 6, 17, 17, "#FFFFFF").Stroke = Paint("#A8C8E8");
        c.Box(6, 5, 16, 2.4, "#3C3489", 1);
        c.Box(9, -3, 10, 9, "#534AB7", 1);
        c.Oval(10, 11, 2, 2.4, "#2C2C2A");
        c.Oval(16, 11, 2, 2.4, "#2C2C2A");
        c.Shape("M 14,14 L 23,16 L 14,17 Z", "#EF7F27");
        foreach (var y in new[] { 26, 31, 36 }) c.Oval(13, y, 2, 2, "#2C2C2A");
    }

    public static void Kite(Canvas c)
    {
        c.Line("M 36,18 C 42,10 44,-6 52,-20", "#878787", 0.8);
        c.Shape("M 52,-34 L 61,-26 L 52,-12 L 43,-24 Z", "#F2706A", "#A83A36");
        c.Shape("M 52,-34 L 61,-26 L 52,-24 Z M 52,-12 L 43,-24 L 52,-24 Z", "#FFCF4A");
        c.Line("M 52,-12 C 48,-8 54,-4 49,0 C 46,3 50,6 47,9", "#5DCAA5", 1.4);
    }

    public static void Lantern(Canvas c)
    {
        c.Put(new Ellipse { Width = 26, Height = 26, Fill = Paint("#44FFE08A") }, 27, 8);
        c.Line("M 36,17 C 38,12 42,12 43,16", "#5F4A2A", 1);
        c.Box(36, 16, 8, 10, "#FFE08A", 2).Stroke = Paint("#7A4A08");
        c.Box(35, 15, 10, 2.4, "#7A4A08", 1);
        c.Box(35, 25, 10, 2.4, "#7A4A08", 1);
    }

    /// <summary>One life leaving.</summary>
    public static void Ghost(Canvas c)
    {
        c.Put(new Ellipse { Width = 10, Height = 3.5, Stroke = Paint("#EF9F27"), StrokeThickness = 1.2 }, 2, -5);
        c.Shape("M 0,16 L 0,6 C 0,-1.5 14,-1.5 14,6 L 14,16 L 11.5,13.5 L 9.3,16 L 7,13.5 L 4.7,16 L 2.5,13.5 Z", "#E6FFFFFF", "#85B7EB");
        c.Oval(3.5, 5, 2, 3, "#26215C");
        c.Oval(8.5, 5, 2, 3, "#26215C");
    }
}
