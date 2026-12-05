Every disc from three throws of it - a transform of the tuned numbers, not a hand tune per disc.

`plans\tuned-flight-within-5m.md` ended with three discs inside 5 m: Captain (`DistanceDriver`), Explorer
(`FairwayDriver`) and Fuse (`Midrange`), each with its own section of `analysis\tuned-physics\tuned-flight.cfg`.
This plan is the same engine covering the rest of the roster. Three rules shape it:

- **A transform, not a hand tune.** Nobody sits at a keyboard tuning a disc. A disc's numbers come from
  its own `DiscMold` fields - speed, glide, turn, fade, mass, diameter, jxy, jz, moldType - plus, at most,
  a two-number correction fitted automatically on that disc's own three throws.
- **Three throws per disc**, chosen here: one baseline, one slower, one on an anhyzer line. The disc's
  whole tuning comes from those three rows.
- **A wider gate across the roster.** 5 m was the price of tuning three discs by hand over 36 flights; the
  roster gate is 10 m, and it is written down rather than discovered later.

The question to answer first is whether each disc is its own thing or whether the flight numbers say it
all. That is measured below and stage 0 measures the rest.

## What is already measured, so this starts from numbers

All of this is reproducible from committed files with `dotnet run --project src\TechDiscPhysics -c Release --
eval --tuning <file> --curves analysis\tuned-physics\curve-capture.csv`.

