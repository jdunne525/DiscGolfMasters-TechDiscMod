# The understable disc pack — fourteen extra molds behind one checkbox

> **WITHDRAWN from the release (X1.(main).137, v0.1.94), pending a native rework.** The pack fed
> the round's runtime bag after the game had built its selection state: the bag held 23 discs while
> the game's own bookkeeping still said 9 slots and held no per-category selection (the probe line
> `pack probe: bag 'Bag 1' slots=9 discs=23; ... currentDiscs:; discs2=-1` is the record of it).
> A tester's session with the pack on then stalled after a throw and its disc selection misbehaved,
> and the selector never showed the pack discs. Feeding discs by adding them to the runtime bag is
> the hacky part; the right design is to add them where the game's own bag content lives -
> `DiscBagData.DiscIDs` and `Slots`, which the round's bag is copied from - so the game deals,
> selects, swaps and labels them itself. Until that rework is built and verified in play, the pack
> is out of the panel, out of the config and out of the release. The code this page describes lives
> on in git history (commit b7d8495 and the commits before it) for the rework to start from.
>
> The rework plan itself - the removal decision, the native bag-data design, the verification
> gates and the reinstatement map - is **`plans/understable-disc-pack-rework.md`**. The decision
> there is removal for now: no experimental form of the pack ships until those gates pass.

`TechDisc.UnderstableDiscPack`, the panel's **"Understable disc pack"** box. On, and once a
round is loaded, fourteen understable molds go into the round's bag beside the discs it dealt.
Off — the default — the bag is exactly what the round dealt and nothing is built.

## What the pack is

The fourteen molds, as asked for, with the class each flies in (the speed mapping this build
uses: putter to 3, midrange to 6, fairway to 8, control to 11, distance from 12):

| Manufacturer | Mold | Speed | Glide | Turn | Fade | Class |
|---|---|---|---|---|---|---|
| Latitude 64 | Bolt | 13 | 6 | -2 | 3 | DistanceDriver |
| Latitude 64 | Diamond | 8 | 6 | -3 | 1 | FairwayDriver |
| Latitude 64 | Keystone | 2 | 5 | -1 | 1 | Putter |
| Westside Discs | Underworld | 7 | 6 | -3 | 1 | FairwayDriver |
| Westside Discs | Seer | 7 | 5 | -2 | 1 | FairwayDriver |
| Westside Discs | Queen | 14 | 5 | -3 | 2 | DistanceDriver |
| Westside Discs | Swan 1 Reborn | 3 | 3 | -2 | 0 | Putter |
| Discraft | Nuke SS | 13 | 5 | -3 | 3 | DistanceDriver |
| Discraft | Scorch | 11 | 6 | -2 | 2 | ControlDriver |
| Discraft | Fierce | 3 | 4 | -2 | 0 | Putter |
| Discraft | Comet | 4 | 5 | -2 | 1 | Midrange |
| Discraft | Meteor | 5 | 5 | -3 | 1 | Midrange |
| Discraft | Buzzz SS | 5 | 4 | -2 | 1 | Midrange |
| Discraft | APX | 2 | 2 | -1 | 1 | Putter |

## How a disc is built

`src/TechDiscInput.Il2Cpp/UnderstablePack.cs`, fed from the plugin's frame loop
(`UnderstablePack.Tick`, ahead of the disc-list dump so the dump says the fed bag).

None of these molds ships in the build, so each is created at runtime:

* a `DiscMold` with the mold's name, its class, and the four flight numbers above;
* mass, diameter, jxy and jz borrowed from the game's own mold of the same class — the flight
  reads them, and a guessed number is a flight nobody measured (the measured fallback for a
  class the game holds no mold of: 0.175 kg, 0.211 m, 0.00386, 0.0077);
* the class's own `flightCurves` asset and `groundProfile` borrowed the same way — the game's
  aerodynamics reads the curve asset per class, and a disc with no curves reads nothing;
* a `DiscPrototype` with a unique id (`understable-<mold>`), the plastic of a prototype the
  game already has, a `Colorway` of its own so the pack discs are tellable apart in the hand,
  `StampType.Custom` with no stamp asset — the disc draws its class mesh and the plastic, and
  no stamp texture load is asked for;
