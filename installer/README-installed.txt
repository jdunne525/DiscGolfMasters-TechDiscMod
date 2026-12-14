Tech Disc mod - installed alongside Disc Golf Masters
=====================================================

Installed means working. There is no switch to turn the mod on and none to turn it off: the
mod is installed, so from the next launch a throw on your Tech Disc throws the disc in the
game. To play the game exactly as shipped again, uninstall it.

Opening the panel
-----------------
"DGM tech disc mod control panel" - a shortcut on the Desktop and in the Start menu, or this file:

  <mod folder>\TechDiscMod\TechDiscModGui.exe

The panel opens by itself at the end of the install. It shows what is installed, holds your
Tech Disc Play token, and starts the game.

The mods on this loader - one window
------------------------------------
"Disc Golf Masters Mod Manager" - a shortcut in the Start menu, and on the Desktop unless that box
was unticked - opens the mod manager. It lists every mod installed on this loader, this one
and any other, and from there each one is installed, switched off, switched back on, and uninstalled
on its own; "Take every mod out" leaves the game loading with no mods at all. A mod's own control
panel opens from that window too, by running that mod's own program - this panel is that program for
the tech disc mod, and the manager never reads its settings. Taking the last mod out takes the loader
and this window with it, which puts the game folder back to what
Steam installed.

It is installed with whichever mod you installed first: there is no loader to install on its own and
nothing to run afterwards. The same verbs are on the command line, in
TechDiscMod\tools\loader.cmd, if you prefer that.

Where things are
----------------
<game folder>\              Disc Golf Masters, installed by Steam
  winhttp.dll               the loader the game process picks up
  doorstop_config.ini       which loader to load - the mod loader's own file, marked as such,
                            switched on and pointing at the mod folder below. Neither mod
                            overwrites it; whichever mod installed first brought it in.

<mod folder>\               the mod's own folder - C:\Games\DiscGolfMasters_TechDiscMod unless
                            another was chosen at install
  winhttp.dll               the same loader, kept here so mod.cmd can put it back in the game
  BepInEx\                  BepInEx 6, the plugin, and its config
    core\                   the loader itself
    plugins\TechDiscInput.Il2Cpp.dll     the plugin
    config\com.techdisc.input.cfg        the mod's few choices
    config\BepInEx.cfg                   the loader's switches
    LogOutput.log           what the plugin printed at the last launch - each launch writes a new
                            one over it, so this is the launch you are reading about, not the
                            history of them
  dotnet\                   .NET 6 coreclr the loader starts the game's domain with
  loader\                   the mod loader's own files: its library, its command line, and its
                            manager ModLoaderGui.exe. Whoever installed first put these down - this
                            setup, or the other mod's setup - and they go only when the last mod on
                            the loader is uninstalled
  loader-mods.json          the loader's registry: every mod installed on it, its version, its
                            plugin, whether it loads, and which files an uninstall of it removes.
                            It also names the manager and the shortcuts that open it, so removing
                            the loader takes them out by name rather than by hunting for them
  TechDiscMod\              the control panel and the command-line switches
    TechDiscModGui.exe      the panel: the same thing in a window
    game-folder.txt         which game this install loads into
    tools\mod.cmd           the same thing in a command prompt
    tools\loader.cmd        the mod loader's verbs: status, enable, disable, uninstall of either
                            mod, adopt for an install made before the loader repo existed
    tools\techdisc-token.cmd  shows whether a Play token is on file (never prints it)

