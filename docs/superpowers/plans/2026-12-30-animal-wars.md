# Animal Wars Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The animals carry their own weapons, plan, and fight four wars a day, one of them massive and prepared for all day.

**Architecture:** `Campaign.cs` decides when a war or preparation is due, what the preparations changed, and what is remembered. It knows nothing of WPF, so the test program covers it. `MainWindow` asks it once a second and passes what is due to `World`, which plays it as a shared scene (`Act`) like the existing ones. `War` is the scene of both kinds of war, `Drill` that of a preparation.

**Tech Stack:** C#, WPF, .NET 10. No new packages.

**Spec:** [design](../specs/2026-12-30-animal-wars-design.md). Read it with this plan.

## Global Constraints

- No blood, no realistic guns, no death. Everyone makes up at the end. No sound. Nothing goes online.
- Text is Egyptian Arabic, short and funny. Code comments in the plain style of the project.
- At most 90 particles at once (`World.Emit` drops the rest): nothing the viewer must see may be a particle.
- War settings never enter `Share` or `WidgetConfig`: the gallery refuses unknown fields. The existing "fields of a share" tests must stay unchanged and pass.
- Short war at most 75 seconds, massive at most 150, preparation 15 to 30, truce about 3.
- The snowball war stays as it is.
- Try things only with `--data <scratch folder>`, never with the owner's own data. That folder's `config.json` needs `"HideFromCapture": false`, or screenshots show nothing. Close only the copy you started.
- Commit after each task on the current branch. No push or release without the owner's yes.

## Review Focus

1. The islands are rebuilt or resized in the middle of a war (a setting, a screen unplugged): the animals come home in their own clothes, and a war whose battle had begun is not fought again (Tasks 1 and 4).
2. The owner clicks animals, homes, or another scene during a war: no crash, no soldier left on the wrong island, no helmet or weapon that stays (Task 4).
3. The number of wars is changed after some were fought: no fought war is repeated and no burst follows (Task 1).
4. The computer sleeps through the massive war and wakes the same day, or the next one (Task 1).
5. An alert that stays on screen for an hour: the war waits, and does not start and stop again and again (Tasks 1 and 4).

## Files

| File | Responsibility |
|---|---|
| `Campaign.cs` (new) | Choices, times, preparations' results, cutting the armies, odds. No WPF |
| `Armory.cs` (new) | Drawings of weapons, shots, helmet, map, dummy (`partial class Draw`), and which animal has which |
| `War.cs` (new) | Armies, the short war, plans, truce, ending |
| `Shots.cs` (new, `partial class War`) | How each weapon attacks |
| `Drill.cs` (new) | The five preparations |
| `GrandWar.cs` (new, `partial class War`) | The three acts of the massive war |
| `WarPage.cs` (new, `partial class SettingsWindow`) | The page الحرب |
| `Config.cs`, `Core.cs`, `Hub.cs`, `Stage.cs`, `MainWindow.xaml.cs`, `IslandView.xaml.cs`, `SettingsWindow.cs`, `App.xaml.cs`, `Actors.cs`, `Gear.cs` | Small additions named in the tasks |

---

### Task 1: When there is war, and what is remembered

**Files:** create `Campaign.cs`; modify `Config.cs` (`Config.War`, `Clean`), `Core.cs` (`State.War`), `Hub.cs`, `tests/Tests.csproj` (compile `../Campaign.cs`), `tests/Program.cs`.

**Produces:**

```csharp
public enum Tactic { Ambush, Siege, Raid }
public enum Moment { Council, Training, Spying, Supplies, Oath }
public enum Side { Left, Right }
public enum Alarm { Short, Massive, Prepare }

public class WarChoices { public const int Most = 12; public bool On = true; public int PerDay = 4; public int Massive = 1; } // properties

/// What the preparations changed. Null: not decided.
public class Edge { Tactic? Left, Right; Side? Aim, First, Stock, Spy; } // properties; the spy was caught when Spy != First

/// State.War. Null before the first war day.
public class WarDay { DateTime Began; DateTime? Handled, Early, Last; bool Grand, Called; List<Moment> Shown; Edge Edge; } // properties

public record Call(Alarm Kind, Moment? Moment = null);

public class Campaign(State state, Func<WarChoices> choices, Func<double> hours)
{
    public bool Seen(DateTime now);                     // begins a new war day; true when the state changed
    public Call? Due(DateTime now);                     // asks only, changes nothing
    public DateTime? Next(DateTime now);                // the next war, for the settings page
    public Edge Prepare(Moment m, Random dice);         // a copy of today's Edge with the result of this moment
    public void Prepared(Moment m, Edge edge);          // the scene ended
    public void Fought(bool massive, DateTime now);     // its battle began
    public void Over(DateTime now);                     // the war ended
    public void Cut(DateTime now);                      // ended before its battle: not again for 2 minutes (not saved)
    public void Finished(Session shift, DateTime now);
    public static int CutAt(IReadOnlyList<int> animals); // how many islands are in the left army
    public static int Odds(bool aim, bool archer, bool cover, bool smoke); // percent
}
```