**A disc with no section of its own today gets the base, and the base is bad.** Fly the 36 committed
TechDisc rows on the base numbers alone (a cfg with `tuned-flight.cfg`'s base keys and no sections), read
as the game answers them: mean carry 9.34 m, mean right 22.66 m, worst carry **-29.34 m**
(`CAP-18`), worst right **-114.75 m**. The base is a leftover that happens to suit a midrange (its Midrange
rows are inside 2 m) and nothing else. So "no section" is not a safe default for a new disc.

**Numbers do not carry across classes.** Give the FairwayDriver Captain's whole section and keep Midrange
as it is: Explorer's worst row goes to 30.26 m carry and 50.83 m sideways (`EXP-09`).

**Which half of the numbers carries which error.** Give Explorer its own curve-side numbers
(lift, drag, moment, momentOffset, aoa, spin) and take Captain's two accelerations instead: worst carry
-5.02 m, worst sideways **-17.36 m**. Give it Captain's curve-side numbers as well and carry goes to 30 m.
So the curve-side numbers set **carry** and the turn/fade accelerations set **sideways**, and both have to
come out right for a disc nobody tuned.

**The fitted numbers are not a function of the flight numbers alone - as far as we can tell.** Captain
and Explorer have the same fade number (2) and needed fade accelerations of +0.205 and -0.358 m/s^2 per
number. Same number, opposite sign. What differs between them is the curve asset and the mold type.

**The curve asset differs between discs, and nothing has been measured inside one class.**
`analysis\tuned-physics\curve-capture.csv` holds 945 rows per mold, one block per disc, tagged with
moldType and moldName. Captain against Explorer: mean |difference| 0.0068 on Cl (4.4% of the value),
0.0030 on Cd (3.4%), 0.0068 on Cm (22.7% of the value). Either driver against Fuse: 22.8% on Cl,
29.7% on Cd, 42.2% on Cm. Mass, diameter, jxy and jz are identical for Captain and Explorer
(0.175 kg, 0.21 m, 0.00386, 0.0077) and differ slightly for Fuse (0.00406, 0.00815). All three discs are
different classes, so whether two discs of one class share a curve asset has never been tested - that is
stage 0, and it is the whole difference between "this is easy" and "this needs per-disc numbers".

**Two of the fitted accelerations are multiplied by a zero flight number and say nothing.** The model applies
turn and fade as `-(turn number * turnAccel) * fraction^2 - (fade number * fadeAccel) * (1 - fraction)`.
Explorer's turn number is 0, so Explorer's fitted turnAccel (2.048) has never been exercised. Fuse's fade
number is 0, so Fuse's fitted fadeAccel (2.604) has never been exercised. Only Captain has both numbers
non-zero (-2 and +2). The three sections therefore constrain turn accel from Captain and Fuse and fade
accel from Captain and Explorer, and a roster must contain discs with both numbers non-zero to pin them
down. Discs whose turn or fade is 0 are insensitive to that acceleration, which is worth saying in the
report rather than hiding.

**The tuner cannot currently tune one disc.** `Tuner.cs` groups flights by `MoldType`, not by mold name
(`GroupsByMold`), and `MinTechForMoldTune = 6` refuses a section to a mold with fewer than six flights of
its own - deliberately, because ten numbers fitted on three rows memorise them. Three throws per disc is
under that floor by design, so the tuner needs the correction mode described below, and the plugin needs a
lookup that knows a disc's name (`TunedFlight.For` is keyed on moldType only).

**A second disc of the same class would corrupt the capture.** `CurveCapture.Read` matches rows on the
moldType column only (`RowIsFor`), so two `DistanceDriver` blocks in one file put two value sets on the
same angle axis. The probe already writes the mold name in the fifth column; the reader has to use it.

**What the game varies per disc**: the mold type's curve asset, the four flight numbers, mass, diameter
and jxy/jz, all read off `DiscPrototype` - `DiscHarness.cs` builds a pinned disc from
`DiscPrototype.prototypeList`. The roster of discs "we have" is that list and must be dumped from the
game, not guessed from the wiki.

## Stage 0 - the one experiment that decides how simple this is

Three discs of **one** class (three distance drivers, say Captain, and two others from the prototype
list), three throws each, curves captured per disc in the same session. Then two questions, both answered
without fitting anything:

1. Are the three captured curve blocks identical? `diff` the blocks the way the numbers above were
   compared. Identical means the curve asset is class-level and the disc's differences are its flight
   numbers - which is the simple world, and the transform is then a class table plus per-number turn/fade
   terms, with validation as the remaining job.
2. Does one class table hold all three inside 10 m? Take the class numbers already fitted for
   `DistanceDriver` in `tuned-flight.cfg`, fly the other two discs' rows against their TechDisc targets,
   read with `--game-bias`, and report the worst row per disc.

Cost is 9 throws and 9 requests, roughly 20 minutes. **Decision rule**: if (1) is identical and (2) is
inside 10 m, the roster needs class tables plus the law, no per-disc corrections, and the job is mostly
measurement and validation. If either fails, keep the per-disc correction tier below and expect some discs
to need it.

## The three throws of a disc

Fixed for every disc so the rows compare: launch 8 degrees, nose 0, spin at the measured 20.3 rpm per mph.

| Row | Speed | Spin | Hyzer | What it is for |
|-----|-------|------|-------|----------------|
| R1 | 55 mph | 1118 rpm | 0 | The baseline, the row the earlier rounds are built on |
| R2 | 40 mph | 813 rpm | +10 | A slower speed **and** a hyzer line - the low-speed half of the speed axis, and the high-side attitude |
| R3 | 55 mph | 1118 rpm | -10 | The baseline speed on an **anhyzer** line - the low-side attitude at full speed |

That is a hyzer and an anhyzer at two different speeds in three throws, which is the brief's minimum.
Coupling the hyzer with the slow speed is the choice, and it is deliberate. Round 6's 18 clean rows sat at
40, 45, 50, 55 and 65 mph and at hyzer -10, 0 and +10, but only 7 of them were at 45 mph or slower and
only 3 of those were off the flat line (CAP-14 at 40 mph +10, CAP-12 and EXP-10 at 45 mph -10), so
slow-and-off-the-line is the thinnest corner of everything measured so far - and that corner is where a
driver's low-speed turn and fade behave least like the numbers say. R2 opens it. Round 6's worst rows were
mid-speed on the flat or hyzer line (CAP-18 50 mph +10, -3.56 m, EXP-07 55 mph 0, -3.99 m, MID-07 55 mph
0, -2.75 m), which is the case R1 and R3 keep covered. If the roster shows a disc whose errors track speed
rather than line, the fix is a fourth row, not a re-think.

**Where they are thrown.** Minoka Springs YELLOW 1, hole 1, aim +136 - the band +130..+148 is measured
open over the landing zone (sweep18 band note). A disc whose +136 line is not open is thrown at its own
line inside that band, and the aim is recorded per disc so the next session can repeat it. `Debug.NoWind`
on, `Debug.FixDisc` on with `Debug.FixDiscMold` naming the disc, `Debug.AeroProbeFile` pointing at the
capture - one throw of the disc captures its curves for free, because the probe writes one block per mold
on that mold's first throw.

**Rows that do not land clean.** A tree, a penalty or a wrong-hole landing is DISCARDED, kept in the file
and not scored. One DISCARDED row may be re-thrown once on the disc's own line; a disc left with fewer
than three clean rows is reported as under-data and keeps class or law numbers rather than a correction
fitted on two rows.

## The roster, and how many discs fit the budget

The TechDisc API is throttled and `tools\techdisc-flights.py` holds to it: `--pause 30` seconds between
requests and `--limit 50` requests. Three requests per disc means **15 discs is the ceiling** (45 fetches
plus 3 smoke rows is 48), about 25 minutes of fetching before any fitting. Throwing 45 rows takes about as
long again - round 6's 18 throws took about 20 minutes including the 50 s round restarts and the menu
walking.

Pick the 15 from the dumped prototype list to make the fit identifiable rather than to cover brands:

- every moldType present, including `Putter` (whose curve asset has never been captured),
- at least two discs with turn 0 and two with fade 0, so the insensitive cases are measured,
- at least two discs with turn at or below -2 and two with fade at or above 3, so the law is not
  extrapolating past everything it was fitted on,
- at least two discs of one class, which is stage 0 - run stage 0 as the first three discs of the roster
  rather than as a separate session.

## The transform

Three tiers, tried in that order when the disc is thrown, and the log line says which one it got:

1. **`[DiscName]`** - a disc that was thrown and got a correction. Two numbers only.
2. **`[MoldType]`** - the class numbers, fitted on that class's discs pooled (3 throws per disc times
   however many discs of it were thrown is enough rows for a class fit).
