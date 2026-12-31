using System.Collections;
using System.Windows.Controls;

namespace AttendanceIsland;

/// <summary>The massive war: every island takes part, in three acts, with a parade and a meal at the end.</summary>
public partial class War
{
    /// <summary>Most shots in the air at once, and how many drops of one water jet count among them.</summary>
    const int Crowd = 8, JetLoad = 5;
    /// <summary>With so few hearts left it is time for the last act.</summary>
    const int Few = 5;

    /// <summary>The flags, one for each island of an army.</summary>
    readonly Dictionary<Army, Banner[]> banners = [];
    /// <summary>Shots in the air, or about to be.</summary>
    int flying;
    int plotting; // armies that still follow their plan
    double lateFrom = double.PositiveInfinity;

    /// <summary>The plans have had their time.</summary>
    bool late => clock > lateFrom;
    bool finale;
    /// <summary>Before the last act of a massive war. Nobody falls yet.</summary>
    bool early => massive && !finale;
    bool Weak => Math.Min(left!.Hearts, right!.Hearts) <= Few;

    /// <summary>The sky is full: this attack has to wait.</summary>
    bool Crowded(Soldier from) => massive && flying + waiting + Load(from) > Crowd;

    static int Load(Soldier from) => from.Animal?.Species switch
    {
        _ when from.Weapon == Weapon.Pistol => Pair,
        _ when from.Weapon == Weapon.Gun => Salvo,
        _ when from.Weapon != Weapon.Own => 1,
        Species.Lion => 0,
        Species.Squirrel => 3,
        Species.Penguin => 4,
        Species.Elephant => JetLoad,
        Species.Monkey => 2, // two peels
        _ => 1,
    };

    IEnumerator Grand(Army one, Army two)
    {
        if (edge.Left is null || edge.Right is null)
        {
            foreach (var camp in Camps(one).Concat(Camps(two)).Where(c => c.Key != one.General.Ground && c.Key != two.General.Ground)) Also(Overhear(camp.ToArray()));
            yield return Both(Council(one), Council(two));
        }
        Begun = true;
        BattleBegan?.Invoke();
        yield return Challenge(one, two);
        yield return Plot(one, two);
        yield return Finale(one, two);
        yield return Triumph(beaten == one ? two : one, beaten!);
    }

    /// <summary>An army, island by island. The one at the front comes first.</summary>
    static IEnumerable<IGrouping<Spot, Soldier>> Camps(Army army) => army.All.GroupBy(s => s.Ground);

    /// <summary>The council is on another island, and they would like to know too.</summary>
    IEnumerator Overhear(Soldier[] camp)
    {
        foreach (var words in new[] { "بيقولوا إيه؟", "مش سامع حاجة!", Pick("أكيد هنكسب", "حد جاب أكل؟") })
        {
            yield return Wait(R(0.6, 1.4));
            var who = Pick(camp).Body;
            Also(Jump(who, 70));
            yield return Talk(who, words, 1.5);
        }
    }

    // ---- Act one ----

    /// <summary>Flags and forts, a word between the generals, and the first strike.</summary>
    IEnumerator Challenge(Army one, Army two)
    {
        foreach (var army in new[] { one, two })
        {
            banners[army] = [.. Camps(army).Select(c => Enter(new Banner(army.Side), -army.Way * (c.Key.Reach + 8), -230, c.Key))];
            foreach (var flag in banners[army]) Also(Rise(flag));
            foreach (var s in army.All) if (s.Animal is null && s.Body.Y < 0) Also(Rise(s.Body)); // there was no council
        }
        Announce("الحرب الكبيرة!");
        yield return Both(Arms(one), Arms(two));

        var (dare, answer) = Pick(("سلّموا نفسكم!", "تعالوا خدونا!"), ("مستعدين للهزيمة؟", "بعد الأكل!"), ("آخر كلام؟", "مفيش كلام!"));
        yield return Shout(one, dare);
        yield return Shout(two, answer);

        // Whoever earned it strikes alone. When nobody did, both strike.
        var strikers = new[] { one, two }.Where(a => a.First).ToArray();
        if (strikers.Length == 0) strikers = [one, two];
        int busy = strikers.Length;
        foreach (var army in strikers) Also(Strike(army, army == one ? two : one));
        while (busy > 0) yield return null;
        // It is spent: from here on the plans decide.
        one.First = two.First = one.ShotAt = two.ShotAt = false;

        IEnumerator Strike(Army own, Army enemy)
        {
            yield return Shout(own, "اضربوا!", 0.8);
            // From every island, as far as three go round.
            yield return Together(Camps(own).SelectMany(c => c.Select((s, i) => (s, i))).OrderBy(x => x.i).Select(x => x.s).Take(3), own, enemy);
            busy--;
        }
    }

