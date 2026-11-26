// The ini-format reader for both files this panel reads: the game folder's
// doorstop_config.ini and the plugin's BepInEx\config\com.techdisc.input.cfg. They are the
// same shape - [Section] headers, "key = value" lines, '#' comment lines - so one reader
// covers both, and the section is part of a key's identity.
//
// The section matters: the plugin has an "Enabled" key in both [Launch] and [TechDisc], so
// a reader that ignores sections can read the launch override's switch as the throw source.
// Comment lines matter too - BepInEx writes "# Setting type: Boolean" and "# Default value:
// false" above every key, and those are not values.
//
// Values are returned as written, trimmed. Nothing here interprets them; callers decide what
// "true" means.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TechDiscModGui
{
    public static class IniFile
    {
        /// <summary>The value of section/key, or null when either is absent. Keys are matched
        /// without regard to case because a person edits these files by hand.</summary>
        public static string Read(string text, string section, string key)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var current = "";
            foreach (var raw in SplitLines(text))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("["))
                {
                    current = StripBrackets(line);
                    continue;
                }
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim();
                if (!string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) continue;
                return line.Substring(eq + 1).Trim();
            }
            return null;
        }

        public static string ReadFile(string path, string section, string key)
        {
            try { return File.Exists(path) ? Read(File.ReadAllText(path), section, key) : null; }
            catch (Exception) { return null; }   // an unreadable file reads as "absent", which is what the panel shows
        }

        /// <summary>
        /// Set section/key to value, keeping everything else - comments, blank lines, the
        /// order of sections - exactly as it was. A key that belongs to the section is
        /// replaced in place; a missing key is added inside the section (not at the end of
        /// the file, which would file it under whichever section came last); a missing
        /// section is appended.
        /// </summary>
        public static string Set(string text, string section, string key, string value)
        {
            var newline = DetectNewline(text);
            var lines = new List<string>(SplitLines(text ?? ""));

            var header = -1;
            for (var i = 0; i < lines.Count; i++)
            {
                var t = lines[i].Trim();
                if (t.StartsWith("[") && StripBrackets(t).Equals(section, StringComparison.OrdinalIgnoreCase))
                {
                    header = i;
                    break;
                }
            }

            if (header < 0)
            {
                if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
                lines.Add("[" + section + "]");
                lines.Add(key + " = " + value);
                return Join(lines, newline);
            }

            var end = lines.Count;
            for (var i = header + 1; i < lines.Count; i++)
                if (lines[i].Trim().StartsWith("[") && i > header + 1) { end = i; break; }

            for (var i = header + 1; i < end; i++)
            {
                var t = lines[i].Trim();
                if (t.Length == 0 || t.StartsWith("#") || t.StartsWith(";")) continue;
                var eq = t.IndexOf('=');
                if (eq <= 0) continue;
                if (!t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
                lines[i] = key + " = " + value;
                return Join(lines, newline);
            }

            // the section exists but does not hold this key: put it at the end of the
            // section, after its last real line rather than after its trailing blank one
            var insert = end;
            while (insert > header + 1 && lines[insert - 1].Trim().Length == 0) insert--;
            lines.Insert(insert, key + " = " + value);
            return Join(lines, newline);
        }

        public static void Write(string path, string text)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        /// <summary>
        /// Read, set, write - through a temp name and a move, the same way
        /// TechDiscTokenStore writes, so a game that is mid-write and a reader that is
        /// mid-read never meet in the middle of a file.
        /// </summary>
        public static bool TrySet(string path, string section, string key, string value)
        {
            string text = null;
            if (File.Exists(path))
            {
                try { text = File.ReadAllText(path); }
                catch (Exception) { return false; }
            }
            var updated = Set(text, section, key, value);
            try
            {
                var tmp = path + ".writing";
                Write(tmp, updated);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception) { return false; }
        }

        private static string StripBrackets(string line)
        {
            var s = line.Trim();
            if (s.StartsWith("[")) s = s.Substring(1);
            var close = s.IndexOf(']');
            if (close >= 0) s = s.Substring(0, close);
            return s.Trim();
        }

        private static string DetectNewline(string text) =>
            text != null && text.IndexOf("\r\n") >= 0 ? "\r\n" : "\n";

        private static IEnumerable<string> SplitLines(string text)
        {
            foreach (var l in text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n'))
                yield return l;
        }

        private static string Join(IEnumerable<string> lines, string newline) =>
            string.Join(newline, lines);
    }
}
