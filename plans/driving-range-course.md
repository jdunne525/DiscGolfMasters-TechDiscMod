# The Driving Range: one huge flat field, no wind, for the tune tests

The task: a new course that is just a huge field, called the Driving Range, with terrain
perfectly flat and no wind by default, and used as the course the physics-engine tunes are
tested on.

Everything the task left open is decided here and implemented in
`src\TechDiscInput.Il2Cpp\DrivingRange.cs` (the course as numbers and words) and
`src\TechDiscInput.Il2Cpp\DrivingRangeWorld.cs` (the half that needs Unity).

## Why a course of one field exists

Every flight comparison and every fit in this repo is read against a flight with nothing in it
but the disc and the air: `analysis\flight-comparison` throws with `Debug.NoWind` and accepts a
row only when the disc touched nothing; `analysis\tuned-physics` fitted its ten numbers on those
rows. On a real hole that reading is never clean — Canon Park's fairway tilts, every hole's wind
gusts and swings (R4 in `plans\game-physics-vs-techdisc.md`), and a drive that clips a trunk is
discarded by `FlightRecorder` rather than measured. `plans\game-physics-vs-techdisc.md` says the
game's carry repeats to centimetres on level ground and 2.89 m elsewhere; the "elsewhere" is the
terrain, not the tune.

`Debug.NoWind` takes the air away and nothing else. The Driving Range takes the ground, the
vegetation, the water and the out-of-bounds lines away too, and does it as a course rather than
as a patch over somebody's hole.

## The decisions

**The course is built at runtime, not shipped as an asset.** A `.asset` needs a `.meta`, an
Addressables key and a catalog line in *the person's* game, and the mod is installed into a copy
of the game this repo does not own. `ScriptableObject.CreateInstance<CourseLayout>()` needs
nothing from the install and gives the same course from a Steam copy or from a folder with no
Addressables catalog.

**No new scene; a hole is borrowed.** `globalgamemanagers` of the shipped IL2CPP build lists
exactly three course scenes — `Canon_Park`, `MapleHill_Unified`, `Nothern Pine` (the game's own
spelling) — and a scene cannot be added to a shipped build from outside Unity. So the range
carries a borrowed layout's `sceneName`, `holePinVariants`, country, logo and preview art, and
replaces the ground and everything standing on it. `TechDisc.DrivingRangeBaseLayout` names the
layout it borrows, matched loosely (`Canon`, `canon_bronze`, `Canon_Bronze_CourseLayout.asset`
and `Canon Park` are one name); empty prefers `Canon_Park`, because that is the scene a
measurement run of this repo reached in the offline solo game and the tee every
`analysis\flight-comparison` row was thrown from. A name matching nothing is said in the log with
the layouts that *are* loaded, and no card is added — a field must stand in a scene the game can
load.

**Perfectly flat is one height, not a flattened hillside.** The height is measured before
anything moves: a `Physics.Raycast` down onto the `Terrain` layer under the tee pad, then under
the basket, then the terrain's own pivot as the last resort (`DrivingRange.PickFieldHeight`). A
raycast rather than `Terrain.SampleHeight` because `SampleHeight` is one of the three reads this
course answers, and asking it after the patch is asking the patch its own answer. The course's
terrain is then switched off as ground (`TerrainCollider.enabled = false`) and as paint (its
renderers hidden) — the `Terrain` component itself stays enabled, because `DiscBehaviour` looks
one up to decide grounding and a disc with no terrain at all has nothing to ask. In its place: a
Unity `Plane` primitive on the `Terrain` layer, `DrivingRange.FieldSpanM = 2000` m across centred
on the tee at that one height (scale 200, since the primitive is 10 m at scale 1), in fairway
green.

**The three reads of the ground all answer the plane.** The game asks about the ground three ways
and all three have to agree with the plane the disc flies over, or a landing depends on which read
happened to fire:

| read | answered with |
|---|---|
| `Terrain.SampleHeight` (used by `DiscBehaviour.GroundAction`, by the player's footing) | `_fieldY` |
| `TerrainData.GetInterpolatedHeight` (the heightmap's own 0..1 scale, used by `SurfaceMapper`) | `DrivingRange.NormalizedHeightFor(fieldY, pivotY, sizeY)` |
| `SurfaceMapper.GetMainTexture` (which surface a resting disc is given, so which roll rules apply) | one texture index — whatever the tee stood on before the field was built |
| `SurfaceMapper.GetTextureMix` (the same answer as a layer mix) | that one layer at weight 1, every other at 0 |

One surface is the point: a fairway that is rough where the disc lands would make a roll differ by
where it landed, which is a physics difference no tune put in.

**Nothing stands on the field.** `Terrain.drawTreesAndFoliage = false` (Canon Park hole 1's
terrain carries 20750 tree instances; `TerrainData.treeInstances`, `treePrototypes` and
`detailPrototypes` are read-only in this build, so the vegetation is switched off rather than
rewritten — and the terrain collider that carried tree and detail hits is off anyway), and every
object on `TerrainTrees`, `TerrainTree`, `Trees`, `Tree`, `Foliage`, `Grass`, `Obstacles`,
`Obstacle`, `Water`, `WaterHazard`, `Hazard` is switched off, plus every `WaterHazard` component
found. `Terrain` is deliberately not in that list — that is the ground. `Basket` and `Chains` are
not either: the hole keeps its target, so it can still be finished, and a throw into the basket is
still discarded by `FlightRecorder`, which is the honest reading of that row either way.

**No wind is the hole's weather, not a fourth wind patch.** The range ships its own
`CourseCondition` with `id driving_range_calm`, `conditionName Calm`, `windSpeed 0`, and that
condition is put in `CourseLayout.layout_dict`/`layout_list`, `CourseCondition.condition_list`/
`condition_dict`, and — when the range is played — into the three places the round keeps a
condition. The last of those is the one that flies the disc: `StarterObject.cs:104` shows the game
calling `WeatherManager.SetCourseConditions(round.GetCourseConditions(), round.GetRoundSeed())` at
round start and keeping that condition in a private field that `GetWindAtPos` samples every
physics step, so the calm is pushed there as well, with the round's own seed so nothing else about
its randomisation moves. The shipped step keeps a 0.001 m/s floor on a still hole, which is the
most any sample answers here. `Debug.NoWind` and `Debug.WindOverride` are untouched: a tune test
that wants a headwind at a flat field names one and gets it, and the field's build line says which
of the three is answering the samples.

**Nothing is out of bounds.** `OutOfBoundsManager.IsInOBAreaCheck` answers no OB area and
`IsPointInsidePlayArea` answers inside while the field is up, because a 2 km field has no edge that
matters and the borrowed scene's own OB lines would score a drive against a fairway that is not
there any more.

**Offered, not forced.** `TechDisc.DrivingRangeCourse` puts the card in the game's lists
(`layout_dict`, `layout_list`, `CourseLayout.LayoutOrder` under `CourseID` 90 — no shipped layout
holds it — `CourseManager.courseLayouts`, and `SoloConfiguration.courses` read through
`ServiceResourceManager.Instance`, which is where the offline front end reads its own list). Off,
nothing is added and no hole is touched. `Debug.DrivingRangeOnHole` is the harness's version: the
loaded hole becomes the field whatever course it belongs to, which is how a measurement run reaches
the field when the card is not the way to a tee — the solo front end is the game's own, and a mod
can ask it for a card but not insist. Both default to `false`, and `tools\mod.cmd play-normal`
writes both off. The field is rebuilt when it has gone (a hole load, a round restart) and taken
out when the scene changes: the plane destroyed, the terrain back as ground and paint, foliage
drawing again, the props that were switched off switched back, and the hole's own condition handed
back to `WeatherManager`.

## Which course the round says it is playing

A card in a list is not a hole. The hole a picked card loads is the borrowed scene's hole, so the
field is only honest when the mod can tell that the round being played is this course. That is one
question with several answers, and asking one of them is what made a picked card load Canon
unmodified. `DrivingRange.CourseReadings` holds the answers and says what each one gave;
`DrivingRangeWorld.KeepField` asks all of them and builds on any one naming the range:

| read | what it is | what it answered when the range card was played |
|---|---|---|
| `RoundProperties.layout` | the layout the round was started with | `driving_range (Driving Range)` - the reading that decides |
| `OfflineRoundManager.selectedCourseLayout` | the layout an offline round was built with | `nothing`; this round is a plain `RoundManager` |
| `SoloRoundManager.selectedCourse` | the solo entry a solo round was built with, and the layouts under it | `nothing` |
| `CourseManager.layoutToPlay` | what the loaded scene was authored to play | `Canon_gold (Gold)` - the borrowed course, whatever was picked |
| `CourseIntroduction.courseLayout` | the layout the course-introduction screen showed while it was up | `sc_blue (Blue)` - that screen carries a *tier* layout, so it names a tier rather than a course |
| the round's `CourseCondition` | the weather the round carries | `driving_range_calm at 0.0 m/s` - believed only when it is the same object as this course's own calm asset, because a shipped hole at 0 m/s is calm and is not the range |

Two rules came out of the same measurement:

* **A field is not asked again.** Once built it stands while the scene it was built in is loaded.
  A running round answers `layoutToPlay` with the course its scene was authored with, so asking a
  hole under a flying disc whether it is still the range would take the ground out from under it.
  The field is rebuilt only when its own plane has gone, and then on the same `ReadyToThrow` gate
  as the first build.
* **The field has its own retry clock.** `KeepField` used to ask `_nextTry`, the second the offer
  loop spends keeping the card in the game's lists, and while a card is offered and no field is
  built that loop runs first every second and leaves the clock spent - so the build was refused,
  once a second, forever. With `TechDisc.DrivingRangeCourse` off (the harness route,
  `Debug.DrivingRangeOnHole`) the offer loop never runs, the clock was free, and the field built -
  which is why the harness worked and the card never did. `_fieldNextTry` is its own clock now.

Silence was the other half of the report. Every path that leaves a loaded hole un-fielded now says
so once per hole, naming the scene, the player's state and what each reading answered
(`SayNotTheRange`, `SayNotBuiltYet`, `SayNothingInScene`), and the build line names what it
recognised the course from.

Measured in `_sandbox\game-full` on 2026-12-06, driving the front end with the UI driver
(`_sandbox\range-drive.sh`): pressing the range card at `CourseConditions(Clone) @(274,1152)` and
Play loads `Canon_Park` and the log reads `driving range: field built in scene Canon_Park at y 39.99
over 2000 m … The course being played is Driving Range, read from the round's own layout; what the
round says: …`, and the screen is the flat plane with `NO WIND 0.0 mph`. A Captain off the RNG-01
row landed 182.3 m (598 ft) with no penalty, its lie on the plane. Pressing **Canon Park**'s card
with the range offered leaves that hole alone and says so: `a hole is loaded in scene Canon_Park …
but the round does not say it is the range - … the round's own layout Canon_gold (Gold) …`. With
the card off and `Debug.DrivingRangeOnHole` on the field still builds, and its line now carries what
the round said as well.

## What the record says

`FlightRecorder` gained two columns, `range` (1 when the throw was made over the field) and
`range_field_y` (that height). `course` alone cannot say it: `Debug.DrivingRangeOnHole` puts the
field onto a hole of another course, so a row from a hole that merely happens to be flat must not
be read as a row from a field a course declared. The flight line says
`ground: the driving range's flat field at y …` instead of `ground: this hole's own terrain`.

## Checked without the game

`DrivingRange.cs` holds no Unity types, so the control panel and `src\TechDiscPanelCheck` compile
it and read the same course the game builds:

* `src\TechDiscPanelCheck` — 530 checks, 0 failures: the field's size, plane scale, layer name and
  colour; `PickFieldHeight`, `IsUsableHeight`, `NormalizedHeightFor`; the calm condition and
  `IsCalmCondition`; which layers are cleared and that `Terrain`, `Basket`, `Chains` are not; the
  three built-in scenes and `ChooseBase`'s preference for `Canon_Park`; base-layout matching
  (asset names, scene names, one- and two-letter names refused); `IsRangeLayout`; the readings a
  round gives - nothing is nothing, a hole that says the borrowed course everywhere is not the
  range, each single reading naming the range being enough, two naming it said as both, `Explain`
  readable in full, `IsRangeCourse`; the startup, panel, terrain, wind, cleared and stage
  sentences.
* `src\TechDiscModGui --selftest` — 242 checks, 0 failures: the panel reads and writes
  `TechDisc.DrivingRangeCourse`, `Debug.DrivingRangeOnHole` (from `[Debug]`, not `[TechDisc]`) and
  `TechDisc.DrivingRangeBaseLayout`, and each checkbox's label names the key it writes.
* `tests\TechDiscPhysics.Tests` — 70 passing; the new CSV columns are read by header, so the saved
  flights written before this course exist still parse.

## What was measured in the shipped game

`_sandbox\game-full`, IL2CPP build, config with `TechDisc.DrivingRangeCourse = true`:

```
Harmony patches applied: 24                  (18 before this course + the six ground/OB patches)
driving range: the solo course list now holds Driving Range, which is how the offline game's
  own front end reaches the card
driving range: card added as Driving Range (CourseID 90), borrowing canon_bronze's scene
  Canon_Park and its hole; its weather is Calm 0.0 m/s
driving range: driving range offered (card added); no range hole loaded yet; …
```

so the offer runs, the base selection finds `canon_bronze` and its `Canon_Park` scene, all six new
patches bind, and no exception is logged.

## The field in a loaded hole, and a round thrown on it

The field has since been built in a loaded hole and thrown on, on an unlocked desktop. The card was
not reached: this build's front end opens on the course-picker page (four course cards, one Daily
Challenge card) rather than on the main menu's SOLO row, and the card route that
`_sandbox\run-range.sh` walks did not find the Driving Range card among the pointer's entries. The
round was therefore flown the other way the course offers - `Debug.DrivingRangeOnHole = true` with
`TechDisc.DrivingRangeCourse = false`, which builds the field on whatever hole the game was playing
and leaves the card unoffered:

```
driving range: this hole's weather is Calm 0.0 m/s (it came in as Gentle Breeze at 5.0 m/s);
  WeatherManager now reports 0.0 m/s, which is what GetWindAtPos is multiplied by …
driving range: field built in scene Canon_Park at y 39.99 over 2000 m; terrain Terrain off as
  ground and paint; 3062 terrain trees and 7 detail patches off …; 1011 prop objects switched off
driving range: the loaded hole is the driving range - flat field, no wind, nothing in its way
  (scene Canon_Park); … This hole is the field because Debug.DrivingRangeOnHole is on; the course
  being played is Canon_gold.
flight telemetry: row=RNG-04 mode=game … wind: off (calm), 2077 samples taken by the flight, 2077
  answered calm, 0 answered with the named wind; ground: the driving range's flat field at y 39.99,
  no hole terrain under it; … CLEAN
```

and the row that line wrote carries `range 1` and `range_field_y 39.993`, which is what says the
throw was flown on the field and not on the hole's own ground.

Ten Captain throws followed, at 65, 70, 80, 90 and 100 mph with hyzer -15, 0 and +15, and what they
measured is in
[../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md):
the first touch within 5 m of each throw's Tech Disc flight on both numbers, worst 4.80 m of carry
and 4.08 m across. Files: `analysis\flight-comparison\data\dr-range-captain-r1.csv` (telemetry),
`dr-range-captain-r1-attitude.csv` (the disc's frame-by-frame attitude),
`flight-requests-range.csv` (the releases), `../analysis/flight-comparison/acceptance-dr-1.csv`
(the scoring).

The scratch route that got there is `_sandbox\dr-range.sh` (stage, launch, dismiss the modification
dialogs, walk whatever front-end screen is up) with `_sandbox\press-needle.sh` for one pointer step
and `_sandbox\throw-loop.sh` for the throws. Two things it learned:

* The EA anti-cheat quits the game while the pointer is still hunting the menu, so the
  `GAME MODIFICATION DETECTED` dialogs are dismissed with Enter *before* the UI driver is turned on,
  and each pointer step is read from the pointer's own log line rather than guessed at a button index.
* The field was reached on the hole the game was already playing (`Canon_Park`), so a session that
  has once been driven onto a hole can be re-run without walking the front end again.

## Limits worth knowing

* The field is a `Plane` primitive on the `Terrain` layer. The player's footing reads that layer,
  so walking works; the tee pad's own mesh is left where it was, at the field's height.
* Objects on a layer no shipped course uses are left standing, and the build line counts how many
  of the named layers this build does not have. Measured on the round above: the cleared count was
  1011, and a disc still met `Rock_Overgrown_I_LOD00`, `Concrete_fence_element_LOD0` and `Cube (67)`
  - those sit on `Default`, the layer the player, the disc and the UI live on, so switching it off
  would switch the thrower off with them. The recorder writes a row's contacts in the order they
  happened, and the field is the first entry in every row of that round, so the props were met during
  the roll and the first touch the telemetry row measures is its own. The clean flag is about a hard
  speed drop and not about what was touched, so it is the `hit[...]` list that says what a disc met -
  five of that round's seven clean rows met a prop somewhere in the roll.
* `Terrain.drawTreesAndFoliage` has no getter in this build's metadata, so leaving the range hands
  back "foliage drawn" rather than the value the course had.
* A round started before the field was built keeps the weather it started with until the field is
  applied; the field pushes its calm into `WeatherManager` when it is built, which is the write
  that actually stills the air.
* The card borrows one hole: par, pin variants and the basket are that hole's, so the range is a
  field with a target on it rather than a 18-hole course.
