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
terrain is then switched off three ways: its collider off as ground, `drawTreesAndFoliage` off as
foliage, and the **`Terrain` component itself off** as paint. That last one is the step an earlier
build of this course was missing: a terrain's surface is not a `Renderer` in the hierarchy — it is
drawn by the component — so hiding the renderers under the terrain object hid nothing and the
hillside kept painting itself through the plane laid over it. The component is switched off rather
than its object deactivated, because `DiscBehaviour` looks a `Terrain` up to decide grounding and a
disc with no terrain at all has nothing to ask; the `SampleHeight` patch answers the ask with the
plane. In its place: a Unity `Plane` primitive on the `Terrain` layer,
`DrivingRange.FieldSpanM = 3000` m across centred on the tee at that one height (scale 300, since
the primitive is 10 m at scale 1), named `DrivingRange.FieldObjectName` so the clearing rule below
can recognise the plane it made.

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

The plane's own paint is drawn here rather than borrowed. Measured, the only material in the
shipped course scene whose name says ground is the tee pad's `M_Teepad_Grass`, and its texture is
the wooden deck the tee is built from: painting the plane with it striped 3 km of boardwalk, and
tiling it 300 times made 10 m squares that read as a checkerboard. `FieldMaterialWords` still
looks for a course material — `fairway`, `field`, `lawn`, `meadow`, `turf`, `grass` — with
`FieldMaterialRejects` passing over anything whose name says `tee`, `pad`, `wood`, `deck`, `rock`,
`water` or the like, and the candidates it found are named in the build line so the choice can be
read rather than guessed. With nothing fit to borrow, `DrivingRangeWorld.FieldTexture` draws an
8 px texture of two greens, tiled so a stripe is `FieldStripeM = 8` m across — the mown lines a
range is kept with, and something for a drive to judge its roll against. The plane is made matte
(`FieldSmoothness = 0`, metallic and specular off): at URP Lit's own smoothness a 3 km plane mirrors
the sky, and measured, the cloud deck showed as pale lines drawn across the field and the horizon
had no ground in it.

**Nothing stands in the play area.** `Terrain.drawTreesAndFoliage = false` (Canon Park hole 1's
terrain carries 20750 tree instances; `TerrainData.treeInstances`, `treePrototypes` and
`detailPrototypes` are read-only in this build, so the vegetation is switched off rather than
rewritten — and the terrain collider that carried tree and detail hits is off anyway), and
everything else that could stand in a disc's way is switched off by `DrivingRange.Decide`.

A list of layer names is what an earlier build cleared by, and it is what left a swingset, a river
and rocks standing on the field. Read root by root out of the loaded `Canon_Park` — the harness key
`Debug.RangeWorldProbe` dumps one line per root object, its layer, its renderer and collider counts,
its distance from the tee and its components — Canon Park's scenery is on `Default`, the layer the
player and the disc are on, under roots named `BasketBall`, `Rocks/Cliffs`, `Water`, `Park Stuff`,
`Curb`, `TreeColliders` and a thousand-odd renderers and colliders under `Course Manager`. Switching
`Default` off would switch the thrower off with the scenery, and a list of those names would be a
guess about the next course. So the rule answers what an object *is*, measured by
`DrivingRangeWorld.Measure` — how much it draws, how much it blocks, how near the nearest of those
comes to the tee-to-target line, and what components hang on it:

| the node | kept | because |
|---|---|---|
| the field's own plane | its subtree | the field cannot clear itself |
| its name says basket, chain, tee pad or pin | its subtree | the hole needs its target; whole words only, because `BasketBall` is Canon Park's basketball court and a substring match on `basket` kept its backboard and fence |
| an `ActorComponents` component on the node — `PlayerBehaviour`, `DiscBehaviour`, `BasketBehaviour`, `ChainManager`, `TeePadBehaviour`, … | its subtree | the player's body, the disc, the basket's cage and chains, the tee pad |
| only interface pixels below it | its subtree | the game's HUD is not scenery |
| draws nothing and blocks nothing | itself | a node with nothing in it is not in anybody's way |
| a `LogicComponents` component on the node — `CourseManager`, `HoleSettings`, `WeatherManager`, … | itself, children judged one by one | `Course Manager` holds this course's plane *and* the borrowed hole's tee pads, baskets and a fairway's worth of props, so keeping its subtree keeps the props |
| an actor somewhere below it and nothing on it | itself, children judged one by one | same reason: `StarterObject` holds the player, and its other children are scenery |
| its nearest point more than `ClearRadiusM = 500` m from the line | its subtree | that is background — the shipped skyline and the far ridge stay standing |
| anything else inside the play area | switched off, with everything under it | a mesh or a collider in a disc's way |

The line the distance is measured against is the tee to where the target has been put, worked out
before anything moves, and it is thickened by `ClearRadiusM` so a drive and a hook and a roll are
all inside it. `ClearPlayArea` walks the loaded course scene's roots — not the menu and HUD scenes,
which is how the game's own canvases are left alone — and an object the hole shipped switched off is
left switched off, because that is not the field's doing.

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

**The target is a thousand metres out.** A borrowed par-3's basket sits 90 m from its tee, which is
two throws and an end — not a range. `MoveTargetFar` puts `hole.ActiveBasket` at
`DrivingRange.TargetDistanceM = 1000` m from the tee, down the line the hole already throws at (a
basket on its own tee gives no direction, and then it is straight ahead), and moves only that
transform: the chains, the flag and the completion trigger are its children, so they go with it and
the hole can still be finished. The game reads a hole's distance from the lie to the basket
(`PlayerBehaviour.GetLieDistanceToBasket`), so the number on the screen moves with the basket rather
than disagreeing with where it stands — measured, `3274 FT` on the tee and `2024 FT` four throws
later, and each throw's lie at the field's own height. `CourseLengthM` says 1000 m to match. The
basket's original position is kept and handed back with everything else when the field is taken out.

**Nothing is out of bounds.** `OutOfBoundsManager.IsInOBAreaCheck` answers no OB area and
`IsPointInsidePlayArea` answers inside while the field is up, because a 3 km field has no edge that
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

* `src\TechDiscPanelCheck` — 644 checks, 0 failures: the field's size, plane scale, layer name and
  colour, and the paint drawn for it (`FieldTextureTilingFor`, the two stripe greens,
  `FieldSmoothness`); `PickFieldHeight`, `IsUsableHeight`, `NormalizedHeightFor`; the calm condition
  and `IsCalmCondition`; the play area (`DistanceToSegmentM`, `InsidePlayArea` at the ends and the
  sides of the line), `TargetPositionFor` down the hole's own line and the target's distance in feet;
  `IsTargetName` keeping `Pin 2`, `Chains` and `TeePad_Bronze` and refusing `Pine Tree`, `Spine
  Marker` and `BasketBall`; `Decide` over hand-built `WorldNode`s — actor keeps its subtree, a group
  holding an actor below keeps itself while its children are judged, interface pixels stay, a node
  that draws and blocks nothing stays, background outside the radius stays, scenery inside it goes,
  the field's own plane keeps itself — and `ReasonFor` in the words the log prints; the three
  built-in scenes and `ChooseBase`'s preference for `Canon_Park`; base-layout matching
  (asset names, scene names, one- and two-letter names refused); `IsRangeLayout`; the readings a
  round gives - nothing is nothing, a hole that says the borrowed course everywhere is not the
  range, each single reading naming the range being enough, two naming it said as both, `Explain`
  readable in full, `IsRangeCourse`; the startup, panel, terrain, wind, cleared and stage
  sentences.
* `src\TechDiscModGui --selftest` — 284 checks, 0 failures: the panel reads and writes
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

*(This section is the first build of the field, quoted as it measured. The clearing rule and the
target distance it describes were then found not to hold in the shipped game - the round after it,
"The field cleared by what an object is, measured again", is the one that says what stands now.)*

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

## The field cleared by what an object is, measured again