`Config.War` is a `WarChoices`; `Hub.Campaign` is built with `() => Config.War` and `() => Settings.ShiftHours`.

**The rules, exactly:**

- The war day of `t` is `(t - 4 hours).Date`. `Seen` starts a new `WarDay` when there is none or it is of another day.
- Place `k` of `N` is at `Began + hours * (k + 0.5) / N`, rounded to the second (or a place falls a moment after its minute).
- `Next` is `now` when a war is due or only held back, otherwise the first unspent place; null when there is none or the wars are off.
- With one massive war its place is the `k` with the least `|10k + 5 - 6N|`, the later one on a tie. With `M > 1`: `floor((j + 0.5) * N / M)` for `j` in `0..M-1`.
- A place is spent when it is at or before `Handled`, or when it is massive and at or before `Early`.
- Wars due are the unspent places at or before `now`. With a massive one among them: `Massive`. Otherwise `Short`. `Fought` sets `Handled = Last = now`, so the others are dropped. A massive one also sets `Grand`, clears `Called`, `Shown` and `Edge`.
- No war within 20 minutes of `Last`. `Over` moves `Last` to the end of the war.
- `Finished` sets `Called` when the wars are on, `Grand` is false and the shift began in this war day. While `Called`, `Due` is `Massive` whatever the 20 minutes. `Fought` then sets `Early` to the first unspent massive place.
- The preparations of an unspent massive place `D` count from `S`, the previous massive place or `Began`: moment `i` is at `S + (D - S) * (i + 1) / 6`. It is due until the next moment is, the last one until `D`. A due war goes before a preparation. None while `Called`.
- A `Cut` holds back wars and preparations alike.
- `Prepare`: Council gives each side a random `Tactic`. Training a random `Aim`, Supplies a random `Stock`. Spying a random `Spy`, and `First` is the spy's side 65% of the time, otherwise the other. The oath changes nothing.
- `CutAt` gives the cut from 1 to n-1 with the least difference in animals, the first on a tie; 1 for a single island.
- `Odds`: 65, +10 aim, +15 archer, -15 cover, and 0 in smoke.
- `Clean`: `War ??= new()`, `PerDay` to 1..12, `Massive` to 1..`PerDay`.

- [ ] **Step 1: Write the failing tests** in `tests/Program.cs`, before the "data goes beside the program" part. `T(day, h, m)` exists.