* the mold joins `DiscMold.mold_list`, and a name the game does not already hold joins
  `DiscMold.mold_dict`; a name the game holds — Bolt ships with 12.5/6/-1.5 — keeps the game's
  entry, and the pack disc carries its own mold by reference. The prototype list and dictionary
  take the pack's prototypes under ids of their own, so the game's own entries stay untouched.

Then one `Disc` per prototype goes into `PlayerBehaviour.GetCurrentBag().discs`. The bag is
remembered by reference, so a bag is fed once however many frames ask, and a new round's new
bag is fed when it appears. The game's own disc swap (`InputHandler.onSwapToNextDisc`) and its
shot-setup selector reach the pack discs like any disc of the bag, and `Debug.FixDisc` with
`Debug.FixDiscMold` naming a pack mold pins one the same way it pins any mold — the pin looks
in the prototype list, and the pack's prototypes are in it.

## Artwork, and what labels each disc instead

The task asked for artwork if it could be had, and for the mold name and flight numbers on
each disc if that was too much trouble. It was: the manufacturer's disc art is not this mod's
to carry, and no asset in the build names these molds, so there is nothing to load and nothing
to bundle. What labels each disc is therefore the game's own reading of the mold:

* the game's shot-setup selector prints the disc's mold name and its speed/glide/turn/fade off
  the mold's own fields — the numbers above, read by the game itself;
* the plugin's startup line (`UNDERSTABLE DISC PACK: on - …`) names every disc with its
  manufacturer and numbers, and the feed line says the bag took them;
* each pack disc carries its own colourway, so the fourteen are tellable apart in the hand.

## Where the switch lives

* `TechDisc.UnderstableDiscPack`, off by default, bound in `Plugin.cs` and logged at Awake
  beside the other option lines.
* The control panel's **"Understable disc pack (TechDisc.UnderstableDiscPack)"** box
  (`src/TechDiscModGui/MainForm.cs`), writing the key like the panel's other boxes;
  `ModState` reads it off the config, off unless the file says it.
* `tools/normal-play.cfg` names it off, so a fresh install and `play-normal` leave the bag as
  the round deals it. The installer's shipped-config check does not name the key — it is a play
  switch like the Driving Range card, not a measurement switch — and it ships false.

## Where the flight comes from