3. **`[Law]`** - the transform for a disc nobody threw: the two accelerations computed from the mold's own
   fields. This is the part that answers "apply a transform to the existing parameters of each disc".

The law covers only the two accelerations. The curve-side numbers come from the curve asset, which stage 0
shows is a class property (or shows it is not, in which case the capture is per disc and free anyway, and
the curve-side numbers stay class-level while the report says why they may be wrong). The law starts small
and earns its terms:

```
[Law]
# The two accelerations, from the mold's own fields. The bases are tuned-flight.cfg's base values,
# so a disc the law covers starts where a disc with no section of its own starts today.
turnAccelBase=0.620793
turnAccelPerSpeed=...           # per speed rating point
turnAccelPerTurn=...            # per turn rating point, signed
turnAccelClassDriver=...        # one per Driver / Midrange / Putter
fadeAccelBase=0.562008
fadeAccelPerSpeed=...
fadeAccelPerFade=...
fadeAccelClassDriver=...
```

Two of those eight are known to be needed and the rest have to earn their place.

Fit it as a regression over the discs that have been thrown and corrected, and keep a term only when
dropping it makes the **leave-one-out** error worse: hold each disc's own correction out, predict it from
the law fitted on the others, and report the error. A law with terms that leave-one-out does not want is
the memorising the brief wants avoided, and the report must show the leave-one-out error per disc, not the
in-sample one.

**The correction fit** is the only per-disc work and it is automatic: the disc's class or law numbers as
the basis, `turnAccelPerTurnNumber` and `fadeAccelPerFadeNumber` as the only free parameters, bounds kept,
and the acceleration whose flight number is 0 left at the basis because it cannot be seen. Three rows
carry twelve residuals (carry, sideways, apex, air time), so two numbers is a fit rather than a
memorisation. Nothing else is free: letting a disc's three rows move its lift and moment is how a disc
starts fitting its own tee instead of its disc.

