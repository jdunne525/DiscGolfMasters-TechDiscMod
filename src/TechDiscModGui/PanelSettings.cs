// The panel's own one setting: which game folder it controls.
//
// It lives in the mod's data folder next to the play token - the game's own LocalLow folder -
// because that is where this mod already keeps things, and because a setting inside the repo
// would fail the case that matters: the exe copied out of the repo onto another machine, where
// the person's choice still has to survive.
//
// Nothing else is stored here. Everything else the panel shows is read from the files, so a
// setting can never go stale against what is really installed.

using System;
using System.IO;
using TechDiscInput;

namespace TechDiscModGui
{
    public static class PanelSettings
    {
        private const string Section = "panel";
        private const string GameDirKey = "game_dir";

        /// <summary>The folder the person chose, or null when nothing was chosen yet.
        /// A path argument is for callers that must not touch the real file (the self test).</summary>
        public static string GameDir(string path = null)
        {
            var p = path ?? ModPaths.SettingsPath();
            try { return IniFile.ReadFile(p, Section, GameDirKey); }
            catch (Exception) { return null; }
        }

        public static bool SaveGameDir(string gameDir, string path = null)
        {
            var p = path ?? ModPaths.SettingsPath();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                var text = File.Exists(p) ? File.ReadAllText(p) : "[panel]" + Environment.NewLine;
                IniFile.Write(p, IniFile.Set(text, Section, GameDirKey, gameDir ?? ""));
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
