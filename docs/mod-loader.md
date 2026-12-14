# The Disc Golf Masters mod loader

Both Disc Golf Masters mods - TechDiscMod and Course Studio - load through **one** loader, and that
loader is its own repo: `DiscGolfMasters_ModLoader`. This repo does not own the loading files.

What the loader owns:

| File | Where | Whose |
| --- | --- | --- |
| `doorstop_config.ini` | game folder | the loader, marked `# Disc Golf Masters mod loader doorstop config` |
| `winhttp.dll` | game folder | the loader's doorstop shim |
| `BepInEx\` (core, Unity.IL2CPP, interop) | loader root | the loader |
| `dotnet\` (.NET coreclr) | loader root | the loader |
| `loader-mods.json` | loader root | the loader's registry of installed mods |
| `BepInEx\plugins\TechDiscInput.Il2Cpp.dll` | loader root | this mod |
| `BepInEx\plugins\CustomCourseLoader\` | loader root | Course Studio, and its player's `Courses\`, `Maps\`, `CourseEditor\` |

Every ini the loader writes carries `enabled = true` and `ignore_disable_switch = true`: a
`DOORSTOP_DISABLE` inherited from Steam's environment would otherwise start the game with no loader
at all, and neither key is a switch for the player. There are no Steam launch options and no
environment variables in this design.

## The verbs

```
tools\loader.cmd status                       the loader, its owner, every mod, what each verb removes
tools\loader.cmd install   [-DeployDir <dir>]  bring the loader and register this mod
tools\loader.cmd disable -Mod <id>            rename that mod's dll aside (X.dll -> X.dll.disabled)
tools\loader.cmd enable  -Mod <id>            rename it back
tools\loader.cmd uninstall [-Mod <id>] [-DryRun]  that mod's own files, verified file by file
tools\loader.cmd adopt                        take over an install made before the loader repo existed
tools\loader.cmd audit  [-Dll <built dll>]    does the built plugin ask this build for a member it
tools\loader.cmd sync                         the pinned loader copy matches the loader repo
                                              does not answer (a release gate)
```

`tools\loader.cmd` is this repo's thin wrapper around the pinned library
(`vendor\mod-loader\ModLoader.ps1`); the loader repo's `tools\loader.ps1` answers the same verbs.
Exit codes are the loader's: `0` done or nothing to do, `1` an action failed, `2` the game is
running, `3` no IL2CPP install or no loader, `4` refused (a foreign ini, a reparse point, protected
data), `5` no registry, `6` that mod is not registered, `7` the interop audit failed.

A mod is switched off by renaming its own dll, never its folder - Course Studio's folder holds the
person's courses and imported maps, and a folder rename fails while the game runs.

## What the registry says

`<loader root>\loader-mods.json` records each installed mod: its `id`, `name`, `version`,
`pluginPath`, `enabled`, the `files` that belong to it, the `keep` list of things an uninstall must
leave (config, log, a person's courses and maps), which installer put it there, and - when the
loader took over an install it did not write - `adopted` and who brought the loader in. Both mods
read it for status; both write only their own record. This mod's control panel is this mod's own -
its throws, its tuning, its token - and it never lists or switches another mod: the window that does
that is the mod manager below, which reaches another mod only through the loader's verbs, so this
mod's Uninstall never touches Course Studio's files and theirs never touches this mod's.

## The mod manager, and its shortcut

The setup installs the loader's window - `DiscGolfMastersModManager.exe`, the **Disc Golf Masters Mod
Manager** - into the loader's own `loader\` folder and puts a "Disc Golf Masters Mod Manager"
shortcut in the Start Menu and on the Desktop. Nothing is installed separately: whichever mod's setup
brings the loader also brings that window, and a setup that finds a loader already there adds the
window to it if it is missing. The launcher is only a launcher, so it travels with the three files it
runs - `DiscGolfMastersModManager.dll`, `DiscGolfMastersModManager.deps.json`,
`DiscGolfMastersModManager.runtimeconfig.json` - and a payload with the launcher and no dll beside it
is refused rather than shipped, because that shortcut opens an error instead of a window. It is named
for the game, not for either mod, and both mods install the same file: a machine with both mods has
one manager, not one per mod.

The window lists every mod the loader's registry holds, not a list written into this repo, so a mod
neither repo knows about appears and behaves the same way: its own enable and disable, its own
install, its own uninstall, a button that runs that mod's own control panel executable when that mod
recorded one, and `Take every mod out` to leave the game loading with no mods at all. Its verbs are
the loader's verbs, so `tools\loader.cmd` and the window cannot disagree, and it reads no mod's
settings: a mod's panel is that mod's program.

## An install made the old way

Before the loader repo existed, TechDiscMod wrote the game folder's ini itself, marked
`# TechDiscInput doorstop config`, and Course Studio installed into whatever plugin folder that ini
pointed at. That install is not broken and is not clobbered:

```
tools\loader.cmd adopt
```

`adopt` reads the ini's own `target_assembly` to find the loader root, writes the loader's marker
while keeping this mod's marker in an `adopted from` note, sets `enabled = true` and
`ignore_disable_switch = true`, backs the ini up as `doorstop_config.ini.loader-backup`, and writes
a registry record for each mod whose plugin is really in the plugin folder. Nothing is deleted, and
the next launch loads what loaded before. Run it once; running it again changes nothing.

## Uninstall

Each mod's uninstall removes only that mod's recorded files. The loader's own files - the two in the
game folder, `BepInEx\`, `dotnet\` - go only when no registered mod and no plugin dll remain, and a
game folder is never deleted by folder. Uninstalling both mods puts the game folder back to what
Steam installed.