```csharp
(Campaign C, State S, WarChoices W) Wars(int n = 4, int massive = 1)
{
    var state = new State(); var w = new WarChoices { PerDay = n, Massive = massive };
    var c = new Campaign(state, () => w, () => 8);
    c.Seen(T(28, 8));
    return (c, state, w);
}
string Day(int n, int massive) // every minute from 8 to 16, each war fought at once
{
    var (c, _, _) = Wars(n, massive); var all = new List<string>();
    for (var t = T(28, 8); t <= T(28, 16); t = t.AddMinutes(1))
        if (c.Due(t) is { Kind: not Alarm.Prepare } call) { c.Fought(call.Kind == Alarm.Massive, t); all.Add((call.Kind == Alarm.Massive ? "M" : "s") + t.ToString("H:mm")); }
    return string.Join(" ", all);
}
Check("a default day", "s9:00 s11:00 M13:00 s15:00", Day(4, 1));
Check("one war", "M12:00", Day(1, 1));
Check("five wars: the later on a tie", "s8:48 s10:24 s12:00 M13:36 s15:12", Day(5, 1));
Check("two massive", "s9:00 M11:00 s13:00 M15:00", Day(4, 2));
Check("twelve wars", 12, Day(12, 1).Split(' ').Length);

var (war, day, chosen) = Wars();
Check("the first preparation", new Call(Alarm.Prepare, Moment.Council), war.Due(T(28, 8, 50)));
war.Prepared(Moment.Council, war.Prepare(Moment.Council, new Random(1)));
Check("shown once", null, war.Due(T(28, 8, 55)));
Check("both have a plan", true, day.War!.Edge is { Left: not null, Right: not null });
Check("a war goes first", Alarm.Short, war.Due(T(28, 9, 40))!.Kind);
war.Fought(false, T(28, 9, 40));
Check("a missed preparation is skipped", Moment.Spying, war.Due(T(28, 10, 35))!.Moment);
Check("the massive war is kept, the short one dropped", Alarm.Massive, war.Due(T(28, 22))!.Kind);
war.Fought(true, T(28, 22));
Check("nothing piles up", null, war.Due(T(28, 23)));
Check("a new plan for a new war", null, day.War!.Edge.Left);
Check("still the same day at 3", false, war.Seen(T(29, 3, 59)));
Check("a new day at 4", true, war.Seen(T(29, 4)));
Check("nothing left from yesterday", null, war.Due(T(29, 4, 1)));

(war, day, chosen) = Wars();
war.Fought(false, T(28, 12, 50)); war.Over(T(28, 12, 51));
Check("20 minutes between wars", ((Call?)null, Alarm.Massive), (war.Due(T(28, 13, 10)), war.Due(T(28, 13, 11))!.Kind));
chosen.PerDay = 12;
Check("more wars: no burst", Alarm.Prepare, war.Due(T(28, 12, 52))!.Kind); // only the oath, whose time it is
chosen.On = false;
Check("switched off", ((Call?)null, (DateTime?)null), (war.Due(T(28, 14)), war.Next(T(28, 14))));

(war, day, _) = Wars();
war.Finished(new Session(T(27, 8), T(28, 8, 1)), T(28, 8, 1));
Check("a forgotten shift starts nothing", null, war.Due(T(28, 8, 2)));
war.Fought(false, T(28, 11)); war.Over(T(28, 11, 1));
war.Finished(new Session(T(28, 8), T(28, 11, 5)), T(28, 11, 5));
Check("finishing starts it, whatever the 20 minutes", Alarm.Massive, war.Due(T(28, 11, 5))!.Kind);
war.Cut(T(28, 11, 5));
Check("not again at once", ((Call?)null, Alarm.Massive), (war.Due(T(28, 11, 6)), war.Due(T(28, 11, 7))!.Kind));
war.Fought(true, T(28, 11, 7));
Check("only the last short one is left", ((Call?)null, Alarm.Short), (war.Due(T(28, 13, 1)), war.Due(T(28, 15))!.Kind));

var again = new Campaign(Store.Read<State>(Store.Write(day))!, () => new WarChoices(), () => 8);
Check("a restart continues the day", null, again.Due(T(28, 13, 1)));
Check("the next war", T(28, 15), again.Next(T(28, 13, 1)));
Check("cutting the armies", (1, 1, 2, 3), (Campaign.CutAt([2]), Campaign.CutAt([4, 1, 1]), Campaign.CutAt([1, 1, 2]), Campaign.CutAt([1, 1, 1, 4])));
Check("odds", (65, 90, 0), (Campaign.Odds(false, false, false, false), Campaign.Odds(true, true, false, false), Campaign.Odds(true, true, false, true)));
var spies = Enumerable.Range(0, 200).Select(i => war.Prepare(Moment.Spying, new Random(i))).ToList();
Check("some spies are caught", true, spies.Any(e => e.Spy == e.First) && spies.Any(e => e.Spy != e.First));
var strange = Config.Import("""{ "Profiles": [], "War": { "PerDay": 99, "Massive": 0 } }""")!.War;
Check("odd war choices are repaired", (12, 1), (strange.PerDay, strange.Massive));
Check("an old file gets the default", (true, 4, 1), Config.Import("""{ "Profiles": [], "War": null }""")!.War is var o ? (o.On, o.PerDay, o.Massive) : default);
```

- [ ] **Step 2:** `dotnet run --project tests`. Expected: it does not compile, `Campaign` is unknown.
- [ ] **Step 3:** Implement the rules in `Campaign.cs` and the three modified files.
- [ ] **Step 4:** `dotnet run --project tests`. Expected: `ALL PASSED`.
- [ ] **Step 5:** Commit: `Decide when the animals go to war, and remember the day`.

