// Where the panel's world is: the repo, the game install, the deploy folder, and the mod's
// own files. Nothing here writes anything, and nothing here trusts a guess it cannot check:
// every path is reported with whether it exists, so the panel can say "absent" instead of
// pretending.
//
// The rules are the same ones tools\dgm-paths.ps1 uses, and the same ones the installer's
// game page uses, on purpose: the panel, the command line and the installer must point at the
// same game and the same deploy folder, or they disagree about what is on. Where the panel can
// be better than the script is that it reads the game folder's doorstop_config.ini to see where
// BepInEx will really be loaded from, rather than assuming a default deploy folder.
//
// One game is looked for: the shipped Disc Golf Masters, Steam app 2819400, which is an IL2CPP
// build. The mod is built for that build alone, so a folder with the exe and no
// GameAssembly.dll is reported as unsupported rather than offered as a target.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using TechDiscInput;

namespace TechDiscModGui
{
    public static class ModPaths
    {
        // The line every doorstop_config.ini this mod writes starts with. install-mod.ps1 and
        // the installer write their own tail after it, so ownership is decided on the prefix:
        // an ini without it is somebody else's mod framework, and this panel leaves it alone
        // (uninstall-mod.ps1 does the same).
        public const string DoorstopMarker = "# TechDiscInput doorstop config";

        public const string ShippedSteamAppId = "2819400";
        public const string ExeName = "Disc Golf Masters.exe";
        public const string ProcessName = "Disc Golf Masters";
        public const string GameFolderName = "Disc Golf Masters";

        /// <summary>
        /// The repo root: the folder holding tools\mod.ps1. The exe sits several levels
        /// under it (bin\Release\net8.0-windows), so walk up until the script is found.
        /// Null means the exe was copied out of a repo, which the panel says out loud
        /// instead of inventing a tools folder. An install made by TechDiscMod-Setup.exe has
        /// its own tools folder next to the exe, so this finds that too.
        /// </summary>
        public static string FindRepoDir()
        {
            var dir = AppContext.BaseDirectory;
            for (var i = 0; i < 12 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "tools", "mod.ps1"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }

        /// <summary>
        /// The game folder this code was installed inside, if any. TechDiscMod-Setup.exe puts
        /// the panel at &lt;game&gt;\TechDiscMod\ and the command-line switches next to it, so
        /// walking up from here reaches the game. That is checked before Steam's records: an
        /// install standing in the game folder knows where it is, and a machine whose Steam
        /// registry says nothing still gets the right game.
        /// </summary>
        public static string InstalledGameDir()
        {
            var dir = AppContext.BaseDirectory;
            for (var i = 0; i < 4 && !string.IsNullOrEmpty(dir); i++)
            {
                dir = Path.GetDirectoryName(dir);
                if (dir == null) return null;
                if (File.Exists(Path.Combine(dir, ExeName)) &&
                    File.Exists(Path.Combine(dir, "GameAssembly.dll")))
                    return dir;
            }
            return null;
        }

        /// <summary>
        /// The game install to control. A folder the user chose wins; then the folder this
        /// panel was installed in; then Steam's own records - the registry says where Steam is,
        /// Steam's library folders say where each library is, and a library's appmanifest for
        /// this app names the folder. Only the shipped build is looked for.
        /// </summary>
        public static string FindGameDir(string chosen)
        {
            if (!string.IsNullOrWhiteSpace(chosen) && File.Exists(Path.Combine(chosen, ExeName)))
                return SafeFullPath(chosen);

            var inside = InstalledGameDir();
            if (inside != null) return inside;

            foreach (var candidate in InstallCandidates())
                if (File.Exists(Path.Combine(candidate, ExeName))) return candidate;
            return null;
        }

        /// <summary>A path made absolute, or null when the text is not a path. A folder name
        /// typed into the panel's box can be anything, and "which game is this" is not a
        /// question that should throw.</summary>
        private static string SafeFullPath(string path)
        {
            try { return Path.GetFullPath(path.TrimEnd('\\', '/')); } catch (Exception) { return null; }
        }

        /// <summary>The folders that could hold the game, in the order a person would guess:
        /// Steam's registry entry, the libraries Steam lists, then the usual library roots.</summary>
        public static IEnumerable<string> InstallCandidates()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var steam in SteamInstallPaths())
            {
                foreach (var lib in SteamLibraries(steam))
                {
                    foreach (var dir in CandidatesInLibrary(lib, seen))
                        yield return dir;
                }
            }
            foreach (var root in DefaultSteamLibraryRoots())
                foreach (var dir in CandidatesInLibrary(root, seen))
                    yield return dir;
        }

        private static IEnumerable<string> CandidatesInLibrary(string library, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(library)) yield break;
            var common = Path.Combine(library, "steamapps", "common");

            var direct = Path.Combine(common, GameFolderName);
            if (seen.Add(direct)) yield return direct;

