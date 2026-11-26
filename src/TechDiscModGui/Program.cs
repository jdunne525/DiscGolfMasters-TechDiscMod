// The entry point.
//
// One exe, two faces. Double-clicked (or run by tools\mod-gui.cmd) it is the panel. Given a
// first argument of --status, --selftest or --check-key it does that one thing and exits,
// which is how a script - or the person who prefers a prompt - reads the state, and how the
// checks run without a window.
//
// A Windows-subsystem exe has no console of its own, so the CLI modes attach the parent
// process's console before anything is printed; without that, `TechDiscModGui.exe --status`
// from a prompt would print into nowhere.

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TechDiscInput;

namespace TechDiscModGui
{
    public static class Program
    {
        private const uint ATTACH_PARENT_PROCESS = 0xFFFFFFFF;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint dwProcessId);

        [STAThread]
        public static void Main(string[] args)
        {
            var mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (mode.StartsWith("--") && mode != "--panel")
            {
                AttachConsole(ATTACH_PARENT_PROCESS);
                var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                Console.SetOut(stdout);
                Console.SetError(stdout);
                Environment.Exit(RunCli(mode));
                return;
            }

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        private static int RunCli(string mode)
        {
            try
            {
                switch (mode)
                {
                    case "--status":
                        Console.Write(ModState.Read(PanelSettings.GameDir()).Report());
                        return 0;

                    case "--selftest":
                        return SelfTest.Run();

                    case "--check-key":
                    {
                        var st = ModState.Read(PanelSettings.GameDir());
                        var token = TechDiscTokenStore.ReadToken(st.TokenPath, out var source);
                        var r = ApiProbe.CheckAsync(st.BaseUrl, token, source,
                            new Progress<string>(Console.WriteLine), CancellationToken.None)
                            .GetAwaiter().GetResult();
                        return r.KeyAccepted ? 0 : 1;
                    }

                    case "--help":
                    case "-h":
                        Usage();
                        return 0;

                    default:
                        Usage();
                        return 2;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("! " + e.Message);
                return 1;
            }
        }

        private static void Usage()
        {
            Console.WriteLine("TechDiscModGui - the Tech Disc mod's control panel");
            Console.WriteLine();
            Console.WriteLine("  (no arguments)   open the window: install, on/off, throw source, the API key, the log");
            Console.WriteLine("  --status         print what is where and what the next launch does");
            Console.WriteLine("  --check-key      read the stored key and ask the API whether it works");
            Console.WriteLine("  --selftest       run the panel's own checks (no game, no network, no real files touched)");
            Console.WriteLine();
            Console.WriteLine("Everything else is on the command line already: tools\\mod.cmd, tools\\techdisc-token.cmd,");
            Console.WriteLine("tools\\reader.cmd. The panel runs the same scripts; it does not replace them.");
        }
    }
}
