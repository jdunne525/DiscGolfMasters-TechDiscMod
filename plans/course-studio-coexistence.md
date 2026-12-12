# Course Studio on this loader — what coexistence needs, and what it does not get

Written 2026-12-11 for task `KYXsax1KeWHA`: set Course Studio's beta up beside this mod and say
whether anything is needed on this side. Course Studio is
[`disc-golf-masters-course-studio` v0.5.118-beta](https://github.com/josesantosdigital/disc-golf-masters-course-studio/releases/tag/v0.5.118-beta),
whose plugin is `CustomCourseLoader`; the maps it was played with came from the Mega folder the
task named (six imported maps, 2.2 GB of course data).

## The short answer

Both mods load through one BepInEx and neither damages the other, and nothing in this repo's
plugin had to change. What had to change here was **what this mod's setup program and scripts do
with a loader that is not theirs alone**: they used to sweep `BepInEx` and `dotnet` whole at
uninstall, which would have taken Course Studio's plugin, its courses and its imported maps out
with them. That is fixed, and the scripts now say what shares the loader.

What coexistence does **not** get from either side: Course Studio 0.5.118's plugin throws out of
the game's `DiscBehaviour.FixedUpdate` every physics step on this game build, and the game's own
throw bookkeeping never runs - a thrown disc comes to rest and the hole never takes the next lie.
That is theirs to fix; it is measured below, and it is what a person will hit first if both are
installed today.

## The machine it was checked on

* game: `G:\Games\steam_joe\steamapps\common\Disc Golf Masters`, Steam app `2819400`, Unity
  `6000.3.27f1`, `GameAssembly.dll` of 2026-12-01
* this mod's deploy folder: `C:\Games\DiscGolfMasters_TechDiscMod`, its
  `doorstop_config.ini` in the game folder with `ignore_disable_switch = true`
* Course Studio installed into that same loader, as its own docs describe:
  `BepInEx\plugins\CustomCourseLoader\` holding `CustomCourseLoader.dll`, `Courses\`, `Maps\`,
  `CourseEditor\`. Its package ships no `BepInEx\core` of its own - it is meant to load through
  whichever loader is already in the game.

## What both-installed does, measured

Launched through Steam with both plugins in the plugin folder:

* `TechDiscInput` loaded and patched (its patch lines and the `TECH DISC` box on screen), and
  `Disc Golf Masters Custom Course Loader 0.5.118` loaded and installed its own patches.
* Course Studio added 7 custom courses to the offline selector - `711 DGC`, `Hood Corner DGC`,
  `Milsim Forest DGC`, `Southside DGC`, `Teeny Tiny Isle DGC`, `Tree Land DGC`,
  `Sample Meadow Nine` - and exported 4 built-in course maps for its Course Editor. This mod's
  Driving Range card is added to the same list beside them (`driving range: card added as
  Driving Range (CourseID 90) with 4 layouts`).
* A custom course was driven to and played with this mod's own auto-run: the plugin's auto-run
  pressed the game's solo front end onto card 6 and the round loaded as
  `Round scene hook: manager=RoundManager, course=172582, layout=custom_bonelab-hoodcorner,
  custom=bonelab-hoodcorner.` The tee rendered as Hood Corner DGC, hole 1, par 3, 341 ft, with
  this mod's box reading `engine  Tech Disc flight, with wind` on it.
* A swing went out on that course: `launch: mph=53.1 rpm=1079.3 ... source=game controls`.
* Course Studio's own warnings in the same launch: `Course list loading timed out while waiting
  for its layout; releasing the selector.` and `Course Studio couldn't export one or more
  built-in preview textures: Method not found: 'UnityEngine.RenderTexture
  UnityEngine.RenderTexture.GetTemporary(Int32, Int32, Int32, UnityEngine.RenderTextureFormat)'`.

So: one loader, two plugins, both loaded, both adding cards, and this mod reads and throws on a
Course Studio course. Nothing here had to be re-ordered, renamed or re-patched.

The six maps the task's Mega folder carries are in the places Course Studio reads them: each
`Courses\bonelab-*.json` names `map.bundlePath` and `map.dependencyBundlePaths` under
`Maps\<name>\`, and those `scene.bundle` and `dependencies\*_monoscripts.bundle` files are there
(175 MB for Hood Corner alone, 2.2 GB for the folder). Only Hood Corner was played: its tee
rendered, and no further map was tried because a throw cannot be completed while their plugin is
loaded (below). `Sample Meadow Nine` is a course written on a shipped base course rather than an
imported map - it carries no `map` object - and it loaded too.

## What a throw does not get while Course Studio is loaded

`ImportedMapPhysicsSupport.CaptureDiscPhysicsStepStart` is called from a **prefix** on
`DiscBehaviour.FixedUpdate` (`Runtime/Patches/CourseScenePatch.cs`,
`ImportedMapWaterCheckPatch`), and it reads `body.velocity`:

```
Exception: System.MissingMethodException: Method not found: 'UnityEngine.Vector3 UnityEngine.Rigidbody.get_velocity()'.
   at DgmCustomCourses.ImportedMapPhysicsSupport.CaptureDiscPhysicsStepStart(DiscBehaviour disc)
   at DMD<Dgm.DiscBehaviour::FixedUpdate>(DiscBehaviour disc)
   at (il2cpp -> managed) FixedUpdate(IntPtr , Il2CppMethodInfo* )
[Error  :Il2CppInterop] During invoking native->managed trampoline
```

The method's own `try/catch (Exception)` does not catch it: a call to a method that does not
exist in the runtime's interop assembly throws when the *calling method is compiled*, on entry,
before its `try` block is reached. The exception therefore leaves the prefix, Il2CppInterop's
trampoline catches it and logs it, and the game's `FixedUpdate` body never runs - 24,915 times in
one four-minute launch.

Measured A/B on the same machine, same scripted swing (`_sandbox\cs-auto.sh`, card 0, which is
Canon Park, `custom=<none>`):

| Course Studio's dll | what the throw did |
|---|---|
| in the plugin folder | `swing emitted: 21 samples, player power 0.90`, `launch: mph=53.1 ... elev=4.8`, disc came to rest on the fairway, **no `throw landed:` line in 180 s**, `PlayerState` still `InFlight` |
| renamed aside (`CustomCourseLoader.dll.off`) | `swing emitted`, `launch: mph=53.1 ... elev=5.1`, `throw landed: distance=83.6 m (274.3 ft) basket=False putt=False penalized=False duration=7.5s`, and the state reads `ThrowComplete` |

The same absence was seen on both Course Studio courses that were played (`Hood Corner DGC`,
`Sample Meadow Nine`) and on a shipped course with Course Studio loaded, so it is not about
imported maps - it is the prefix throwing wherever their plugin is loaded. A disc still moves
(PhysX), so the game looks playable for about one throw and then stops taking a lie; the hole
cannot be finished.

That is why the panel's log grows: one launch with Course Studio loaded wrote ~230 MB of
`LogOutput.log`, almost all of it that same exception.

### Why it is their side, not this build's interop

The interop assemblies in `BepInEx\interop` are generated from this game's metadata by the loader
this mod installs - `assembly-hash.txt` there is `accaaa10ea291ee27011645a86f77139`, generated
2026-12-02 from the `GameAssembly.dll` of 2026-12-01, which is the installed build. In
`UnityEngine.PhysicsModule.dll` of that set `get_linearVelocity` appears and `get_velocity` does
not: this Unity build has no `Rigidbody.velocity`. Course Studio's own dll carries both names
(`get_linearVelocity` and `get_velocity`), so it was compiled against reference assemblies that
still hold the obsolete name - Unity's own Mono ones, not this game's generated interop. This
mod's plugin was built against the generated interop and reads `Rigidbody.linearVelocity`
(`src\TechDiscInput.Il2Cpp\FlightRecorder.cs`, `SimulatedFlight.cs`), which is why it never throws.

For whoever reports it, the four call sites that this build cannot answer:

* `UnityEngine.Rigidbody.velocity` -> `Rigidbody.linearVelocity` (`ImportedMapPhysicsSupport`
  lines 586, 615, 699, 883, 902, 921, 978 of the shipped source)
* `UnityEngine.LODGroup.SetLODs(Il2CppReferenceArray<LOD>)` -> `LODGroup.SetLODCollective` /
  whatever this build's `LODGroup` offers; throws in `CourseScenePatcher.RestoreSnapshots()` once
  per round load
* `UnityEngine.Font.CreateDynamicFontFromOSFont(string, int)`
* `UnityEngine.RenderTexture.GetTemporary(int, int, int, RenderTextureFormat)` - the overload is
  gone; their preview-texture export says so in its own warning line

A playable combination today needs either their rebuild or their plugin out of the folder for the
session; `_sandbox\cs-auto.sh` with `DISABLE_COURSE_STUDIO=1` renames their dll aside and puts it
back, which is the shortest way to see the difference.

## What was changed here

* `installer\techdisc-mod.iss` - `[UninstallDelete]` no longer deletes `{app}\BepInEx`,
  `{app}\dotnet` or the mod's folder by folder. `CurUninstallStepChanged` asks, at the start of
  the uninstall, whether any plugin dll in `BepInEx\plugins` (subfolders walked two deep) is not
  this mod's; with another plugin there nothing is swept, only the files this setup wrote go, and
  the uninstall says why the folders stayed. With none there, `BepInEx`, `dotnet` and - when the
  mod folder is a folder of its own - the mod folder are swept at `usPostUninstall`, which is what
  the old `[UninstallDelete]` entries did for the files a launched game writes into `BepInEx`.
  A game folder is still never deleted by folder.
* Found while testing that: `WizardSilent()` cannot be called during an uninstall - Inno raises
  `Cannot call WizardSilent function during Uninstall`, reports it as a fatal internal error and
  deletes nothing, so the "close the game first" refusal and the "loader could not be removed"
  message reached the person as an internal error. `UninstallIsQuiet` reads the uninstall command
  line instead.
* `tools\dgm-paths.ps1` - `Get-DgmForeignPluginDlls` and `Format-DgmForeignPlugins`: the plugin
  dlls in the deploy folder that are not this mod's, named by the folder that holds them, because
  that folder is where that mod's courses and maps live.
* `tools\mod.ps1 status` - names whatever else loads through this loader, and says that taking
  this mod's loader out stops it loading while leaving its files.
* `tools\uninstall-mod.ps1` - the same warning before it deletes the game folder's two files, and
  after: the other mod's files stay and nothing loads them now. When the game folder holds neither
  switch file it also says that deleting the deploy folder would take that mod's plugin, courses
  and maps out too.
* `README.md`, `installer\install-notes.txt`, `installer\README-installed.txt` - the sharing rule
  and the uninstall behaviour in the words a player reads, plus the row in "If something looks
  wrong" for the exception spam and the throw that never lands.

Checked: `tools\uninstall-test.ps1` 76 passed, 0 failed - the ten checks it grew cover a plugin
folder holding `CustomCourseLoader\CustomCourseLoader.dll` beside this mod's own dll and tuning
files, and say that only the other mod's dll is named, that `status` names it, that uninstall
warns before and after, exits 0, takes both game-folder files out and deletes none of that mod's
files. The setup script compiles as it stands
(Inno Setup 6.7.4's `ISCC`, against the staged payload in `_sandbox\installer-payload`, which is
what `tools\build-installer.cmd` hands it); and its install/uninstall behaviour was run on scratch
folders with a scratch game folder - 30 checks, 0 failed (`_sandbox\iss-coexist-test.sh`), covering
install alone then uninstall (both game-folder files gone, `BepInEx`, `dotnet` and the mod folder
swept), install with a foreign plugin (`CustomCourseLoader\CustomCourseLoader.dll`, a course json,
a loose `Other.dll`) then uninstall (that plugin's dll and course file and the loose dll stay,
`BepInEx` stays, the mod folder stays, this setup's loader files, plugin dll and panel go, the game
folder's two files go, and the log says why the folders stayed), and install with the mod folder
chosen *inside* the game with a foreign plugin then uninstall (the game's own `Disc Golf Masters.exe`
and `GameAssembly.dll` survive, this setup's loader and ini go, that mod's dll and course file stay,
this mod's plugin and panel go).

## Left open

* Course Studio's four calls above, and the prefix that lets the exception escape - theirs, and
  fixed in the clone (see "Closed 2026-12-12" below): the patches on `DiscBehaviour.FixedUpdate`,
  `.Throw` and `.GroundAction` are out of their source, and the four members this build does not
  answer are gone from the compiled paths. Open only in the sense that nothing was pushed to their
  remote: the handover is `patches\0001-coexistence-and-shared-loader.patch` and
  `patches\course-studio-coexistence.diff` in `G:\work\git\DiscGolfMasters_CourseStudio`, and a
  person who installs from `josesantosdigital/disc-golf-masters-course-studio` still gets the plugin
  that breaks the throw until upstream takes them.
* Whether this repo should refuse to uninstall while another mod loads through the loader rather
  than uninstall-and-explain. It explains now, and keeps their files, which is the safer half; a
  refusal would strand a person who wants this mod out.
* `Debug.AutoRunCourseCard` cannot match a card by text in this build - neither a shipped card nor
  a Course Studio one answers readable text - so `Debug.AutoRunCardIndex` is how a run reaches a
  named course. Card 6 was Hood Corner, card 0 Canon Park on this machine, and the order is the
  list's own, so it is per-machine.
* Course Studio's own uninstall leaving files in this mod's folder was exercised on 2026-12-12,
  and its setup program was run here (see the same section below): their uninstall took only their
  dll and left this mod's dll, config and log, and their one-click setup fixture covers an install
  beside an external TechDiscMod-style BepInEx and preserves the other plugin on update.
* The window an interactive uninstall shows when another mod shares the loader was not seen by
  anything: every uninstall run here was `/VERYSILENT`, which skips it. Its words are read from
  the same string the log gets, and the compile proves the call binds.

## Closed 2026-12-12 (task `JnJbxc1cvbCV`): the loader is its own repo, both mods load through it, and the throw lands with both enabled

The design above is what shipped. The loader lives in `G:\work\git\DiscGolfMasters_ModLoader` and owns
the game folder's `doorstop_config.ini` and `winhttp.dll`, BepInEx core, the .NET coreclr runtime, the
plugin folder, `<loader root>\loader-mods.json`, per-plugin enable/disable by renaming the plugin dll,
status, and the removal of the loader when the last registered mod and the last plugin dll are gone. It
carries no Disc Golf Masters code of either mod. Both mods pin `loader\ModLoader.ps1` into
`vendor\mod-loader\` with `tools\pin-loader.ps1` and a sync check that fails when the pinned copy and
the loader repo's file differ; Course Studio's pinned copy is `vendor\mod-loader\ModLoader.ps1` there
too. Neither mod writes the ini of a loader it does not own, every ini the loader writes carries
`enabled = true` and `ignore_disable_switch = true`, and no part of the design uses a Steam launch
option or an environment variable.

Their side of it is five commits in `G:\work\git\DiscGolfMasters_CourseStudio` on base `d4f7615`,
exported as the two files named above: the lifecycle patches out, the build against the installed
game's `BepInEx\interop` with the release gate that fails a dll referencing a member that interop does
not answer, the load-time self-check that logs which members this build answers, the loader delegation,
and the registry version read from `Plugin.cs`.

This repo's side: `tools\install-mod.ps1`, `tools\mod.ps1`, `tools\loader.ps1` and
`installer\techdisc-mod.iss` delegate the loader to that repo, `tools\interop-audit.ps1` runs the same
gate against this plugin so this class of bug cannot be shipped here, the panel and the setup read both
mods from the loader's registry and switch or uninstall either one, and a throw that never completes is
reported by name - `throw <n> never completed: ...` names the plugin whose patch is throwing and says to
disable it. `plans/todo-left-open.md` item 21 carries what is still not ours to close.

Measured on the real install with both plugins enabled, in both install orders, with the log lines
quoted in the last section of [handoff-next-session.md](handoff-next-session.md): a swing of the game's
own controls lands and moves the player to its own lie, on a shipped course and on Hood Corner DGC, at
`0` exceptions, where before the same swing logged `launch:` and no `throw landed:` at all.