### Task 2: Twelve weapons

**Files:** create `Armory.cs`; modify `Actors.cs` (`Draw` becomes `partial`; add `Helmet` to `ForHead`), `Gear.cs` (`Helmet` is fitted to the head; `HayMan` and `MapTable` are props and never held), `App.xaml.cs` and `MainWindow.xaml.cs` (`--arms`).

**Produces:**

```csharp
public record Arm(Action<Canvas> Weapon, Action<Canvas> Shot, double ShotWide, double ShotTall, string Splash);
public static class Armory { public static Arm Of(Species kind); }
// In Draw, each (Canvas c):
// weapons: Slingshot, Boomerang, Catapult, CheeseCannon, CarrotLauncher, SmokeBomb, Spear, LeafBow, WoodSword, FishLauncher, PeelLauncher, WaterCannon
// shots:   Arrow, WaterDrop, Hay; the others exist: Yarn, Bone, Acorn, Cheese, Carrot, Fish, Peel, Snowball
// others:  Helmet, HayMan, MapTable, Sandbags, Target, Crate, Disguise
```

| Animal | Weapon | Shot | Splash |
|---|---|---|---|
| Cat | Slingshot | Yarn | `#ED93B1` |
| Dog | Boomerang | Bone | `#F1EFE8` |
| Squirrel | Catapult | Acorn | `#B9772F` |
| Mouse | CheeseCannon | Cheese | `#EF9F27` |
| Rabbit | CarrotLauncher | Carrot | `#EF9F27` |
| Fox | SmokeBomb | Snowball | `#E6F1FB` |
| Panda | Spear | Spear | `#5DCAA5` |
| Giraffe | LeafBow | Arrow | `#5DCAA5` |
| Lion | WoodSword | Snowball (a returned shot keeps its own drawing) | `#EF9F27` |
| Penguin | FishLauncher | Fish | `#85B7EB` |
| Monkey | PeelLauncher | Snowball | `#EF9F27` |
| Elephant | WaterCannon | WaterDrop | `#85B7EB` |

Held drawings use the 40x28 space of the other tools, the handle at the paw where `Draw.Wand` and `Draw.Racket` have it. Use at most 12 shapes each, because `Gear.Thick` gives every shape depth and a complicated drawing stops the animation for a moment the first time. They must look like toys: wood, food, bright colours.

- [ ] **Step 1:** Add the drawings, the table, and the helmet for the head in 2D and 3D.
- [ ] **Step 2:** Add `--arms`: every animal of the main island holds its weapon and wears its helmet, standing still, until the program closes. It is used only to look.
- [ ] **Step 3:** Run with a scratch folder three times: animals 1 to 4, 5 to 8, 9 to 12 on the main island. Take a screenshot in 3D and in 2D (`"Solid": false`). Expected: each weapon can be told apart at 100%, sits in the paw facing both ways, and the helmet fits, the lion and the giraffe included.
- [ ] **Step 4:** `dotnet run --project tests`: `ALL PASSED`. Commit: `Give every animal its own weapon`.

### Task 3: The short war

**Files:** create `War.cs`, `Shots.cs`; modify `Stage.cs`, `App.xaml.cs` and `MainWindow.xaml.cs` (`--war short`).

**Consumes:** `Armory.Of`, `Campaign.CutAt`, `Campaign.Odds`, `Edge`, `Tactic`, `Side`.

**Produces:**

```csharp
/// One who fights: an animal, or a dummy of hay.
class Soldier(Actor body, Animal? animal) { Actor Body; Animal? Animal; double Place; double DazedUntil; }
class Army { Side Side; List<Soldier> All; Soldier General; int Hearts, Full; Tactic Tactic; bool Aim, First, Spoiled; Actor? Fort; int FortHits; double SmokeUntil; }

public partial class War(World world, Pet[] cast, bool massive, Edge edge) : Act(world, cast)
{
    public bool Massive { get; }
    public bool Begun { get; }              // the battle began
    public event Action? BattleBegan;
    public void Truce();
    // Shots.cs: one attack of one soldier, from raising the weapon to the effect
    IEnumerator Attack(Soldier from, Army own, Army enemy);
}
// World:
public bool CanFight { get; }                                  // animals shown, animations on, someone lives here
public War? Fighting { get; }
public bool Mustering { get; }                                 // a war or preparation is planned or running
public void Muster(Call call, Edge edge, int? island = null);  // plans it; removes other plans of the same animals
public event Action<Act, bool>? Ended;                         // a war or preparation left the stage; true when it played to its end
```

