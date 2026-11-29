Tech Disc mod - installed alongside Disc Golf Masters
=====================================================

Where things are
----------------
<game folder>\              Disc Golf Masters, installed by Steam
  winhttp.dll               the loader the game process picks up
  doorstop_config.ini       which loader to load, and whether it loads at all
  BepInEx\                  BepInEx 6, the plugin, and its config
    core\                   the loader itself
    plugins\TechDiscInput.Il2Cpp.dll     the plugin
    config\com.techdisc.input.cfg        the mod's switches
    config\BepInEx.cfg                   the loader's switches
    LogOutput.log           what the plugin printed at the last launch
    logs\                  past launches
  dotnet\                   .NET 6 coreclr the loader starts the game's domain with
  TechDiscMod\              this folder: the control panel and the command-line switches
    TechDiscModGui.exe      the panel: the switches in a window
    tools\mod.cmd           the switches in a command prompt
    tools\techdisc-token.cmd  shows whether a Play token is on file (never prints it)

The switches
------------
One switch decides everything: whether the plugin is loaded. The mod has no in-game key that
presses it and no menu - the game has no mod menu, so it is pressed from here.

  TechDiscMod\tools\mod.cmd status      what the next launch will do
  TechDiscMod\tools\mod.cmd enable      a Tech Disc swing throws the disc from the next launch
  TechDiscMod\tools\mod.cmd disable     the game's own swings throw the normal disc
  TechDiscMod\tools\mod.cmd play-normal what you swing with when a Tech Disc throw arrives
  TechDiscMod\tools\mod.cmd play-harness  swing with your Tech Disc settings
  TechDiscMod\tools\mod.cmd launch      start the game through Steam

Or open TechDiscModGui.exe, which shows the same and lets you launch the game and read its
last launch. Either way the change takes effect at the next launch.

Your swing settings, and Tech Disc online play
----------------------------------------------
While the plugin loads, Tech Disc online play is off on this machine: the game refuses its
anti-cheat handshake once a modification is present. Offline swings, practice and local games
are unaffected. To go back online, run mod.cmd disable (or untick the switch in the panel).

The game writes your Tech Disc Play token to its own save folder, which this mod cannot read.
Paste it into the panel once - Tech Disc Play token box, Save - and the plugin can then hand
your swings to the disc. It expires on the date the panel shows; paste a fresh one when it does.

After a game update
-------------------
A Steam "verify integrity" or a game update can put the game's own winhttp.dll back and drop
the loader. Run the installer again: it detects the install and re-stages the loader. Nothing
about your settings is lost - they are in BepInEx\config.

Taking it out
-------------
Uninstall "Tech Disc mod for Disc Golf Masters" in Add and remove programs. It removes the
loader, the config it wrote, BepInEx, the plugin and this folder. The game's own files are
never modified, so the game is as it was installed.