    /// <summary>Big letters over every island.</summary>
    void Announce(string words)
    {
        foreach (var at in banners.Values.SelectMany(b => b).Select(b => b.At).Distinct()) Also(Title(at));

        IEnumerator Title(Spot at)
        {
            double most = at.Headroom < 160 ? 1.3 : 1.7;
            var sign = Enter(new Sign(words, 260) { Fixed = true }, at: at);
            for (double t = 0; t < 2.4; t += dt)
            {
                sign.Size = most * Math.Min(1, 0.3 + t * 3);
                sign.Y = Math.Min(130, at.Headroom - sign.H * most - 1);
                // A helicopter pushes it aside, also one that is still on the ground.
                double half = sign.Place.Width / 2, least = half - at.Middle, last = Math.Max(least, at.Area.Width - at.Middle - half), home = Math.Clamp(0, least, last);
                var copters = new[] { left, right }.Select(a => a?.Ride?.Body).OfType<Copter>().Where(m => m.At == at && m.Art.Parent is not null).Select(m => (m.X, Apart: m.W * m.Size / 2 + half + 6)).ToArray();
                bool Free(double x) => copters.All(m => Math.Abs(x - m.X) >= m.Apart - 0.1);
                double goal = Free(home) ? home : copters.SelectMany(m => new[] { m.X - m.Apart, m.X + m.Apart, least, last }).Where(x => x >= least && x <= last && Free(x)).OrderBy(x => Math.Abs(x - sign.X)).FirstOrDefault(home);
                sign.X = t == 0 ? goal : sign.X + Math.Clamp(goal - sign.X, -1400 * dt, 1400 * dt);
                yield return null;
            }
            Exit(sign);
        }
    }

    /// <summary>A star where a shot hits, as in a comic.</summary>
    IEnumerator Bang(Actor at)
    {
        var star = Enter(new Actor(60, 60, 28, Star) { Free = true, Floating = true, Angle = R(-20, 20) }, at.X, at.Y - 6, at.At);
        star.Art.IsHitTestVisible = false;
        for (double t = 0; t < 0.45; t += dt)
        {
            star.Size = Math.Min(1.1, 0.4 + t * 6);
            star.Art.Opacity = Math.Min(1, (0.45 - t) * 5);
            yield return null;
        }
        Exit(star);
    }

    static void Star(Canvas c)
    {
        string Points(double far, double near) => "M " + string.Join(" L ", Enumerable.Range(0, 20).Select(i =>
            FormattableString.Invariant($"{30 + Math.Sin(i * Math.PI / 10) * (i % 2 == 0 ? far : near):0.#},{30 - Math.Cos(i * Math.PI / 10) * (i % 2 == 0 ? far : near):0.#}"))) + " Z";
        c.Shape(Points(29, 18), "#FFCF3A", "#C8620F");
        c.Shape(Points(17, 10), "#FFFFFF");
    }

    IEnumerator Shout(Army army, string words, double seconds = 1.5)
    {
        var body = army.General.Body;
        Also(Shake(body, 0.6, 9, 20)); // a jump would push the words into the score
        yield return Talk(body, words, seconds);
    }

    // ---- Act two ----

    /// <summary>Both plans play out while the other islands join in. Then whoever has not attacked yet does.</summary>
    IEnumerator Plot(Army one, Army two)
    {
        double start = clock, least = start + 20;
        lateFrom = start + 30;
        plotting = 2;
        yield return Both(Shout(one, "الخطة: " + PlanNames[one.Tactic]), Shout(two, "الخطة: " + PlanNames[two.Tactic]));
        yield return Both(Follow(one, two), Follow(two, one));
        // The surprise is over, and everything of it has left the sky, before the vehicles are ordered.
        double paused = clock;
        yield return Interlude(one, two);
        start += clock - paused;
        Reinforce(one, two);
        foreach (var army in new[] { one, two }) Also(Wave(army));
        yield return Both(Both(Rest(one, two), Rest(one, two)), Both(Rest(two, one), Rest(two, one)));
        while (calling > 0) yield return null; // both generals speak in the last act

        IEnumerator Follow(Army own, Army enemy)
        {
            bool open = true;
            Also(Support());
            yield return Open(own, enemy);
            open = false;
            plotting--;
            while (!late && !Weak && (plotting > 0 || clock < least))
            {
                if (Next(own) is not { } next) { yield return null; continue; }
                yield return Attack(next, own, enemy);
                yield return Wait(R(0.2, 0.7));
            }

            // The plan is played on the front. Meanwhile the islands behind it shoot too, unless all lie in wait.
            IEnumerator Support()
            {
                yield return Wait(1);
                while (open && !late)
                {
                    var next = own.Hidden || Weak ? null : own.All.Where(s => s.Ground != own.General.Ground && Ready(s)).MinBy(s => s.Turns);
                    if (next is null) { yield return null; continue; }
                    yield return Attack(next, own, enemy);
                    yield return Wait(R(0.4, 1));
                }
            }
        }

        IEnumerator Rest(Army own, Army enemy)
        {
            while (clock < start + 48 && own.All.Any(s => s.Turns == 0))
            {
                if (own.All.FirstOrDefault(s => s.Turns == 0 && Ready(s)) is { } next) yield return Attack(next, own, enemy);
                else if (!Weak && Next(own) is { } again) yield return Attack(again, own, enemy); // no pause while the last ones get ready
                else yield return null;
            }
        }
    }