BepInEx\plugins is the loader's plugin folder, and the loader loads every plugin dll it finds
there, subfolders included. Another mod can sit beside this one - Course Studio's
CustomCourseLoader does that on purpose, installing itself onto the loader whichever mod brought it
in first - and its own courses and imported maps sit under it in
BepInEx\plugins\CustomCourseLoader. That folder is that mod's, and nothing here deletes it.
Either mod can be switched off and back on (tools\loader.cmd disable -Mod <id>, then enable -Mod
<id>: that mod's dll is renamed aside, its data untouched), and each mod's uninstall removes only
that mod's files. The loader and the game folder's two files go only when the last mod on it is
gone, which puts the game folder back to what Steam installed.

The command line, if you want it
--------------------------------
  TechDiscMod\tools\mod.cmd status       what is installed, and what the next launch does
  TechDiscMod\tools\loader.cmd status    every mod on this loader, its state, and what an uninstall
                                         of each one removes
  TechDiscMod\tools\loader.cmd disable -Mod coursestudio   switch the other mod off, one command;
                                         enable -Mod coursestudio puts it back
  TechDiscMod\tools\loader.cmd gui       put the Disc Golf Masters Mod Manager back, with its
                                         shortcut, on a loader that is already here
  TechDiscMod\tools\loader.cmd install-offered -Mod techdiscmod
                                         put this mod back from the copy it left in the loader, with
                                         no setup program and no repo on the machine
  TechDiscMod\tools\mod.cmd install      put the game folder's two files back in (e.g. after a
                                         game update)
  TechDiscMod\tools\mod.cmd uninstall    take them out: the game starts exactly as shipped
                                         (also removes a winhttp.dll left behind by an uninstall
                                         that could not delete it - close the game and run it again)
  TechDiscMod\tools\mod.cmd play-normal  what a swing throws with when no Tech Disc throw arrives

Either way the change takes effect at the next launch.

Your Play token, and online play
--------------------------------
Paste your Tech Disc Play token into the panel once - the Tech Disc API key box, Save key -
and the plugin can then read your throws. It is pasted here because the game writes its own
copy somewhere this mod cannot read. It expires on the date the panel shows; paste a fresh one
when it does. Nothing prints the token.

While the mod is installed, the game's online modes are closed on this machine: the game
refuses its anti-cheat handshake once a modification is present. Solo rounds, practice and
offline games are unaffected.

After the first launch
----------------------
The game shows a "GAME MODIFICATION DETECTED - Online modes will currently be unavailable"
dialog: press Enter and it continues.

If the mod stops loading
------------------------
Steam can carry a loader variable of its own. Restarting Steam from inside a modded game gives
Steam that game's DOORSTOP_* variables, and from then on Steam hands DOORSTOP_DISABLE to every
game it launches: the loader loads, does nothing, and the game starts exactly as shipped, with
nothing about this install changed. This install's doorstop_config.ini says
ignore_disable_switch = true, so that inherited variable is ignored and the mod loads anyway.
Restarting Steam from the Desktop rather than from a game clears the variable, but nothing here
depends on it. The switches that do work are the enabled line in that ini and the two files in
the game folder - mod.cmd install puts them back, mod.cmd uninstall and Add and remove programs
take them out.

After a game update
-------------------
A Steam "verify integrity" or a game update can put the game's own winhttp.dll back and drop
the loader. Run this setup program again - it detects the install and puts the loader back -
or run TechDiscMod\tools\mod.cmd install. Nothing about your settings is lost: they are in
BepInEx\config.

Taking it out
-------------
Uninstall "Tech Disc mod for Disc Golf Masters" in Add and remove programs. It removes the
mod's folder and the two files the game folder was given: the loader, the config it wrote,
BepInEx, the plugin, the panel and the shortcuts. Close the game first - a running game holds
the loader, so the uninstall says so and removes nothing rather than leave half of it behind.
The game's own files are never modified, so the game is as Steam installed it.

With another mod's plugin in BepInEx\plugins the uninstall sweeps nothing: it takes out the
files this setup wrote - the plugin dll, the loader's core, the panel, the game folder's two
files - and leaves the mod's folder standing so that mod's plugin, courses and maps stay.
Nothing loads them after that, because the game folder no longer names a loader; that mod's own
setup program gives it one. Deleting the mod's folder by hand takes that mod out with it.

If a loader could not be deleted the game folder keeps it, and keeps its doorstop_config.ini
beside it so that it can be named and removed later: the panel and mod.cmd then say NOT FULLY
UNINSTALLED rather than calling the folder clean. Close the game and run
TechDiscMod\tools\mod.cmd uninstall - it takes a leftover loader out even once the config is
gone - or delete those two files by hand.