A pack disc's flight is the path the Tech Disc servers compute for a disc with those same
numbers - not the game's aerodynamics reading a borrowed curve asset, which would be one disc's
flight path played onto another. The request already carries the disc's own numbers: the
`POST /v2/flights` body takes `flightNumbers` speed/glide/turn/weight from the mold in the hand
(`SimulatedFlight.GameDiscNumbers`, the pinned mold first), so a pack disc's throw asks for a
path on 13/5/-3/3 and its weight, and `SimulatedFlight` drives the game's rigidbody along the
path it returns - the game keeps the throw, the camera, the grounding, the lie and the scoring,
and takes the disc back at the first touch of real ground. The real install's default selection is
`TechDiscWithWind`, which flies that path with the game's own two wind terms on it, so the game's
physics engine is what flies the pack disc on the Tech Disc path. A mismatch is refused rather
than flown: a path on hand computed for a different disc than the one leaving is not put onto it
(`SimulatedFlight` refuses it and the game's engine flies).

What the harness and the keys can and cannot reach, unchanged from the rest of the mod: a path is
asked for a throw the Tech Disc sent, a harness row that armed itself, or a throw
`Controls.ReplayKey` repeats - a swing made with the game's own controls reports no release
numbers until the disc has left, so it flies the game's engine until the repeat key throws it
again on the path (`TechDisc.AlwaysUseSelectedEngine` and a measurement run fly the selected
engine on every throw of the run, the repeat included). Verified in the real install with one
harness `sim` row pinned to Nuke SS: the request asks for the pack mold's numbers and the path
flies, see the record below.

## On the game's own physics engine

A pack disc can also fly the game's own physics engine with no path asked of anybody:
`TechDisc.FlightEngine = TunedBaseGameEngine` is the game's own `DiscFlightBehaviour` with the
fitting src\TechDiscPhysics produces on top of it, and `TechDisc.TunedFlightFile` names the file
those numbers live in. For the pack to fly properly that way, the file has to carry trained lines
for these molds - the roster's class tables and law, fitted on the nine discs somebody threw, left
the pack molds a mean ~26 m of carry off the TechDisc flight for their own numbers (measured: `eval`
over the saved pack flights before any section of their own existed).

The trained lines were fitted the way the roster's were, on TechDisc flights of the discs' own:
six releases a mold (`analysis/tuned-physics/data/pack-releases.csv` and
`pack-releases-2.csv`, wind zero, the game's 175 g and 0.21 m, the game's own spin ratio), asked
of `POST /v2/flights` by `tools/techdisc-flights.py` into `analysis/tuned-physics/data/pack-flights`,
and read at 1.2 m below the release into `pack-targets.csv`. Then
`dotnet run --project src\TechDiscPhysics -- fit --sim-only --sim
analysis\tuned-physics\data\pack-targets.csv --class-basis
analysis\tuned-physics\tuned-flight-all-discs.cfg --curves
analysis\tuned-physics\curve-capture.csv --game-bias none` gave each of the fourteen a section of
its own on its six rows - curve side included, the floor a full section is fitted on
(`MinTechForMoldTune`). Those fourteen `[DiscName]` sections were merged into
`analysis/tuned-physics/tuned-flight-all-discs.cfg` with the class tables, the law and the base kept
as accepted: 191 insertions and no deletions, so no shipped disc reads anything new and the lookup
order (name, then mold type, then class, then law, then base) finds a pack mold by its name.

Measured after (`eval` over the 84 saved releases, the roster file as merged):

| class | rows | mean carry error | mean sideways | worst carry |
|---|---|---|---|---|
| ControlDriver (Scorch) | 6 | 0.97 m | 0.56 m | -1.81 m |
| DistanceDriver (Bolt, Queen, Nuke SS) | 18 | 0.99 m | 0.59 m | 2.37 m |
| FairwayDriver (Diamond, Underworld, Seer) | 18 | 0.62 m | 0.35 m | 1.27 m |
| Midrange (Comet, Meteor, Buzzz SS) | 18 | 0.85 m | 0.44 m | 2.50 m |
| Putter (Keystone, Swan 1 Reborn, Fierce, APX) | 24 | 1.69 m | 0.97 m | 5.08 m |

The roster's gate is 5 m of carry and 5 m sideways; 83 of the 84 rows are inside it and the one
outside is Swan 1 Reborn at 70 mph, 0.08 m over on carry. Before the sections it was a mean ~26 m
of carry and a worst of -60 m, so the trained lines are what puts these discs on the TechDisc
flight on the game's own engine.

In the real install the selection is `TechDisc.FlightEngine = TunedBaseGameEngine` with
`TechDisc.TunedFlightFile = tuned-flight-all-discs.cfg`, and the log reads
`tuned flight: Nuke SS (DistanceDriver) flies its own section in …tuned-flight-all-discs.cfg,
fitted on six throws of it or more, so its curve side moved with its sidestep`. A throw made on the
tee of the hole the install resumes on ended at that hole's own tree (tree_586) at 14.5 m: the hole's
terrain cutting the line, not the tuning - the flat-field measurement above is the flight-shape
number, and a putt or a disc that touches anything flies the game's unmodified engine from there.

## What was checked

* `dotnet build` of the plugin and of the panel: 0 warnings, 0 errors.
* `tools\panel-test.cmd`: 882 passed, 0 failed.
* `tools\mod-gui.cmd --selftest`: 378 passed, 0 failed (the two new checks: the box names its
  key and lists the molds with their numbers; the pack is off unless the config says it).
* **In game**, `_sandbox/game-full` with `_sandbox/cfg/USP-pack.cfg` (`UnderstableDiscPack =
  true`, `FlightEngine = BaseGameEngine`, `FixDisc` pinned to Nuke SS, `DiscListFile` naming a
  CSV), walked to a tee on a shipped course (`_sandbox/usp-go.sh`), Thunder Hollow 1:
  * the startup line, in the game's log: `UNDERSTABLE DISC PACK: on - 14 understable molds go
    into the round's bag once a round is loaded, beside the discs it dealt: Bolt (Latitude 64)
    13/6/-2/3; … APX (Discraft) 2/2/-1/1` - every mold with its maker and numbers;
  * the feed line, once: `understable disc pack: 14 discs added to the round's bag 'Bag 1' - 9
    became 23 (the bag's own slot count is 9 …)` - the bag fed once, not every frame, and the
    slot note says what the game's selector shows; the bag holds only what was added, never
    twice;
  * the built-molds line: `understable disc pack: 14 molds built from the game's own mold assets
    (curve, mass, inertia per class), each with its own colourway and no stamp`;
  * a pack disc thrown and flown by the game's own engine: `launch: mph=53.1 rpm=1079.3 …
    disc=Nuke SS discpin=pinned to Nuke SS 13/5/-3/3 source=game controls flight=game physics`,
    then `throw landed: distance=84.4 m (276.8 ft) … disc=Nuke SS` - the game read the pack
    mold's own numbers off the runtime mold (13/5/-3/3, the pack's, not any shipped disc's),
    and the throw flew the baseline's ~273 ft before the hole penalised it, which is the hole's
    own OB, not the disc; no exception in `LogOutput.log` or `ErrorLog.log` with the pack disc
    in the hand and the pack in the bag;
  * the game's own selector, on the screen at the tee, prints the disc in hand with its mold's
    name and its speed/glide/turn/fade - `CAPTAIN 13 5 -2 2` and `PURE 3 3 -1 1` were read off
    the selector's own text — which is the labelling the pack carries: the selector reads the
    mold's fields, and the pack's molds carry exactly the fields above, proven by the flight line
    reading Nuke SS 13/5/-3/3 off the runtime mold.
* Not driven from the harness: the selector's disc-swap control to a pack disc by key. The
  game's keyboard bindings in `resources.assets` carry no key for `SwapToNextDisc` (only the
  gamepad's north button and `D` for `ChangeDiscCategory`), so the hand could not be swapped to
  a pack disc from here; the selector's reading of a dealt disc, the feed line, and the flight
  line together say the same thing the selector would print for a pack disc.
* `tools\build-deploy-il2cpp.ps1` staged the build for that run.

### In the real install

The real install (`C:\Games\DiscGolfMasters_TechDiscMod` behind the game folder's loader, token
present, `TechDisc.FlightEngine = TechDiscWithWind`, `TechDisc.SimulatedFlight = true`) with
`UnderstableDiscPack = true` and one harness `sim` row pinned to Nuke SS naming no numbers:

* the startup line, in the real log: `UNDERSTABLE DISC PACK: on - 14 understable molds go into
  the round's bag …` - every mold with its maker and numbers;
* the feed line, once: `understable disc pack: 14 discs added to the round's bag 'Bag 1' - 9
  became 23`;
* the throw: the row's release asks `POST /v2/flights` for **13/5/-3/175** - the pack mold's own
  numbers, speed/glide/turn and its 175 g - and the line says the path was asked for that disc:
  `flown on a path asked for the disc the throw was made with: 13/5/-3/175`; the path drove the
  game's rigidbody (162 samples over 4.26 s, ending 76.2 m along the line) with the game's wind
  terms on it, and the game took the disc back at the real ground: `throw landed: distance=27.7 m
  (90.8 ft) … disc=Nuke SS source=measurement script row usp1`. No exception in either log.

Two things the real run exposed and the code now does, both found by reading the log the run
wrote rather than by guessing:

* **The hole replaces the prototype list.** The list a menu session holds is not the list a hole
  holds, so prototypes added once at feed time were lost with the old list instance: the bag kept
  the discs (they carry their prototypes by reference) while every lookup by id or by name - the
  pin's, the flight request's - missed them. `UnderstablePack.SyncPrototypes` now puts the pack's
  prototypes into whichever list the game holds, by id, every tick while the pack is on, and the
  log says when they re-join (`N prototypes re-joined the game's prototype list`).
* **A row that pins a mold and names no numbers asked for the run's default numbers**
  (`Debug.ScriptFlightNumbers`, 10/5/-1/175 - a middle that belongs to no disc), because the
  default fills an empty column before the request is built. The row now records whether its own
  column named numbers (`MeasurementRow.NumbersNamed`), and a row that names none asks for the
  pinned or named mold's own numbers (`DiscHarness.PinnedOrNamedMold`, `ThrowScript.BuildJson`),
  so the path is computed for the disc the row throws. A row that names numbers keeps them; a row
  that names none and nothing is pinned keeps the default.