    // ---- Act three ----

    /// <summary>Two of each army shoot at a time and the others cheer, until one army falls.</summary>
    IEnumerator Finale(Army one, Army two)
    {
        Announce("الهجوم الأخير!");
        yield return Both(Shout(one, "كله يضرب!", 1.2), Shout(two, "ولا خطوة ورا!", 1.2));
        finale = true;
        fighting = 4;
        foreach (var (own, enemy) in new[] { (one, two), (two, one) })
            for (int i = 0; i < 2; i++) Also(Barrage(own, enemy));
        yield return Judge(one, two, 28);
        while (riding > 0) yield return null; // everybody is home for the end
    }

    /// <summary>Whoever does not shoot jumps, one after the other, from the last island to the front.</summary>
    IEnumerator Wave(Army army)
    {
        while (!Over)
        {
            foreach (var s in Enumerable.Reverse(army.All))
            {
                if (!Ready(s) || s.Body.InAir) continue;
                if (s.Animal is null) Also(Shake(s.Body, 0.4, 8, 20)); else s.Body.Vy = Spring(s.Body, 85);
                if (Chance(35)) Say(s.Body, Pick("يلا!", "هيييه", "جامد!"), Green);
                yield return Wait(0.13);
            }
            yield return Wait(R(0.7, 1.3));
        }
    }

    // ---- The end ----

    /// <summary>White flags, a parade behind the crowned general, a meal for everybody, and hearts.</summary>
    IEnumerator Triumph(Army winners, Army losers)
    {
        var hero = winners.General.Animal!;
        foreach (var s in winners.All.Concat(losers.All)) Ungild(s);
        foreach (var flag in banners[losers]) flag.White = true;
        yield return Surrender(winners, losers);
        Announce("كسب جيش " + hero.Name + "!");
        if (Flown(winners)) Also(FlyPast(winners));
        yield return Parade(winners, losers);

        foreach (var flag in banners[losers]) flag.White = false;
        foreach (var p in Cast)
        {
            var x = p.Animal;
            x.Hold(null);
            if (x != hero) x.Dress(clothes[x]);
            Also(March(x, p.Lane, 1.2));
        }
        yield return Wait(0.5);
        yield return Talk(hero, Pick("الأكل عليا!", "اتفضلوا كلوا!"), 1.2);
        int eating = 0;
        foreach (var p in Cast) { eating++; Also(Dine(p.Animal)); }
        foreach (var s in losers.All.Where(s => s.Animal is null)) Also(Shake(s.Body, 3, 6, 7));
        while (eating > 0) yield return null;

        yield return MakeUp(winners, losers);
        hero.Dress(clothes[hero]);
        foreach (var flag in banners.Values.SelectMany(b => b)) Also(Sink(flag));
        foreach (var s in losers.All.Where(s => s.Animal is null)) Also(Sink(s.Body));
        yield return Wait(2); // the flags are tall
        yield return Back(Cast);

        IEnumerator Dine(Animal x)
        {
            yield return Wait(R(0, 0.4));
            while (x.InAir) yield return null;
            var food = Enter(x.Snack(), x.X + x.Face * 28, 0, x.At);
            food.Size = 1.6; // a feast
            yield return Eat(x, food);
            eating--;
        }
    }

