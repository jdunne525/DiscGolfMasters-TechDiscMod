// The panel itself: one window, five groups, no tabs.
//
//   Where it is        which game, which backend, where the plugin dll and the log are
//   The mod's switch   install / on / off / uninstall / rebuild, and starting the game
//   Throw source       Tech Disc or the game's own controls, plus the two switches a player
//                      actually flips (auto-release, the on-screen panel)
//   Tech Disc API key  the play token: paste it, save it, see when it dies, check it works
//   What happened      the output of whatever just ran, and the plugin log's tail
//
// Two things govern it. Nothing is decided in the window that the command line would decide
// differently - every switch runs the repo's own script - and nothing destructive happens
// without saying so first: uninstall asks, and a running game blocks the actions that need
// the loader not to be holding the dll.
//
// The key box is masked, and its content never reaches the log pane - the log is the thing a
// person pastes into a bug report.
//
// Laid out in code rather than a designer file: nothing to merge-conflict over, no .resx, and
// the rows say what they read.

using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TechDiscInput;
using TechDiscReader;

namespace TechDiscModGui
{
    public sealed class MainForm : Form
    {
        private ModState _st;
        private bool _busy;
        private bool _suppress;
        private CancellationTokenSource _cts;
        private const int LogCapChars = 200_000;

        private Label _banner;
        private Label _status;
        private Label _lGame, _lBackend, _lDeploy, _lBepInEx, _lPlugin, _lFiles, _lSwitch, _lSource, _lConfig, _lLog;
        private Label _lKeyState, _lKeyExpiry;

        private Button _btnInstall, _btnEnable, _btnDisable, _btnUninstall, _btnBuild, _btnRefresh;
        private Button _btnStartGame, _btnStartSteam, _btnBrowse, _btnOpenDeploy, _btnOpenLog, _btnReadLog, _btnCancel;
        private Button _btnSaveKey, _btnPasteKey, _btnRemoveKey, _btnCheckKey;
        private TextBox _keyBox;
        private TextBox _logBox;
        private CheckBox _chkShowKey;
        private RadioButton _radTech, _radGameControls;
        private CheckBox _chkAutoThrow, _chkHud;

        public MainForm()
        {
            Text = "Tech Disc mod - control panel (Disc Golf Masters)";
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 9f);
            // MinimumSize is the window's size, not the client's, so the panel's minimum is
            // converted rather than guessed: the five fixed rows plus the log at its own minimum
            // need 940 px of client, and a shorter window hides the API key group, the log and
            // the status line - the state this layout exists to avoid. The window still grows,
            // and the extra room goes to the log.
            MinimumSize = SizeFromClientSize(new Size(760, 940));
            ClientSize = new Size(1000, 940);
            StartPosition = FormStartPosition.CenterScreen;

