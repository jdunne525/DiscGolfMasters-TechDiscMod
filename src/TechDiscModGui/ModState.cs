// A snapshot of everything the panel shows, read from the files on disk. Read-only: the
// panel changes state by running the same tools\*.ps1 that tools\mod.cmd runs (see
// ModTasks), so this class never writes and cannot drift from what the scripts do.
//
// What it answers, in the order a person asks:
//   which game, is it the build this mod is for, where BepInEx and the plugin dll are,
//   are the two files in the game folder (installed) - and installed means it loads, because
//   there is no on/off switch: the only line that decides it is written by the install,
//   and when the folder is only half uninstalled - a winhttp.dll left where an uninstall could
//   not delete it, with its doorstop_config.ini gone - which is said as that and never as
//   "uninstalled", because the file is still there and still removable,
//   the throw source - the Tech Disc, whenever the mod loads: there is no key for it, so
//   what this class reads instead is whether the config still holds the key the plugin no
//   longer reads, and the two settings the plugin keeps for itself now (auto-release, the
//   nose-angle sign), which the report says and the panel no longer writes,
//   is there a play token, how big it is, when it dies - never what it says.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TechDiscInput;
using TechDiscReader;

namespace TechDiscModGui
{
    public sealed class ModState
    {
        public const string PluginConfigName = "com.techdisc.input.cfg";

        public string RepoDir;
        public string ToolsDir;
        public string GameDir;
        public string GameExe;
        public string DeployDir;
        public string IniPath;
        public string ShimPath;
        public string PluginDllPath;
        public string BepInExCorePath;
        public string LogPath;
        public string ConfigPath;
        public string TokenPath;
        public string BaseUrl;

        public bool HasRepo;
        public bool HasBuildScript;
        /// True when this panel was installed inside the game folder - which is what happens
        /// when the person points TechDiscMod-Setup.exe at the game itself. That install knows
        /// where it is without asking Steam. An install in a folder of the mod's own is
        /// recognised by the game-folder.txt it writes instead.
        public bool InstalledInGame;
        public bool HasGame;
        public bool IsIl2Cpp;
        public bool ShimPresent;
        public bool IniPresent;
        public bool IniIsOurs;
        /// The game folder's ini carries the shared mod loader's marker: the loader repo owns
        /// doorstop_config.ini and winhttp.dll, whether this mod brought it in or the other mod did.
        public bool IniIsLoaderOwned;
        /// Where the loader rooted at the deploy folder records its mods, and what it records.
        public string LoaderRegistryPath;
        public bool LoaderRegistryPresent;
        public string LoaderOwner = "";
        public string LoaderRoot = "";
        public string LoaderPluginDir = "";
        public bool LoaderSaysAdopted;
        public List<LoaderMod> LoaderMods = new List<LoaderMod>();
        /// Which of these mods is this panel's own mod, read by its id rather than by its name.
        public const string OwnModId = "techdiscmod";
        public bool Installed;
        /// What the loader shim's bytes say: "doorstop", "not-doorstop", "unreadable" (a handle
        /// nobody else will share - the file an uninstall cannot delete) or "absent".
        public string ShimContent;
        /// Witness that this mod's files belong to this game folder, used only when the ini that
        /// would have said so is gone. See ModPaths.HasModFilesForGame.
        public bool ModFilesSeen;
        /// Whose winhttp.dll the game folder holds - ModPaths.ShimClaim, the same rule
        /// tools\dgm-paths.ps1 answers with.
        public string ShimClaim;
        public bool DeployPresent;
        public bool BepInExPresent;
        public bool PluginPresent;
        public bool LogPresent;
        public bool ConfigPresent;
        public bool GameRunning;

        /// "true", "false", or null when the ini has no enabled line. Only an older build
        /// writes false: an install writes true, so a mod that is installed loads.
        public string DoorstopEnabled;
        /// The value of TechDisc.Enabled in the plugin's config, or null when there is none.
        /// The plugin no longer reads that key - the Tech Disc is the throw source, with nothing
        /// to switch - so a config a previous run left behind holds it and says nothing.
        public string StaleSourceKey;
        public bool AutoThrow;
        public bool InvertNose;
        public bool ShowStatusHud;
        /// TechDisc.FlightEngine: the app's selection, one of the four names FlightRule.Options
        /// holds. Empty means the file names no engine, which is what makes the three switches
        /// below answer - see FlightOption, which is the same call the plugin makes.
        public string FlightEngine = "";
        /// TechDisc.ForceDisableWind: the box that overrides the selection about the wind and about
        /// nothing else. On, the game's wind samples answer calm and no wind term is put on a
        /// simulated path, whichever engine is selected - including TechDiscWithWind, the option
        /// that asks for one. It changes no engine and no throw source.
        public bool ForceDisableWind;
        /// TechDisc.SimulatedFlight. One of the three switches the selection replaced: it is the
        /// plugin's runtime state for a driven disc, written to match the selection, and it is read
        /// as an engine only when TechDisc.FlightEngine names nothing. A config that never held it
        /// reads as off, and the plugin still flies a path on the next launch, because the selection
        /// that names nothing falls back on TechDiscWithWind and that engine is this switch.
        public bool SimulatedFlight;
        /// TechDisc.TunedFlight. Off is the plugin's own default and the game's aerodynamics as
        /// installed. On, the game's own engine flies a disc thrown with your Tech Disc with the
        /// fitted numbers from tuned-flight.cfg put on them: nothing is asked of the TechDisc
        /// servers, the hole's wind and the hole's terrain stay in the flight, and the numbers come
        /// from a fitting done offline against the saved flights (see analysis\tuned-physics\README.md).
        /// A disc thrown with the game's own controls, and a putt, fly unmodified while it is on -
        /// the fitted numbers are a Tech Disc correction - unless the override box below is on or a
        /// measurement run is armed.
        public bool TunedFlight;
        /// TechDisc.SimulatedFlightWind. Off in a config that never held it: a disc flying a
        /// simulated path would then fly the still-air path the servers returned, because that
        /// request carries no wind and a still-air path cannot be turned into a wind flight
        /// afterwards. The selection that names nothing asks for it anyway, because the default
        /// option is TechDiscWithWind. On, the wind the game would hand its aerodynamics is applied
        /// to the disc as the two wind terms the shipped step pushes on a body - its downwind push
        /// and the drag the changed airspeed adds - so the path is still the path, with a wind
        /// moving it.
        public bool SimulatedFlightWind;
        /// TechDisc.TunedFlightFile: a tuned-flight.cfg named by the config. Empty is the plugin's
        /// own search; a rooted path is used as given. Read so the panel can say whether the tuned
        /// option has anything to lay on the game's engine.
        public string TunedFlightFile = "";
        /// <summary>
        /// The engine this config flies a disc on: TechDisc.FlightEngine where it names one of the
        /// four options, the engine one of the three switches it replaced names where it does not,
        /// and FlightRule's default - the Tech Disc flight with the game's wind on it - where
        /// nothing is named. It is FlightRule's own answer, the same call the plugin makes at the release, so
        /// the panel cannot show one engine and the log fly another.
        /// </summary>
        internal FlightEngineOption FlightOption =>
            FlightRule.EffectiveOption(FlightEngine ?? "", SimulatedFlight, TunedFlight,
                                       SimulatedFlightWind, out _);

