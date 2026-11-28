// The panel's own checks, runnable without the game, without the network, and without
// touching anyone's real config or token: `TechDiscModGui.exe --selftest`.
//
// They cover the parts the panel decides things with, because those are the parts a mistake
// in would silently do the wrong thing to a game install: reading a key out of the right
// section (the plugin has "Enabled" in two sections), writing a key back inside its own
// section, finding the deploy folder the doorstop ini actually points at, and never letting
// the play token into a string the person might paste into a bug report.
//
// Same shape as tools\techdisc-reader-test.sh: "== N passed, M failed", exit code 1 on any
// failure.

using System;
using System.IO;
using System.Text;
using TechDiscInput;

namespace TechDiscModGui
{
    public static class SelfTest
    {
        private static int _pass;
        private static int _fail;

        public static int Run()
        {
            var scratch = Path.Combine(Path.GetTempPath(), "techdisc-gui-selftest-" + Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(scratch);
            try
            {
                IniSectionScoping();
                IniComments();
                IniSetInPlace();
                IniSetAddsInsideSection();
                IniSetAddsMissingSection();
                IniKeepsCrlfAndOrder();
                IniMissingFile();
                DeployDirFromIni();
                SteamUri();
                TokenRoundTrip(scratch);
                TokenExpiryClaim();
                TokenNeverDescribed();
                SettingsRoundTrip(scratch);
                StateReportIsSafe();
                BannerWithoutGame();
                LogTail(scratch);
            }
            finally
            {
                try { Directory.Delete(scratch, true); } catch (Exception) { }
            }

            Console.WriteLine($"== {_pass} passed, {_fail} failed ==");
            return _fail == 0 ? 0 : 1;
        }

        // ---- ini / plugin config -------------------------------------------------------

        // BepInEx writes the plugin's config with Enabled in [Launch] and - in a file an older
        // plugin left behind - in [TechDisc]: a reader that ignores sections would read the
        // launch override's switch as the throw source's key, which is the mistake this scoping
        // is here to prevent.
        private static void IniSectionScoping()
        {
            var text = "[Launch]\nEnabled = false\n\n[TechDisc]\nEnabled = true\n";
            Check("section scoping: [TechDisc] Enabled", IniFile.Read(text, "TechDisc", "Enabled") == "true");
            Check("section scoping: [Launch] Enabled", IniFile.Read(text, "Launch", "Enabled") == "false");
            Check("a key in no section is not found", IniFile.Read(text, "Debug", "Enabled") == null);
        }

        private static void IniComments()
        {
            var text = "[Debug]\n\n## Draw the on-screen status.\n# Setting type: Boolean\n# Default value: true\nShowStatusHud = true\n";
            Check("a real value past the comments", IniFile.Read(text, "Debug", "ShowStatusHud") == "true");
            Check("a comment line is not a value", IniFile.Read(text, "Debug", "Setting") == null);
            Check("a default line is not a value", IniFile.Read(text, "Debug", "Default") == null);
        }

        private static void IniSetInPlace()
        {
            var text = "[TechDisc]\n# Setting type: Boolean\nEnabled = false\nBaseUrl = https://api.techdisc.com\n";
            var updated = IniFile.Set(text, "TechDisc", "Enabled", "true");
            Check("set replaces the value", IniFile.Read(updated, "TechDisc", "Enabled") == "true");
            Check("set keeps the comment", updated.Contains("# Setting type: Boolean"));
            Check("set keeps the neighbouring key", IniFile.Read(updated, "TechDisc", "BaseUrl") == "https://api.techdisc.com");
            Check("set does not duplicate the key", CountOf(updated, "Enabled =") == 1);
        }

        // The bug this exists to avoid: appending at the end of the file would file the key
        // under whatever section came last, and BepInEx would read it as that section's.
        private static void IniSetAddsInsideSection()
        {
            var text = "[TechDisc]\nEnabled = true\nBaseUrl = https://api.techdisc.com\n\n[Debug]\nShowStatusHud = true\n";
            var updated = IniFile.Set(text, "TechDisc", "AutoThrow", "false");
            Check("the new key is inside its section", IniFile.Read(updated, "TechDisc", "AutoThrow") == "false");
            Check("and not read as the next section's", IniFile.Read(updated, "Debug", "AutoThrow") == null);
            Check("the next section is still there", updated.Contains("[Debug]"));
            Check("the later key is untouched", IniFile.Read(updated, "Debug", "ShowStatusHud") == "true");
        }

        private static void IniSetAddsMissingSection()
        {
            var updated = IniFile.Set("[Debug]\nShowStatusHud = true\n", "TechDisc", "Enabled", "true");
            Check("a missing section is appended", IniFile.Read(updated, "TechDisc", "Enabled") == "true");
            Check("the old section survives", IniFile.Read(updated, "Debug", "ShowStatusHud") == "true");
        }

        private static void IniKeepsCrlfAndOrder()
        {
            var text = "[Debug]\r\nShowStatusHud = true\r\n\r\n[TechDisc]\r\nEnabled = true\r\n";
            var updated = IniFile.Set(text, "Debug", "LogPowerSamples", "false");
            Check("crlf is kept", updated.Contains("\r\n") && !updated.Replace("\r\n", "").Contains("\n"));
            Check("[Debug] still comes first", updated.IndexOf("[Debug]") < updated.IndexOf("[TechDisc]"));
        }

        private static void IniMissingFile()
        {
            Check("an absent file reads as absent", IniFile.ReadFile(Path.Combine(Path.GetTempPath(), "no-such-mod-file.cfg"), "TechDisc", "Enabled") == null);
            Check("empty text reads as absent", IniFile.Read("", "TechDisc", "Enabled") == null);
        }

        // ---- paths ---------------------------------------------------------------------

        private static void DeployDirFromIni()
        {
            var il2cpp = "[General]\nenabled = true\ntarget_assembly=G:\\Game\\deploy\\BepInEx\\core\\BepInEx.Unity.IL2CPP.dll\n\n[Il2Cpp]\ncoreclr_path=G:\\Game\\deploy\\dotnet\\coreclr.dll\n";
            Check("deploy folder from target_assembly", ModPaths.DeployDirFromIni(il2cpp) == @"G:\Game\deploy");
            var mono = "[General]\nenabled = true\ntarget_assembly=D:\\mods\\deploy\\BepInEx\\core\\BepInEx.Preloader.dll\n";
            Check("deploy folder from a mono ini", ModPaths.DeployDirFromIni(mono) == @"D:\mods\deploy");
            var other = "[General]\nenabled = true\ntarget_assembly=\n";
            Check("an ini that points nowhere gives no folder", ModPaths.DeployDirFromIni(other) == null);
        }

        private static void SteamUri()
        {
            Check("shipped build's app id", ModPaths.SteamRunUri(@"X:\steamapps\common\Disc Golf Masters") == "steam://rungameid/" + ModPaths.ShippedSteamAppId);
            Check("demo's app id", ModPaths.SteamRunUri(@"X:\steamapps\common\Disc Golf Masters Demo") == "steam://rungameid/" + ModPaths.DemoSteamAppId);
        }

        // ---- the play token ------------------------------------------------------------

        private static void TokenRoundTrip(string scratch)
        {
            var path = Path.Combine(scratch, "sub", "play-token.txt");
            var token = "header." + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"exp\":1893456000}")).Replace('+', '-').Replace('/', '_') + ".sig";
            TechDiscTokenStore.Write(path, token);
            var read = TechDiscTokenStore.ReadToken(path, out var source);
            Check("the token is stored and read back", read == token && source == "file");
            Check("the temp file is gone", !File.Exists(path + ".writing"));
            Check("a watcher sees a write time", TechDiscTokenStore.LastWriteUtc(path) != DateTime.MinValue);
            Check("an env key wins over the file",
                WithEnv("from-the-environment", () => TechDiscTokenStore.ReadToken(path, out var s2) == "from-the-environment" && s2 == "env"));
            Check("no key reads as none", WithEnv(null, () => TechDiscTokenStore.ReadToken(Path.Combine(scratch, "absent.txt"), out var s3) == "" && s3 == ""));
        }