## The fitting order - the method that worked, unchanged

This is round 6's method, which is what got the three discs to 3.99 m / 2.98 m. It is not redesigned for
the roster; only the amount of data per disc changes.

1. **Fetch the flights.** `tools\techdisc-flights.py --releases <rows> --drop 6 --targets
   data\all-discs-targets.csv --depths data\all-discs-depths.csv`. The release file carries the fade
   number - without it a fade-0 disc was modelled as fade 3, which is what put Fuse 74 m over. Every
   flight is read at the touch height the game measured for that throw, never at one plane.
2. **Capture the curves in the same session** (`Debug.AeroProbeFile`), so every thrown disc has its own
   block and the fit is anchored to the shipped asset rather than to the tuner's presets.
3. **Fit** `fit --curves <capture> --game-bias <the last round's transfer> --restarts 20`: class tables
   from pooled rows, then the per-disc corrections, then the law regressed over the corrections.
4. **Predict** `predict --curves <capture> --targets <targets> --depths <depths>` for the model's landing
   of each throw at that throw's own touch height.
5. **Transfer** `transfer --scores <round CSVs> --predictions <predictions>` writes the per-mold metres
   between the model's landing and the game's first touch. That is the round-to-round correction, and it
   is a measurement.
6. **Ask the question** `eval --tuning <the file the game reads> --curves <capture> --tolerance 10`: it
   prints the worst row per disc and answers yes or no with its exit code, and it also prints the
   flat-plane reading, because the acceptance number always has that underneath it.
7. **Throw it in the shipped game**, which is the judge. Per disc: write the cfg, restart the round, arm
   the throw, launch, wait for the settle, read the telemetry row. Score against the disc's saved path at
   that throw's own touch height, and record the round the way `analysis\tuned-physics\acceptance.md`
   records round 6.

## The gate

- **Roster discs: worst clean row inside 10 m on carry and 10 m sideways.** Worst row, not mean, per disc
  and across the roster.
- **The three discs already tuned stay at 5 m.** Round 6 is committed and asserted, and a roster run must
  not quietly widen the number it passed on.
- **A disc worse than 25 m sideways is called broken, not accepted at a wider margin.** Wrong numbers do
  not fail gently: the measurements above blow up to 30 m carry and 50-115 m sideways, so a 10 m gate is
  not met by accident and a 25 m row means a number is wrong, not that the disc is difficult.

## The report

`analysis\tuned-physics\all-discs.md`, written from the committed files so anyone can re-add it:

- the prototype table: every disc the game has, with moldType, the four numbers, mass, diameter, jxy, jz,
  and which of them were thrown;
- per thrown disc: its three rows, game carry and sideways, TechDisc's carry and sideways at that throw's
  touch height, the error, pass or DISCARDED, and its aim line;
- per thrown disc: the three readings - class numbers only, law only, its own correction - with the worst
  row of each, which one was shipped and why;
- the law's coefficients and its leave-one-out error per disc;
- the roster's worst row per disc, and the overall worst, against the 10 m gate;
- what was **not** measured: classes with one disc only, discs under three clean rows, discs whose numbers
  fall outside the range the law was fitted on (say so per disc), and putters if putters were not thrown.

## The code the roster needs, and what each piece is for

- `src\TechDiscPhysics\Tuner.cs` - group by mold name as well as moldType (`GroupsByMold`), a correction
  `ParamSet` holding only the two accelerations, and a floor of 3 rows for that fit while
  `MinTechForMoldTune = 6` stays for a full section.
- `src\TechDiscPhysics\TelemetryTargets.cs` - `CurveCapture.Read` keyed on the mold name column when the
  caller names a disc, class tag as the fallback. Without this, two discs of one class corrupt each
  other's curves.
- `src\TechDiscPhysics\AeroTuning.cs` and `TuningFile` - `[DiscName]` sections, a `[Law]` block, and
  `For(moldName, moldType)` returning the tier a disc got.