        /// Whether a tuned-flight.cfg sits where the plugin reads one. The tuned option is the game's
        /// engine with that file's numbers on it; with no file it lays nothing and flies exactly what
        /// the option that moves nothing flies, so a radio that offered "tuned" without saying which
        /// of the two it is offers a comparison that cannot be told apart.
        ///
        /// The places are TunedFlight's own search: a path the config names, next to the plugin's dll
        /// in the game's and the deploy folder's `BepInEx\plugins`, the game's data folder under
        /// LocalLow, and the repository's `analysis\tuned-physics`, which is where the tuner writes it.
        /// A state that knows none of those folders knows nothing about the file, which is what
        /// `TuningFileUnknown` says rather than a wrong "missing".
        /// </summary>
        public static bool TuningFileIn(string tunedFlightFile, string modFolder, string dataFolder,
                                        string repoDir)
        {
            var f = (tunedFlightFile ?? "").Trim();
            var candidates = new System.Collections.Generic.List<string>();
            if (f.Length > 0)
            {
                if (Path.IsPathRooted(f)) candidates.Add(f);
                else
                {
                    if (!string.IsNullOrEmpty(modFolder)) candidates.Add(Path.Combine(modFolder, f));
                    if (!string.IsNullOrEmpty(dataFolder)) candidates.Add(Path.Combine(dataFolder, f));
                }
            }
            else
            {
                const string name = "tuned-flight.cfg";
                if (!string.IsNullOrEmpty(modFolder)) candidates.Add(Path.Combine(modFolder, name));
                if (!string.IsNullOrEmpty(dataFolder)) candidates.Add(Path.Combine(dataFolder, name));
                if (!string.IsNullOrEmpty(repoDir))
                    candidates.Add(Path.Combine(repoDir, Path.Combine("analysis", "tuned-physics", name)));
            }
            foreach (var c in candidates)
                try { if (File.Exists(c)) return true; } catch (Exception) { }
            return false;
        }

        /// The game's data folder the plugin looks in. This is the path `TunedFlight` builds - the
        /// folder above Roaming, then `Low\Spinoff Games\Disc Golf Masters\TechDiscInput` - so the
        /// panel and the plugin cannot look in two different places.
        private static string LocalLowTechDiscFolder()
        {
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) ?? "";
            var above = roaming.Length > 0 ? Path.GetDirectoryName(roaming) : "";
            return Path.Combine(above ?? "", Path.Combine("Low", "Spinoff Games", "Disc Golf Masters", "TechDiscInput"));
        }

        /// Where the plugin's dll sits in a game or deploy folder, which is the folder `TunedFlight`
        /// calls ModFolder: the tuning is looked for beside the assembly that reads it.
        private static string PluginsFolder(string root) =>
            string.IsNullOrEmpty(root) ? "" : Path.Combine(root, Path.Combine("BepInEx", "plugins"));

        public bool TuningFileFound =>
            TuningFileIn(TunedFlightFile,
                         PluginsFolder(string.IsNullOrEmpty(DeployDir) ? GameDir : DeployDir),
                         LocalLowTechDiscFolder(), RepoDir);

        /// Whether this state knows nothing about where a tuning would be - no game, no deploy
        /// folder, no repository. A hand-built state (a report before a read, a panel check) is in
        /// that case, and saying "no tuning file" for it would be the panel claiming something it
        /// never looked at.
        public bool TuningFileUnknown =>
            string.IsNullOrEmpty(DeployDir) && string.IsNullOrEmpty(GameDir) && string.IsNullOrEmpty(RepoDir);

        /// The state worth saying out: the folders are known and none of them holds the file.
        public bool TuningFileMissing => !TuningFileUnknown && !TuningFileFound;