**Who fights (`World.Muster`, short):** two neighbouring islands with animals, `island` among them when given, not the pair of last time when there is another. One island: its animals in the order of their places, the first half (rounded up) on the left. One animal: itself on the left of the island it is on, two `HayMan` on the right. The scene is a `Trip` when more than one island takes part.

**The numbers:** 5 hearts each in a short war. A miss shows a dodge and a word. A fort falls after 4 hits of a siege; before that its army has `cover`. Smoke lasts 3 seconds. The army of dummies cannot take the last heart of a lone animal. The battle lasts at most 40 seconds: then the army with fewer hearts gives up; on a tie the next hit decides, and after 5 more seconds the left army wins.

**The weapons (`Attack`), by the design's table:**

| Weapon | Flight | Hearts | More |
|---|---|---|---|
| Yarn slingshot | high arc | 1 | tangled (`Draw.Tangle`) 2 s |
| Boomerang | out and back to the paw | 1 | after a miss, 30% to hit on the way back |
| Catapult | 3 acorns, scattered | 1 in all | |
| Cheese cannon | slow arc | 2 | the mouse is thrown back and sits 1.5 s |
| Carrot | climbs straight, then dives | 1 | |
| Smoke / snowball | every third turn smoke on its own army | 0 / 1 | |
| Spear | straight, fast | 1 | |
| Leaf bow | flat arc | 1 | `archer` |
| Sword | jumps over, strikes, jumps home | 1 | every third turn a roar instead: the enemy's next turn is lost. A shot at a lion that misses is struck back, 50% to hit |
| Fish | 4 small fish | 1 in all | 25%: the target eats one and loses a turn |
| Peels / snowball | every third turn peels before the enemy | 0 / 1 | the next enemy to walk or jump slips and loses its turn |
| Water | a jet of drops for 1 s | 1 | the target slides back 15, never off its island |

A dazed soldier does not attack; if all of an army are dazed it waits. A dummy throws `Hay` in an arc for 1 heart and wobbles when hit.

**The plans:**

- Ambush: the army hides behind homes and fort for at most 5 seconds, or until shot at, then all attack together. Ambush against ambush: 3 seconds of silence, peeking, a sneeze, and both begin. With `First` it attacks at once.
- Siege: only the general and one other attack at first, aiming at the fort. When it falls, all aim at the soldiers.
- Raid: one soldier (a dummy never) flies to the enemy's ground, strikes for 1 heart at 80%, and flies home while two others attack. Then normal fire.
- `Spoiled`, 25% each army: its funny failure is shown and its opening does nothing. Then it fights normally.
- The council of a short war draws a random `Tactic` for a side that has none in `edge`. The arrows of that plan are drawn on the map, and a `Sign` over the general names it: كمين, حصار, هجوم مفاجئ.

**The order of the scene:** helmets and map (12 s at most), weapons and forts (6 s), `Begun = true` and `BattleBegan`, the battle, white flag, crown, making up (10 s at most), `Back`.

**Coming home:** `War` notes every animal's `Outfit` when it starts and puts it back, with an empty paw and `Angle = 0`, in an override of `ClearStage`. That runs however the scene ends: played out, interrupted by the menu, or cut by a resize.

- [ ] **Step 1:** Write `Shots.cs` and `War.cs`; add the members of `World`. `End(Act)` raises `Ended`. In a war nobody lands on water or on nothing: a jump to another island ends on `[-Reach, Reach]` of that island.
- [ ] **Step 2:** Add `--war short`, which musters one at once with an empty `Edge`.
- [ ] **Step 3:** Run it with a scratch folder and watch whole wars with: one animal; two and four animals on one island; two islands, if this PC has two screens. In each, take a screenshot of the council, the battle and the crown. Run every weapon at least once and each of the nine pairs of plans (for this, let `--war short:<left>-<right>` such as `short:Ambush-Siege` fill the `Edge`). Expected: at most 75 seconds, one winner, everybody home in their own clothes.
- [ ] **Step 4:** Review Focus 2: during a battle click an animal, a home, and choose another scene from the menu. Resize an island. Expected: no crash, no helmet, weapon or flag left, everyone on their own island.
- [ ] **Step 5:** `dotnet run --project tests`: `ALL PASSED`. Commit: `Let the animals plan a battle and fight it`.

