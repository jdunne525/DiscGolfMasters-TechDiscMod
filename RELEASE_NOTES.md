# Release notes — V0.1.50

This release is **0.1.50**, shared as `TechDiscMod-Setup-0.1.50+77d8e587.exe`, and everything
below is what changed since the previous release, **V0.1.0**. Only what you notice while playing
or installing is listed here; the rest is measurement and build work that changes nothing about a
round. This file is the text the GitHub release page carries.

## Which engine flies the disc

* A Tech Disc throw now flies the flight the TechDisc servers computed for it, and that is what a
  fresh install does out of the box.
* Such a flight is simulated in still air down to flat ground, so the game takes the disc back the
  moment it touches the real fairway and the roll, the lie and the score stay the game's own.
* The panel's **"TechDisc path, with wind"** option puts the game's own wind on that flight, so a
  headwind shortens it, a crosswind drifts it and the disc turns over into the wind the way the
  game's own disc does.
* The panel's **"Game engine as installed"** option gives back the game's aerodynamics exactly as
  they ship, asking nothing of the TechDisc servers.
* The panel's **"Game engine + fitted numbers"** option flies the game's own aerodynamics with
  numbers fitted against Tech Disc flights, which over nine molds came down within about 8 m of
  the Tech Disc flight on the worst throw.
* The tuning this build carries covers every disc the bag deals rather than three of them, and
  `TechDisc.TunedFlightFile = tuned-flight-all-discs.cfg` asks for that whole set.
* A swing made with the game's own mouse controls, and every putt, fly the game's physics
  untouched, so a flight option reaches only discs thrown with your Tech Disc.
* A disc that comes into contact with anything — ground, a trunk, the chains, a brush of grass —
  is handed back to the game's own physics for the rest of that flight.
* The flight choice is four radio options in the panel rather than three tick boxes, so a
  settings file can no longer hold two engines at once.
* **P** moves that choice to the next engine without leaving the hole, and **G** throws the last
  throw again on whichever engine is selected now — which is how one throw is read on two engines.
* The panel's **"Selected engine for every throw"** box puts the chosen engine on every disc, your
  own swings and putts included, and the page says which discs it reaches.
* The new **"No in-game putting mode"** box throws a Tech Disc throw made while the game is in
  putting mode as the throw it was reported rather than as a game putt.
* The **"Wind off for the selected engine"** box silences the hole's breeze for whichever engine
  is selected.

## What the screen says

* The box on the left of the screen now names the engine flying the disc and prints the distance
  the game scored once it lands.
* Its last line names the keys that work on the tee: `arrows aim  z/x/bs = lie  P engine  G repeat`.
* Each control on the control panel now has one short line of its own under it instead of a
  paragraph shared by a group of them.
* Two boxes nobody needed left the panel — "Release the disc when a throw arrives" and the nose
  sign — and both settings still do what they did, on by default.
* One switch, `Debug.EnableDebugControls`, turns off the keys that exist to measure the game
  rather than play it, so nothing swings a disc you did not swing.

## The Driving Range

* A new **Driving Range** course is offered in the game's course lists: 3000 m of flat field with
  nothing standing on it and its basket 1000 m out, so a hole there is a dozen throws rather than
  two.
* It comes in four layouts over that one field that differ only in the air above it — calm, then
  light, moderate and strong breeze at 4, 8 and 12 m/s — each card naming nothing but its own
  wind band.
* Offering it is all the switch does: nothing about a hole you play moves until a layout is
  picked, every course the game ships stays in the list beside it, and the panel's box puts the
  lists back to as shipped.
* The menu's COURSES grid still draws only the courses its own prefab carries, so a Driving Range
  card there is still open, and until it lands the field is flown with the panel's **"Loaded hole
  becomes that field"** box.

## Installing, the version, and taking it out

* **Fixed:** an uninstall that could not delete the loader — almost always a game still running —
  no longer leaves it behind quietly; it now says which file it could not remove, keeps its marker
  beside that file, and the next uninstall takes the leftover out.
* Until that leftover is gone, the panel and `mod.cmd status` say **NOT FULLY UNINSTALLED** rather
  than calling the game folder clean.
* The setup program, the files it installs and the version the game logs are one number now,
  worked out from the source rather than typed, so the version in Add/Remove Programs names the
  build you installed.
* A fresh install starts on this mod's own normal-play settings rather than on whatever the
  machine that built it had been left holding.
* The panel's shortcut is named **"DGM tech disc mod control panel"** on the Desktop and in the
  Start menu.
* The readme that ships with the install no longer promises a logs folder the loader does not
  write; the mod's log is `BepInEx\LogOutput.log`.
