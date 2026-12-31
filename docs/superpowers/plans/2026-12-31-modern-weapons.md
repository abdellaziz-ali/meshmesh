# Modern Weapons Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development. Tasks 1 and 2 run at the same time, then 3, 4 and 5 at the same time, then 6.

**Goal:** Modern weapons, vehicles and surprises in the animals' wars, with a setting for which weapons are used and one for their look.

**Architecture:** What a weapon does moves from the species to the soldier's weapon (`Weapon`). Pure rules (who gets what) live in `Kit.cs`, tested without WPF. Every drawing takes its colours from the chosen `Finish`. Effects (explosion, bullet, soot, parachute) are helpers of `Act` in one file, used by weapons, vehicles and surprises.

**Tech Stack:** C#, WPF, .NET 10, no new packages.

**Spec:** docs/superpowers/specs/2026-12-31-modern-weapons-design.md, on top of 2026-12-30-animal-wars-design.md

## Global Constraints

- A hit is a cartoon in both looks: no blood, no wounds, no death, nobody lies still, no real brands or insignia, no sound. Everyone makes up at the end, without soot.
- Short war at most 75 s, massive at most 150 s, preparation 15 to 30 s, truce about 3 s, a surprise between the acts at most 14 s.
- At most 90 particles at once: whatever must be seen is a prop or a Sign, never a particle. At most 8 shots in the air in the massive war.
- Props over the islands let clicks through (`Art.IsHitTestVisible = false`) and never cover the text of an island.
- With `Arsenal.Own` and `Finish.Toy` the wars look and behave exactly as before this plan.
- War settings never enter Share or WidgetConfig. Existing tests stay unchanged and pass.
- Text is Egyptian Arabic, short and funny.
- Everything that leaves the stage does so through `Enter`/`Exit`, so that a truce or cut at any frame leaves nothing behind and everybody at home in its own clothes.
- A running war keeps the kit it began with.

## Review Focus