### Task 4: Four a day

**Files:** modify `MainWindow.xaml.cs`, `IslandView.xaml.cs` (`Finish`), `Stage.cs`; create `tests` additions as below.

**Consumes:** `Campaign` (Task 1), `World.Muster`, `Fighting`, `Mustering`, `Ended` (Task 3).

**Produces:** `MainWindow.War(bool massive, int? island)`, for the menu and the settings page: a war outside the count, with an empty `Edge`. It does nothing while `Mustering` or when `CanFight` is false.

- In `Tick`, when idle for less than a minute: `Campaign.Seen(now)`, save when it changed.
- `bool calm` = idle under 3 minutes, not `Celebration.Unwelcome`, not in quiet hours (`Quiet.After(now) == now`), and no view with `Mood.Alert`. When calm, `CanFight` and not `Mustering`: muster `Campaign.Due(now)`. For a preparation the `Edge` is `Prepare(...)`, and it is given to `Prepared` when its scene played to its end.
- When a planned scene has not begun and `calm` ends, its plan is removed; it is asked for again later.
- A scheduled war's `BattleBegan` calls `Fought` and saves. Its `Ended` calls `Over`, or `Cut` when it never began, and saves. A war from the menu calls none of these.
- During any war: a view with `Mood.Alert`, or `Celebration.Unwelcome`, calls `Truce()`, once. Check at the `Felt` event and in `Tick`. Truce: everything in the air vanishes, all hold the white flag for a second, all fly or walk home.
- `IslandView.Finish` calls `hub.Campaign.Finished(finished, DateTime.Now)` before it saves. Taking the finish back changes nothing in the campaign.
- `World.Close` during a war needs nothing more: `Fought` was saved when the battle began, and a war that had not begun is due again.

- [ ] **Step 1:** Add the test for Review Focus 5 to `tests/Program.cs`: with the default day, calling `Due` every minute from 13:00 to 14:00 without `Fought` always gives `Massive` and leaves `Store.Write(state)` unchanged. Run: it passes already, and guards that asking changes nothing.
- [ ] **Step 2:** Implement the above.
- [ ] **Step 3:** In a scratch folder write a `state.json` whose `War.Began` makes a short war due now. Run without options. Expected: a war within a minute, then `Handled` in `state.json`, and no second one after a restart.
- [ ] **Step 4:** Let a reminder ring in the middle of a battle. Expected: white flags, everyone home in about 3 seconds, the reminder shown. Leave it on screen for 5 minutes: no war. Repeat with the settings changed in mid-battle (a rebuild): the war is not fought again.
- [ ] **Step 5:** Tests pass. Commit: `Four wars a day, which wait for a good moment and stop for a reminder`.

### Task 5: Preparing all day

**Files:** create `Drill.cs`; modify `Stage.cs` (`Muster` for `Alarm.Prepare`, sandbags that stay), `MainWindow.xaml.cs` and `App.xaml.cs` (`--war Council` and the other names of `Moment`).

**Consumes:** `Moment`, `Edge`, `World.Muster`, the drawings of Task 2.

**Produces:** `public class Drill(World world, Pet[] cast, Moment moment, Edge edge) : Act(world, cast)`; `World.Pile(bool shown)`.

Armies are cut as for the massive war (Task 6 uses the same helper, `World.Armies()`, made here: islands in their order cut by `CutAt`, or the two halves of one island, or a lone animal and dummies). The result in `edge` was decided before; the scene shows it.

| Moment | Scene |
|---|---|
| Council | Each general with a helmet at a `MapTable`; the plan's arrows; one nods, one argues, one sleeps |
| Training | Each army in turn shoots at a `Target` and marches, one out of step. The army of `edge.Aim` hits the middle |
| Spying | The spy (a fox of that side, else any) goes to the enemy in `Disguise`. `First == Spy`: it returns with a rolled map. Otherwise everyone turns round, and it comes home in `Draw.Tangle` |
| Supplies | All carry `Crate` and `Sandbags`. The pile of `edge.Stock` is higher |
| The oath | The general on a crate, three short lines, weapons raised |

A lone animal does the same with dummies in place of the enemy; a dummy catches it by falling over.