        /// <summary>What decided FlightOption: null when TechDisc.FlightEngine did, a sentence
        /// naming an old switch when one of those did. Said out when it is not null, because the
        /// radio then shows an engine its own key did not choose.</summary>
        internal string FlightOptionSource
        {
            get
            {
                FlightRule.EffectiveOption(FlightEngine ?? "", SimulatedFlight, TunedFlight,
                                           SimulatedFlightWind, out var saidBy);
                return saidBy;
            }
        }
        /// TechDisc.AlwaysUseSelectedEngine: the override box. Off (the default, and normal play)
        /// the engine the selection names is used for a disc thrown with your Tech Disc, and a disc
        /// thrown with the game's own controls or thrown as a putt flies the game's own physics
        /// engine unmodified - the tuning and the simulated path are Tech Disc
        /// corrections, and none of them describes a swing made with the mouse or a putt. On, the
        /// engine the selection names flies every disc however it was thrown. Either way a disc
        /// comes back to the game's unmodified engine the moment it touches anything.
        public bool AlwaysUseSelectedEngine;
        /// TechDisc.PuttingUsesSelectedEngine: the putting box. Off - the default, and normal play -
        /// is the game's own putting mode: a Tech Disc thrown while the game is putting throws a game
        /// putt, at a speed the game takes from the distance to the basket, on the game's own engine,
        /// with none of the Tech Disc's numbers on the disc. On, a Tech Disc throw thrown in putting
        /// mode is thrown as the throw it was reported: its own numbers on the disc and the engine the
        /// selection names flying it. A putt swung with the game's own controls is the game's either
        /// way, because it is not a Tech Disc throw.
        public bool PuttingUsesSelectedEngine;
        /// TechDisc.TestFlightEngine's cousin Debug.TestFlightEngine: this session is testing a
        /// flight engine on purpose, so the engine the selection names flies every throw of it -
        /// the way a comparison between two engines is made. Off by default.
        public bool TestFlightEngine;
        /// Which key says this session is measuring flights, or empty for an ordinary session.
        /// The harness keys say the same thing as Debug.TestFlightEngine, and a session that
        /// throws with the game's own controls while one of them is armed is a measurement run,
        /// not normal play.
        public string FlightDebugMode = "";
        /// Debug.WindOverride: the wind a measurement run names, "along/across/up" m/s against
        /// each throw's own aim, or empty for the hole's own wind. A harness key, empty by
        /// default; said in the report because a flight read against another run's is the wrong
        /// conclusion if a named wind was armed and nobody said it.
        public string WindOverride = "";
        /// TechDisc.DrivingRangeCourse: the Driving Range course - one huge flat field, offered in
        /// layouts that differ only in the air over it - offered in the game's course lists. On by
        /// default, because that field and its still air are what this mod's flights are measured
        /// against. It is offered rather than forced: playing the card is the only thing the key
        /// does, no other hole is touched, and off puts the course lists back to exactly what the
        /// game ships.
        public bool DrivingRangeCourse = true;
        /// Debug.DrivingRangeOnHole: the harness's version of the same field, put onto whatever hole
        /// is loaded. Off by default, because it flattens a hole of another course, which is a
        /// measurement run's decision and not normal play.
        public bool DrivingRangeOnHole;
        /// TechDisc.DrivingRangeBaseLayout: which layout lends the range its scene and its hole.
        /// Empty, the default, is the plugin's own preference - the first loaded layout whose scene
        /// this build can load, Canon Park first. A name that matches nothing is why a card is not
        /// added, and the log says it.
        public string DrivingRangeBaseLayout = "";
        /// TechDisc.DrivingRangeLayout: which of the range's layouts the air over a field comes from
        /// when the round names none - a Debug.DrivingRangeOnHole run, or a round that says it is the
        /// range without saying which layout of it. Empty, the default, is the calm field, so a
        /// measurement run flies the air every flight record in this repo was thrown in. The layout
        /// pressed on the card brings its own wind and this key does not overwrite that pick.
        public string DrivingRangeLayout = "";
        /// <summary>
        /// Controls.EngineKey: the key that moves the flight selection to its next option in game.
        /// The plugin's default ("P") when the file names nothing, because that is what the next
        /// launch will answer; empty in the file means no key, which is what the report says rather
        /// than what it hides behind the default.
        /// </summary>
        public string EngineKey = FlightRule.DefaultEngineKey;

        /// <summary>
        /// Controls.ReplayKey: the key that throws the last throw again. Read the same way as the
        /// engine key - the plugin's default when the file says nothing, and what the file holds when
        /// it holds a name, because a name the input system will not read is worth seeing in the box
        /// rather than hidden behind the default.
        /// </summary>
        public string ReplayKey = FlightRule.DefaultReplayKey;

        /// <summary>
        /// Debug.EnableDebugControls: the switch on the keys that measure the game rather than play
        /// it - F9, F10, F12 and the repeat key. On unless the file says off: that is the plugin's
        /// default, and a file that never mentions the switch means the keys are read.
        /// </summary>
        public bool DebugControls = true;

        public DateTime PluginBuiltUtc;
        public DateTime LogLastWriteUtc;
        public long LogBytes;

        public string TokenSource;        // "env", "file", or "" for none
        public string TokenDescribe;      // length and fingerprint, never the token
        public string TokenExpiryText;    // from the token's own exp claim
        public DateTime TokenExpiryUtc;
        public bool TokenExpiryKnown;
        public bool EnvTokenSet;
        public DateTime TokenFileUtc;

