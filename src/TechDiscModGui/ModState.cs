// A snapshot of everything the panel shows, read from the files on disk. Read-only: the
// panel changes state by running the same tools\*.ps1 that tools\mod.cmd runs (see
// ModTasks), so this class never writes and cannot drift from what the scripts do.
//
// What it answers, in the order a person asks:
//   which game, is it the build this mod is for, where BepInEx and the plugin dll are,
//   are the two files in the game folder (installed) - and installed means it loads, because
//   there is no on/off switch: the only line that decides it is written by the install,
//   the throw source - the Tech Disc, whenever the mod loads: there is no key for it, so
//   what this class reads instead is whether the config still holds the key the plugin no
//   longer reads, and the two switches a player does flip (auto-release, the panel),
//   is there a play token, how big it is, when it dies - never what it says.

using System;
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
        public bool Installed;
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
                s.Installed = s.IniIsOurs && s.ShimPresent;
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

        public bool LoadsAtNextLaunch => string.Equals(DoorstopEnabled, "true", StringComparison.OrdinalIgnoreCase);
        public bool TokenPresent => TokenSource == "env" || TokenSource == "file";
        public bool TokenExpiresSoon => TokenExpiryKnown && (TokenExpiryUtc - DateTime.UtcNow).TotalDays < 7;
        /// The one game this mod loads into: the shipped IL2CPP build (Steam app 2819400).
        public bool SupportedInstall => HasGame && IsIl2Cpp;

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
        /// are two answers, not three: installed, or not installed. An install loads.
        public string Banner()
        {
            if (!HasGame) return "No Disc Golf Masters install found. Pick the game folder.";
            if (!IsIl2Cpp) return "NOT THE SHIPPED BUILD - " + GameDir + " holds no GameAssembly.dll, and this mod loads the shipped IL2CPP build only.";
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
            if (HasGame)
            {
                Line("game files", Installed
                    ? $"installed: winhttp.dll + doorstop_config.ini{((DoorstopEnabled ?? "") == "" ? ", doorstop has no enabled line" : ", doorstop enabled = " + DoorstopEnabled)}"
                    : (IniPresent && !IniIsOurs
                        ? "a doorstop_config.ini that is not ours - left alone"
                        : "not installed: no winhttp.dll + doorstop_config.ini of ours"));
            }
            Line("next launch", LoadsAtNextLaunch
                ? "the mod loads, and a throw on your Tech Disc throws the disc"
                : Installed
                    ? "installed, but the game folder's ini says it does not load - press Install"
                    : "nothing installed - press Install");
            Line("throw source", "TECH DISC whenever the mod loads - there is no switch for it"
                + (LoadsAtNextLaunch ? "" : ", and the mod is not loaded at all")
                + (StaleSourceKey == null ? "" : $"  (the config still holds a TechDisc.Enabled = {StaleSourceKey} key that the plugin no longer reads; tools\\mod.cmd play-normal writes the file without it)"));
            Line("auto-release", s_AutoThrow());
            Line("status panel", ShowStatusHud ? "shown in game" : "hidden (Debug.ShowStatusHud = false)");
            Line("config", s0(ConfigPath, "(none)") + (ConfigPresent ? "" : "  (none yet)"));
            Line("log", s0(LogPath, "(none)") + (LogPresent ? $"  ({LogBytes} bytes, {Local(LogLastWriteUtc)})" : "  (none yet)"));
            Line("api base", s0(BaseUrl));
            Line("token file", s0(TokenPath) + (File.Exists(TokenPath) ? $"  ({Local(TokenFileUtc)})" : "  (no file)"));
            Line("api key", $"{TokenDescribe}{(TokenSource == "" ? "" : " from " + TokenSource)}");
            Line("key expiry", TokenExpiryText);
            Line("env key", $"{TechDiscTokenStore.EnvVar} set: {EnvTokenSet}  (an env key wins over the file)");
            return t.ToString();
        }

        private static string s0(string v) => v ?? "";
        private static string s0(string v, string whenMissing) => string.IsNullOrEmpty(v) ? whenMissing : v;
        private string s_AutoThrow() => AutoThrow
            ? "the disc releases when a Tech Disc throw arrives (TechDisc.AutoThrow)"
            : "you release with the game's controls; only the numbers come from Tech Disc";

        private static string Local(DateTime utc) =>
            utc == DateTime.MinValue ? "unknown" : utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

        private static bool IsFalse(string v) =>
            v != null && v.Trim().Equals("false", StringComparison.OrdinalIgnoreCase);

        private static string NonEmpty(string v, string fallback) =>
            string.IsNullOrWhiteSpace(v) ? fallback : v;
    }
}