            // Two things made the panel a banner over an empty window: a group's inner table was
            // never added to its group, and a group whose table fills it reports no preferred
            // size of its own, so an AutoSize row of the root table hands it zero height. Each
            // table is now added to its group, and each group gets a row of the height its
            // content needs - measured, with room for a value that wraps to a second line. The
            // groups fill the column so a long path wraps inside its own row instead of pushing
            // the window wider, and only the log row and the two AutoSize labels (a Label does
            // report a preferred size) stretch. The log keeps the Percent row so the window has
            // something to grow into.
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(10, 8, 10, 8),
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // the banner
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 240f));    // Where it is
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 158f));    // The mod's switch
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 148f));    // Throw source
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 200f));    // Tech Disc API key
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));     // What happened
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // the status line

            _banner = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Margin = new Padding(2, 2, 0, 6),
                Text = "reading…",
            };
            root.Controls.Add(_banner, 0, 0);

            root.Controls.Add(BuildWhereItIs(), 0, 1);
            root.Controls.Add(BuildSwitch(), 0, 2);
            root.Controls.Add(BuildSource(), 0, 3);
            root.Controls.Add(BuildApiKey(), 0, 4);
            root.Controls.Add(BuildOutput(), 0, 5);

            _status = new Label
            {
                AutoSize = true,
                Margin = new Padding(2, 4, 0, 0),
                Text = "Ready. Nothing has been changed yet.",
            };
            root.Controls.Add(_status, 0, 6);

            Controls.Add(root);

            Load += async (_, _) => await RefreshAsync("read the files on disk");
        }

        // ---- the groups ----------------------------------------------------------------

        private GroupBox BuildWhereItIs()
        {
            var g = Group("Where it is");
            var t = TwoColumn();

            _lGame = Value();
            _lBackend = Value();
            _lDeploy = Value();
            _lBepInEx = Value();
            _lPlugin = Value();
            _lFiles = Value();
            _lConfig = Value();
            _lLog = Value();

            Row(t, "game folder", _lGame);
            Row(t, "backend", _lBackend);
            Row(t, "deploy folder", _lDeploy);
            Row(t, "BepInEx", _lBepInEx);
            Row(t, "plugin dll", _lPlugin);
            Row(t, "game folder files", _lFiles);
            Row(t, "mod config", _lConfig);
            Row(t, "log", _lLog);

            var flow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
            _btnBrowse = Button("Change game folder…", async (_, _) => await ChangeGameDirAsync());
            _btnOpenDeploy = Button("Open deploy folder", (_, _) => Say(ModTasks.OpenFolder(_st?.DeployDir) ?? "opened " + _st?.DeployDir));
            _btnOpenLog = Button("Open log file", (_, _) => Say(ModTasks.OpenInEditor(_st?.LogPath) ?? "opened " + _st?.LogPath));
            _btnReadLog = Button("Show the log here", (_, _) => AppendLog(ModTasks.ReadLogTail(_st?.LogPath, 200)));
            flow.Controls.Add(_btnBrowse);
            flow.Controls.Add(_btnOpenDeploy);
            flow.Controls.Add(_btnOpenLog);
            flow.Controls.Add(_btnReadLog);
            Span(t, flow);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildSwitch()
        {
            var g = Group("The mod's switch");
            var t = TwoColumn();

            _lSwitch = Value();
            _lSource = Value();
            Row(t, "next launch", _lSwitch);
            Row(t, "throw source", _lSource);

            var flow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
            _btnInstall = Button("Install", async (_, _) => await RunAsync("install",
                (p, ct) => ModTasks.InstallAsync(_st.ToolsDir, _st.GameDir, p, ct), needsGameClosed: true));
            _btnEnable = Button("Turn ON", async (_, _) => await RunAsync("enable",
                (p, ct) => ModTasks.EnableAsync(_st.ToolsDir, _st.GameDir, p, ct), needsGameClosed: false));
            _btnDisable = Button("Turn OFF", async (_, _) => await RunAsync("disable",
                (p, ct) => ModTasks.DisableAsync(_st.ToolsDir, _st.GameDir, p, ct), needsGameClosed: false));
            _btnUninstall = Button("Uninstall", async (_, _) => await UninstallAsync());
            _btnBuild = Button("Rebuild plugin", async (_, _) => await BuildAsync());
            _btnRefresh = Button("Refresh", async (_, _) => await RefreshAsync("refreshed"));
            _btnStartGame = Button("Start the game", (_, _) => StartGame(false));
            _btnStartSteam = Button("Start via Steam", (_, _) => StartGame(true));
            foreach (var b in new[] { _btnInstall, _btnEnable, _btnDisable, _btnUninstall, _btnBuild, _btnRefresh, _btnStartGame, _btnStartSteam })
                flow.Controls.Add(b);
            Span(t, flow);

            var note = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(880, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 4, 0, 0),
                Text = "On and off is one line in the game folder's doorstop_config.ini, so turning the mod off needs no " +
                       "rebuild and survives a game update. Uninstall deletes exactly the two files this mod added.",
            };
            Span(t, note);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildSource()
        {
            var g = Group("Throw source, and what you see in game");
            var t = TwoColumn();

            _radTech = new RadioButton
            {
                AutoSize = true,
                Text = "TECH DISC - a throw on your disc releases the disc in the game",
                Margin = new Padding(0, 2, 20, 2),
            };
            _radGameControls = new RadioButton
            {
                AutoSize = true,
                Text = "IN GAME CONTROLS - the mod is loaded but does not throw",
                Margin = new Padding(0, 2, 0, 2),
            };
            _radTech.CheckedChanged += async (_, _) => { if (!_suppress && !_busy && _radTech.Checked) await SourceAsync(true); };
            _radGameControls.CheckedChanged += async (_, _) => { if (!_suppress && !_busy && _radGameControls.Checked) await SourceAsync(false); };

            var radios = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
            radios.Controls.Add(_radTech);
            radios.Controls.Add(_radGameControls);
            Span(t, radios);

            _chkAutoThrow = new CheckBox
            {
                AutoSize = true,
                Text = "Release the disc when a throw arrives (TechDisc.AutoThrow)",
                Margin = new Padding(0, 4, 20, 4),
            };
            _chkHud = new CheckBox
            {
                AutoSize = true,
                Text = "Show the on-screen panel (Debug.ShowStatusHud)",
                Margin = new Padding(0, 4, 20, 4),
            };
            _chkAutoThrow.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("TechDisc", "AutoThrow", _chkAutoThrow.Checked); };
            _chkHud.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("Debug", "ShowStatusHud", _chkHud.Checked); };

            var checks = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
            checks.Controls.Add(_chkAutoThrow);
            checks.Controls.Add(_chkHud);
            Span(t, checks);

            var note = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(880, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 4, 0, 0),
                Text = "Ctrl+F12 in game switches the source mid-round, and BepInEx saves that choice - what you last " +
                       "chose in game is what the next launch starts with. These buttons write the same key.",
            };
            Span(t, note);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildApiKey()
        {
            var g = Group("Tech Disc API key (the play token)");
            var t = TwoColumn();

            _keyBox = new TextBox
            {
                AutoSize = false,
                Width = 360,
                Height = 24,
                UseSystemPasswordChar = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 2, 8, 2),
            };
            _btnSaveKey = Button("Save key", async (_, _) => await SaveKeyAsync());
            _btnPasteKey = Button("Paste", (_, _) =>
            {
                if (Clipboard.ContainsText()) _keyBox.Text = Clipboard.GetText().Trim();
                else Say("the clipboard is empty - copy the Play token from the TechDisc app first");
            });
            _btnRemoveKey = Button("Remove key", async (_, _) => await RemoveKeyAsync());
            _btnCheckKey = Button("Check it works", async (_, _) => await CheckKeyAsync());
            _chkShowKey = new CheckBox { AutoSize = true, Text = "Show", Margin = new Padding(4, 4, 0, 4) };
            _chkShowKey.CheckedChanged += (_, _) => _keyBox.UseSystemPasswordChar = !_chkShowKey.Checked;

            var keyRow = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                Margin = new Padding(0, 2, 0, 2),
            };
            keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360f));
            keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            keyRow.Controls.Add(_keyBox, 0, 0);
            keyRow.Controls.Add(_btnSaveKey, 1, 0);
            keyRow.Controls.Add(_btnPasteKey, 2, 0);
            keyRow.Controls.Add(new FlowLayoutPanel
            {
                AutoSize = true,
                Margin = new Padding(0),
                Controls = { _btnRemoveKey, _chkShowKey },
            }, 3, 0);
            Span(t, keyRow);

            _lKeyState = Value();
            _lKeyExpiry = Value();
            Row(t, "stored key", _lKeyState);
            Row(t, "expiry", _lKeyExpiry);

            var flow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
            flow.Controls.Add(_btnCheckKey);
            Span(t, flow);

            var hint = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(880, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 4, 0, 0),
                Text = "Get a Play token from the TechDisc web or mobile app (it needs the loadLastThrow permission). " +
                       "It is stored in the game's own data folder, not in the mod's config file, and a running plugin " +
                       "re-reads it within about a second - saving a new one needs no restart and no rebuild. The key " +
                       "itself is never shown here or written to the log: only its length, its fingerprint and its expiry.",
            };
            Span(t, hint);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildOutput()
        {
            var g = new GroupBox
            {
                Text = "What happened",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 0),
                Padding = new Padding(10, 6, 10, 8),
                MinimumSize = new Size(0, 120),
            };
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var flow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
            _btnCancel = Button("Cancel the run", (_, _) =>
            {
                _cts?.Cancel();
                Say("cancelling…");
            });
            _btnCancel.Enabled = false;
            flow.Controls.Add(_btnCancel);
            flow.Controls.Add(Button("Clear", (_, _) => _logBox.Clear()));
            panel.Controls.Add(flow, 0, 0);

            _logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = false,
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(250, 250, 250),
                Font = new Font("Consolas", 9f),
                Margin = new Padding(0, 2, 0, 0),
            };
            panel.Controls.Add(_logBox, 0, 1);
            g.Controls.Add(panel);
            return g;
        }

        // ---- reading the state ---------------------------------------------------------

        private async Task RefreshAsync(string why)
        {
            try
            {
                var chosen = PanelSettings.GameDir();
                var st = await Task.Run(() => ModState.Read(chosen));
                _st = st;
                ApplyState(st);
                if (!_busy) _status.Text = why + ".";
            }
            catch (Exception e)
            {
                _status.Text = "could not read the state: " + e.Message;
            }
        }

        private void ApplyState(ModState st)
        {
            _suppress = true;
            try
            {
                _banner.Text = st.Banner();
                _banner.ForeColor = !st.HasGame ? Color.Firebrick
                    : st.ModOn ? Color.FromArgb(18, 120, 40)
                    : st.Installed ? Color.FromArgb(140, 105, 20)
                    : SystemColors.ControlText;

                _lGame.Text = st.HasGame ? st.GameDir : "none found - pick the folder with 'Change game folder…'";
                _lBackend.Text = st.HasGame ? (st.IsIl2Cpp ? "IL2CPP - the shipped EA build (BepInEx 6)" : "Mono - the demo (BepInEx 5)") : "-";
                _lDeploy.Text = OrMissing(st.DeployDir, st.DeployPresent);
                _lBepInEx.Text = st.BepInExPresent ? st.BepInExCorePath : "not staged - a build will fetch it";
                _lPlugin.Text = st.PluginPresent
                    ? $"{Path.GetFileName(st.PluginDllPath)}  built {st.PluginBuiltUtc.ToLocalTime():yyyy-MM-dd HH:mm}"
                    : "not staged - use 'Rebuild plugin'";
                _lFiles.Text = st.HasGame
                    ? (st.Installed
                        ? $"winhttp.dll + doorstop_config.ini, doorstop enabled = {st.DoorstopEnabled ?? "(no enabled line)"}"
                        : st.IniPresent && !st.IniIsOurs
                            ? "a doorstop_config.ini that is not ours - left alone"
                            : "not installed - the folder holds none of the mod's files")
                    : "-";
                _lSwitch.Text = st.ModOn
                    ? "the mod loads at the next launch"
                    : st.Installed ? "OFF: the game starts exactly as shipped, the files stay in place" : "nothing installed";
                _lSource.Text = (st.SourceIsTechDisc ? "TECH DISC" : "IN GAME CONTROLS") +
                    (st.ThrowSourceEnabled == null ? " (no config file yet - the plugin writes its defaults on the first launch)" : "") +
                    (st.ModOn ? "" : ", and the mod is not loaded at all");
                _lConfig.Text = OrMissing(st.ConfigPath, st.ConfigPresent);
                _lLog.Text = st.LogPresent
                    ? $"{st.LogPath}  ({st.LogBytes} bytes, {st.LogLastWriteUtc.ToLocalTime():yyyy-MM-dd HH:mm})"
                    : OrMissing(st.LogPath, false);

                _radTech.Checked = st.SourceIsTechDisc;
                _radGameControls.Checked = !st.SourceIsTechDisc;
                _chkAutoThrow.Checked = st.AutoThrow;
                _chkHud.Checked = st.ShowStatusHud;

                _lKeyState.Text = st.TokenPresent
                    ? $"{st.TokenDescribe} from {st.TokenSource}" +
                      (st.TokenSource == "env" ? $" ({TechDiscTokenStore.EnvVar} overrides the file)" : "")
                    : "none - paste a Play token and save it";
                _lKeyExpiry.Text = st.TokenExpiryText;
                _lKeyExpiry.ForeColor = st.TokenExpiresSoon ? Color.Firebrick : SystemColors.ControlText;

                SetButtonsEnabled(st);
            }
            finally
            {
                _suppress = false;
            }
        }

        private void SetButtonsEnabled(ModState st)
        {
            var hasWork = st != null && st.HasRepo && st.HasGame;
            foreach (var b in new[] { _btnInstall, _btnEnable, _btnDisable, _btnUninstall, _btnBuild })
                b.Enabled = !_busy && hasWork;
            _btnRefresh.Enabled = !_busy;
            _btnStartGame.Enabled = !_busy && st != null && st.HasGame;
            _btnStartSteam.Enabled = !_busy && st != null && st.HasGame;
            _btnBrowse.Enabled = !_busy;
            _btnSaveKey.Enabled = _btnPasteKey.Enabled = _btnRemoveKey.Enabled = _btnCheckKey.Enabled = !_busy && st != null && st.HasRepo;
            _btnCancel.Enabled = _busy;
        }

        // ---- actions -------------------------------------------------------------------

        /// <summary>Run one of the repo's scripts, with its output in the log pane.</summary>
        private async Task RunAsync(string label, Func<IProgress<string>, CancellationToken, Task<RunResult>> body, bool needsGameClosed)
        {
            if (_busy) return;
            if (_st == null || !_st.HasRepo || !_st.HasGame)
            {
                Say("nothing to act on yet: no repo tools folder, or no game folder chosen");
                return;
            }
            if (needsGameClosed && _st.GameRunning)
            {
                Say($"{label} needs the game closed: the loader holds the plugin dll and the shim this would " +
                    "copy or delete. Close it, then try again. Turning the mod on or off is safe while it runs - " +
                    "that is one line in doorstop_config.ini, and it takes effect on the next launch.");
                return;
            }
            await GuardAsync(label, async (progress, ct) =>
            {
                AppendLog("");
                AppendLog("--- " + label + " ---");
                var r = await body(progress, ct);
                if (!r.Started) AppendLog("! " + r.Error);
                else AppendLog(r.ExitCode == 0 ? "--- " + label + ": done ---" : "--- " + label + ": exit code " + r.ExitCode + " ---");
                return r.Ok;
            });
        }

        /// <summary>One guarded unit of work: busy while it runs, cancelled by the Cancel button,
        /// and the state re-read afterwards whatever happened.</summary>
        private async Task GuardAsync(string label, Func<IProgress<string>, CancellationToken, Task<bool>> body)
        {
            if (_busy) return;
            _busy = true;
            _cts = new CancellationTokenSource();
            SetButtonsEnabled(_st);
            _status.Text = label + "…";
            var progress = new Progress<string>(AppendLog);
            var ok = false;
            try { ok = await body(progress, _cts.Token); }
            catch (OperationCanceledException) { AppendLog("! cancelled"); }
            catch (Exception e) { AppendLog("! " + e.Message); }
            finally
            {
                _busy = false;
                _cts = null;
                _status.Text = ok ? label + ": done" : label + ": see 'What happened'";
                await RefreshAsync(ok ? label + ": done" : label + " - state re-read");
            }
        }

        private async Task UninstallAsync()
        {
            var answer = MessageBox.Show(this,
                "Uninstall removes exactly the two files this mod added to the game folder - winhttp.dll and " +
                "doorstop_config.ini - and nothing else. BepInEx and the plugin stay in the deploy folder.\n\n" +
                "Close the game first, or the files may be held by it.",
                "Uninstall", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) { Say("uninstall cancelled"); return; }
            await RunAsync("uninstall", (p, ct) => ModTasks.UninstallAsync(_st.ToolsDir, _st.GameDir, p, ct), needsGameClosed: true);
        }

        private async Task BuildAsync()
        {
            if (_st.GameRunning)
            {
                Say("a rebuild needs the game closed: BepInEx holds the plugin dll while it loads.");
                return;
            }
            await RunAsync("rebuild the plugin",
                (p, ct) => ModTasks.BuildAsync(_st.ToolsDir, _st.RepoDir, _st.GameDir, _st.DeployDir, _st.IsIl2Cpp, p, ct),
                needsGameClosed: false);
        }

        private async Task SourceAsync(bool techDisc)
        {
            await RunAsync(techDisc ? "throw source: TECH DISC" : "throw source: IN GAME CONTROLS",
                (p, ct) => techDisc
                    ? ModTasks.SourceOnAsync(_st.ToolsDir, _st.GameDir, p, ct)
                    : ModTasks.SourceOffAsync(_st.ToolsDir, _st.GameDir, p, ct),
                needsGameClosed: false);
        }

        private async Task SetConfigAsync(string section, string key, bool value)
        {
            if (_suppress || _busy) return;
            var path = _st?.ConfigPath;
            if (string.IsNullOrEmpty(path))
            {
                Say("no deploy folder to write a config to yet - install or rebuild first");
                Revert(_st);
                return;
            }
            var wrote = await Task.Run(() => IniFile.TrySet(path, section, key, value ? "true" : "false"));
            if (!wrote)
            {
                Say($"could not write {key} to {path}");
                Revert(_st);
                return;
            }
            Say($"{section}.{key} = {(value ? "true" : "false")} written to {path}" +
                (_st.GameRunning ? "  - a running game rewrites its config when it exits, so change the source in game with Ctrl+F12" : "") +
                ". It takes effect on the next launch.");
        }

        private void Revert(ModState st)
        {
            _suppress = true;
            if (st != null) { _chkAutoThrow.Checked = st.AutoThrow; _chkHud.Checked = st.ShowStatusHud; }
            _suppress = false;
        }

        private async Task SaveKeyAsync()
        {
            var token = (_keyBox.Text ?? "").Trim();
            if (token.Length == 0) { Say("nothing to save - paste the Play token into the box first"); return; }
            var path = _st?.TokenPath ?? TechDiscTokenStore.DefaultTokenPath();
            try
            {
                await Task.Run(() => TechDiscTokenStore.Write(path, token));
                // the describe line is what goes in the log: length and fingerprint, never the key
                AppendLog($"wrote the API key to {path}");
                AppendLog("  " + TechDiscTokenStore.Describe(token) + " - the key is not kept in this panel");
                _keyBox.Clear();
                _chkShowKey.Checked = false;
                await RefreshAsync("API key saved - a running plugin re-reads it within about a second");
            }
            catch (Exception e)
            {
                Say("could not write the key: " + e.Message);
            }
        }

        private async Task RemoveKeyAsync()
        {
            var path = _st?.TokenPath ?? TechDiscTokenStore.DefaultTokenPath();
            if (!File.Exists(path)) { Say("there is no key file to remove at " + path); return; }
            var answer = MessageBox.Show(this,
                "Remove the stored Tech Disc API key?\n\n" + path + "\n\nThe mod keeps working; it simply has no key to " +
                "read throws with until you save one again.",
                "Remove the API key", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) { Say("kept the key"); return; }
            try
            {
                await Task.Run(() => File.Delete(path));
                AppendLog("removed the key file " + path);
                await RefreshAsync("API key removed");
            }
            catch (Exception e) { Say("could not remove it: " + e.Message); }
        }

        private async Task CheckKeyAsync()
        {
            if (_busy) return;
            var path = _st?.TokenPath ?? TechDiscTokenStore.DefaultTokenPath();
            var baseUrl = _st?.BaseUrl ?? TechDiscClient.DefaultBaseUrl;
            await GuardAsync("check the API key", async (progress, ct) =>
            {
                AppendLog("");
                AppendLog("--- the API key, checked against the endpoint the game will call ---");
                var read = await Task.Run(() =>
                {
                    var t = TechDiscTokenStore.ReadToken(path, out var s);
                    return (Token: t, Source: s);
                });
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromMinutes(2));
                var r = await ApiProbe.CheckAsync(baseUrl, read.Token, read.Source, progress, cts.Token);
                return r.KeyAccepted;
            });
        }

        private void StartGame(bool viaSteam)
        {
            if (_st == null || !_st.HasGame) { Say("no game folder to start"); return; }
            var err = viaSteam ? ModTasks.StartViaSteam(_st.GameDir) : ModTasks.StartGame(_st.GameExe);
            if (err != null) { Say("could not start it: " + err); return; }
            AppendLog(viaSteam
                ? "asked Steam to start " + ModPaths.SteamRunUri(_st.GameDir)
                : "started " + _st.GameExe);
            AppendLog("  The EA build shows a 'game modification identified' dialog: press Enter. Online play is off while");
            AppendLog("  the mod loads; solo and offline rounds are not.");
            AppendLog("  In game a small box on the left edge says TECH DISC (green) or GAME CONTROLS (grey), with the link's state and the throw's numbers under it; Ctrl+F12 switches it.");
        }

        private async Task ChangeGameDirAsync()
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Pick the Disc Golf Masters install folder - the one holding Disc Golf Masters.exe",
                ShowNewFolderButton = false,
            };
            if (_st != null && _st.HasGame) dlg.SelectedPath = _st.GameDir;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (!File.Exists(Path.Combine(dlg.SelectedPath, ModPaths.ExeName)))
            {
                Say(dlg.SelectedPath + " holds no Disc Golf Masters.exe - the game folder was not changed");
                return;
            }
            if (!PanelSettings.SaveGameDir(dlg.SelectedPath)) { Say("could not save that choice"); return; }
            Say("game folder set to " + dlg.SelectedPath);
            await RefreshAsync("game folder changed");
        }

        // ---- small pieces --------------------------------------------------------------

        private void AppendLog(string line)
        {
            if (_logBox.TextLength > LogCapChars)
                _logBox.Text = _logBox.Text.Substring(_logBox.TextLength - LogCapChars / 2);
            _logBox.AppendText((line ?? "") + Environment.NewLine);
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        private void Say(string text) { if (!string.IsNullOrEmpty(text)) AppendLog(text); }

        private static string OrMissing(string path, bool present) =>
            string.IsNullOrEmpty(path) ? "(unknown)" : present ? path : path + "  (missing)";

        private static GroupBox Group(string text) => new()
        {
            Text = text,
            AutoSize = false,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 4),
            Padding = new Padding(10, 8, 10, 8),
        };

        private static TableLayoutPanel TwoColumn() => new()
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 0),
            ColumnCount = 2,
            // The name column is a fixed width and the value column takes the rest, so a long
            // path wraps inside its own row instead of pushing the group wider than the window.
            ColumnStyles = { new ColumnStyle(SizeType.Absolute, 150f), new ColumnStyle(SizeType.Percent, 100f) },
        };

        private static void Row(TableLayoutPanel t, string name, Control control)
        {
            t.Controls.Add(new Label { AutoSize = true, Text = name, Margin = new Padding(0, 3, 12, 3), ForeColor = SystemColors.GrayText });
            t.Controls.Add(control);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        /// <summary>A control that takes the whole width, under the label rows.</summary>
        private static void Span(TableLayoutPanel t, Control control)
        {
            t.Controls.Add(control);
            t.SetColumnSpan(control, 2);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        private static Label Value() => new()
        {
            AutoSize = true,
            MaximumSize = new Size(880, 0),
            Margin = new Padding(0, 3, 0, 3),
            Font = new Font("Consolas", 9f),
        };

        private static Button Button(string text, EventHandler onClick)
        {
            var b = new Button
            {
                AutoSize = true,
                Text = text,
                Margin = new Padding(0, 2, 8, 2),
                UseVisualStyleBackColor = true,
            };
            b.Click += onClick;
            return b;
        }
    }
}