- `src\TechDiscInput.Il2Cpp\TunedFlight.cs` - the same lookup at the throw (name, then type, then law
  computed from the `DiscMold` fields, then base), one log line naming the tier, and `StartupText` saying
  how many discs have corrections. The option stays default-off and a disc that gets nothing flies the
  asset.
- `src\TechDiscInput.Il2Cpp\DiscHarness.cs` and `Plugin.cs` - `Debug.DiscListFile`, one row per prototype
  with its numbers and inertia fields, so the roster is the game's roster.
- `tools\acceptance\run-discs.py` - the per-disc three-row loop. `_sandbox\acceptance.py` works but
  `_sandbox` is gitignored; the harness that judges a round belongs in `tools\`, and its cfg files beside
  it, the way `analysis\flight-comparison\acc-smoke\cfg` does.
- `tests\TechDiscPhysics.Tests\DataTests.cs` - the 10 m roster gate on the committed roster targets with
  the committed file and `GameTransfer`, a law test (a disc with no rows gets law numbers, a disc with
  rows gets its correction, a turn-0 disc ignores turn accel), and the existing 5 m assertions left alone.
- `tools\panel-test.cmd` - the panel's line saying which tier the disc in hand got.

## What must not be done

- The target-moving loop. Rounds 2 and 3 of the last plan moved TechDisc's target to where the model
  landed and got worse each time (161.68 m mean sideways, disc after disc, until a tree stopped it). The
  round-to-round correction is the measured `game-transfer.csv`, never a target moved.
- Ten numbers fitted on three rows. That is memorising, and it is what `MinTechForMoldTune` exists to stop.
- Trusting an acceleration multiplied by a zero flight number, or quoting it as a tuned value.
- Mixing two discs' curve blocks on one angle axis.
- Re-fitting the three accepted discs into a different tuning. If the roster run changes the shared or
  class numbers, the three discs must be re-thrown before their 5 m claim is repeated, and the roster's
  transfer goes in its own file the way `game-transfer-r5.csv` and `game-transfer.csv` do - not over them.
- Turning `TechDisc.TunedFlight` on by default. `normal-play.cfg` keeps the keys off.
- Scoring a DISCARDED row, or a row flown by a disc the log does not name.

## The state that says this is done

- The prototype table dumped from the game and committed, and the roster chosen from it.
- Stage 0 answered in writing: whether a class shares one curve asset, with the block comparison.
- At least twelve discs thrown, three clean rows each, their curves captured, their targets and touch
  heights committed.
- The file the game reads carries class tables, the law and the corrections, and
  `eval --tuning <that file> --curves <capture> --tolerance 10` answers yes with exit code 0.
- One in-game round over the roster discs with every clean row inside 10 m, worst row reported per disc,
  recorded like `acceptance.md` records round 6.
- `analysis\tuned-physics\all-discs.md` written, including the law's leave-one-out error and the list of
  what was not measured.
- The three tuned discs still answer 5 m, physics tests and panel checks pass, and the plugin builds.
- `plans\todo-left-open.md` gains an item for what the roster did not cover - the classes it reached
  with one disc only and the discs left under three clean rows.

## Choices made here, so nobody has to re-decide them

- Three rows per disc are **R1 55 mph hyzer 0, R2 40 mph hyzer +10, R3 55 mph hyzer -10**. Hyzer and
  anhyzer at two speeds, one speed axis opened at the low end, launch and nose held still.
- The roster gate is **10 m worst row**, with 5 m kept for the three tuned discs and 25 m treated as a
  broken number rather than a wide margin.
- The transform is **class tables plus a law for the two accelerations plus a two-number per-disc
  correction**, in that priority. The curve-side numbers stay class-level, because they belong to the
  curve asset, and stage 0 is what proves or breaks that.
- The law earns its terms by leave-one-out, and the report quotes held-out error, not fitted error.
- **Stage 0 is the first three discs of the roster**, not a separate session, so the cheapest experiment
  also earns its data.
- Roster size is capped at 15 discs by the request budget, so coverage is chosen for identifiability -
  every class, some turn-0 discs, some fade-0 discs, some putters - rather than for brand variety.
- `acceptance.py` moves from `_sandbox` (ignored) to `tools\`, because a round that judges a gate is a
  tool, not scratch.

## Where it stopped, and what to pick up

Paused mid-implementation so the game could be played. Nothing above this line changed, and no
request was spent and no throw was thrown since the plan was committed.

**Repository state at the pause.** `git status` clean at `X1.(main).50` (this plan). No source file
was edited, so there is nothing stashed and nothing half-built: `git stash list` is empty. The
working tree is the committed state, which is the state round 6 was accepted in.

**The game is playable as left.** `tools\mod.cmd install` (BepInEx lives in
`_sandbox\deploy-il2cpp`, the game folder only gets `winhttp.dll` + `doorstop_config.ini` pointing
at it) then `tools\mod.cmd play-normal`, then a launch. Verified from
`_sandbox\deploy-il2cpp\BepInEx\LogOutput.log`: `TechDiscInput v0.0.1 awake`, `frame loop running`,
`techdisc: connected`, 11 disc presets, no error lines, and the menu drawn. The normal-play keys are
the ones the plan depends on staying off - `TunedFlight = false`, `SimulatedFlight = false`,
`NoWind = false`, `WindOverride` empty, `RecordFlight = false`, `ThrowScriptFile` empty, `FixDisc =
false`, `RestartHoleAfterThrowSec = 0`, `MaxFoliageHits = 0`. `tools\mod.cmd uninstall` takes the two
files out and the game starts exactly as shipped; `tools\mod.cmd play-normal` rewrites
`_sandbox\deploy-il2cpp\BepInEx\config\com.techdisc.input.cfg` whole before any measurement run.
One cosmetic thing in that command: its "still holding something" check reads `Debug.ThrowScriptFile`,
`Debug.FlightLogFile` and `Debug.WindOverride` as the comment line above them (`# Setting type:
String`) and reports them as armed when the baked file's values are empty. The file it wrote is the
normal-play file; the checker is being fooled by its own header comments.

**Code facts the implementation needs, now read rather than assumed.**

- `src\TechDiscInput.Il2Cpp\TunedFlight.cs:460` looks a disc up by `mold.moldType.ToString()` alone,
  and `:167` answers `Tuning ?? Loaded.Base`. So today every mold whose class has no section flies
  `tuned-flight.cfg`'s base, which is the class tune - that is the `-29.34 m` no-section number this
  plan measured. The lookup has to take the mold *name* first, then the type, then the law, and the
  tier under the law is `AeroTuning.Identity()` plus the law's two accelerations, not `Base`: a
  disc nobody threw should fly its own curve asset with a sideways correction, not another class's
  coefficient scales.
- `src\TechDiscPhysics\TelemetryTargets.cs:396` `CurveCapture.Read(text, which, moldType)` and
  `:465` `Covers` match the `mold_type` column only, although the probe writes
  `curve,angleRadians,value,moldType,moldName`. Both need the name, with the class as fallback; a
  second disc of one class otherwise puts its values on the first disc's angle axis.
- `src\TechDiscPhysics\Tuner.cs:313` `MinTechForMoldTune = 6` and `:385` `GroupsByMold` keys on
  `MoldType`, so three rows cannot tune a disc and two discs of one class arrive as one group. Both
  change: a per-disc group keyed on the name, and a 3-row path that fits only the two accelerations.
- `src\TechDiscPhysics\Tuner.cs:190` caches the simulator on
  `MoldType|MassKg|DiameterM|turn|fade`. Two discs of one class with the same mass, diameter and
  numbers - which the curve capture says exist, since Captain and Explorer share mass, diameter,
  `jxy` and `jz` and differ in their captured curves - would share one simulator and one curve
  block. The disc name has to be in that key.
- The law cannot be a function of speed, diameter or mass, however well those predict a flight:
  `AeroTuning` reaches only the curve scales, the angle, the step amounts, the inertia scale and the
  two accelerations, and `DiscMold` fields other than inertia cannot be written from the plugin.
  So the law's inputs are `speed/turn/fade` numbers, the mold class and the mass, and its outputs are
  only `turnAccelPerTurnNumber` and `fadeAccelPerFadeNumber`. A 10.75 g putter against a 175 g driver
  is not reachable by a law and must show up in the report as an unmeasurable disc, not be fitted.

**The one open question, answered for the run.** "Every disc I presently own" is not readable from
anything in this repo or in the game's data: nothing outside Captain, Explorer and Fuse appears in
any committed row, and the bag is built in code (`Dgm.DefaultBag`), not in a save file the repo can
read. So the roster comes from the game, through `Debug.DiscListFile` over
`DiscPrototype.prototypeList` plus the dealt bag from `PlayerBehaviour.DiscBag.Contents`, and the
report states which list it was drawn from. If that list is longer than the 15 the request budget
holds, the pick is one disc per class plus discs that open the identifiability gaps the plan names -
some turn-0 discs, some fade-0 discs, some putters - and the discs left out are listed, not silently
dropped.

**What a full run costs, so the session that resumes can budget it.** 45 flight requests for 15 discs
(3 each) plus 6 for stage 0, inside `--limit 50` at `--pause 30`, so roughly 25 minutes of requests
minimum, plus retries. In-game, three clean throws per disc plus the disc-change and restart waits and
the discarded rows round 6 ran at about one in five: near two hours of the game, uninterrupted, on
Minoka Springs YELLOW 1 at aim +136 where the fairway is open for all three classes - the trees on
that tee are why `MaxFoliageHits 8` exists, and a putter on that line is a short throw into a band
that has to be checked per disc rather than assumed.

**A record gap, noted so nobody re-derives it.** The per-disc acceptance write-ups of round 6
(`acceptance-captain-r6.md`, `acceptance-explorer-r6.md`, `acceptance-fuse-r6.md`, `acceptance-all.md`,
`tuned-captain.md`/`tuned-explorer.md`/`tuned-fuse.md`) are on neither disk nor in `git` at this
pause; they were staged once and the tree was reset to the plan commit. Nothing in the committed docs
links to them, so nothing dangles. What the roster needs from round 6 is present and tracked:
`analysis\tuned-physics\acceptance.md` (the 18-row table), `analysis\flight-comparison\acceptance-r6-acc-*.csv`
(per-disc score CSVs, r1-r6), `analysis\tuned-physics\game-transfer.csv` and `-r5.csv`,
`curve-capture.csv`, `tuned-flight.cfg`, `model-predictions-r6.csv`. The raw telemetry rows
`analysis\flight-comparison\data\acc-<disc>-rN.csv` and `data\acc-depths-r6.csv` are on disk but
gitignored (`data\*.csv`), so a resumed run should re-commit them the way `X1.(main).48` committed
rounds 1-4's.

**Resume order.** 1. `Debug.DiscListFile` on `DiscHarness` + `Plugin.cs`, launch, dump the prototype
and bag lists, commit them, choose the roster. 2. `tools\acceptance\roster\releases.csv` - 3 rows per
disc, the three releases chosen above - and the fetch through `tools\techdisc-flights.py --releases ...
--out ... --limit 50 --pause 30`, stage 0's three same-class discs first so the curve question is
answered before the roster's requests are spent. 3. The four code changes (curve capture by name,
simulator cache key, per-disc groups and the 3-row correction path, the law regression with
leave-one-out) with their tests. 4. `fit` writing class tables + `[Law]` + `[DiscName]` corrections,
`eval --tolerance 10` answering per disc. 5. `TunedFlight`'s tier lookup and the panel's tier line.
6. `tools\acceptance\run-discs.py`, the in-game round, `--targets` with the round's own depths, `eval`,
`analysis\tuned-physics\all-discs.md`.

**What is running right now.** The game is open at its main menu with the mod loaded in normal-play
state, ready to play. It is not a measurement session: nothing is recorded, nothing is scripted, and
the tuned flight is off.
