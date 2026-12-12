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
        /// The marker the shared mod loader (DiscGolfMasters_ModLoader) writes on the ini it owns.
        /// An ini of ours adopted by that loader carries both: the loader's marker as its first
        /// line and ours kept in the "adopted from" note, so neither side loses its witness.
        /// An ini with only this marker is the loader's, brought in by the other mod, and it
        /// still says where the loader is - which is where this mod's plugin loads from when this
        /// mod is installed onto it.
        public const string LoaderMarker = "# Disc Golf Masters mod loader doorstop config";

        public const string ShippedSteamAppId = "2819400";
        public const string ExeName = "Disc Golf Masters.exe";
        public const string ProcessName = "Disc Golf Masters";
        public const string GameFolderName = "Disc Golf Masters";
        public const string ShimName = "winhttp.dll";
        public const string PluginDllName = "TechDiscInput.Il2Cpp.dll";

        // ---- whose winhttp.dll is in the game folder -------------------------------------------
        //
        // The same rule tools\dgm-paths.ps1 uses, because the panel and the command line have to
        // describe one folder the same way. The loader shim is a copy of doorstop's own dll and
        // carries no marker of ours: the ini beside it is what says both files are ours. When that
        // ini is gone - which is what an uninstall that could not delete a loaded dll leaves - the
        // leftover is claimed on two witnesses: the file is a doorstop loader rather than the
        // Windows winhttp library, and this mod's files are here for this game. Without both, it
        // is left alone and said as that.

        /// <summary>"doorstop" when the file's bytes carry doorstop's loader strings,
        /// "not-doorstop" when they do not, "unreadable" when no process will let it be read
        /// (which is the file uninstall then cannot delete) and "absent" when there is no file.</summary>
        public static string ShimContent(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "absent";
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                var bytes = new byte[fs.Length];
                var read = fs.Read(bytes, 0, bytes.Length);
                var text = System.Text.Encoding.ASCII.GetString(bytes, 0, read);
                // doorstop's shim names the loader dll it hands the process to and its own entry
                // point; the Windows winhttp library names neither.
                return text.Contains("doorstop.dll") || text.Contains("Doorstop.Entrypoint")
                    ? "doorstop"
                    : "not-doorstop";
            }
            catch (Exception) { return "unreadable"; }
        }

        /// <summary>Witnesses that this mod was put in place for this game folder, for when the ini
        /// that said so is gone: the plugin in a BepInEx inside the game, the panel folder the setup
        /// program installs there, the mod's own folder recording that it wired this game, or the
        /// deploy folder holding this mod's plugin.</summary>
        public static bool HasModFilesForGame(string gameDir, string deployDir)
        {
            if (!string.IsNullOrEmpty(gameDir))
            {
                if (File.Exists(Path.Combine(gameDir, "BepInEx", "plugins", PluginDllName))) return true;
                if (Directory.Exists(Path.Combine(gameDir, "TechDiscMod"))) return true;
                var modHome = ModHomeDir();
                if (modHome != null)
                {
                    var wired = RecordedGameDir();
                    if (!string.IsNullOrEmpty(wired) &&
                        string.Equals(wired.TrimEnd('\\'), gameDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            if (!string.IsNullOrEmpty(deployDir) &&
                File.Exists(Path.Combine(deployDir, "BepInEx", "plugins", PluginDllName))) return true;
            return false;
        }

        /// <summary>Is a winhttp.dll read like this the loader this mod installs? "doorstop" is its
        /// own strings; "unreadable" is the loader a running game holds exclusively, which is the
        /// same file and the one uninstall has to attempt. Anything else - the Windows library a
        /// Steam verify put back - is the game's own file and never this mod's to delete.</summary>
        public static bool LoaderIsOurs(string shimContent) =>
            shimContent == "doorstop" || shimContent == "unreadable";

        /// <summary>What the two witnesses say about a winhttp.dll in a game folder:
        /// "ours" (an ini of ours beside it), "ours-leftover" (the loader an uninstall could not
        /// delete, which uninstall is still allowed to take out), "not-ours" (another framework's
        /// ini is in the folder), "ours-ini-only" (our ini beside the game's own winhttp.dll, which
        /// a Steam verify or a game update restored - the ini is ours to remove, that file is not),
        /// "not-doorstop", "unknown", or "none".</summary>
        public static string ShimClaim(bool iniPresent, bool iniIsOurs, string shimContent, bool modFilesSeen)
        {
            if (iniPresent)
            {
                if (!iniIsOurs) return "not-ours";
                if (shimContent != "absent" && !LoaderIsOurs(shimContent)) return "ours-ini-only";
                return "ours";
            }
            if (shimContent == "absent") return "none";
            if (shimContent == "not-doorstop") return "not-doorstop";
            // a file nobody will let us read is the file uninstall cannot delete; the witnesses
            // still say whose it is, and the attempt is what turns "left over" into a named failure.
            return modFilesSeen ? "ours-leftover" : "unknown";
        }

        /// <summary>The file TechDiscMod-Setup.exe writes next to this panel, naming the game it
        /// wired. The mod's files live in a folder of their own, so this - or Steam's records -
        /// is how the panel knows which game it is controlling.</summary>
        public const string GameRecordName = "game-folder.txt";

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
        /// The game folder this code was installed inside, if any. A mod folder chosen inside
        /// the game - the setup program lets the person pick any folder, the game folder
        /// included - puts the panel at &lt;game&gt;\TechDiscMod\ and the command-line switches
        /// next to it, so walking up from here reaches the game. That install knows where it
        /// is without asking Steam. An install in a folder of the mod's own is answered by
        /// RecordedGameDir instead.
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
        /// panel was installed in; then the game the setup program recorded when it wired this
        /// mod folder; then Steam's own records - the registry says where Steam is, Steam's
        /// library folders say where each library is, and a library's appmanifest for this app
        /// names the folder. Only the shipped build is looked for.
        /// </summary>
        public static string FindGameDir(string chosen)
        {
            if (!string.IsNullOrWhiteSpace(chosen) && File.Exists(Path.Combine(chosen, ExeName)))
                return SafeFullPath(chosen);

            var inside = InstalledGameDir();
            if (inside != null) return inside;

            var recorded = RecordedGameDir();
            if (recorded != null) return recorded;

            foreach (var candidate in InstallCandidates())
                if (File.Exists(Path.Combine(candidate, ExeName))) return candidate;
            return null;
        }

        /// <summary>
        /// The game folder an install's record file names: its first non-empty line, when that
        /// line is a full path. Pure, so the selftest can check it without anyone's install.
        /// A relative line is nobody's game folder - it would be read against whatever folder
        /// the panel happens to run from.
        /// </summary>
        public static string GameDirFromRecord(string recordText)
        {
            if (string.IsNullOrWhiteSpace(recordText)) return null;
            var line = recordText
                .Split('\n')
                .Select(s => s.Trim())
                .FirstOrDefault(s => s.Length > 0);
            if (string.IsNullOrEmpty(line) || !Path.IsPathRooted(line)) return null;
            return SafeFullPath(line);
        }

        /// <summary>
        /// The game TechDiscMod-Setup.exe wired to this mod folder, read from the
        /// game-folder.txt it writes next to this exe. Believed only when the folder it names
        /// really holds the shipped build: an install whose game folder was deleted should fall
        /// back on Steam rather than be told about a folder that is gone.
        /// </summary>
        public static string RecordedGameDir(string baseDir)
        {
            if (string.IsNullOrEmpty(baseDir)) return null;
            var file = Path.Combine(baseDir, GameRecordName);
            if (!File.Exists(file)) return null;
            var dir = GameDirFromRecord(SafeReadAllText(file));
            if (string.IsNullOrEmpty(dir)) return null;
            return File.Exists(Path.Combine(dir, ExeName)) && File.Exists(Path.Combine(dir, "GameAssembly.dll"))
                ? dir
                : null;
        }

        public static string RecordedGameDir() => RecordedGameDir(AppContext.BaseDirectory);

        /// <summary>
        /// The mod's own folder when this exe runs from inside one. TechDiscMod-Setup.exe puts
        /// its files in a folder of the mod's own (C:\Games\DiscGolfMasters_TechDiscMod by
        /// default) - the panel in its TechDiscMod subfolder, BepInEx and dotnet beside that -
        /// so the mod folder is the parent of the folder this exe sits in, and it is only the
        /// answer when it really holds the loader. A repo checkout has no folder of that name.
        /// </summary>
        public static string ModHomeDir(string baseDir)
        {
            if (string.IsNullOrEmpty(baseDir)) return null;
            var exeFolder = new DirectoryInfo(baseDir);          // the folder holding this exe
            if (exeFolder.Name != "TechDiscMod") return null;
            var modHome = exeFolder.Parent;                      // <mod folder>
            if (modHome == null) return null;
            return File.Exists(Path.Combine(modHome.FullName, "BepInEx", "core", "BepInEx.Unity.IL2CPP.dll"))
                ? modHome.FullName
                : null;
        }

        public static string ModHomeDir() => ModHomeDir(AppContext.BaseDirectory);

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
        /// setup program points at the mod's own folder from the game's doorstop_config.ini,
        /// and DeployDirFromIni reports that.</summary>
        public static string DefaultDeployDir(string repoDir) =>
            string.IsNullOrEmpty(repoDir) ? null : Path.Combine(repoDir, "_sandbox", "deploy-il2cpp");

        /// <summary>
        /// Where doorstop will hand the process to BepInEx, read out of the game folder's
        /// doorstop_config.ini. target_assembly points into <deploy>\BepInEx\core, so the
        /// deploy folder is two levels up from it; coreclr_path is a second witness for the
        /// same folder. A setup-program install points at the mod's own folder, and an
        /// install-mod.ps1 run at a deploy folder of its own - both are read here rather than
        /// assumed. Null when the ini says nothing usable.
        /// </summary>
        public static string DeployDirFromIni(string iniText)
        {
            // Either marker is a loader this mod can load through: ours, or the shared loader's.
            // A third framework's ini carries neither and gives no folder.
            if (string.IsNullOrEmpty(iniText) ||
                (!iniText.Contains(DoorstopMarker) && !iniText.Contains(LoaderMarker))) return null;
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

        /// <summary>Does this ini text carry the shared loader's marker - the loader repo, not a
        /// mod, owns the game folder's two files?</summary>
        public static bool IniIsLoaderOwned(string iniText) =>
            !string.IsNullOrEmpty(iniText) && iniText.Contains(LoaderMarker);

        /// <summary>The Steam URI that starts this install, so the game can be started the way
        /// Steam wants it started (Steamworks init fails otherwise).</summary>
        public static string SteamRunUri(string gameDir) =>
            string.IsNullOrEmpty(gameDir) ? null : "steam://rungameid/" + ShippedSteamAppId;

        /// <summary>The panel's own settings file, alongside the token in the game's data folder.</summary>
        public static string SettingsPath() => Path.Combine(TechDiscTokenStore.DataDir(), "gui-panel.cfg");
    }
}
