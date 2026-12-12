// Reading the shared mod loader's registry: the one file that says which mods load through
// this loader, what belongs to each of them, and what would be removed to take one out.
//
// Why this file exists: the loader is a repo of its own (DiscGolfMasters_ModLoader) and both
// mods load through it, so the control panel has to answer "what else loads here" from the
// loader's record rather than from a guess about the plugin folder. The registry is written by
// the loader's PowerShell library; this reads it with the plugin's own MiniJson, the parser
// already compiled into the panel and the reader, so nothing new is pulled in.
//
// Two things are read, and they are not the same thing:
//   what the registry says - the mod's name, its version, its plugin dll, which files belong to
//     it, and which files an uninstall of that mod keeps (a course folder, imported map bundles);
//   what the disk says - whether that dll is there, or sits renamed as `X.dll.disabled`, which is
//     how the loader switches one plugin off without disturbing the others.
// The registry's `enabled` is the last state the loader wrote; the disk is what the next launch
// loads, so State answers from the disk and the registry's own word is kept beside it.
//
// Nothing here writes. Every change goes through the loader's own tool (tools\loader.ps1), so
// the panel cannot disagree with the command line - the same rule ModTasks follows for install.

using System;
using System.Collections.Generic;
using System.IO;
using TechDiscInput;

namespace TechDiscModGui
{
    public sealed class LoaderMod
    {
        public string Id = "";
        public string Name = "";
        public string Version = "";
        public string PluginPath = "";
        public string Installer = "";
        public bool RegistrySaysEnabled;
        public bool DllPresent;
        public bool DisabledOnDisk;
        public List<string> Keep = new List<string>();
        public List<string> Files = new List<string>();

        /// What the next launch loads, read off the disk: the dll, the dll renamed aside, or
        /// neither. A registry entry whose dll is gone is a record of a mod that is not installed.
        public string State => DllPresent ? "loads"
                              : DisabledOnDisk ? "switched off"
                              : "not installed";

        /// One line for the panel: the mod's own name, its version, what loads, and where.
        public string Line =>
            $"{(string.IsNullOrEmpty(Name) ? Id : Name)}  {(string.IsNullOrEmpty(Version) ? "no version" : "v" + Version)}" +
            $"  - {State}" +
            (string.IsNullOrEmpty(PluginPath) ? "" : $"  ({PluginPath})");

        /// What an uninstall of this mod would take, and what it would leave: the loader's
        /// uninstall removes only the mod's own files, and the keep list is the player's data.
        public string RemovalLine
        {
            get
            {
                var takes = Files.Count == 0 ? (string.IsNullOrEmpty(PluginPath) ? "nothing recorded" : PluginPath)
                                             : string.Join(", ", Files);
                var keeps = Keep.Count == 0 ? "nothing" : string.Join(", ", Keep);
                return $"removes {takes}; keeps {keeps}";
            }
        }
    }

    public static class LoaderRegistry
    {
        public const string FileName = "loader-mods.json";
        public const string DisabledSuffix = ".disabled";

        /// <summary>The registry file of the loader rooted at `loaderRoot` - the deploy folder
        /// the ini points at, which is where the loader's own library writes it.</summary>
        public static string PathFor(string loaderRoot) =>
            string.IsNullOrEmpty(loaderRoot) ? null : Path.Combine(loaderRoot, FileName);

        public static List<LoaderMod> Read(string registryPath)
        {
            var mods = new List<LoaderMod>();
            if (string.IsNullOrEmpty(registryPath) || !File.Exists(registryPath)) return mods;

            Dictionary<string, object> root;
            try { root = MiniJson.ParseObject(File.ReadAllText(registryPath)); }
            catch (Exception) { return mods; }
            if (root == null) return mods;
            if (!root.TryGetValue("mods", out var raw) || raw is not List<object> list) return mods;

            foreach (var item in list)
            {
                if (item is not Dictionary<string, object> o) continue;
                var m = new LoaderMod
                {
                    Id = MiniJson.Text(o, "id") ?? "",
                    Name = MiniJson.Text(o, "name") ?? "",
                    Version = MiniJson.Text(o, "version") ?? "",
                    PluginPath = MiniJson.Text(o, "pluginPath") ?? "",
                    Installer = MiniJson.Text(o, "installer") ?? "",
                    RegistrySaysEnabled = MiniJson.Flag(o, "enabled") ?? false,
                    Keep = MiniJson.TextList(o, "keep"),
                    Files = MiniJson.TextList(o, "files"),
                };
                if (m.Id.Length == 0) continue;
                if (m.PluginPath.Length == 0 && m.Files.Count > 0) m.PluginPath = m.Files[0];
                m.DllPresent = m.PluginPath.Length > 0 && SafeExists(m.PluginPath, false);
                m.DisabledOnDisk = m.PluginPath.Length > 0 && SafeExists(m.PluginPath + DisabledSuffix, false);
                mods.Add(m);
            }
            return mods;
        }

        /// Who owns this loader, as the registry says it - the mod that brought the loader in,
        /// or "adopted" when the loader took over an install made before the loader repo existed.
        public static string OwnerOf(string registryPath) => Field(registryPath, "loaderOwner");

        public static string RootOf(string registryPath) => Field(registryPath, "loaderRoot");

        public static string PluginDirOf(string registryPath) => Field(registryPath, "pluginDir");

        /// True when the registry records an adoption rather than an install it wrote itself.
        public static bool SaysAdopted(string registryPath)
        {
            if (!SafeExists(registryPath, false)) return false;
            try
            {
                var root = MiniJson.ParseObject(File.ReadAllText(registryPath));
                return root != null && (MiniJson.Flag(root, "adopted") ?? false);
            }
            catch (Exception) { return false; }
        }

        /// The panel's one-line answer to "what loads through this loader": every mod with its
        /// state, and the plain words when there is no registry to read.
        public static string Summary(List<LoaderMod> mods, string registryPath)
        {
            if (mods == null || mods.Count == 0)
                return SafeExists(registryPath, false)
                    ? "a loader registry with no mod recorded in it"
                    : "no loader registry - this loader has not been recorded";
            var parts = new List<string>();
            foreach (var m in mods)
                parts.Add($"{(string.IsNullOrEmpty(m.Name) ? m.Id : m.Name)} {m.State}");
            return string.Join(", ", parts);
        }

        private static string Field(string registryPath, string key)
        {
            if (!SafeExists(registryPath, false)) return "";
            try
            {
                var root = MiniJson.ParseObject(File.ReadAllText(registryPath));
                return root == null ? "" : (MiniJson.Text(root, key) ?? "");
            }
            catch (Exception) { return ""; }
        }

        private static bool SafeExists(string path, bool isDirectory)
        {
            try { return isDirectory ? Directory.Exists(path) : File.Exists(path); }
            catch (Exception) { return false; }
        }
    }
}
