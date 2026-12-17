# Release notes — V0.1.93

This release is **0.1.93**, shared as `TechDiscMod-Setup-0.1.93+b7d84955.exe`, and everything
below is what changed since the previous release, **V0.1.50**. Only what you notice while playing
or installing is listed here; the rest is measurement and build work that changes nothing about a
round. This file is the text the GitHub release page carries.

## Playing on the game's December update

* The game updated on 2026-12-16, and this build plays on it: every part of the mod registers on
  the updated build — the frame loop, the Tech Disc link, the on-screen panel and the aiming
  dashes — and a Tech Disc throw was measured landing in the shipped game on it.
* The plugin's startup no longer dies at the first thing a build's interop refuses: whatever the
  game cannot run is named in the log as a list, and everything else still installs, so an update
  that breaks one seam costs that seam's words rather than the whole mod.

## Installing beside another mod — the shared mod loader

* The setup program now installs the **shared mod loader** together with this mod, and brings its
  window with it: the **Disc Golf Masters Mod Manager**, with a shortcut of its own in the Start
  menu, listing every mod that loads through the loader.
* If the game folder already answers with a loader — Course Studio's install, for instance — this
  setup installs **onto** that loader and adds only this mod's plugin, instead of putting a second
  loader beside the first.
* Uninstall takes out **only this mod's own files**: another mod's plugin, its courses and its
  imported maps stay untouched, and the loader itself goes only when the last mod registered on it
  goes. The status and the panel say what loads through the loader and which of it is whose.
* The control panel lists every mod on the loader and can switch another mod off and back through
  the loader's own verbs — a plugin is renamed aside and its data is not touched.
* **Fixed:** launching the game through Steam no longer leaves the mod behind. Steam can hand the
  game a `DOORSTOP_DISABLE` it inherited from a modded session, and the loader used to stop on it;
  the loader now ignores that inherited switch, so the mod loads from a Steam launch again.

## The understable disc pack

* A new panel box, **"Understable disc pack (TechDisc.UnderstableDiscPack)"**, adds fourteen
  understable molds to the round's bag beside the discs it dealt: Latitude 64 Bolt, Diamond and
  Keystone; Westside Underworld, Seer, Queen and Swan 1 Reborn; Discraft Nuke SS, Scorch, Fierce,
  Comet, Meteor, Buzzz SS and APX.
* The game's own disc swap reaches them like any disc of the bag, and the game's selector prints
  each disc's mold name and its speed/glide/turn/fade — the pack carries no artwork.
* Off by default: the bag is what the round dealt.
* On the tuned flight engine these molds fly fitted flight sections of their own, fitted on six
  saved TechDisc flights each and merged into the roster the engine reads.

## Installing, and the version

* A setup build named for a version other than the one deployed refuses to compile rather than
  leaving the game holding a build nobody asked for; the version the game logs and the setup
  program's name remain one string, worked out from git.
* An interop audit of the built plugin against the installed loader is now a release gate: a build
  whose references the loader cannot answer is not shipped.