        public static ModState Read(string configuredGameDir)
        {
            var s = new ModState();

            s.RepoDir = ModPaths.FindRepoDir();
            s.HasRepo = !string.IsNullOrEmpty(s.RepoDir) && Directory.Exists(s.RepoDir);
            s.ToolsDir = s.HasRepo ? Path.Combine(s.RepoDir, "tools") : null;
            s.HasBuildScript = s.HasRepo && File.Exists(Path.Combine(s.ToolsDir, "build-deploy-il2cpp.ps1"));

            s.GameDir = ModPaths.FindGameDir(configuredGameDir);
            s.HasGame = !string.IsNullOrEmpty(s.GameDir);
            s.InstalledInGame = ModPaths.InstalledGameDir() != null;
            if (s.HasGame)
            {
                s.GameExe = Path.Combine(s.GameDir, ModPaths.ExeName);
                s.IsIl2Cpp = ModPaths.IsIl2Cpp(s.GameDir);
            }

            // what to fall back on when nothing says where BepInEx is: a mod folder install has
            // its loader in the mod's own folder, an install standing inside the game folder has
            // it there, and a repo build has it in the sandbox folder a build script fills
            var fallbackDeploy = ModPaths.ModHomeDir()
                                 ?? (s.InstalledInGame && s.HasGame
                                       ? s.GameDir
                                       : ModPaths.DefaultDeployDir(s.RepoDir));

            if (s.HasGame)
            {
                s.IniPath = Path.Combine(s.GameDir, "doorstop_config.ini");
                s.ShimPath = Path.Combine(s.GameDir, "winhttp.dll");
                s.IniPresent = File.Exists(s.IniPath);
                s.ShimPresent = File.Exists(s.ShimPath);

                string iniText = null;
                if (s.IniPresent)
                {
                    try { iniText = File.ReadAllText(s.IniPath); } catch (Exception) { iniText = null; }
                }
                s.IniIsOurs = iniText != null && iniText.Contains(ModPaths.DoorstopMarker);
                s.IniIsLoaderOwned = ModPaths.IniIsLoaderOwned(iniText);
                s.DoorstopEnabled = iniText == null ? null : IniFile.Read(iniText, "General", "enabled");

                // The ini's answer only when that folder is really there: an ini an uninstall
                // left behind names a loader that has gone, and every action would then be
                // aimed at a folder that does not exist.
                var fromIni = ModPaths.DeployDirFromIni(iniText);
                s.DeployDir = (fromIni != null && Directory.Exists(fromIni))
                    ? fromIni
                    : (s.IsIl2Cpp && Directory.Exists(Path.Combine(s.GameDir, "BepInEx", "core"))
                        ? s.GameDir                     // a mod folder chosen inside the game
                        : fallbackDeploy);
            }
            else
            {
                s.DeployDir = fallbackDeploy;
            }

            if (!string.IsNullOrEmpty(s.DeployDir))
            {
                s.DeployPresent = Directory.Exists(s.DeployDir);
                s.BepInExCorePath = Path.Combine(s.DeployDir, "BepInEx", "core");
                s.BepInExPresent = Directory.Exists(s.BepInExCorePath);
                s.LogPath = Path.Combine(s.DeployDir, "BepInEx", "LogOutput.log");
                s.ConfigPath = Path.Combine(s.DeployDir, "BepInEx", "config", PluginConfigName);
                s.ConfigPresent = File.Exists(s.ConfigPath);
                s.LogPresent = File.Exists(s.LogPath);

                var il2cppDll = Path.Combine(s.DeployDir, "BepInEx", "plugins", "TechDiscInput.Il2Cpp.dll");
                s.PluginDllPath = File.Exists(il2cppDll) ? il2cppDll : null;
                s.PluginPresent = s.PluginDllPath != null;
                // The loader's own record of what loads through it, read from the folder the ini
                // points at. Its absence says nothing bad: a loader installed before the loader
                // repo existed has no registry yet, and the panel then says so and offers Adopt.
                s.LoaderRegistryPath = LoaderRegistry.PathFor(s.DeployDir);
                s.LoaderRegistryPresent = !string.IsNullOrEmpty(s.LoaderRegistryPath) &&
                                         File.Exists(s.LoaderRegistryPath);
                if (s.LoaderRegistryPresent)
                {
                    s.LoaderMods = LoaderRegistry.Read(s.LoaderRegistryPath);
                    s.LoaderOwner = LoaderRegistry.OwnerOf(s.LoaderRegistryPath);
                    s.LoaderRoot = LoaderRegistry.RootOf(s.LoaderRegistryPath);
                    s.LoaderPluginDir = LoaderRegistry.PluginDirOf(s.LoaderRegistryPath);
                    s.LoaderSaysAdopted = LoaderRegistry.SaysAdopted(s.LoaderRegistryPath);
                }
                if (s.PluginPresent)
                {
                    try { s.PluginBuiltUtc = File.GetLastWriteTimeUtc(s.PluginDllPath); }
                    catch (Exception) { s.PluginBuiltUtc = DateTime.MinValue; }
                }
                if (s.LogPresent)
                {
                    try
                    {
                        var fi = new FileInfo(s.LogPath);
                        s.LogLastWriteUtc = fi.LastWriteTimeUtc;
                        s.LogBytes = fi.Length;
                    }
                    catch (Exception) { }
                }
            }

            // Whose loader the game folder holds, read once the deploy folder is known - the
            // deploy folder is one of the witnesses that this mod was installed for this game.
            if (s.HasGame)
            {
                s.ShimContent = ModPaths.ShimContent(s.ShimPath);
                s.ModFilesSeen = ModPaths.HasModFilesForGame(s.GameDir, s.DeployDir);
                s.ShimClaim = ModPaths.ShimClaim(s.IniPresent, s.IniIsOurs, s.ShimContent, s.ModFilesSeen);
                // Installed means a loader this mod put there, not any file with that name: a Steam
                // verify puts the game's own winhttp.dll back, and that pair loads nothing. A loader
                // the other mod brought in counts too, but only when this mod's plugin sits in its
                // plugin folder: that is the A9 state - the loader is not ours, the plugin is, and
                // the next launch loads it.
                s.Installed = (s.IniIsOurs || (s.IniIsLoaderOwned && s.PluginPresent)) &&
                              ModPaths.LoaderIsOurs(s.ShimContent);
            }
            else
            {
                s.ShimContent = "absent";
                s.ShimClaim = "none";
            }

            string cfgText = null;
            if (s.ConfigPresent)
            {
                try { cfgText = File.ReadAllText(s.ConfigPath); } catch (Exception) { cfgText = null; }
            }
            s.StaleSourceKey = cfgText == null ? null : IniFile.Read(cfgText, "TechDisc", "Enabled");
            // the plugin's own defaults, so an absent config file still shows the truth about
            // the next launch rather than an empty box
            s.AutoThrow = cfgText == null || !IsFalse(IniFile.Read(cfgText, "TechDisc", "AutoThrow"));
            s.InvertNose = cfgText == null || !IsFalse(IniFile.Read(cfgText, "TechDisc", "InvertNose"));
            s.ShowStatusHud = cfgText == null || !IsFalse(IniFile.Read(cfgText, "Debug", "ShowStatusHud"));
            // The selection, empty when the file holds no such key or was never written: empty is no
            // choice, which is what makes the three switches below answer and, when they name nothing
            // either, leaves FlightRule's default - the Tech Disc flight with the game's wind on it.
            s.FlightEngine = cfgText == null ? "" : (IniFile.Read(cfgText, "TechDisc", "FlightEngine") ?? "").Trim();
            // Off unless the config says it, like the other flight keys: a config that never
            // mentions it must not take the hole's wind out of a flight.
            s.ForceDisableWind = cfgText != null && IsTrue(IniFile.Read(cfgText, "TechDisc", "ForceDisableWind"));
            // Off unless the config says it, like the other flight keys: a config that never
            // mentions the box must leave a putt to the game's own putt swing, which is how the game
            // ships and how every flight record in this repo was made.
            s.PuttingUsesSelectedEngine = cfgText != null && IsTrue(IniFile.Read(cfgText, "TechDisc", "PuttingUsesSelectedEngine"));
            // The driving range: the field is offered by default, like the plugin's own entry, so a
            // config that never mentions it still offers the card; Debug.DrivingRangeOnHole stays off
            // unless the file says it, because it flattens the hole a person is playing.
            s.DrivingRangeCourse = cfgText == null || !IsFalse(IniFile.Read(cfgText, "TechDisc", "DrivingRangeCourse"));
            s.DrivingRangeOnHole = cfgText != null && IsTrue(IniFile.Read(cfgText, "Debug", "DrivingRangeOnHole"));
            s.DrivingRangeBaseLayout = cfgText == null
                                       ? ""
                                       : (IniFile.Read(cfgText, "TechDisc", "DrivingRangeBaseLayout") ?? "").Trim();
            // Empty unless the file names one, like the base layout above: a config that never
            // mentions a layout flies the calm field, which is the air every flight record in this
            // repo was thrown in, and a layout pressed on the card answers over this key anyway.
            s.DrivingRangeLayout = cfgText == null
                                   ? ""
                                   : (IniFile.Read(cfgText, "TechDisc", "DrivingRangeLayout") ?? "").Trim();
            // The one key whose plugin default is false: no config file at all means no driven disc,
            // not a simulated path on every throw.
            s.SimulatedFlight = cfgText != null && IsTrue(IniFile.Read(cfgText, "TechDisc", "SimulatedFlight"));
            // Off unless the config says otherwise, like SimulatedFlight: a config that never
            // mentions it must not put a tuning on the game's aerodynamics.
            s.TunedFlight = cfgText != null && IsTrue(IniFile.Read(cfgText, "TechDisc", "TunedFlight"));
            s.TunedFlightFile = IniFile.Read(cfgText, "TechDisc", "TunedFlightFile") ?? "";
            // Off unless the config says it, like the other two flight keys.
            s.SimulatedFlightWind = cfgText != null && IsTrue(IniFile.Read(cfgText, "TechDisc", "SimulatedFlightWind"));
            // Off unless the config says it, like the other flight keys: a config that never
            // mentions it must not take a Tech Disc engine onto the game's own swings.
            s.AlwaysUseSelectedEngine = cfgText != null && IsTrue(IniFile.Read(cfgText, "TechDisc", "AlwaysUseSelectedEngine"));
            s.TestFlightEngine = cfgText != null && IsTrue(IniFile.Read(cfgText, "Debug", "TestFlightEngine"));
            s.WindOverride = cfgText == null ? "" : (IniFile.Read(cfgText, "Debug", "WindOverride") ?? "");
            // The key that cycles the selection in game. The plugin's default when the file says
            // nothing; a key the file holds is shown as it was written, because a name the input
            // system does not read is a thing worth seeing rather than a box that silently shows P.
            s.EngineKey = cfgText == null
                          ? FlightRule.DefaultEngineKey
                          : (IniFile.Read(cfgText, "Controls", "EngineKey") ?? FlightRule.DefaultEngineKey).Trim();
            s.ReplayKey = ReplayKeyOf(cfgText);
            s.DebugControls = DebugControlsOf(cfgText);
            s.FlightDebugMode = FlightDebugModeOf(cfgText);
            s.BaseUrl = cfgText == null ? TechDiscClient.DefaultBaseUrl : NonEmpty(IniFile.Read(cfgText, "TechDisc", "BaseUrl"), TechDiscClient.DefaultBaseUrl);

            s.TokenPath = TechDiscTokenStore.DefaultTokenPath();
            s.EnvTokenSet = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TechDiscTokenStore.EnvVar));
            var token = TechDiscTokenStore.ReadToken(s.TokenPath, out var source);
            s.TokenSource = source ?? "";
            s.TokenDescribe = TechDiscTokenStore.Describe(token);
            s.TokenFileUtc = TechDiscTokenStore.LastWriteUtc(s.TokenPath);
            if (TechDiscTokenStore.TryReadExpiryMs(token, out var expMs))
            {
                s.TokenExpiryKnown = true;
                s.TokenExpiryUtc = DateTimeOffset.FromUnixTimeMilliseconds(expMs).UtcDateTime;
                var days = (s.TokenExpiryUtc - DateTime.UtcNow).TotalDays;
                s.TokenExpiryText = string.Format(CultureInfo.InvariantCulture,
                    "{0:yyyy-MM-dd HH:mm}Z ({1:+0.0;-0.0} days from now{2})",
                    s.TokenExpiryUtc, days, days < 7 ? " - rotate it soon, the API does not refresh tokens" : "");
            }
            else
            {
                s.TokenExpiryText = token.Length == 0
                    ? "no key stored"
                    : "not readable from the key (it is not a JWT with an exp claim)";
            }

            try
            {
                foreach (var p in System.Diagnostics.Process.GetProcessesByName(ModPaths.ProcessName))
                {
                    p.Dispose();
                    s.GameRunning = true;
                }
            }
            catch (Exception) { }

            return s;
        }

        /// Does the mod load at the next launch? The ini's enabled line says so, and only of a
        /// folder that really holds this mod's loader: an ini left behind by an unfinished
        /// uninstall, or a Steam verify that put the game's own winhttp.dll back over the loader,
        /// still reads enabled = true and loads nothing.
        public bool LoadsAtNextLaunch => Installed &&
            string.Equals(DoorstopEnabled, "true", StringComparison.OrdinalIgnoreCase);
        public bool TokenPresent => TokenSource == "env" || TokenSource == "file";
        public bool TokenExpiresSoon => TokenExpiryKnown && (TokenExpiryUtc - DateTime.UtcNow).TotalDays < 7;
        /// The one game this mod loads into: the shipped IL2CPP build (Steam app 2819400).
        public bool SupportedInstall => HasGame && IsIl2Cpp;

        /// The half-uninstalled state: the loader is still in the game folder and the ini that
        /// named it is gone. Nothing loads at the next launch, but the folder is not back to as
        /// shipped, and the file still has to be deleted - by Uninstall, once nothing holds it.
        public bool ShimLeftBehind => ShimClaim == "ours-leftover";
        /// The winhttp.dll in the game folder is a loader this mod put there: its own strings, or a
        /// file no other process will share, which is the loader a running game holds.
        public bool LoaderIsOurs => ShimPresent && ModPaths.LoaderIsOurs(ShimContent);
        /// The other half state: an ini of ours with no loader of ours beside it, which Uninstall
        /// removes. The file beside it can be the game's own winhttp.dll - see the next one.
        public bool IniWithoutShim => IniIsOurs && !LoaderIsOurs;
        /// Our ini beside the game's own winhttp.dll: a Steam verify or a game update put that
        /// library back over the loader. Nothing loads, the ini is ours to remove, and the library
        /// is the game's to keep.
        public bool OwnLibraryBesideOurIni => ShimClaim == "ours-ini-only";
        /// Something of this mod is still in the game folder even though the mod does not load.
        public bool NotFullyUninstalled => ShimLeftBehind || IniWithoutShim;

        /// What the panel calls the folder it found: the build the mod is for, or the reason
        /// the folder it found is not.
        public string BackendText()
        {
            if (!HasGame) return "-";
            return IsIl2Cpp
                ? "IL2CPP - the shipped EA build (BepInEx 6)"
                : "not an IL2CPP install - this mod loads the shipped build (Steam app 2819400) only";
        }

        /// The banner the panel leads with - the one thing the person came here to know. There
        /// are two answers, not three: installed, or not installed - except the folder an
        /// unfinished uninstall left, which is neither and has to be said as itself.
        public string Banner()
        {
            if (!HasGame) return "No Disc Golf Masters install found. Pick the game folder.";
            if (!IsIl2Cpp) return "NOT THE SHIPPED BUILD - " + GameDir + " holds no GameAssembly.dll, and this mod loads the shipped IL2CPP build only.";
            if (ShimLeftBehind)
                return "NOT FULLY UNINSTALLED - the game folder still holds winhttp.dll, and the " +
                       "doorstop_config.ini that named it is gone, so nothing loads at the next launch " +
                       "but the folder is not back to as shipped either. Press Uninstall and that file " +
                       "goes too" + (GameRunning ? " - close the game first, it holds the loader" : ".") +
                       " The mod is not installed, so nothing is read and nothing is written.";
            if (IniWithoutShim)
                return OwnLibraryBesideOurIni
                    ? "NOT INSTALLED - the game folder's winhttp.dll is the game's own, put back by a " +
                      "Steam verify or a game update, so nothing loads, and a doorstop_config.ini of " +
                      "ours is left in the folder. Press Uninstall to take that config out; the game's " +
                      "own winhttp.dll stays, because it is the game's."
                    : "NOT INSTALLED - winhttp.dll is gone so nothing loads, but a doorstop_config.ini " +
                      "of ours is still in the game folder. Press Uninstall to take it out, or Install " +
                      "to put both files back.";
            if (!Installed) return "NOT INSTALLED - press Install below: the game folder is given the two files that load the mod, and it loads from the next launch.";
            if (LoadsAtNextLaunch)
                return "INSTALLED - the mod loads at the next launch, and the throw source is TECH DISC: " +
                       "a throw on your Tech Disc releases the disc in the game.";
            return "INSTALLED, but this game folder's doorstop_config.ini says enabled = false - an older " +
                   "build wrote that. Press Install and it loads again.";
        }

        /// The same state as text, for --status and for the panel's log pane.
        public string Report()
        {
            var t = new System.Text.StringBuilder();
            void Line(string k, string v) => t.Append(k.PadRight(14)).Append(v).Append('\n');

            Line("repo", s0(RepoDir, "(this exe is not inside a repo or an installed mod folder - run tools\\mod-gui.cmd)") +
                  (InstalledInGame ? "  (installed alongside the game by TechDiscMod-Setup)" : ""));
            Line("game", s0(GameDir, "(none found)") + (HasGame ? "  [" + BackendText() + "]" : ""));
            Line("game process", GameRunning ? "RUNNING - close it before install, uninstall or a rebuild" : "not running");
            Line("deploy", s0(DeployDir, "(unknown)") + (DeployPresent ? "" : "  (missing)"));
            Line("bepinex", BepInExPresent ? s0(BepInExCorePath) : "(not staged - run a build)");
            Line("plugin", PluginPresent
                ? $"{s0(PluginDllPath)}  built {Local(PluginBuiltUtc)}"
                : "(none staged - run tools\\build-deploy-il2cpp.ps1)");
            if (HasGame) Line("game files", GameFilesText());
            Line("next launch", LoadsAtNextLaunch
                ? "the mod loads, and a throw on your Tech Disc throws the disc"
                : Installed
                    ? "installed, but the game folder's ini says it does not load - press Install"
                    : ShimLeftBehind
                        ? "nothing loads, but the game folder still holds winhttp.dll - press Uninstall"
                        : OwnLibraryBesideOurIni
                            ? "nothing loads: the winhttp.dll there is the game's own, and only this mod's "
                              + "doorstop_config.ini is left - press Uninstall to take it out"
                            : IniWithoutShim
                                ? "nothing loads; a doorstop_config.ini of ours is still in the game folder - "
                                  + "press Uninstall to take it out, or Install to put both files back"
                                : "nothing installed - press Install");
            Line("throw source", "TECH DISC whenever the mod loads - there is no switch for it"
                + (LoadsAtNextLaunch ? "" : ", and the mod is not loaded at all")
                + (StaleSourceKey == null ? "" : $"  (the config still holds a TechDisc.Enabled = {StaleSourceKey} key that the plugin no longer reads; tools\\mod.cmd play-normal writes the file without it)"));
            Line("auto-release", s_AutoThrow());
            Line("putting mode", s_Putting());
            Line("status panel", ShowStatusHud ? "shown in game" : "hidden (Debug.ShowStatusHud = false)");
            Line("disc flight", s_DiscFlight());
            Line("course", s_Course());
            Line("config", s0(ConfigPath, "(none)") + (ConfigPresent ? "" : "  (none yet)"));
            Line("log", s0(LogPath, "(none)") + (LogPresent ? $"  ({LogBytes} bytes, {Local(LogLastWriteUtc)})" : "  (none yet)"));
            Line("api base", s0(BaseUrl));
            Line("token file", s0(TokenPath) + (File.Exists(TokenPath) ? $"  ({Local(TokenFileUtc)})" : "  (no file)"));
            Line("api key", $"{TokenDescribe}{(TokenSource == "" ? "" : " from " + TokenSource)}");
            Line("key expiry", TokenExpiryText);
            Line("env key", $"{TechDiscTokenStore.EnvVar} set: {EnvTokenSet}  (an env key wins over the file)");
            return t.ToString();
        }

        /// Which course the next launch offers and plays, in the plugin's own words. It is
        /// DrivingRange.PanelSentence - the same code the plugin logs at startup - so the panel
        /// cannot offer a course the game does not build, and cannot name an air the layouts do not
        /// carry.
        private string s_Course() =>
            DrivingRange.PanelSentence(DrivingRangeCourse, DrivingRangeOnHole, DrivingRangeBaseLayout ?? "",
                                       DrivingRangeLayout ?? "");

        /// Which engine the next launch flies a disc on, in the plugin's own words. The selection is
        /// one key, TechDisc.FlightEngine; a file that holds none of it and holds one of the three
        /// switches it replaced is read as that engine and said as such, because a panel showing the
        /// app's default where an old switch is what flies the disc says the wrong thing about the
        /// flight - which is the whole reason the fallback exists.
        private string s_DiscFlight()
        {
            var option = FlightOption;
            var s = FlightRule.OptionText(option, ForceDisableWind) + " (" + FlightRule.OptionKey + " = " +
                    FlightRule.Key(option) + ")";
            var source = FlightOptionSource;
            if (source != null)
                s += ", taken from " + source + " because " + FlightRule.OptionKey + " names nothing";
            // The air the disc flies, in FlightRule's own sentence. The wind is left out of the
            // engine's name, and it is the one thing the force-off box changes while the engine
            // stays put, so a report that said only which engine flies would say a windless flight
            // is a windy one.
            s += ". " + FlightRule.WindSentence(option, ForceDisableWind) + ".";
            // The tuned option's other half: with no tuned-flight.cfg where the plugin reads one it
            // lays nothing on the game's engine, so it flies what the option that moves nothing
            // flies and a person moving between the two gets the same flight twice. Said only when
            // the folders were actually looked at.
            if (FlightRule.KindOf(option) == FlightEngineKind.TunedGameEngine && TuningFileMissing)
                s += " No tuned-flight.cfg is where the plugin looks for one, so this option lays no " +
                     "fitted numbers on the game's engine and flies exactly what " +
                     FlightRule.Key(FlightEngineOption.BaseGameEngine) + " flies; the tuner " +
                     "(src\\TechDiscPhysics) writes it into analysis\\tuned-physics.";
            if (FlightRule.WindFlies(option, ForceDisableWind) && !string.IsNullOrWhiteSpace(WindOverride))
                s += " Debug.WindOverride = " + WindOverride.Trim() + " is the wind it flies.";
            else if (FlightRule.KindOf(option) == FlightEngineKind.SimulatedPath &&
                     !FlightRule.WindFlies(option, ForceDisableWind) && !string.IsNullOrWhiteSpace(WindOverride))
                s += " Debug.WindOverride = " + WindOverride.Trim() + " is named but answered calm" +
                     (ForceDisableWind ? " because TechDisc.ForceDisableWind is on" : " by the selection") + ".";
            return s + " " + FlightRuleText();   // the wind sentence already ends its own line
        }

        /// Which key says this session is measuring flights, or empty for an ordinary session. The
        /// list of keys is FlightRule's - the plugin's own - so the panel and the game cannot call
        /// one session two different things.
        /// Which key says this session is measuring flights, or empty for an ordinary session.
        /// A state read from the config file answers from the file, which is every key on
        /// FlightRule's list; a state built by hand - a report before a read, the panel's own
        /// checks - answers from the two fields it holds, which are two of those same keys, so a
        /// hand-built state cannot describe a session the file would name differently.
        public string FlightDebugModeName() =>
            !string.IsNullOrEmpty(FlightDebugMode) ? FlightDebugMode
            : TestFlightEngine ? "Debug.TestFlightEngine"
            : !string.IsNullOrEmpty(WindOverride) ? "Debug.WindOverride"
            : "";

        /// <summary>
        /// Controls.ReplayKey as the plugin's own entry reads it: the default when the file says
        /// nothing, and what the file holds when it holds a name - including an empty name, which is
        /// a person asking for no repeat key rather than a blank that silently means G.
        /// </summary>
        internal static string ReplayKeyOf(string cfgText) =>
            cfgText == null
            ? FlightRule.DefaultReplayKey
            : (IniFile.Read(cfgText, "Controls", "ReplayKey") ?? FlightRule.DefaultReplayKey).Trim();

        /// <summary>
        /// Debug.EnableDebugControls as the plugin's own entry reads it: on unless the file says off.
        /// A file that has been loaded once names the switch, because BepInEx writes its defaults; a
        /// file that never mentions it, or that only describes it, means the keys are read - which is
        /// how every session before this switch existed was driven.
        /// </summary>
        internal static bool DebugControlsOf(string cfgText) =>
            cfgText == null || !IsFalse(IniFile.Read(cfgText, "Debug", "EnableDebugControls"));

        private static string FlightDebugModeOf(string cfgText)
        {
            if (cfgText == null) return "";
            return FlightRule.DebugMode((section, key) => IniFile.Read(cfgText, section, key), out var which)
                ? which : "";
        }

        /// The rule the plugin flies discs by, in the plugin's own words: FlightRule.Decide - the
        /// same call the game makes at the release - run once for each way a disc can be thrown.
        /// The panel saying "the tuned engine" where the log says "the game's own, unmodified" is
        /// the mistake this avoids, and it is why the words come from the rule rather than from
        /// prose written here.
        public string FlightRuleText()
        {
            var option = FlightOption;
            var tech = FlightRule.Decide(option, ForceDisableWind, true, false, FlightDebugModeName(),
                                         AlwaysUseSelectedEngine, PuttingUsesSelectedEngine, false, true);
            // A swing of the game's own controls carries no throw a flight can be asked about, which
            // is the one thing the always box cannot override; a Tech Disc throw carries one.
            var swing = FlightRule.Decide(option, ForceDisableWind, false, false, FlightDebugModeName(),
                                          AlwaysUseSelectedEngine, PuttingUsesSelectedEngine, false, false);
            var putt = FlightRule.Decide(option, ForceDisableWind, false, true, FlightDebugModeName(),
                                         AlwaysUseSelectedEngine, PuttingUsesSelectedEngine, false, false);
            // A Tech Disc throw made in putting mode carries a throw the servers can be asked about
            // only when the putting box keeps its numbers on the disc; off, the game's putt swing
            // throws it and nothing is armed, which is the case the path branch answers.
            var techPutt = FlightRule.Decide(option, ForceDisableWind, true, true, FlightDebugModeName(),
                                             AlwaysUseSelectedEngine, PuttingUsesSelectedEngine, false,
                                             PuttingUsesSelectedEngine);
            var t = new System.Text.StringBuilder();
            t.Append("which engine flies which disc: your Tech Disc throw - ").Append(FlightRule.Name(tech.Engine));
            t.Append("; a throw made with the in-game controls - ").Append(FlightRule.Name(swing.Engine));
            t.Append("; a putt - ").Append(FlightRule.Name(putt.Engine));
            t.Append("; a Tech Disc throw made while the game is putting - ").Append(FlightRule.Name(techPutt.Engine));
            t.Append("; and from the moment the disc touches anything, whatever was flying it stops and the game's " +
                     "own engine, unmodified, flies the rest of the flight");
            if (ForceDisableWind)
                t.Append(". TechDisc.ForceDisableWind is on, so the wind is off for this engine whichever one " +
                         "the selection names - it overrides " + FlightRule.OptionKey + " about the wind alone");
            // The one case the always box cannot honour, said where the four readings above would
            // otherwise look like a contradiction: the box says every disc, and a path is still not
            // put on a swing that carries no throw to compute one from.
            if (AlwaysUseSelectedEngine && FlightRule.KindOf(option) == FlightEngineKind.SimulatedPath &&
                swing.Engine == FlightEngineKind.GameUnmodified)
                t.Append(". " + FlightRule.AlwaysKey + " cannot put a path on that swing: a path is computed " +
                         "from a throw's own speed, spin, hyzer, nose and launch, and a swing made with the " +
                         "game's controls reports none of them until the disc has left. Controls.ReplayKey " +
                         "throws the last throw again on the engine the selection holds now, which is how " +
                         "one throw is compared on two engines");
            var measuring = FlightDebugModeName();
            if (!string.IsNullOrEmpty(measuring))
                t.Append(". This session is measuring flights (" + measuring + "), so the selected engine flies " +
                         "every throw of it however it was thrown" +
                         (FlightRule.KindOf(option) == FlightEngineKind.SimulatedPath
                             ? " that carries numbers a flight can be computed from - a script row does, a swing " +
                               "of the game's own controls does not"
                             : ""));
            if (AlwaysUseSelectedEngine)
                t.Append(". TechDisc.AlwaysUseSelectedEngine is on, so the selected engine flies every disc " +
                         (FlightRule.KindOf(option) == FlightEngineKind.SimulatedPath
                             ? "that carries a throw the servers can be asked about; the swing of your own above " +
                               "carries none, so it stays the game's throw unless " + FlightRule.ReplayKeyKey +
                               " throws it again"
                             : "however it was thrown, your own swings and putts included"));
            if (PuttingUsesSelectedEngine)
                t.Append(". TechDisc.PuttingUsesSelectedEngine is on, so a Tech Disc throw made in the game's " +
                         "putting mode keeps its own numbers and flies the selected engine, while a putt you " +
                         "swing with the game's own controls is still the game's own throw");
            return t.ToString();
        }

        /// What the game folder holds, said as the state it is in - the panel's "game folder files"
        /// line and the report's "game files" line from the same words, so the two cannot describe
        /// one folder two ways. The half-uninstalled folder is named there, with the file that is
        /// still in it: calling it "not installed" is what made a leftover loader permanent.
        /// Which entry in the loader's registry is this mod's own, by id rather than by name.
        /// Null when the loader has recorded nothing - a loader installed before the loader repo
        /// existed, which the panel says and offers to adopt.
        public LoaderMod OwnMod()
        {
            foreach (var m in LoaderMods)
                if (m.Id == OwnModId) return m;
            return null;
        }

        /// The other mods that load through this loader. Naming them is the point: a person who
        /// sees Course Studio here knows an uninstall of this mod leaves it in place, and knows its
        /// own enable, disable and uninstall are the loader's verbs, not this panel's Uninstall.
        public List<LoaderMod> OtherMods()
        {
            var others = new List<LoaderMod>();
            foreach (var m in LoaderMods)
                if (m.Id != OwnModId) others.Add(m);
            return others;
        }

        /// The panel's "mods on this loader" line: who owns the loader, whether it was adopted, and
        /// every mod with what the next launch loads. No registry is said as that rather than as
        /// "nothing", because a loader written before the loader repo existed is a real folder with
        /// a real plugin in it that the loader tool adopts.
        public string LoaderModsText()
        {
            if (!LoaderRegistryPresent)
                return LoaderPluginDirPresent()
                    ? "a loader with no registry yet - run tools\\loader.cmd adopt (or press Adopt below)"
                    : "no loader recorded here";
            var who = string.IsNullOrEmpty(LoaderOwner) ? "the mod loader" : LoaderOwner;
            return LoaderRegistry.Summary(LoaderMods, LoaderRegistryPath) +
                   $" - loader of {LoaderRoot}" +
                   (LoaderSaysAdopted ? ", adopted from an install made before the loader repo existed" : "") +
                   $", brought in by {who}";
        }

        /// Does the deploy folder really hold a loader, whether or not anything recorded it?
        public bool LoaderPluginDirPresent() =>
            !string.IsNullOrEmpty(DeployDir) &&
            Directory.Exists(Path.Combine(DeployDir, "BepInEx", "plugins"));

        public string GameFilesText()
        {
            if (Installed)
                return "installed: winhttp.dll + doorstop_config.ini" +
                       ((DoorstopEnabled ?? "") == ""
                           ? ", doorstop has no enabled line"
                           : ", doorstop enabled = " + DoorstopEnabled);
            if (IniPresent && !IniIsOurs)
                return "a doorstop_config.ini that is not ours - left alone";
            if (ShimLeftBehind)
                return "NOT FULLY UNINSTALLED: winhttp.dll is still in the game folder and its " +
                       "doorstop_config.ini is gone, so nothing loads but the file is still there. " +
                       "Uninstall takes it out" + (GameRunning ? " once the game is closed" : "") +
                       "; it reads as '" + ShimContent + "' and this mod's files are here for this game";
            if (OwnLibraryBesideOurIni)
                return "doorstop_config.ini of ours beside a winhttp.dll that is not a loader - it reads " +
                       "as '" + ShimContent + "', which is the game's own winhttp.dll that a Steam verify " +
                       "or a game update put back. Nothing loads. Uninstall removes the ini and leaves " +
                       "that file, which belongs to the game";
            if (IniWithoutShim)
                return "doorstop_config.ini of ours with no winhttp.dll beside it - nothing loads; Uninstall removes it";
            if (ShimContent == "not-doorstop")
                return "winhttp.dll is in the game folder and it is the game's own library, not a loader " +
                       "- nothing of this mod is there and the game starts as shipped";
            if (ShimPresent)
                return "winhttp.dll is in the game folder and nothing here says it is ours " +
                       "(it reads as '" + ShimContent + "') - left alone. Nothing loads while no " +
                       "doorstop_config.ini names a loader";
            return "not installed: no winhttp.dll + doorstop_config.ini of ours";
        }

        private static string s0(string v) => v ?? "";
        private static string s0(string v, string whenMissing) => string.IsNullOrEmpty(v) ? whenMissing : v;
        private string s_AutoThrow() => AutoThrow
            ? "the disc releases when a Tech Disc throw arrives (TechDisc.AutoThrow)"
            : "you release with the game's controls; only the numbers come from Tech Disc";

        /// Which engine flies a Tech Disc thrown in the game's putting mode, in FlightRule's own
        /// words - the same call the game makes at the release. Off is the game's own putting mode,
        /// so the line says the game's putt; on, the throw is thrown as the throw it was reported.
        private string s_Putting() => PuttingUsesSelectedEngine
            ? "a Tech Disc thrown while the game is putting is thrown as the throw it was reported " +
              "(" + FlightRule.PuttingKey + " = true)"
            : "the game's own putting mode: a Tech Disc thrown while the game is putting throws a game " +
              "putt on the game's engine (" + FlightRule.PuttingKey + " = false)";

        private static string Local(DateTime utc) =>
            utc == DateTime.MinValue ? "unknown" : utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

        private static bool IsFalse(string v) =>
            v != null && v.Trim().Equals("false", StringComparison.OrdinalIgnoreCase);

        private static bool IsTrue(string v) =>
            v != null && v.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);

        private static string NonEmpty(string v, string fallback) =>
            string.IsNullOrWhiteSpace(v) ? fallback : v;
    }
}