    /// <summary>The general lands on the outermost island and leads its soldiers along it, then on the next one, until it is home.</summary>
    IEnumerator Parade(Army winners, Army losers)
    {
        var hero = winners.General.Animal!;
        double way = winners.Way;
        bool marching = true;
        Soldier[] line = [];
        foreach (var s in winners.All) s.Animal!.Hold(winners.Side == Side.Left ? Draw.PawFlag : Draw.FishFlag);
        Also(Applaud());
        var stops = Camps(winners).Reverse().ToArray();
        foreach (var camp in stops)
        {
            var at = camp.Key;
            line = [.. camp.Where(s => s != winners.General).OrderByDescending(s => way * s.Body.X)];
            double gap = Math.Min(44, 2 * at.Reach / (line.Length + 1)), start = -way * (at.Reach - gap * line.Length);
            // Along the island once. When it is the only one, back as well.
            double first = Math.Abs(way * at.Reach - start), length = first + (stops.Length == 1 ? 2 * at.Reach : 0), speed = 100 * Math.Max(1, stops.Length / 3.0);
            for (int i = 0; i < line.Length; i++) Also(March(line[i].Body, start - way * gap * (i + 1), 0.9));
            if (hero.At == at) yield return March(hero, start, 0.9);
            else yield return Leap(hero, at, start);
            Burst(hero, 10, 110, Pink, Amber, Green, Blue);

            double shower = 0, beat = 0;
            for (double done = 0; done < length; done += speed * dt)
            {
                bool hop = (beat -= dt) < 0;
                if (hop) beat = 0.62;
                Step(hero, done);
                for (int i = 0; i < line.Length; i++) Step(line[i].Body, done - gap * (i + 1));
                if ((shower -= dt) < 0)
                {
                    shower = 0.1;
                    Dot(R(-at.Reach, at.Reach), Math.Min(125, at.Headroom), R(-12, 12), -20, R(3.5, 6), Pick(Pink, Amber, Green, Blue), 1.5, 30, at: at);
                }
                yield return null;

                // In step, behind each other, also round the turn.
                void Step(Actor a, double far)
                {
                    bool back = far > first;
                    a.X = back ? way * (at.Reach - (far - first)) : start + way * far;
                    a.Face = back ? -way : way;
                    a.Moving = true;
                    if (hop && !a.InAir) a.Vy = Spring(a, 60);
                }
            }
        }
        marching = false;

        IEnumerator Applaud()
        {
            while (marching)
            {
                yield return Wait(R(0.15, 0.4));
                var s = Pick(winners.All.Concat(losers.All).ToArray());
                if (s == winners.General || line.Contains(s) || s.Body.InAir) continue;
                Say(s.Body, Pick("برافو!", "هيييه", "♪", "♥"), Pick(Pink, Amber, Green, Blue));
                if (s.Animal is null) Also(Shake(s.Body, 0.6, 9, 14)); else s.Body.Vy = Spring(s.Body, 75);
            }
        }
    }

    /// <summary>Hearts fly between the armies, and whoever gets one jumps for joy.</summary>
    IEnumerator MakeUp(Army winners, Army losers)
    {
        Also(Talk(losers.General.Body, Pick("مبروك يا أبطال", "المرة الجاية علينا"), 1.2));
        Also(After(1.2, Talk(winners.General.Body, Pick("حبايب!", "لعبتوا حلو!"), 1.2))); // on one island they stand close together
        const int count = 8;
        int busy = count;
        for (int i = 0; i < count; i++)
        {
            var (own, other) = i % 2 == 0 ? (winners, losers) : (losers, winners);
            var from = own.All[i / 2 % own.All.Count];
            Also(Send(from, Anyone(other, from)));
            yield return Wait(0.2);
        }
        while (busy > 0) yield return null;

        IEnumerator Send(Soldier from, Soldier to)
        {
            var heart = Enter(new Actor(22, 20, 31, Heart) { Free = true, Floating = true }, from.Body.X, from.Body.Tall, from.Ground);
            yield return Fly(heart, world.Row(to.Body), 24, Time(from.Body, to.Body, 1300, 0.8, 1.3), 60);
            Exit(heart);
            Say(to.Body, "♥", Pink);
            if (to.Animal is null) Also(Shake(to.Body, 0.6, 9, 14)); else if (!to.Body.InAir) to.Body.Vy = Spring(to.Body, 100);
            busy--;
        }
    }

    static void Heart(Canvas c) => c.Shape("M 11,19 C 2,12 0,8 0,5.4 C 0,-0.4 8,-1.6 11,4 C 14,-1.6 22,-0.4 22,5.4 C 22,8 20,12 11,19 Z", "#F0699A", "#98264E");
}