1. A truce or cut while a pilot flies, a driver sits in the tank, a crate falls or the saucer holds a helmet: everybody home, visible, in own clothes, no prop left.
2. A lone animal that flies: the dummies need a target, and the war must go on.
3. Low sky (island at the top of the screen, `Spot.Headroom` small): helicopter, plane, saucer, parachute.
4. A soldier whose weapon is modern but whose species has special rules (lion parries only with its sword; penguin's fish are only eaten when they are fish).
5. An old or damaged config.json, and one from this version read by the version before.

---

### Task 1: The kit, the two looks and the settings

**Files:** Create `Kit.cs`. Modify `Campaign.cs` (WarChoices), `Config.cs`, `Armory.cs`, `War.cs`, `Shots.cs`, `WarCouncil.cs`, `GrandWar.cs` (Load), `Drill.cs`, `Muster.cs`, `MainWindow.xaml.cs`, `App.xaml.cs`, `WarPage.cs`, `Group.cs` (--arms), `tests/`.

**Produces (exact):**
```csharp
public enum Arsenal { Both, Own, Modern }      // which weapons
public enum Finish { Toy, Army }                // how they look
public enum Weapon { Own, Pistol, Sniper, Gun, Bazooka, Grenade }
public readonly record struct Kit(Arsenal Arsenal, Finish Finish)
{
    public bool Modern => Arsenal != Arsenal.Own;
    /// The weapons of an army, the general first. sniper: it has one for certain (it won the training).
    public Weapon[] Deal(int soldiers, bool sniper, Random dice);
}
// WarChoices: public Arsenal Weapons { get; set; }  public Finish Finish { get; set; }  public Kit Kit => new(Weapons, Finish);
// Armory: static Arm Of(Species kind, Finish finish); static Arm Of(Weapon weapon, Species kind, Finish finish);
// Soldier: public Weapon Weapon; public Arm Arm (set in Recruit and Dummy, hay for a dummy)
// World.Kit { get; set; } set by MainWindow before each Muster or Rehearse; War and Drill take it in their constructor and expose `Kit kit`.
```
Until Task 3, `Armory.Of(Weapon, ...)` gives plain placeholder drawings for the five modern tools, and `War.Use` lets each of them shoot one ordinary shot.

- [ ] **Step 1: failing tests** for `Kit.Deal`, each over 500 seeds and 1 to 6 soldiers: length is right; `Own` gives only `Weapon.Own`; `Modern` gives no `Weapon.Own`; `Both`: with two or more soldiers the general has `Own`, and the number of modern ones is `soldiers / 2` (rounded down); one soldier alone gets either in both ways over the seeds; at most one Sniper and one Bazooka; never only grenades (one soldier never gets a Grenade); `sniper: true` with `Modern` true gives exactly one Sniper (with `Both` and one soldier: that soldier has it).
- [ ] **Step 2: failing tests** for the choices: defaults `(Both, Toy)`; an old file without them, null, unknown numbers and unknown names give the defaults and keep the rest of the file; they survive export and import; the "fields of a share" tests unchanged.
- [ ] **Step 3:** implement; `Use` switches on `from.Weapon` first and on the species only for `Weapon.Own`. Parry, Snack, Smoke, Roar, Peels and `Load` ask for `Weapon.Own` as well as the species. The army that won the training (`edge.Aim`) has the sniper in a massive war.
- [ ] **Step 4:** the twelve existing weapons in `Finish.Army`: what is made (launchers, cannons, handles, slingshot, bow, catapult, sword hilt) black and olive with a metal gleam and a camouflage patch; food, bone, bamboo, yarn and water keep their colours. One drawing per weapon with colours from the style, and one delegate per weapon and style, because `Gear` keeps its 3D pieces by delegate.
- [ ] **Step 5:** the page الحرب: الأسلحة (الاتنين · أسلحتهم المضحكة · أسلحة حديثة) and شكل الأسلحة (ألوان فاقعة · عسكري), with a small picture of two weapons in the chosen look. The change counts from the next war or preparation, with no rebuild. `--arms` takes `army` and a `Weapon` name as options, to look at any weapon in any look.
- [ ] **Step 6:** proof that nothing changed for `Own` + `Toy`: the drawings are the same, and many fast wars run as before.

### Task 2: Effects

**Files:** Create `Effects.cs` (`public abstract partial class Act`; make `Act` partial). Nothing else changes; it needs nothing of Task 1.

**Produces (exact):** all `protected`, all props through `Enter`, none takes clicks:
```csharp
IEnumerator Explode(Spot at, double x, double y, double size);   // flash, ball of fire, ring, smoke that rises; about 1 s
IEnumerator FeatherBurst(Spot at, double x, double y);           // the bright look's explosion of an egg
IEnumerator Splat(Actor on, string colour);                      // tomato or watermelon on a face, slides off in 1 s
IEnumerator Tracer(Spot from, double x, double y, double row, double toY, double seconds, bool smoke); // a bullet as a line of light, across islands; smoke: a thin line that fades
void Flash(Actor from, double x, double y);                      // at the muzzle, 0.08 s
void Case(Actor from, double x, double y);                       // an empty case that flies out, falls and fades
IEnumerator Soot(Animal x, double seconds);                      // face black, white blinking eyes, cough "كح كح"; ends by itself and never outlives the scene
IEnumerator Tumble(Actor a, double way);                         // thrown back in a somersault, lands on its feet, stays on its island
Actor Trail(Actor behind);                                       // smoke behind a rocket or a damaged helicopter until it leaves
IEnumerator Chute(Actor a, Spot to, double x);                   // down under a parachute, swinging, lands on its feet
```
- [ ] **Step 1:** the effects, seen in 3D and 2D at 70%, 100% and 175%, near the top of the screen too. Temporary code plays them; it is removed.
- [ ] **Step 2:** cut each one at several frames: no prop, no soot and no angle stays. Measure the time per frame with four explosions at once.

### Task 3: Five weapons for the paw

**Files:** Create `Modern.cs` (partial War) and `Guns.cs` (partial Draw, both styles). Small hooks in `Shots.cs`, `Armory.cs`, `GrandWar.cs` (Load). Consumes Tasks 1 and 2.

- [ ] **Step 1:** drawings of the five in both styles, held in the paw in 3D and 2D, each told apart at 70%.
- [ ] **Step 2:** what they do, by the table of the spec, in both looks. One heart for a hit; a pair or burst one heart at most; bazooka 2; grenade none, those within 60 lose their turn. Kick of the bazooka as `Recoil`. The red dot is a prop. The dummies' reactions too.
- [ ] **Step 3:** the dud (one rocket or grenade in ten, at most one a war), the bush for the sniper of an ambushing army, the jetpack for a raider when `kit.Modern`, the slow last shot of a massive war (only when that hit decides it; at most 2.5 s).
- [ ] **Step 4:** fast wars: 60 short and 30 massive for each `Arsenal`, both styles, casts from one animal to three islands; lengths, hearts, no scene that waits for ever, everybody home in own clothes; truces during each weapon.

### Task 4: Helicopter and tank

**Files:** Create `Vehicles.cs` (partial War) and `Machines.cs` (partial Draw, both styles). Hooks in `GrandWar.cs`. Rules in `Kit.cs`: `static Side? Flyer(Edge edge, bool lone, Random dice)` with tests. Consumes Tasks 1 and 2.

**Produces:** `bool Flown(Army army)`: its helicopter was not shot down.

- [ ] **Step 1: failing tests** for `Flyer`: the side of `Stock`; by lot without it, both over many seeds; `Left` for a lone animal.
- [ ] **Step 2:** the helicopter as in the spec: radio, climbs in, three drops, can be hit twice, falls away with the pilot under a parachute, or lands. Low sky: lower and smaller; no room: a tank. The rotor turns. The tank as in the spec: rolls, two shots, shots at the driver bounce off, breaks down, is pushed away.
- [ ] **Step 3:** one per army, at the start of act three at the latest, never two armies' vehicles waiting for each other. A single soldier shoots from its vehicle. The fly-past over the parade.
- [ ] **Step 4:** fast massive wars, 40 with each style, from one animal to three islands, low sky, truces while flying, falling, driving and pushing; time per frame.

### Task 5: Drone, box, airdrop and saucer

**Files:** Create `Surprises.cs` (partial War) and `Odd.cs` (partial Draw). Modify `Drill.cs` (spying). One hook between the acts in `GrandWar.cs`. Rules in `Kit.cs`: `static Surprise? Between(Kit kit, Random dice)` with `enum Surprise { Airdrop, Saucer }`, tested. Consumes Tasks 1 and 2.

- [ ] **Step 1: failing tests** for `Between`: never with `Arsenal.Own`; over 10,000 seeds about a third airdrops and an eighth saucers.
- [ ] **Step 2:** the spying in three ways when `kit.Modern`, by lot; the result follows the `Edge` in each; 15 to 30 s.
- [ ] **Step 3:** the airdrop with its three contents, and the saucer, as in the spec, at most 14 s each, also with a lone animal, one island, and a low sky. A soldier who races is `Away` while it does.
- [ ] **Step 4:** a hidden option `--war massive:airdrop` and `massive:saucer`, `--war Spying:drone|box|disguise` for looking at them. Fast runs with truces at every moment.

### Task 6: A whole day, and a last look

- [ ] **Step 1:** tests, Release publish into a scratch folder without warnings; README: the two settings, the new weapons, vehicles and surprises in the Wars section.
- [ ] **Step 2:** a sped-up day in a scratch copy (`ShiftHours` 0.7) with the default kit, to the end of the massive war.
- [ ] **Step 3:** pictures of every weapon, vehicle and surprise in both looks for the owner. A list of what could not be tried.
