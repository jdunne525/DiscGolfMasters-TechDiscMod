# Tech Disc Mod for Disc Golf Masters — V0.1.94

Download **`TechDiscMod-Setup-0.1.94+5c3072c3.exe`**, run it, and your Tech Disc throws the disc
in the game. Here's what's new since the last release (V0.1.50) — everything you'll notice while
installing or playing.

## The game's December update is supported

The game updated on December 16, and this version plays on it: throw with your Tech Disc and the
disc flies, the box on the left of the screen shows your throw, and the aiming dashes work. If a
future game update ever breaks part of the mod, the mod now tells you exactly which part in its
log instead of quietly doing nothing.

## It plays nicely with other mods — Course Studio and friends

* **One loader, one window.** The setup now brings the **Disc Golf Masters Mod Manager** with the
  mod: a window listing every mod installed in your game, with its own Start menu shortcut.
* **Course Studio stays safe.** If you already have Course Studio (or any other mod) installed,
  this setup installs *alongside* it instead of standing its own loader beside it. Uninstalling
  this mod removes only this mod — your courses, maps and other mods' files are never touched, and
  the shared loader is only removed when the last mod goes.
* **The control panel shows every mod** in your game and can switch another mod off and back on
  without deleting anything.
* **Fixed:** launching the game through Steam no longer leaves the mod behind. Previously, after
  Steam had been opened from a modded game session, it could pass the game a setting that stopped
  the mod from loading — the mod now loads from a normal Steam launch every time.

## Installing and uninstalling

* **A setup from the wrong build refuses to install.** If the setup program's version doesn't
  match the mod build it would put into your game, it stops instead of leaving your game holding a
  mix of the two.