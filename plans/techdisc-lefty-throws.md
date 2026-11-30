# Left-handed throws — what to do next

Written 2026-11-30, after the forehand/backhand stance switch (`X1.(main).36`) and the
question "are left handed throws handled properly?". The answer that started this file:
**the arm is handled, the handedness is not.**

The two rules this plan works to, from the person who plays here:

* **Never change the throwing hand in the game on a throw's behalf.** What happens when
  `SettingsManager.LeftyMode` is moved under the player is unknown, and it is a setting the
  player chooses on the settings screen. So a throw whose hand differs from the game's is
  **reported, not fixed** — a warning on the box and a line in the log.
* **When the throw's hand and the game's hand agree, the throw has to be right.** A left-handed
  player who has set Lefty mode in the game must get a disc that flies as their Tech Disc
  throw was made — arm, tilt, spin side. That is the case to measure and to fix.

## Where it stands

* `ThrowRecord.ArmOf` reads `LHBH` as backhand and `LHFH` as forehand, so a lefty throw asks
  for the right arm and the stance switch moves it — checked by `tools\panel-test.cmd`.
* Handedness is nowhere in the game's `InputStyle` (the 17 styles are stance × arm, plus the
  putt and sidestep styles), so the arm switch cannot touch it. In this build handedness is a
  **player setting**: `Dgm.SettingsManager.LeftyMode` / `SetLeftyMode(bool)`, the player-pref
  key `SettingsManager.playerPrefsKey_useLeftyMode`, a settings-screen toggle
  (`SubMenuSettingsSetup.leftyModeToggle`, `SettingsContextEnum.LeftyMode = 6`) and
  `PlayerBehaviour.SettingsManager_OnLeftyModeChanged` with a `WaitTheSetLeftyToAnimator`
  coroutine — the animation follows the setting.
* The flight numbers were the gap. `TechDiscThrowState.HyzerForDisc(angle, forehand)` negated
  the hyzer tilt for a forehand disc **only**, and the comment there said `Throw.lefty` was never
  folded in because its tilt convention was never measured. The game's side arithmetic is
  `ThrowAngles.SpinDirection(bool forehand, bool lefty)` and
  `ThrowAngles.RollerSide(PlayerThrow throwType, bool lefty)` — the side flips with handedness as
  well as with the arm, so a lefty disc very likely takes a tilt that fades on the wrong side, the
  exact fault the forehand negation was written for. *Measured; the negation now takes the hand too.*
* Nothing read or set `LeftyMode` before this; `Throw.lefty` was only reported. So a lefty Tech
  Disc throw arriving while the game is right-handed flew right-handed and the log said so:
  `launch: … forehand=True lefty=False`. *That is still what happens — it is now also said on the
  box, in words.*

## What is settled without measuring, and what is not

Settled:

* **The spin's direction is the game's, so no lefty spin numbers are needed.**
  `TechDiscThrowState.cs:186` writes `Math.Abs(v)` (with `TechDisc.InvertSpin` as the only sign
  switch) and the disc's rotational sense comes from `ThrowAngles.SpinDirection(forehand, lefty)`.
  The Tech Disc schema documents `spinRpm` as absolute — "positive clockwise, negative
  counterclockwise, looking from the disc-local +Z (flight-plate side) toward the centre"
  (`plans/techdisc-api-v2.md`) — so it mirrors between left-hand and right-hand throws, and the
  account's own RHBH throw `1795136250` came back `+972.1` against the docs' `-1071.56` anyway.
  Magnitude in, game's direction out is already correct for a lefty disc **when the game is in
  Lefty mode**.
* **The arm rule needs no lefty data** — `LHBH`/`LHFH` read correctly already.

Not known, and both are answerable in the game rather than from an account. **Both were answered
the same day this file was written** — see "What the runs answered" at the end:

1. **Does the game mirror the hyzer tilt for a lefty disc, or leave the tilt sign as it does for
   a forehand?** This decides whether `HyzerForDisc` takes handedness into account, and whether
   the rule is "negate for forehand" or "negate for forehand XOR lefty". It matters only in the
   matching case (lefty player, Lefty mode on). Answered: neither of the two guesses — the game
   mirrors the spin and not the tilt, so the rule is "negate for forehand **or** lefty".
2. **What the throw's hand mismatch looks like to the player**, so the warning says something
   actionable rather than alarming. Answered, off a screenshot of the mismatch run.

## Getting the Tech Disc side without a lefty account

Nobody here has a lefty throw on the account, and the API lists no throw history — only
`latest` — so nothing can be scraped (`plans/techdisc-api-v2.md`). In this order:

1. **Quote what the schema already says.** `handedness` is metadata beside `primaryType`;
   `spinRpm` is documented as an absolute sense; `hyzerAngle` is documented only as "hyzer angle
   in degrees — the *corrected* value for display", which says nothing about handedness. Write
   those into the docs as quoted, and mark the lefty hyzer/nose reading as **not documented**.
2. **Ask for the missing definition.** Question for Tech Disc support (or their manual, if a
   copy reaches this machine — there is no browser here, so a fetched page has to be pasted in):
   *for a left-hand throw, is `hyzerAngle` the thrower-relative tilt, so a lefty hyzer is the
   mirror of a righty hyzer in world terms, and is `noseAngle` likewise?* Record the answer
   verbatim in `plans/techdisc-api-v2.md` with the date. If nothing comes back, the working
   assumption is the physical mirror — a lefty hyzer fades to the opposite side of the line from
   a righty hyzer — written as an assumption, not as a fact.
3. **Synthesize the records.** `tools\techdisc-stub.py` already injects throws and `--forehand`
   says its measured drive as `RHFH`. Add `--lefty`: `handedness "LEFT"` with `primaryType LHBH`,
   and `--lefty --forehand` as `LHFH`, same numbers as the measured drive (`mph=58.3 rpm=-1120.0
   hyzer=10.0 nose=4.0 launch=7.0 wobble=2.2`). Those records test what the **mod** does with a
   lefty throw — its hand reading, its warning, its tilt sign — and the flight they produce is
   measured in the game. Say in the docs that they are synthetic, not captures.
4. **Measure the game's own lefty throw, which needs no Tech Disc data at all.** With Lefty mode
   on, a throw made with the game's own controls at the Canon Park 1 tee tells the tilt side
   directly — the same method that produced the righty baseline. That answers question 1 without
   caring what Tech Disc ever sent.

## Reading the game's side arithmetic, and setting Lefty mode for a measurement

The mod will not change the hand, so the only way to see the lefty case is to put the game in
Lefty mode **by hand, from a harness key**, and take it back out afterwards. Two keys beside
`Debug.EnableUIDriver`, both no-ops by default:

* `Debug.LeftyProbe` — on the frame loop's first frame, log `ThrowAngles.SpinDirection(forehand,
  lefty)` for all four combinations, `ThrowAngles.RollerSide(player.GetActiveThrowType(), lefty)`,
  `SettingsManager.playerPrefsKey_useLeftyMode` (its actual string) and
  `SettingsManager.LeftyMode`. That is the table `HyzerForDisc` gets keyed on, read from the
  shipped build rather than reasoned out.
* `Debug.LeftyMode` — a `bool?`. With a value, call `SettingsManager.SetLeftyMode(value)` once on
  the first frame and log `lefty mode: was <before>, now <after> (Debug.LeftyMode)`, reading the
  value back from `SettingsManager.LeftyMode` so the line proves the game took it. **This key is
  the only place the mod ever calls `SetLeftyMode`.** Nothing derived from a throw touches it —
  that is the rule the person set, and it is stated in the key's own description text so nobody
  later turns it into a feature.

The settings-screen toggle is a Unity `Toggle`, not a `Button`, so the UI driver's `F9`/`F10`
(`Button.onClick`) cannot press it — which is another reason the measurement goes through the
harness key rather than the menu.

Proof the setting really took, all three in one run: the log line with the value read back;
`launch: … lefty=True` from the existing `ThrowDisc` postfix, which proves the disc was built
lefty rather than a flag being set; and a windup screenshot (`shot.ps1`) showing the mirrored
throw.

**Restore it, and know why it matters.** PlayerPrefs for this build live in
`HKCU\Software\Spinoff Games\Disc Golf Masters` — the same store for `_sandbox\game-full` and for
the real install, so a lefty measurement changes the person's own game. Read the value out of the
registry before the run (`reg query "HKCU\Software\Spinoff Games\Disc Golf Masters"`), end the run
with a launch that sets `Debug.LeftyMode = false`, and re-read the registry to show it is back.
Measured 2026-11-30: that key held only the `Screenmanager*` and `unity.*` entries *before* the
runs — no lefty entry, so the player was on the setting's default — and once the setting is written
it appears under Unity's hashed value name `useLefty_h2392278340`, **not** `useLefty`, so a query
that greps for the plain name reads as "unset" when the setting is on. "Restored" means that entry
is `0x0` again, which is what the runs left: `useLefty_h2392278340 = 0x0`. The game's own throw
stats record handedness too (`ThrowStatsRecord.IsLefty`), so a lefty run also writes lefty stats —
say so in the run notes rather than pretending it is inert.

## The measurements, on the tee the baselines came from

Same hole (Canon Park 1), same tee, course tilt dropped, `InvertNose` on, `InvertHyzer` and
`InvertSpin` off — the settings every previous measurement used. Baselines in hand: righty
backhand with the stub's +10 hyzer drifts ~40 ft left, righty forehand ~37-39 ft right, an
in-game-controls throw lands ~272-273 ft 32-37 ft left.

| run | Lefty mode | the record | what to read | what it decides |
|---|---|---|---|---|
| probe | as the player has it | none | the four `SpinDirection` values, the `RollerSide` value, the pref key | whether the game flips the side with `lefty` as it does with `forehand` |
| game's own throw | on (`Debug.LeftyMode`) | none | `launch: … lefty=True`, `throw landed:`, `drift:` | which side a lefty disc takes a plain hyzer tilt in this build |
| matching lefty | on | stub `--lefty` (LHBH) | `hyzer->…`, `drift:` | whether the current rule puts the fade on the lefty disc's hyzer side — the case that must be fixed |
| matching lefty forehand | on | stub `--lefty --forehand` (LHFH) | same | the arm × handedness combination |
| mismatch | off | stub `--lefty` (LHBH) | the warning line, the log line, `lefty=False`, `drift:` | what the player sees today, and what the warning has to say |

Scratch: `_sandbox/cfg/L-lefty.cfg`, `_sandbox/run-lefty.sh` (probe, then Lefty mode on, the two
synthetic throws, then the restore launch) and `_sandbox/run-lefty2.sh` (the game's own lefty
throw as the baseline), built from `_sandbox/run-arm.sh` and `_sandbox/run-arm2.sh`. Those drivers
run `_sandbox\game-full`, whose `doorstop_config.ini` points inside that folder, so the built dll
is copied into `_sandbox\game-full\BepInEx\plugins`; the EA build's `GAME MODIFICATION DETECTED`
dialog needs an injected `enter` before any menu button shows up in the dump; and a throw that
goes out of bounds parks the game on a dialog, so read the screenshot before reading a missing
`launch:` line as a failure.

## What to change

1. **`ThrowRecord.Lefty`** — handedness from `handedness` (`LEFT`/`RIGHT`, trimmed,
   case-insensitive), with `primaryType`'s `L`/`R` prefix as the tiebreaker when the two
   disagree, and `null` when neither says. The summary line gains `hand=left` / `hand=right`
   beside `arm=`. `TechDiscThrowState.Lefty` carries it and is cleared with the rest.
2. **A warning, not a switch.** When a throw names a hand and the game is in the other one:
   * the log: `techdisc throw <id> was thrown left-hand and the game is in right-hand mode, so
     the disc will fly right-handed — Lefty mode is on the game's settings screen; nothing was
     changed`;
   * the box: one line, at the 14 px status font like `SidestepHint`, inside the same ~48
     character budget the hint line was measured at — words like
     `lefty throw  game throws right-handed  set Lefty mode in Settings` — read off a screenshot
     before it is called final, and with `BodyH`/`PanelH` raised by the new line the way the
     arrow-keys line raised them (205 → 228, 305 → 328). It shows while a throw with a mismatched
     hand is registered, including after its disc has flown, because that is when the player is
     wondering why the flight looked wrong.
   * **No config key** for moving the hand, and nothing that calls `SetLeftyMode` from a throw.
     The arm switch (`TechDisc.AutoSwitchArm`) still runs in the mismatch case — the arm is still
     the throw's arm and the game's `F`-key switch is the game's own business — and the warning
     says the hand is what is left wrong.
3. **`TechDiscThrowState.HyzerForDisc(angle, forehand, lefty)`** — the negation rule from the
   measured table, not from reasoning. 0 stays 0. The box's `hyzer +10.0° -> -10.0°` arrow
   follows whatever `RecordReleaseValue` is told, so it needs no new code, only the right number.
4. **The box's status line gains the hand** — `arm backhand  lefty`, the word read from
   `SettingsManager.LeftyMode` in `ThrowStyle.Tick` beside the arm word, so it moves when the
   player changes the setting on the settings screen. `StatusMaxChars` 58 has to be re-measured
   with `lefty` and the longest link words, since that is 5 more characters on a clipped line.
5. **`tools\techdisc-stub.py --lefty`**, and the `--lefty --forehand` combination.
6. **`tools\panel-test.cmd`**: the hand reading (including a `handedness`/`primaryType`
   disagreement and a record that names neither), the `HyzerForDisc` truth table over the four
   arm × handedness combinations, the warning line's text and width, the status line's width.
   `ThrowStyle` stays out of the check — it is the part only a run can reach.
7. **Docs**: a section in `plans/techdisc-implementation.md`, a "Since this file was written"
   section in `plans/handoff-next-session.md` with the measured table and the rule that the mod
   never moves the hand, the lefty answer (or the absence of one) in `plans/techdisc-api-v2.md`,
   a README line under "Forehand and backhand" for the warning, and item 6 of
   `plans/todo-left-open.md` narrowed to what is still unplayed.

## Do not claim before it is measured

* That a lefty disc's fade side is the mirror of a righty one **in this build** — the probe and
  the lefty baseline decide it. *(Measured: the spin and the disc's natural fade are mirrored, the
  tilt is not; see below.)*
* That Tech Disc's `hyzerAngle` for a lefty throw is thrower-relative — the schema does not say
  so, and the synthetic records prove only what the mod does, not what a real lefty device sent.
  *(Still not claimed: no left-hand record has arrived from a device.)*
* That the account has ever thrown left-handed: it has not, and the API lists no history to check.
* That a lefty measurement left the machine as it was — the restore launch and the re-read
  registry entry are part of the run, not a footnote. *(Done: the entry is back at `0x0`.)*

## What the runs answered

Run 2026-11-30 on Canon Park 1's tee with the Explorer, `InvertNose` on, `InvertHyzer` and
`InvertSpin` off, course tilt dropped, the same armed numbers on every throw (58.3 mph, 1120 rpm,
hyzer +10, nose +4, launch +7), Lefty mode set only through `Debug.LeftyMode`. The full write-up,
with the code's reasoning, is the handedness section of
[`techdisc-implementation.md`](techdisc-implementation.md).

**Question 1 — the game mirrors a lefty disc's spin and its natural fade, and not its tilt.** The
probe's table (`SpinDirection` is the XOR of the two flags, `RollerSide` flips with handedness) and
a game-controls throw with nothing armed, 20.5 ft right with Lefty mode on against 36.1 ft left with
it off, say the side is the game's and mirrors. But `LHBH` handed the right-handed baseline's
`hyzer->10.0` faded 24.5 ft left — the baseline's own side, 22.7 ft left, not its mirror. So the tilt
sign needs turning over for the hand, and the rule is `forehand || lefty`, one negation whichever
flag says so: `LHBH` then measured `hyzer->-10.0` and 67.5 ft **right** (the mirror), and `LHFH` at
the forehand's `hyzer->-10.0` measured 11.5 ft left, the mirror of the right-handed forehand's 36.9
ft right, needing nothing more than the negation it already had. "Forehand XOR lefty" is what the
`LHBH` run rules out.

Sizes off these runs are not comparable: the same armed numbers travelled 62.5 ft along the line in
one run and 306.7 ft in another, and the mismatch run read 92.5 ft off the line where the baseline
read 22.7. What is read from a run is which **side** of the aim line the disc ended on.

**Question 2 — the mismatch is legible, and says where the setting is.** With Lefty mode off and the
stub sending `LHBH`, the log warned `techdisc throw 1796066059 was thrown left-hand and the game is
in right-hand mode, so the disc will fly right-handed — Lefty mode is on the game's settings screen;
nothing here changes it, because that setting is the player's own`, the disc said
`forehand=False lefty=False` with `hyzer->10.0` (a right-handed disc, so no hand negation) and
faded 92.5 ft left — the right-handed flight, which is what the sentence says happened. On the box,
the status line read `… arm backhand  righty` with the amber `lefty throw  game right-handed  Lefty
mode on` under it, and the nine body lines and the key note still inside the grown box, with the
game's own bottom-left prompt untouched. The line is drawn only while such a throw's numbers are on a
disc, so a throw that never reached a disc says nothing.

**What the runs did not answer**: Tech Disc's left-hand `hyzerAngle`/`noseAngle` convention (no
left-hand record from a device, no history endpoint, no answer from support yet), and what moving
Lefty mode *during* a hole does — every run set it on the frame loop's first frame, before the menu
was walked. The mirror is the working assumption for the first, written as an assumption.

## Order of work

1. Add `Debug.LeftyProbe` and `Debug.LeftyMode`, build, run the probe, log the table.
2. Put Lefty mode on from the harness key, prove it three ways, throw with the game's own
   controls, read the drift, restore the setting and re-read the registry.
3. Add `--lefty` to the stub, run the matching pair and the mismatch, read the tilt and drift
   lines and the box.
4. Decide the `HyzerForDisc` rule from those numbers; write the hand reading, the warning line,
   the status word and the checks.
5. Re-run everything (`tools\panel-test.cmd`, `tools/techdisc-reader-test.sh`, the panel's
   `--selftest`, one game run per changed path), restore the machine, commit.