`Pile(true)` puts a small `Sandbags` at the outer edge of the outermost island of each army, outside any scene, so it stays. It is shown while today's `Shown` contains `Supplies` and the massive war has not begun, so also after a restart or rebuild. It does not cover a home or catch clicks.

- [ ] **Step 1:** Implement. **Step 2:** Watch each moment by `--war <Moment>` with one animal, with four on one island, and with two islands if possible: 15 to 30 seconds each, the result can be understood without explanation, clothes back at the end.
- [ ] **Step 3:** With a scratch `state.json` where Supplies was shown: the pile is there after a start and after changing a setting.
- [ ] **Step 4:** Tests pass. Commit: `The animals prepare for the big war all day`.

### Task 6: The massive war

**Files:** create `GrandWar.cs`; modify `World.Muster` for `Alarm.Massive`, `--war massive`.

**Consumes:** `World.Armies()`, `Attack`, the plans and the ending of `War`, `Edge`.

- Every island with animals takes part. A lone animal faces three dummies.
- 12 hearts each, `Stock` gives 2 more, `Aim` sets `Army.Aim`, `First` the first strike. Fields that are null give nobody anything. Without a tactic on either side it opens with the short council.
- Targets are chosen among the nearest two enemy islands, so shots do not cross every screen.
- Act one, at most 20 s: flags over every island, a fort on the inner edge of each army, the generals exchange a word, the first strike.
- Act two, at most 55 s: both plans. Then a round in which every soldier who has not attacked yet does.
- Act three, at most 40 s: two soldiers of each army attack at a time, the rest cheer. The end of time is decided as in a short war.
- The end, at most 30 s: white flag; the winners parade along their islands behind the crowned general; every animal gets its `Snack()` and eats; hearts between the armies.
- At most 8 shots in the air at once.

- [ ] **Step 1:** Implement. **Step 2:** `--war massive` with one animal, four animals of one island, two and, if possible, three islands with four each. Expected: at most 150 seconds, every weapon used, smooth to the eye with 3D on, everyone home.
- [ ] **Step 3:** With a scratch `state.json` (all moments shown, `First` and `Stock` on the left, the massive place due): the left strikes first and has 14 hearts; afterwards the pile is gone and `Edge` is empty.
- [ ] **Step 4:** At 70% and 175% island size nothing is cut off. Tests pass. Commit: `One massive war a day, with every island in it`.

### Task 7: Settings, menu, README

**Files:** create `WarPage.cs`; modify `SettingsWindow.cs` (page after الاحتفال, one more constructor argument `Action<bool> war`), `MainWindow.xaml.cs` (menu), `README.md`.

- The page الحرب follows `PartyPage`: a switch (الحيوانات تحارب); fields "كام حرب في اليوم" (1 to 12) and "منهم حروب كبيرة" (1 to the number of wars); buttons "جرّب حرب سريعة" and "جرّب الحرب الكبيرة"; a note with `Campaign.Next(now)` as "الحرب الجاية تقريباً الساعة …", or that there are no more today. When animals are hidden or Windows animations are off, a note says so instead. All use `Change(..., rebuild: false)`. Lowering the number of wars lowers the massive ones with it.
- The menu شغّل مشهد gets "حرب سريعة" and "الحرب الكبيرة" as its last two entries, so the numbers of `--play` stay the same.
- README: a section "Wars" after "Animals" (weapons, the four a day, the preparations, when they wait, how to turn them off), and `--war` among the options.

- [ ] **Step 1:** Implement. **Step 2:** In the app: set 6 wars and 2 massive, then 1 war (massive becomes 1); a refused value such as 13 leaves the old one; both try buttons and both menu entries work and do not change `state.json`'s `War`. Export the settings: `War` is in the file. The tests for the fields of a share are unchanged and pass.
- [ ] **Step 3:** Commit: `Choose how often the animals go to war`.

### Task 8: A whole day, and a last look

- [ ] **Step 1:** `dotnet run --project tests`: `ALL PASSED`. `dotnet publish AttendanceIsland.csproj -c Release -o <scratch folder>`: no warnings that were not there before. The owner's `app/` is not touched.
- [ ] **Step 2:** A quick day: a scratch `settings.json` with `"ShiftHours": 0.7` gives a massive war after about 26 minutes, with its five moments before it. Watch it to the end. The 20-minute rule drops some short wars here; that is right.
- [ ] **Step 3:** List for the owner what could not be tried on this PC (for example three screens).
