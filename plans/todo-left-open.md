# Left open — one build target, an installer, a scrollable panel

Written 2026-11-28 when task `ZcQT6oC2hZGm` was stopped part-way through its last
verification. Everything listed as done below is committed; this file is only the rest.
The record of what was built and measured is
[handoff-next-session.md](handoff-next-session.md), section "Since this file was written:
one build target, an installer, and a window that scrolls".

## Done and verified (so nobody re-does it)

* Demo/Mono support removed: `src/TechDiscInput/`, `tools/build-deploy.ps1` deleted, Steam app
  `4196270` gone from the tree, README free of demo references, docs corrected.
* `tools\dgm-paths.ps1` — one Steam lookup for the scripts; `ModPaths.cs` and the installer's
  Pascal follow the same rules.
* `tools\build-installer.cmd` → `_sandbox\installer-out\TechDiscMod-Setup-1.0.0.exe` (70.2 MB),
  compiled with Inno Setup 6.7.4 at `_sandbox\innosetup\`. Installed silently into a throwaway
  folder, the installed panel and `mod.cmd` answered about that folder, uninstall took the
  install back out. Re-run `cmd /c tools\build-installer.cmd` after any change to `tools\` or
  `src\TechDiscModGui\` — the payload is staged from the working tree.
* `src\TechDiscModGui` scrolls: `--selftest` is 76 checks, and `_sandbox\scroll-check.ps1`
  drives the real window at its 640×420 minimum — scrolled to the top nothing hangs above the
  top edge, scrolled to the bottom nothing hangs below the bottom edge (`RESULT never reachable
  by scrolling: 0`).
* `tools\install-mod.ps1` / `tools\uninstall-mod.ps1` have `[CmdletBinding()]` and `-DryRun`;
  a fresh install writes `enabled = false`, `-Enable` writes `true`, and a `doorstop_config.ini`
  without this mod's marker is refused unless `-Force`. Tested against a throwaway folder.
* The machine's real install is unchanged in state: `tools\mod.cmd status` says
  `installed: yes, doorstop enabled = true`, deploy `_sandbox\deploy-il2cpp`.

## Do next, in order

1. **Measure the wheel over the log box.** The page-scroll half is measured. The other half —
   that a wheel over the log scrolls the log and not the page — is asserted in
   `plans/techdisc-implementation.md` ("the log box over the log box") but not measured:
   `_sandbox\wheel-target.ps1` tried and its measurements were wrong (it compared element
   positions against the *window* rect, so the title bar's height was counted, and a WinForms
   `TextBox` exposes no UIA scroll pattern). Fix it to use the client origin
   (`ClientToScreen(0,0)`, already added as `[W]::ClientOrigin`) and to photograph the log box
   before and after, then either confirm the claim or correct the sentence in
   `plans/techdisc-implementation.md`.
2. **Scrolling without a wheel.** Keyboard and scrollbar dragging are unmeasured.
   `Panel.AutoScroll` gives a scrollbar you can drag, but nothing focuses the page, so arrow
   keys and `PageUp`/`PageDown` do nothing while the page holds no focus. Give the page a
   focusable scroll (or handle the keys on the form) and check with `_sandbox\scroll-check.ps1`.
3. **The wheel's own test should be a selftest check.** `MainForm.PageWrap.For` is covered by
   `--selftest`; the wheel handler's pixel arithmetic (`WheelFilter.PageDelta`) is not. It is
   pure except for `SystemInformation`, so pass those numbers in and assert the sign and the
   clamp at the bottom — the clamp at `Math.Min(max, …)` is what stopped the page overscrolling
   past the last group.
4. **Install into a real Steam library once, by hand.** Everything else was tested on a
   throwaway folder holding a dummy exe and `GameAssembly.dll`. Nobody has run
   `TechDiscMod-Setup.exe` against `G:\Games\steam_joe\steamapps\common\Disc Golf Masters`,
   which is the path a player takes: confirm the detected folder, the "Turn the mod on" task,
   the EA "game modification identified" dialog on the first launch, and the uninstall. Do it
   after `tools\mod.cmd disable`, and leave the real install's BepInEx alone — the setup program
   writes `doorstop_config.ini` over an existing one only after asking.
5. **The installer and the scripts can disagree about the marker's tail.** Ownership is decided
   on the prefix `# TechDiscInput doorstop config`, which all three writers share; a
   hand-written ini carrying that prefix counts as ours. If that is thought too loose, decide
   the rule and change the three places together (`tools\dgm-paths.ps1`,
   `ModPaths.DoorstopMarker`, `installer\techdisc-mod.iss`).
6. **Version the setup program from somewhere.** `installer\techdisc-mod.iss` and
   `tools\build-installer.ps1` each hold `1.0.0`; the plugin's version is in
   `src\TechDiscInput.Il2Cpp`. Pick one place to read it from before this matters.
7. **`_sandbox\fakegame`, `_sandbox\fakegame2`, `_sandbox\installer-payload` and
   `_sandbox\innosetup` are scratch** (gitignored). Nothing depends on them; delete at will.
   `_sandbox\innosetup` is a per-user Inno Setup install and is what
   `tools\build-installer.ps1` finds first.
