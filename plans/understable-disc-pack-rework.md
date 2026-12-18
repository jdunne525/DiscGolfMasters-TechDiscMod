# The understable disc pack, rebuilt — native bag data, not runtime injection

**Status: the pack is removed, entirely, for now.** Release V0.1.94 (commit `5c3072c`,
X1.(main).137) took it out of the plugin, the control panel, the config key, the config template
and the release notes. There is no disabled-experimental form left: no box, no key, nothing
advertised. This plan is the only route by which the feature returns, and until its gates pass
the release stays pack-free.

The mold table (fourteen molds with their speed/glide/turn/fade and the class each flies in), the
class mapping, the labelling rationale (no artwork is shipped or fetched) and what was verified
in game in the shipped form all live in **`plans/understable-disc-pack.md`** and are not repeated
here. Read that page first; the banner at its top records what broke and why.

## Why the pack is out

The shipped form built fourteen molds and prototypes at runtime and appended the resulting discs
to the round's **runtime bag** after the game had already built its selection state. The probe
record of that bag: 23 discs in it, while the game's own bookkeeping still said 9 slots and held
no per-category selection (`pack probe: bag 'Bag 1' slots=9 discs=23; ... currentDiscs:; discs2=-1`).
The game's selector never showed the pack discs, and a played round with the pack on stalled after
a throw with its disc selection misbehaving. Feeding discs by appending to a bag that already
exists is the hacky part; everything below is the opposite of that.

## The target: discs added where the game's own bag content lives

The game's bag content is not the runtime bag. It is `DiscBagData` — fields `ID`, `Name`,
`Slots`, `Unlocked`, `DefinitionItemId`, `DiscIDs` (a `List<string>` of prototype ids),
`DefaultPutterID` / `DefaultMidrangeID` and friends — held by `DiscManager` as the selected and
unlocked bags. The round's bag is a runtime copy (`DiscBag.CreateRuntimeCopy`) of the selected
bag data, and `DiscIDs` are resolved against the game's prototype list. Discs added **there** are
dealt, selected, swapped, labelled and re-selected after throws by the game's own machinery,
because they are present from the moment the copy is made: slots, per-category selection and the
selector all initialise consistently instead of being contradicted afterwards.

### Step 1 — build the prototypes at startup, not at the first bag

The shipped `Build()` ran on the first frame a bag was readable; a bag can load before that. In
the rework the pack's molds and prototypes are built at plugin startup — the prototype list
answers on the menu, which is where the shipped harness already reads it from — so the pack's
prototype ids exist before any bag is created or resolved.

### Step 2 — add the ids to the bag data, in memory, before the first round

At startup, and whenever the selected bag data first appears, append the pack's prototype ids to
that bag's `DiscIDs` and raise `Slots` to the count after the append. In memory only: the mod
never calls a save path of its own. The consequences, stated plainly rather than discovered late:

* If the game itself saves the bag mid-session, the pack discs ride that save like any disc —
  which is exactly what "added to my inventory like normal" means — so the panel's off switch
  must remove them again on the next startup (filter by the pack's own id prefix) for off to keep
  meaning off.
* Editing the user's save files directly is forbidden in every variant of this plan.

Open question, to be settled first: how a plugin reaches the selected `DiscBagData`. `DiscManager`'s
fields are not cheaply readable from the IL2CPP interop metadata, so the discovery mechanism is a
small runtime reflection probe that logs what it finds once at startup — not an assumption baked
into a guess.

### Step 3 — fallback, only if step 2's timing or save semantics misbehave

A Harmony postfix on `DiscBag.CreateRuntimeCopy` that appends the pack discs and fixes the slot
count on the copy itself, before anything reads the copy. Bookkeeping is consistent from birth and
no save is touched. Prefer step 2; this is the fallback, not the plan.

### What must not be repeated

* Appending to `DiscBag.discs` — or to any runtime bag — after the bag exists.
* Claiming the selector reaches discs from the shape of its fields. The shipped build's log line
  said "every disc of the bag is still swappable to" and that claim was never driven true; the
  selector is the gate, and a person's real keyboard presses it.

## Verification gates — all of them, before the box returns

1. **Bookkeeping.** A probe dump (rewritten — it was working-tree only and is not in history; the
   log line it produced is quoted in `plans/understable-disc-pack.md`'s banner) shows
   `slots == discs.Count`, a populated per-category selection, and a consistent prototype-reference
   list, for a round loaded with the pack on.
2. **A played round.** Two or more consecutive throws land with no stall. Harness note that cost a
   session: the game's OUT OF BOUNDS screen is the game waiting for a person on RETHROW /
   MOVE TO LIE, its buttons are not UGUI, so the UI driver cannot press them — a run that ends on
   that screen proves nothing either way. The walk must therefore throw on a course where the
   scripted throw stays in bounds (the Driving Range field is the known in-bounds one), or the
   harness needs a key path that reaches the game's Input System for that screen.
3. **The selector.** A person cycles with real keys to each pack disc and throws one; the selector
   prints each disc's mold name and its speed/glide/turn/fade.
4. **Save integrity.** Bag save, restart, bag load round-trips with the pack discs present when
   the pack is on and absent when it is off; uninstall leaves saves untouched; Course Studio is
   unaffected across all of it.

## What can be reinstated, and from where

* **`src/TechDiscInput.Il2Cpp/UnderstablePack.cs`** — the mold table, the runtime mold and
  prototype build (each class's own curve asset, mass, inertia and ground behaviour borrowed from
  the game's own mold of that class), the colourways, the id slug scheme. Present at tag **`v0.1.93`**
  (commit `b7d8495`; identical content at `cf5c997`): `git show v0.1.93:src/TechDiscInput.Il2Cpp/UnderstablePack.cs`.
  Added in `74f9507` (X1.(main).126), corrected in `eb36142` (X1.(main).127). Reinstatable as-is:
  `Molds`, `TypeOf`, `FindTemplate`/`FindAnyMold`, the mold and prototype construction,
  `MakeColorway`, `Slug`. **Not** reinstatable as-is: the `Tick`/`_fedBags` feed path, the
  every-tick `SyncPrototypes` re-join, and the startup line's claim about swapping — those were the
  injection, and they are the reason for this plan.
* **The panel box, the config binding, the `ModState` field and the self-test checks** — present at
  `v0.1.93` in `src/TechDiscModGui/MainForm.cs`, `ModState.cs` and `SelfTest.cs` (the box arrived
  in `74f9507`): `git show v0.1.93:src/TechDiscModGui/MainForm.cs` and its two siblings. Reinstate
  only after the gates pass, and the box's help text must then describe the native path rather than
  the old injection wording.
* **`Debug.PackSelectorProbe`** — not in history at all (working-tree only; removed with the pull
  in `5c3072c`). Rewrite it; the shape of its log line is quoted above and in the original plan's
  banner.
* **Everything else** — installer, loader, panel plumbing, coexistence with Course Studio — was
  untouched by the pull and needs no reinstatement.

## Out of scope

Artwork and stamps (the labelling stays mold name plus numbers plus the pack's own colourways),
per-plastic variants, and any persistence beyond what the game's own save system does with the
bags it is given.
