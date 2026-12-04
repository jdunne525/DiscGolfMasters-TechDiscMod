# Explorer on Minoka Springs YELLOW 1 - the same comparison, on an open field

The measurement harness of `../README.md`, run again with a different disc and a hole with room
in it: the **Explorer** fairway driver off the **YELLOW** tee of **Minoka Springs hole 1**.
Nothing outside this folder changed - `../flight-comparison-report.md` and the Captain/Bronze
rows are the run this one is compared against, and they are untouched.

`flight-comparison-explorer.md` is the report, `per-condition-explorer.csv` the same table in
machine-readable form.

## The disc, the hole, the pin

`Debug.FixDisc = true`, `Debug.FixDiscMold = Explorer`. The plugin's startup line said:

```
DISC: pinned to the mold named 'Explorer' - ... (Debug.FixDisc)
discpin=pinned to Explorer 7/5/0/2
```

so speed/glide/turn/fade are 7/5/0/2, `mold_type=FairwayDriver`, and a telemetry row's
`mold_mass_kg` is 0.175 → **175 g**. What goes to the simulator is speed/glide/turn/**weight**,
so both `matrix.py --numbers` and `Debug.ScriptFlightNumbers` are `7/5/0/175`.

One pilot row (`rows-pilot-explorer.csv`, telemetry `../data/explorer-pilot.csv`) answered the
hole: `course=Yellow`, `hole=1`, `pin=Default`, and its `aim_azimuth_deg=-53.194` is the pad's
own aim that every `aimOffsetDeg` below is measured from. Every later session ran with
`EXPECT_COURSE=Yellow`. The pilot's throw itself was discarded - it came down on a rock and took
a penalty - which is the first thing the run learned about this tee.

## The aim: +136 deg, chosen from a 10-throw sweep

`rows-aim-explorer.csv` (7 throws) and `rows-aim2-explorer.csv` (3 more) threw the baseline
release one step at a time to the thrower's right, with `--max-retries 0` so each aim answered
for itself. Telemetry `../data/aim-explorer.csv` and `../data/aim2-explorer.csv`:

| aim offset | aim azimuth | what happened | carry m | across m |
|---|---|---|---|---|
| +100 | 47.2 | hit `TerrainTrees:HardCollider`, 4 foliage, 5.7 m of flight | 5.7 | +10.7 |
| +106 | 52.7 | **penalized**, 3 foliage | 83.9 | -15.6 |
| +112 | 58.8 | hit `TerrainTrees:Collider`, **penalized** | 83.7 | -15.3 |
| +118 | 64.9 | **penalized**, 1 foliage | 83.5 | -15.1 |
| +124 | 71.2 | **penalized**, no contact | 83.2 | -14.6 |
| **+130** | 77.0 | clean, 0 foliage, no penalty | 83.05 | -14.4 |
| **+136** | 82.6 | clean, 0 foliage, no penalty | 83.05 | -14.4 |
| +142 | 88.9 | clean, 0 foliage, no penalty | 82.9 | -14.2 |
| +148 | 94.5 | clean, 0 foliage, no penalty | 82.6 | -13.9 |
| +154 | 100.4 | 15 foliage hits - the woods begin here | 59.0 | -7.9 |

The open band is **+130 to +148**: left of it the same throw, flying the same 83 m, lands out of
bounds (the game's own `was_penalized`), right of it lands in trees. Screenshots of the +130 and
+136 landings show fairway with a shelter ahead and trees along the right edge; those shots are
scratch files in `%TEMP%\dgmshots\`, not in git.

**Chosen aim `+136` (aim azimuth 82.553 deg).** `+130` and `+136` tie on the criterion the task
set - both clean, no `TerrainTrees`/`Obstacles` hit, zero foliage contacts, `was_penalized=0`,
and the same `touch_carry` of 83.053 m - so the tie went to margin rather than to the centimetre:
the aim one step left of `+130` was penalized, which puts the out-of-bounds edge between them,
while the trees only start four steps right of `+136`. `+136` therefore keeps ~6 deg of air on
the side where the hyzer-heavy and high-launch conditions fade to, and ~16 deg on the side where
the fast and anhyzer ones turn to. `+142` and `+148` were also clean but sit closer to the trees,
and their carry is 0.2-0.4 m shorter.

## Sessions, in the order they ran

1. **pilot** - `M-explorer-pilot.cfg` → `../data/explorer-pilot.csv` (course/hole/pin, mold numbers).
2. **aim sweep** - `M-aim-explorer.cfg`, `M-aim2-explorer.cfg`, `MAXR=0` (the table above).
3. **the matrix** - `matrix.py --numbers 7/5/0/175 --aim 136 --repeats 3 --out .` wrote
   `matrix.json`, `rows-game.csv` (27 rows) and `rows-sim.csv`; the game session ran it with
   `M-game-explorer.cfg`, `MAXR=3`, `MAXT=40`, `EXPECT_COURSE=Yellow` →
   `../data/game-physics-explorer-minoka.csv`. 24 of the 27 came back clean; `S70`'s three flew
   122 m and every one was penalized.
4. **S70 fill** - `rows-fill-s70-explorer.csv` (3 throws at +130, +124, +142, same telemetry
   file). Only `S70-fill3` at **+142** was clean: 110.9 m carry, 6 foliage brushes.
5. **the simulated side** - `sim-rows.py --per-condition 1` wrote `rows-sim-explorer.csv` (9
   rows, one kept game throw each) and `M-sim-explorer.cfg` (`SimulatedFlight=true`) flew them →
   `../data/simulated-path-explorer.csv`. `rows-sim.csv` from `matrix.py` is unused: the sim side
   wants one row per condition, not three.

`M-*-explorer.cfg` are the scratch configs (in `_sandbox/cfg/`, which is gitignored) built from
`../../_sandbox/cfg/M-game.cfg` and `M-sim.cfg` with the keys the task named - `NoWind=true`,
`RecordFlight=true`, `FixDisc=true`, `FixDiscMold=Explorer`, `MaxFoliageHits=8`,
`RestartHoleAfterThrowSec=8`, `RestartIfThrowStallsSec=45`, `EnableUIDriver=true`,
`SessionTag=game-explorer-minoka` / `sim-explorer-minoka`, `ScriptFlightNumbers=7/5/0/175`, and
the two paths in forward slashes.

`run-measure-minoka.sh` is a copy of `../run-measure.sh` with only the menu walk changed: this
build boots to a PLAY tab whose buttons are the course cards under
`CourseIntroduction/.../CourseLayoutRoot/CourseConditions(Clone)`, so the card is pressed by its
pointer text (`CARD=...`) and then the on-screen `SoloMode-Root/.../PlayButton_OnScreenUIKeyButton`;
`run-measure.sh` itself is untouched and still looks for the older front end. It takes
`ROWFILE`, `TELE`, `MAXR`, `CARD` and `EXPECT_COURSE` from the environment and otherwise judges
every throw with the same `../after-throw.py`.

## One harness quirk this aim exposed

`../after-throw.py` turns a retried throw's line a few degrees with
`aimOffsetDeg = source row's aim + turn`, then clamps with `MAX_OFFSET = 16`, which is written as
a bound on the aim itself, not on the turn. Every run before this one threw at aims near 0, so
the clamp never bit. At `+136` it rewrote the three `S70` retries to `aim_offset_deg=16.000` - a
line off the pad's own aim, into trees - so those rows say `hit TerrainTrees:HardCollider; ...
penalized` and are **not** attempts down the matrix's line. They are kept in the telemetry as
what they are (discarded, listed under "Throws that met something"), and the condition's real
second chance is the fill session in step 4. The same clamp moved `H-12-retry1` on the sim side.
`after-throw.py` was not edited: the dataset is the record, and this paragraph is the note.

## What it says

- **The open field made the game throws repeatable.** On the eight conditions with three clean
  throws on their own line the highest point over the release repeats to `0.000 m` on every one,
  the carry to the first touch spreads at most **0.12 m** (`H+12` 0.12, `B` 0.07, `H-12` 0.05,
  `P560` 0.05, `L3` 0.04, `P1650` 0.02, `S40` and `L14` 0.00) and the air at most 0.02 s. The
  Captain run on Canon Park spread 2.89 m on `B`, 2.57 m on `P1650`, 1.62 m on `L14` and 0.47 s
  of air with the wind off too: the air was already repeatable there, and what varied was the
  ground the disc came down on. Here it is centimetres.
- **The two engines still disagree in the same direction, less than the Captain's did.** Game
  carry minus simulated carry runs **-27.4 m** (`L3`) to **+2.0 m** (`L14`), averaging -11.1 m
  over the nine conditions. The Captain's gap was -33.5 m to +18.6 m, reported as the simulated
  path carrying the disc 8 to 33 m further. The Explorer - a 7-speed, turn-0 fairway driver -
  is closer, and `L14` goes the other way: the game's high-launch throw carried 2 m further
  than the path.
- **The sideways drift no longer points the other way.** The Captain's rows drifted left of the
  aim in game (-9.9 m average) and right on the simulated path (+13.8 m) - opposite directions.
  The Explorer drifts left on both sides: game -11.0 m, simulated path -18.0 m, so the
  simulation over-fades the disc by ~7 m rather than flipping it. `H-12` is the one condition
  where the two agree almost exactly: +11.9 m in game against +11.1 m on the path.
- **Heights stay the best agreement**: apex over the release differs by -2.1 to -0.7 m, against
  tens of metres of carry. The simulated path still ends on a flat plane 7.5 m under the release
  (`sim_end_below`) while the game's kept throws touched ground 0.0 to 3.3 m under it, so part of
  the carry gap is that definition; it does not account for the rest.
- **Conditions with no clean row** - named rather than averaged around:
  - **`S70` has no clean throw on the matrix's own line.** All three `+136` throws flew 121.9 m
    and the game penalized each; the fill throws at `+130` and `+124` were penalized too. The
    condition's one clean row is `S70-fill3` from the turned line at `+142`, so its carry is
    measured along a different line and it is excluded from the repeatability table (0 throws on
    its own line) and rests on a single throw.
  - **`H-12` has no clean throw flown on the simulated path.** The API returned the path
    (108.4 m carry, +11.1 m right) and it is used in the comparison - a path's numbers are what
    the comparison is about - but the disc carrying it through the hole brushed 17 foliage, over
    the tolerance of 8, and the retry that followed met a `TerrainTrees:HardCollider`. Its
    game-side rows are clean (3 throws, carry spread 0.05 m).
  - Everything else has 3 clean game throws and 1 simulated path.
