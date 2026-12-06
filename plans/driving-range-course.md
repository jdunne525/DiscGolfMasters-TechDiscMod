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

## What the record says

`FlightRecorder` gained two columns, `range` (1 when the throw was made over the field) and
`range_field_y` (that height). `course` alone cannot say it: `Debug.DrivingRangeOnHole` puts the
field onto a hole of another course, so a row from a hole that merely happens to be flat must not
be read as a row from a field a course declared. The flight line says
`ground: the driving range's flat field at y …` instead of `ground: this hole's own terrain`.

## Checked without the game

`DrivingRange.cs` holds no Unity types, so the control panel and `src\TechDiscPanelCheck` compile
it and read the same course the game builds:

* `src\TechDiscPanelCheck` — 484 checks, 0 failures: the field's size, plane scale, layer name and
  colour; `PickFieldHeight`, `IsUsableHeight`, `NormalizedHeightFor`; the calm condition and
  `IsCalmCondition`; which layers are cleared and that `Terrain`, `Basket`, `Chains` are not; the
  three built-in scenes and `ChooseBase`'s preference for `Canon_Park`; base-layout matching
  (asset names, scene names, one- and two-letter names refused); `IsRangeLayout`; the startup,
  panel, terrain, wind, cleared and stage sentences.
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
patches bind, and no exception is logged. **The field itself was not yet observed in a loaded
hole**: the walk from the menu stopped at the EA build's modal `GAME MODIFICATION DETECTED`
dialog, whose OK button logs `is not clickable right now` under the UI driver and whose Enter
dismissal needs the window foreground — this session's foreground window was `Idle`, i.e. no
window at all. Re-run it with `_sandbox\run-range.sh DR-range card row` on an unlocked desktop and
read the lines it prints: `driving range: field built in scene Canon_Park at y … over 2000 m …`
and then `flight telemetry: row=…` with `range=1`.

## Limits worth knowing

* The field is a `Plane` primitive on the `Terrain` layer. The player's footing reads that layer,
  so walking works; the tee pad's own mesh is left where it was, at the field's height.
* Objects on a layer no shipped course uses are left standing, and the build line counts how many
  of the named layers this build does not have.
* `Terrain.drawTreesAndFoliage` has no getter in this build's metadata, so leaving the range hands
  back "foliage drawn" rather than the value the course had.
* A round started before the field was built keeps the weather it started with until the field is
  applied; the field pushes its calm into `WeatherManager` when it is built, which is the write
  that actually stills the air.
* The card borrows one hole: par, pin variants and the basket are that hole's, so the range is a
  field with a target on it rather than a 18-hole course.
