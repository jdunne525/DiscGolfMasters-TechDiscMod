// Running the mod's own tools, and nothing else.
//
// The panel deliberately does not re-implement install or uninstall or the plugin build: it
// runs the same tools\*.ps1 that tools\mod.cmd runs, so there is one behaviour for each
// action and the panel cannot quietly disagree with the command line. There is nothing to
// enable or disable: an install loads, and the only line that decides it is written by the
// script, which is why the panel does not touch doorstop_config.ini itself.
//
// Every run streams its output into the panel's log pane as it arrives, so a build that
// takes a minute shows progress instead of a frozen window.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TechDiscModGui
{
    public sealed class RunResult
    {
        public int ExitCode;
        public bool Started;
        public string Error;
        public bool Ok => Started && ExitCode == 0;
    }

    public static class ModTasks
    {
        public static string PowerShell => "powershell.exe";

        /// <summary>
        /// Run a repo tool with -ExecutionPolicy Bypass, which is what a machine where
        /// "running scripts is disabled" needs (the same reason every .cmd wrapper here has it).
        /// </summary>
        public static async Task<RunResult> RunToolAsync(
            string toolsDir, string script, IEnumerable<string> args,
            IProgress<string> onLine, CancellationToken ct)
        {
            var path = Path.Combine(toolsDir ?? "", script);
            if (!File.Exists(path))
                return new RunResult { Started = false, Error = $"no {script} in {toolsDir}" };

            // -Command rather than -File so the script can set its own output encoding: with
            // the streams redirected, PowerShell's default code page garbles anything that is
            // not plain ASCII. No double quotes appear in the command, so the argument needs no
            // escaping beyond doubling single quotes inside a quoted path.
            var cmd = "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; $ErrorActionPreference='Stop'; & '" +
                      Quote(path) + "'" + (args == null ? "" : " " + string.Join(" ", PowerShellArgs(args)));

            var psi = new ProcessStartInfo
            {
                FileName = PowerShell,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(toolsDir),
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false),
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(cmd);

            return await RunAsync(psi, onLine, ct);
        }

        public static Task<RunResult> StatusAsync(string toolsDir, string gameDir, IProgress<string> onLine, CancellationToken ct) =>
            RunToolAsync(toolsDir, "mod.ps1", WithGameDir(new string[] { "-Action", "status" }, gameDir), onLine, ct);

        public static Task<RunResult> InstallAsync(string toolsDir, string gameDir, IProgress<string> onLine, CancellationToken ct) =>
            RunToolAsync(toolsDir, "mod.ps1", WithGameDir(new[] { "-Action", "install" }, gameDir), onLine, ct);

        public static Task<RunResult> UninstallAsync(string toolsDir, string gameDir, IProgress<string> onLine, CancellationToken ct) =>
            RunToolAsync(toolsDir, "mod.ps1", WithGameDir(new[] { "-Action", "uninstall" }, gameDir), onLine, ct);

        /// <summary>
        /// One verb of the shared mod loader (tools\loader.ps1, the pinned copy of the loader repo's
        /// tool): status, adopt, enable, disable, uninstall of a named mod. This is how the panel
        /// touches the other mod - by the loader's own verb, on its id, so neither mod's files are
        /// reached through the other's uninstall, and re-enabling a mod is the same one command as
        /// disabling it.
        /// </summary>
        public static Task<RunResult> LoaderAsync(string toolsDir, string verb, string modId, string gameDir,
                                                 IProgress<string> onLine, CancellationToken ct)
        {
            var args = new List<string> { "-Verb", verb };
            if (!string.IsNullOrEmpty(modId)) { args.Add("-Mod"); args.Add(modId); }
            args.AddRange(WithGameDir(new string[] { "-SkipRecord" }, gameDir));
            return RunToolAsync(toolsDir, "loader.ps1", args, onLine, ct);
        }

        /// <summary>
        /// Rebuild the plugin and stage it. Only the shipped IL2CPP build is built for, and
        /// the game folder is passed so the build compiles against that install rather than a
        /// sandbox default. Only ever run where the repo's build script is present: an install
        /// made by the setup program has no build script, and the panel says so rather than
        /// offering a rebuild that cannot happen.
        /// </summary>
        public static Task<RunResult> BuildAsync(string toolsDir, string repoDir, string gameDir, string deployDir,
                                                IProgress<string> onLine, CancellationToken ct)
        {
            var args = new List<string> { "-RepoDir", repoDir };
            if (!string.IsNullOrEmpty(gameDir)) { args.Add("-GameDir"); args.Add(gameDir); }
            if (!string.IsNullOrEmpty(deployDir)) { args.Add("-DeployDir"); args.Add(deployDir); }
            return RunToolAsync(toolsDir, "build-deploy-il2cpp.ps1", args, onLine, ct);
        }

        private static async Task<RunResult> RunAsync(ProcessStartInfo psi, IProgress<string> onLine, CancellationToken ct)
        {
            var r = new RunResult();
            Process p;
            try
            {
                p = Process.Start(psi);
                r.Started = p != null;
            }
            catch (Exception e)
            {
                r.Error = "could not start " + psi.FileName + ": " + e.Message;
                return r;
            }
            if (p == null) { r.Error = "could not start " + psi.FileName; return r; }

            using (p)
            {
                var outDone = new TaskCompletionSource<bool>();
                var errDone = new TaskCompletionSource<bool>();
                p.OutputDataReceived += (_, e) => { if (e.Data == null) outDone.TrySetResult(true); else onLine?.Report(e.Data); };
                p.ErrorDataReceived += (_, e) => { if (e.Data == null) errDone.TrySetResult(true); else onLine?.Report(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                using (ct.Register(() => { try { if (!p.HasExited) p.Kill(true); } catch (Exception) { } }))
                {
                    try { await p.WaitForExitAsync(ct); }
                    catch (OperationCanceledException) { r.Error = "cancelled"; }
                }
                await Task.WhenAny(outDone.Task, errDone.Task, Task.Delay(500));
                try { r.ExitCode = p.ExitCode; } catch (Exception) { r.ExitCode = -1; }
            }
            return r;
        }

        // ---- small process helpers, all of them the user asking for something ----------

        public static string StartGame(string gameExe)
        {
            try
            {
                Process.Start(new ProcessStartInfo(gameExe)
                {
                    WorkingDirectory = Path.GetDirectoryName(gameExe),
                    UseShellExecute = true,
                });
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        public static string StartViaSteam(string gameDir)
        {
            var uri = ModPaths.SteamRunUri(gameDir);
            if (uri == null) return "no game folder to choose a Steam app id from";
            try
            {
                Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        public static string OpenFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return "no such folder: " + folder;
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", QuoteArg(folder)) { UseShellExecute = true });
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        public static string OpenInEditor(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return "no such file: " + file;
            try
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>The tail of the plugin log, for the log pane. Read, not tailed: the panel
        /// opens it, closes it, and does not hold the file the game is writing.</summary>
        public static string ReadLogTail(string path, int lines)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "(no log file yet: " + path + ")";
            try
            {
                var all = File.ReadAllLines(path);
                var from = Math.Max(0, all.Length - Math.Max(1, lines));
                var sb = new StringBuilder();
                sb.Append($"--- {path}  ({all.Length} lines, showing the last {all.Length - from}) ---\n");
                for (var i = from; i < all.Length; i++) sb.Append(all[i]).Append('\n');
                return sb.ToString();
            }
            catch (Exception e) { return "could not read the log: " + e.Message; }
        }

        private static IEnumerable<string> WithGameDir(string[] args, string gameDir)
        {
            var list = new List<string>(args);
            if (!string.IsNullOrEmpty(gameDir)) { list.Add("-GameDir"); list.Add(gameDir); }
            return list;
        }

        private static string Quote(string s) => s.Replace("'", "''");

        /// <summary>
        /// Arguments as PowerShell wants them: a -Flag stays bare, because a quoted '-Action'
        /// is a string value rather than the parameter name, and a value is single-quoted so a
        /// path with spaces - every Steam install - survives the trip.
        /// </summary>
        private static IEnumerable<string> PowerShellArgs(IEnumerable<string> args)
        {
            foreach (var a in args)
            {
                var s = a ?? "";
                yield return s.StartsWith("-") ? s : "'" + Quote(s) + "'";
            }
        }

        // explorer.exe takes one quoted path; ProcessStartInfo's own escaping is for the C
        // runtime's rules, which explorer does not follow, so quote it here.
        private static string QuoteArg(string s) => "\"" + s.Replace("\"", "\\\"") + "\"";
    }
}
