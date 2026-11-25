// Where the TechDisc play token lives, and how it is changed.
//
// The token is the person's credential for https://api.techdisc.com (a "Play token",
// Authorization: Bearer <token>). The TechDisc web/mobile app issues it and it is good
// for about two months, so it is rotated every month or so. It is deliberately NOT in
// the plugin: not in the dll, not in BepInEx/config/com.techdisc.input.cfg (BepInEx
// writes that file into the log on some setups, and a credential in a mod config file
// that gets pasted into bug reports is a bad trade). It is stored in the game's own
// data folder, next to the game's PlayerStats files, and the plugin re-reads it when
// the file changes - so rotating it is "overwrite the file", with no rebuild and no
// restart.
//
// The same file is read by the standalone reader (src/TechDiscReader) and written by
// tools\techdisc-token.ps1, so this one file is the whole contract. It is compiled into
// both projects (the reader links it), which is what keeps the two sides agreeing.
//
// Order of precedence: an explicit path/argument, then TECHDISC_PLAY_TOKEN, then the
// file. The environment variable exists for tests and one-off runs; the file is the
// method the person uses day to day.
//
// Nothing here ever puts the token in a log line.

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace TechDiscInput
{
    public static class TechDiscTokenStore
    {
        /// Environment override, for tests and one-off runs.
        public const string EnvVar = "TECHDISC_PLAY_TOKEN";

        // Unity's persistent data path for this game is
        // <AppData>\LocalLow\Spinoff Games\Disc Golf Masters - verified on this machine
        // (Player.log and PlayerStats\round_*.json are in it), so putting the mod's files
        // in a subfolder of it stores them with the game's own data.
        public const string CompanyFolder = "Spinoff Games";
        public const string GameFolder = "Disc Golf Masters";
        public const string ModFolder = "TechDiscInput";
        public const string TokenFileName = "play-token.txt";
        public const string ThrowLogFileName = "techdisc-throws.jsonl";

        /// <summary>The game's Unity persistent-data folder, e.g. %LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters.</summary>
        public static string GameDataDir()
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(local))
                return Path.Combine(ModFolderFallback(), CompanyFolder, GameFolder);
            // LocalLow is the sibling of Local, not a child of it.
            var parent = Path.GetDirectoryName(local.TrimEnd(Path.DirectorySeparatorChar));
            var low = Path.Combine(parent ?? local, "LocalLow");
            return Path.Combine(low, CompanyFolder, GameFolder);
        }

        private static string ModFolderFallback()
        {
            var doc = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return string.IsNullOrEmpty(doc) ? Path.Combine(Path.GetTempPath(), ModFolder) : Path.Combine(doc, ModFolder);
        }

        /// <summary>The folder the mod keeps its data in, alongside the game's.</summary>
        public static string DataDir() => Path.Combine(GameDataDir(), ModFolder);

        public static string DefaultTokenPath() => Path.Combine(DataDir(), TokenFileName);

        /// <summary>
        /// The token file to use: a configured path if one was given, otherwise the default
        /// in the game's data folder.
        /// </summary>
        public static string TokenPath(string configured) => ResolvePath(configured, TokenFileName);

        /// <summary>
        /// Where a mod file goes when something names one: an absolute path as given; a bare
        /// file name against the game's data folder; a path with a separator in it against
        /// the working directory, which is what typing one at a prompt means.
        /// </summary>
        public static string ResolvePath(string configured, string defaultName)
        {
            if (string.IsNullOrWhiteSpace(configured)) return Path.Combine(DataDir(), defaultName);
            if (Path.IsPathRooted(configured)) return configured;
            if (configured.IndexOf(Path.DirectorySeparatorChar) >= 0 || configured.IndexOf('/') >= 0)
                return Path.GetFullPath(configured);
            return Path.Combine(DataDir(), configured);
        }

        /// <summary>
        /// The token, with where it came from: "env" for TECHDISC_PLAY_TOKEN, "file" for
        /// the token file, "" for none. Whitespace is trimmed; a file may end with a newline.
        /// </summary>
        public static string ReadToken(string path, out string source)
        {
            source = "";
            var env = Environment.GetEnvironmentVariable(EnvVar);
            if (!string.IsNullOrWhiteSpace(env))
            {
                source = "env";
                return env.Trim();
            }
            try
            {
                if (File.Exists(path))
                {
                    var text = File.ReadAllText(path, Encoding.UTF8).Trim();
                    if (text.Length > 0)
                    {
                        source = "file";
                        return text;
                    }
                }
            }
            catch (Exception)
            {
                // An unreadable token file reads as "no token": the caller logs that and
                // keeps going, which is what a half-written rotation should cause.
            }
            return "";
        }

        /// <summary>
        /// Write the token file, creating the folder. Written through a temp file and
        /// moved into place so a reader that catches the write mid-flight never sees a
        /// half token: the reader re-reads on file change, and a truncated token would
        /// otherwise be logged as a rejected credential.
        /// </summary>
        public static void Write(string path, string token)
        {
            if (string.IsNullOrWhiteSpace(token)) throw new ArgumentException("empty token");
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".writing";
            File.WriteAllText(tmp, token.Trim() + Environment.NewLine, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>
        /// The token's own expiry (the JWT `exp` claim, epoch ms), if it parses. The API
        /// does not refresh tokens, so this is how "rotate it before it dies" is noticed.
        /// Signature is not checked - the claim is only read to warn about expiry.
        /// </summary>
        public static bool TryReadExpiryMs(string token, out long expMs)
        {
            expMs = 0;
            if (string.IsNullOrWhiteSpace(token)) return false;
            var parts = token.Trim().Split('.');
            if (parts.Length < 2) return false;
            try
            {
                var payload = DecodeBase64Url(parts[1]);
                var i = payload.IndexOf("\"exp\"", StringComparison.Ordinal);
                if (i < 0) return false;
                var colon = payload.IndexOf(':', i);
                if (colon < 0) return false;
                var start = colon + 1;
                while (start < payload.Length && (payload[start] == ' ' || payload[start] == '\t')) start++;
                var end = start;
                while (end < payload.Length && payload[end] >= '0' && payload[end] <= '9') end++;
                if (end == start) return false;
                if (!long.TryParse(payload.Substring(start, end - start), NumberStyles.Integer,
                                    CultureInfo.InvariantCulture, out var expSec)) return false;
                expMs = expSec * 1000L;
                return expMs > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string DecodeBase64Url(string s)
        {
            var b = s.Replace('-', '+').Replace('_', '/');
            switch (b.Length % 4)
            {
                case 2: b += "=="; break;
                case 3: b += "="; break;
                case 1: throw new FormatException("bad base64url length");
            }
            return Encoding.UTF8.GetString(Convert.FromBase64String(b));
        }

        /// <summary>
        /// Something safe to print in place of a token: its length and a fingerprint, so a
        /// rotation can be confirmed in the log without the secret being in it. The mask is
        /// applied at every step, not only at the end, so tools\techdisc-token.ps1 prints the
        /// same fingerprint for the same token - that is how a rotation is checked against the
        /// plugin's log line.
        /// </summary>
        public static string Describe(string token)
        {
            if (string.IsNullOrEmpty(token)) return "no token";
            long h = 0;
            foreach (var c in token) h = (h * 31 + c) & 0x7fffffff;
            return $"{token.Length} chars, fingerprint {h:x8}";
        }

        /// <summary>UTC stamp of the token file, or DateTime.MinValue when it cannot be read.</summary>
        public static DateTime LastWriteUtc(string path)
        {
            try
            {
                return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception)
            {
                return DateTime.MinValue;
            }
        }
    }
}