        private static void TokenExpiryClaim()
        {
            var jwt = "a." + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"exp\":1893456000,\"sub\":\"x\"}")).Replace('+', '-').Replace('/', '_') + ".b";
            Check("the exp claim is read", TechDiscTokenStore.TryReadExpiryMs(jwt, out var ms) && ms == 1893456000L * 1000L);
            Check("a non-JWT has no expiry", !TechDiscTokenStore.TryReadExpiryMs("not-a-jwt", out _));
            Check("an empty key has no expiry", !TechDiscTokenStore.TryReadExpiryMs("", out _));
        }

        // The rule the whole token design rests on: what is printable is a length and a
        // fingerprint, never the secret.
        private static void TokenNeverDescribed()
        {
            var token = "hunter2-this-is-a-secret-token-value";
            var d = TechDiscTokenStore.Describe(token);
            Check("describe names the length", d.Contains(token.Length + " chars"));
            Check("describe does not repeat the token", !d.Contains(token));
            Check("describe is stable for one token", d == TechDiscTokenStore.Describe(token));
            Check("describe of nothing says nothing", TechDiscTokenStore.Describe("") == "no token");
        }

        private static void SettingsRoundTrip(string scratch)
        {
            var path = Path.Combine(scratch, "gui-panel.cfg");
            Check("no settings file yet reads as no choice", PanelSettings.GameDir(path) == null);
            Check("the choice is saved", PanelSettings.SaveGameDir(@"G:\Games\steam_joe\steamapps\common\Disc Golf Masters", path));
            Check("and read back", PanelSettings.GameDir(path) == @"G:\Games\steam_joe\steamapps\common\Disc Golf Masters");
            Check("a second save replaces it", PanelSettings.SaveGameDir(@"D:\other", path) && PanelSettings.GameDir(path) == @"D:\other");
        }

        private static void StateReportIsSafe()
        {
            var st = ModState.Read(null);
            var report = st.Report();
            Check("the report is a report", report.Contains("game") && report.Contains("throw source") && report.Contains("api key"));
            var token = TechDiscTokenStore.ReadToken(st.TokenPath, out _);
            Check("the report never carries the token", token.Length == 0 || !report.Contains(token));
            Check("the banner is never empty", !string.IsNullOrEmpty(st.Banner()));
        }

        private static void BannerWithoutGame()
        {
            var st = new ModState { HasGame = false };
            Check("no game is said plainly", st.Banner().StartsWith("No Disc Golf Masters install found"));
            var off = new ModState { HasGame = true, Installed = true, DoorstopEnabled = "false" };
            Check("installed but off says the game is untouched", off.Banner().StartsWith("MOD IS OFF"));
            var on = new ModState { HasGame = true, Installed = true, DoorstopEnabled = "true" };
            Check("on says what throws", on.Banner().Contains("TECH DISC") && on.ModOn);
            var notInstalled = new ModState { HasGame = true };
            Check("nothing installed is said plainly", notInstalled.Banner().StartsWith("NOT INSTALLED"));
        }

        private static void LogTail(string scratch)
        {
            var path = Path.Combine(scratch, "LogOutput.log");
            var sb = new StringBuilder();
            for (var i = 1; i <= 300; i++) sb.Append("line ").Append(i).Append('\n');
            File.WriteAllText(path, sb.ToString());
            var tail = ModTasks.ReadLogTail(path, 50);
            Check("the tail is the last lines", tail.Contains("line 300") && tail.Contains("line 251") && !tail.Contains("line 250\n"));
            Check("the tail names the file", tail.Contains(path));
            Check("a missing log is reported, not thrown", ModTasks.ReadLogTail(Path.Combine(scratch, "none.log"), 10).Contains("no log file yet"));
        }

        // ---- helpers -------------------------------------------------------------------

        private static bool WithEnv(string value, Func<bool> body)
        {
            var saved = Environment.GetEnvironmentVariable(TechDiscTokenStore.EnvVar);
            Environment.SetEnvironmentVariable(TechDiscTokenStore.EnvVar, value);
            try { return body(); }
            finally { Environment.SetEnvironmentVariable(TechDiscTokenStore.EnvVar, saved); }
        }

        private static int CountOf(string text, string needle)
        {
            var n = 0;
            for (var i = text.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = text.IndexOf(needle, i + 1, StringComparison.Ordinal)) n++;
            return n;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) { _pass++; Console.WriteLine("  ok   " + name); }
            else { _fail++; Console.WriteLine("  FAIL " + name); }
        }
    }
}