            // the manifest is Steam's own record of this app, and its installdir survives a
            // folder that was renamed after install
            var acf = Path.Combine(library, "steamapps", $"appmanifest_{ShippedSteamAppId}.acf");
            if (File.Exists(acf))
            {
                var named = SafeFullPath(InstallDirFromManifest(SafeReadAllText(acf), common));
                if (!string.IsNullOrEmpty(named) && seen.Add(named)) yield return named;
            }
        }

        /// <summary>The install folder a Steam appmanifest names, joined onto that library's
        /// common folder. Pure, so the selftest can check it without anyone's Steam.</summary>
        public static string InstallDirFromManifest(string acfText, string commonDir)
        {
            if (string.IsNullOrEmpty(acfText) || string.IsNullOrEmpty(commonDir)) return null;
            var m = Regex.Match(acfText, "\"installdir\"\\s+\"([^\"]+)\"");
            if (!m.Success) return null;
            var joined = Path.Combine(commonDir, m.Groups[1].Value.TrimEnd('\\', '/'));
            try { return Path.GetFullPath(joined); } catch (Exception) { return null; }
        }

        /// <summary>The library paths one libraryfolders.vdf lists. Pure, likewise.</summary>
        public static IEnumerable<string> SteamLibraryPathsFromVdf(string vdfText)
        {
            if (string.IsNullOrEmpty(vdfText)) yield break;
            foreach (Match m in Regex.Matches(vdfText, "\"path\"\\s+\"([^\"]+)\""))
            {
                var p = m.Groups[1].Value;
                if (!string.IsNullOrWhiteSpace(p)) yield return p;
            }
        }

        // Steam writes InstallPath under HKLM\SOFTWARE\Valve\Steam (a 64-bit Steam puts it in
        // the 64-bit view, a 32-bit one in WOW6432Node, and a per-user install only in HKCU),
        // so all three are read. Nothing here requires admin: reading is all of it.
        private static IEnumerable<string> SteamInstallPaths()
        {
            foreach (var (hive, view) in new[]
            {
                (RegistryHive.LocalMachine, RegistryView.Registry64),
                (RegistryHive.LocalMachine, RegistryView.Registry32),
                (RegistryHive.CurrentUser, RegistryView.Default),
            })
            {
                string path = null;
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var steam = baseKey.OpenSubKey(@"SOFTWARE\Valve\Steam");
                    path = steam?.GetValue("InstallPath") as string;
                }
                catch (Exception) { }
                if (!string.IsNullOrWhiteSpace(path)) yield return path.TrimEnd('\\');
            }
        }

        private static IEnumerable<string> SteamLibraries(string steamInstallPath)
        {
            yield return steamInstallPath;
            var vdf = Path.Combine(steamInstallPath, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (var p in SteamLibraryPathsFromVdf(SafeReadAllText(vdf)))
                    yield return p.TrimEnd('\\');
        }

        private static IEnumerable<string> DefaultSteamLibraryRoots()
        {
            foreach (var root in new[]
            {
                @"C:\SteamLibrary", @"D:\SteamLibrary", @"E:\SteamLibrary", @"F:\SteamLibrary",
                @"C:\Program Files (x86)\Steam",
            })
                if (Directory.Exists(Path.Combine(root, "steamapps"))) yield return root;
        }

        private static string SafeReadAllText(string path)
        {
            try { return File.ReadAllText(path); } catch (Exception) { return null; }
        }

        /// <summary>True when the exe is an IL2CPP build - the shipped game this mod is for.</summary>
        public static bool IsIl2Cpp(string gameDir) =>
            !string.IsNullOrEmpty(gameDir) && File.Exists(Path.Combine(gameDir, "GameAssembly.dll"));

        /// <summary>The deploy folder the mod loads from, when nothing says otherwise: the
        /// repo's sandbox folder tools\build-deploy-il2cpp.ps1 fills. An install made by the
        /// installer has BepInEx inside the game folder, and that is what DeployDirFromIni
        /// reports.</summary>
        public static string DefaultDeployDir(string repoDir) =>
            string.IsNullOrEmpty(repoDir) ? null : Path.Combine(repoDir, "_sandbox", "deploy-il2cpp");

        /// <summary>
        /// Where doorstop will hand the process to BepInEx, read out of the game folder's
        /// doorstop_config.ini. target_assembly points into <deploy>\BepInEx\core, so the
        /// deploy folder is two levels up from it; coreclr_path is a second witness for the
        /// same folder. An installer install points at the game folder itself, so this is the
        /// answer that makes the panel agree with it. Null when the ini says nothing usable.
        /// </summary>
        public static string DeployDirFromIni(string iniText)
        {
            if (string.IsNullOrEmpty(iniText) || !iniText.Contains(DoorstopMarker)) return null;
            var target = IniFile.Read(iniText, "General", "target_assembly");
            if (!string.IsNullOrWhiteSpace(target))
            {
                var core = Path.GetDirectoryName(target);              // <deploy>\BepInEx\core
                var bepInEx = core == null ? null : Path.GetDirectoryName(core);   // <deploy>\BepInEx
                var deploy = bepInEx == null ? null : Path.GetDirectoryName(bepInEx);
                if (!string.IsNullOrEmpty(deploy)) return deploy;
            }
            var coreclr = IniFile.Read(iniText, "Il2Cpp", "coreclr_path");
            if (!string.IsNullOrWhiteSpace(coreclr))
            {
                var dotnet = Path.GetDirectoryName(coreclr);            // <deploy>\dotnet
                var deploy = dotnet == null ? null : Path.GetDirectoryName(dotnet);
                if (!string.IsNullOrEmpty(deploy)) return deploy;
            }
            return null;
        }

        /// <summary>The Steam URI that starts this install, so the game can be started the way
        /// Steam wants it started (Steamworks init fails otherwise).</summary>
        public static string SteamRunUri(string gameDir) =>
            string.IsNullOrEmpty(gameDir) ? null : "steam://rungameid/" + ShippedSteamAppId;

        /// <summary>The panel's own settings file, alongside the token in the game's data folder.</summary>
        public static string SettingsPath() => Path.Combine(TechDiscTokenStore.DataDir(), "gui-panel.cfg");
    }
}