The report that opened this round of work was that the field was not a field: the hillside still
showed through the plane, a swingset, a river and rocks still stood on it, and the basket was still
197 ft away. All four were measured again on 2026-12-07 in `_sandbox\game-full`, driven onto Canon
Park hole 1 by `_sandbox\dr-range3.sh` (launch, dismiss the modification dialogs, the CANON PARK
card at `CourseLayoutRoot/CourseConditions(Clone) @(274,775)`, the tee page's PLAY), with
`Debug.DrivingRangeOnHole = true`:

```
driving range: field built in scene Canon_Park at y 39.99 over 3000 m; terrain Terrain off as
  ground, as foliage and as paint; 3062 terrain trees and 7 detail patches gone with it; 92 objects
  switched off out of 122 read, and 7 objects that still draw something stayed: 'Course Manager'
  (the round's own logic (CourseManager)); 'Hole1' (the round's own logic (HoleSettings));
  'Tee 1 Gold' (a part of the hole you play (TeePadBehaviour)); 'Basket (2)' (the target or the tee
  pad, by its name); 'StarterObject', 'PlayerContainer' (the group its baskets and tee pads sit in,
  whose own children were judged one by one); 'Player(Clone)' (a part of the hole you play
  (PlayerBehaviour)) … the basket put 1000 m (3281 ft) out; … field material mown stripes of fairway
  green, one stripe every 8 m, matte, on Universal Render Pipeline/Lit
driving range: the basket is 1000 m (3281 ft) from the tee, at y 40.00 over a field at y 39.99 …
```

The screen is one flat green field to the horizon with nothing on it, `NO WIND 0.0 mph`, and the HUD
reads `3274 FT`. Four throws of the game's own physics then flew down it — 99.2 m, 95.3 m, 99.3 m,
99.8 m, `penalized=False`, no `Exception` in the game's own `-logFile` — and after each one the game
moved the player to its own lie at `y 40.0`, the field's own height, with the marker reading the
basket: 2963 ft after the first, 2024 ft after the fourth. That is what says the field is ground the
game stands on and the hole keeps going rather than ending after two throws.

Three things this round learned, each written into the code rather than into a workaround:

* A terrain is drawn by its component, not by renderers under it, so `Terrain.enabled = false` is
  the switch that takes the hillside out. Hiding its renderers hid nothing.
* `Default` is where a course keeps its scenery, so clearing is by what an object carries and what
  it draws, and by how near it comes to the line being thrown down — never by layer name.
* A borrowed ground material is not a safe assumption: the only ground-named material in the scene
  was the tee pad's wooden deck, so the field's paint is drawn by the plugin and the materials that
  were found are named in the log.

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
* The tee pad and its sign stay, at the field's height, because they are the tee pad the player
  throws from - `TeePadBehaviour` is an actor the rule keeps. The fence the borrowed hole put beside
  its tee goes, and so does everything else inside the play area that is not the player, the disc,
  the basket or the tee.
* What is outside `ClearRadiusM` stays standing on purpose: the shipped skyline, the far ridge and
  the course's distant furniture are the background a range is looked at through. A disc that
  somehow reaches one of them meets it, and the recorder's `hit[...]` list is what says so - the
  clean flag is about a hard speed drop and not about what was touched.
* `Decide` keeps a node that draws and blocks nothing, which leaves empty groups standing. They are
  invisible and hold nothing a disc can meet; clearing them would mean clearing the parent of an
  actor that has not been found yet.
* `Terrain.drawTreesAndFoliage` has no getter in this build's metadata, so leaving the range hands
  back "foliage drawn" rather than the value the course had.
* A round started before the field was built keeps the weather it started with until the field is
  applied; the field pushes its calm into `WeatherManager` when it is built, which is the write
  that actually stills the air.
* The card borrows one hole: par and pin variants are that hole's, and its basket is moved out to
  `TargetDistanceM`, so the range is a field with one distant target on it rather than a 18-hole
  course. Par stays 3 because a range is not scored, and `CourseLengthM` says the 1000 m the basket
  was put at.
