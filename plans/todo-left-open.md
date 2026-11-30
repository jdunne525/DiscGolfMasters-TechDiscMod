# Left open — no on/off switch, an installer a player runs, a panel that scrolls

Written 2026-11-28 for task `ZcQT6oC2hZGm`, updated 2026-11-29 after task `9gw0gdMGyfGR`
closed most of it. The record of what was built and measured is
[handoff-next-session.md](handoff-next-session.md), sections "Since this file was written:
one build target, an installer, and a window that scrolls" and "…no on and no off, and the
panel is what the installer is for".

## Done and verified (so nobody re-does it)

* Demo/Mono support removed: `src/TechDiscInput/`, `tools/build-deploy.ps1` deleted, Steam app
  `4196270` gone from the tree, docs corrected; a folder with no `GameAssembly.dll` is refused.
* `tools\dgm-paths.ps1` — one Steam lookup for the scripts; `ModPaths.cs` and the installer's
  Pascal follow the same rules.
* `tools\build-installer.cmd` → `_sandbox\installer-out\TechDiscMod-Setup-1.0.0.exe` (~70 MB),
  compiled with Inno Setup 6.7.4 at `_sandbox\innosetup\`. Re-run `cmd /c tools\build-installer.cmd`
  after any change to `tools\` or `src\TechDiscModGui\` — the payload is staged from the working tree.
* **The payload is flat and checked.** `dotnet\*` and `BepInEx\core\*` are copied into the staged
  folders (a folder copied into an existing folder nests one level and hides `coreclr.dll` from the
  path the ini names), and the build refuses to compile unless `winhttp.dll`,
  `BepInEx\core\BepInEx.Unity.IL2CPP.dll`, `dotnet\coreclr.dll`, the plugin dll and its config are
  where the written ini points.
* **Installed means loaded.** Every writer of `doorstop_config.ini` writes `enabled = true`; there is
  no enable/disable verb left in the panel or the installer, and `mod.cmd enable|disable` only point
  at `install`, `uninstall` and `play-normal`.
* **The installer a player runs, verified against `_sandbox\game-full`** (a copy of the real install):
  silent install, the ini pointing inside that folder, the game launching to `frame loop running` with
  `Harmony patches applied: 7` and the link listening, the uninstall taking it all back out including
  the Desktop shortcut. Driven through the wizard too: the Desktop-shortcut task ticked by default and
  the finish page's "Open the Tech Disc control panel" ticked by default, with Finish starting the
  panel on that folder.
* **The panel scrolls, and every way of scrolling is measured**: wheel (clamped both ends), wheel
  inside the log vs over a label, `PageUp`/`PageDown`/`Home`/`End`, the scrollbar thumb dragged, and
  arrow keys left to the focused control. `_sandbox\scroll-measure.ps1` does it, and `--selftest` is
  109 checks including the wheel and key arithmetic.
* `tools\install-mod.ps1` / `tools\uninstall-mod.ps1` have `[CmdletBinding()]` and `-DryRun`; a fresh
  install writes `enabled = true`, and a `doorstop_config.ini` without this mod's marker is refused
  unless `-Force`.
* The version is read from `<Version>` in `src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj` and
  passed to ISCC; `techdisc-mod.iss` refuses to compile without it.
* README.md is the player's document (install, first launch, token, playing, uninstall) with the
  `img/` images in it; `img/CfgtoolScreenshot1.png` is a capture of the panel as it ships.

## Still open

1. **Install into a real Steam library once.** Everything above was done against
   `_sandbox\game-full`, a copy that holds the real exe and `GameAssembly.dll`. Nobody has run the
   setup program against `G:\Games\steam_joe\steamapps\common\Disc Golf Masters`, where BepInEx is
   currently in `_sandbox\deploy-il2cpp` and the game folder's ini points there: doing it would move
   BepInEx and `dotnet` into the game folder and rewrite that ini. Decide that with the person who
   plays there, and note that the setup program writes an existing ini only after asking.
2. **The marker's tail.** Ownership of `doorstop_config.ini` is decided on the prefix
   `# TechDiscInput doorstop config`, which all three writers share, so a hand-written ini carrying
   that prefix counts as ours. Kept deliberately — it means a file this toolchain wrote is never
   overwritten by another tool's file — but if that is thought too loose, decide the rule and change
   the three places together (`tools\dgm-paths.ps1`, `ModPaths.DoorstopMarker`,
   `installer\techdisc-mod.iss`).
3. **The panel's arrow keys.** They move focus between the controls rather than scrolling the page,
   which is what a dialog's arrows do and what `PageScrollApplies` keeps them doing. It is measured
   and intended; if it is ever thought wrong, the page's own scroll is already in `ProcessCmdKey` and
   the change is one condition there.
4. **A screenshot for the README's in-game line.** `img/screenshots_a.png` is the player's image and
   shows the box as an older build drew it. If it should show the current box — with the side step's
   keys on its last line — re-shoot it from a run of `_sandbox\run-mode.sh`.
5. **`_sandbox\fakegame`, `_sandbox\fakegame2`, `_sandbox\installer-payload`,
   `_sandbox\innosetup` and `_sandbox\game-full`'s own BepInEx folder are scratch** (gitignored).
   Nothing depends on them; delete at will.
   `_sandbox\innosetup` is a per-user Inno Setup install and is what `tools\build-installer.ps1`
   finds first. `_sandbox\game-full` is the installed copy the tests use — its
   `doorstop_config.ini` points at the BepInEx inside that folder, so a scratch run has to copy the
   built dll into `_sandbox\game-full\BepInEx\plugins`, while the real Steam install points at
   `_sandbox\deploy-il2cpp`; `_sandbox\game-full-doorstop-backup.ini` is the ini it had before the
   installer's own was written.
6. **The forehand/backhand switch has only been played standing still.** `ArmStyleRule` gives the
   runup (2/3) and knee (13/14) stances twins and `tools\panel-test.cmd` checks them, but no run has
   thrown from either, and the "style has no other arm to switch to" line — a putt swing, a
   sidestep — has been reached only in the check, never in the game. Both are one run away: a hole
   where the game puts you in a runup, and a putt swing with a drive's numbers armed.
   See [handoff-next-session.md](handoff-next-session.md), "a throw's arm moves the game's
   forehand/backhand stance".
