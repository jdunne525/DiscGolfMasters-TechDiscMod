// The panel itself: one scrollable window, five groups, no tabs.
//
//   Where it is        which game, which build, where the plugin dll and the log are
//   Install            one Install button: installed means the mod loads, and Uninstall takes
//                      it out again. There is no on and no off to press.
//   In game            what the mod does on the tee: the engine a Tech Disc throw flies, the key
//                      that moves that choice in game, the air, the on-screen line, the putting
//                      mode and the Driving Range card. Each option is one control with one line
//                      under it, because a paragraph nobody can skim is its own kind of cut-off
//                      text. The throw source has no switch: the Tech Disc throws whenever the mod
//                      is installed, so this group says that and offers what is left to choose
//   Tech Disc API key  the play token: paste it, save it, see when it dies, check it works
//   What happened      the output of whatever just ran, and the plugin log's tail
//
// The window is a page that scrolls, not a fixed-height form. Every group is as tall as its
// own content (AutoSize rows all the way down), the page is as tall as all of them together,
// and the window is as tall as it likes: shrink it and the scrollbar reaches what no longer
// fits instead of a group being cut off mid-line. Nothing is hidden behind a window size, so
// the minimum window is a small one.
//
// Two things govern what the page says. Nothing is decided in the window that the command line
// would decide differently - every switch runs the repo's or the install's own script - and
// nothing destructive happens without saying so first: uninstall asks, and a running game
// blocks the actions that need the loader not to be holding the dll.
//
// The key box is masked, and its content never reaches the log pane - the log is the thing a
// person pastes into a bug report.
//
// Laid out in code rather than a designer file: nothing to merge-conflict over, no .resx, and
// the rows say what they read.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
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

        // The page's width is fixed, so a label wraps at a width that is known rather than at
        // whatever the window happens to be: a value that wraps to a second line makes the
        // group taller, and the scrollbar - not a clipped line - is what a short window gets.
        internal const int NameColWidth = 150;
        internal const int ValueColWidth = 700;
        private const int LogHeight = 220;
        internal const int PageWidth = NameColWidth + ValueColWidth + 40 + 40;

        // Controls that wrap at a width, with the width they were built with and whether they
        // sit in the value column. ApplyWrap narrows them to what the window can actually show,
        // so a small window reflows the page rather than clipping a line.
        private readonly List<(Control Control, int Natural, bool ValueColumn)> _wrap = new();

        private T WrapAt<T>(T control, int natural, bool valueColumn) where T : Control
        {
            _wrap.Add((control, natural, valueColumn));
            return control;
        }

        private Panel _page;
        private TableLayoutPanel _content;

        private Label _banner;
        private Label _status;
        private Label _lGame, _lBackend, _lDeploy, _lBepInEx, _lPlugin, _lFiles, _lSwitch, _lSource, _lConfig, _lLog;
        private Label _lKeyState, _lKeyExpiry;

        private Button _btnInstall, _btnUninstall, _btnBuild, _btnRefresh;
        private Button _btnLoaderStatus, _btnLoaderAdopt;
        private Label _lLoader;
        private FlowLayoutPanel _flowLoaderMods;
        private Button _btnStartGame, _btnStartSteam, _btnBrowse, _btnOpenDeploy, _btnOpenLog, _btnReadLog, _btnCancel;
        private Button _btnSaveKey, _btnPasteKey, _btnRemoveKey, _btnCheckKey;
        private TextBox _keyBox;
        private TextBox _logBox;
        private CheckBox _chkShowKey;
        private CheckBox _chkHud, _chkWindOff, _chkAlwaysEngine, _chkPutting;
        // The page no longer offers TechDisc.AutoThrow or TechDisc.InvertNose. Both stay entries the
        // plugin keeps on - both are on as shipped, and a box that lets either be turned off is a way
        // to make a throw fly wrong without meaning to. The report still says what they hold, and the
        // note under the group says they are no longer here.
        // The flight selection: one radio per option, in FlightRule.Options' order, the app's
        // default among them. One control each because a disc flies one engine, and the label under
        // them says the same sentence the plugin logs for the option in hand.
        private RadioButton[] _rbEngine;
        private Label _lblEngine;
        // Set when this panel has written the selection key and not yet re-read the file: the state
        // in hand is the file as it was before that write, so its "an old switch chose the engine"
        // is a sentence about a file that no longer holds that shape.
        private bool _engineKeyWritten;
        private TextBox _windBox;
        // Controls.EngineKey: the key that moves the flight selection to its next option in game.
        // A box rather than a fixed key because the game's own bindings are many, and the one key
        // free on somebody's keyboard is not the one free on another's.
        private TextBox _engineKeyBox;
        // Controls.ReplayKey: the key that throws the last throw again, on the engine the selection
        // holds at the moment of the press. A box for the same reason the engine key is one, with one
        // more refusal: this press swings a disc, so a key the game binds is not offered.
        private TextBox _replayKeyBox;
        // Debug.EnableDebugControls: the one switch on the keys that measure the game rather than
        // play it - F9, F10, F12 and the repeat key - beside the key it switches.
        private CheckBox _chkDebugControls;
        // The driving range: a course that is one huge flat field with no wind. Two switches,
        // because they do two different things - one puts a card in the game's menu, the other
        // flattens the hole this session loaded. Which layout lends the range its scene is the
        // file's own key and no longer a box here: an empty value is the plugin's own preference
        // and a name is a thing to type in a cfg, not a choice to make on a panel.
        private CheckBox _chkRange, _chkRangeOnHole;
        // TechDisc.DrivingRangeLayout: which of the range's layouts the air over a field comes from
        // when the round names none. A box rather than four boxes because the layout a card is
        // pressed for brings its own wind and this key only answers the hole that no layout was
        // named for.
        private TextBox _rangeLayoutBox;

        public MainForm()
        {
            Text = "Tech Disc mod - control panel (Disc Golf Masters)";
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 9f);
            // Small on purpose: the page scrolls, so a short window hides nothing - it only
            // moves the bottom of the page behind the scrollbar. The window still grows, and
            // the extra room goes to the page's own width, which the groups' wrapping follows.
            MinimumSize = SizeFromClientSize(new Size(640, 420));
            ClientSize = new Size(1000, 760);
            StartPosition = FormStartPosition.CenterScreen;

            // A scrolling page, not a fixed-height form: the panel scrolls, the table sizes
            // itself to its content, and each row is AutoSize so a group gets the height its
            // own content asks for. Absolute row heights are what cut a group off before, so
            // none are left except the log box, which is a control with its own scrollbars.
            _page = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                AutoScrollMargin = new Size(16, 16),
                BackColor = SystemColors.Control,
                TabStop = false,
            };
            _content = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(10, 8, 10, 8),
                MinimumSize = new Size(PageWidth, 0),
            };
            _content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (var i = 0; i < 7; i++) _content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _banner = WrapAt(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(PageWidth - 40, 0),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Margin = new Padding(2, 2, 0, 6),
                Text = "reading…",
            }, PageWidth - 40, false);
            _content.Controls.Add(_banner, 0, 0);

            _content.Controls.Add(BuildWhereItIs(), 0, 1);
            _content.Controls.Add(BuildInstallGroup(), 0, 2);
            _content.Controls.Add(BuildLoaderGroup(), 0, 3);
            _content.Controls.Add(BuildSource(), 0, 4);
            _content.Controls.Add(BuildApiKey(), 0, 5);
            _content.Controls.Add(BuildOutput(), 0, 6);

            _status = WrapAt(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(PageWidth - 40, 0),
                Margin = new Padding(2, 4, 0, 0),
                Text = "Ready. Nothing has been changed yet. Scroll to see every group.",
            }, PageWidth - 40, false);
            _content.Controls.Add(_status, 0, 6);

            _page.Controls.Add(_content);
            // The content sits on top of the panel: a control added first is at the back, and a
            // scrollable panel then clips the bottom of a page that has been scrolled to its end
            // - which is exactly the last group, the log.
            _page.BringToFront();
            _content.BringToFront();
            Controls.Add(_page);

            // The wheel should scroll whatever it is over, whichever control holds the focus:
            // Windows sends WM_MOUSEWHEEL to the focused control, so a wheel over a label or a
            // button would otherwise scroll nothing at all. Handing the message to that
            // control's own window procedure is what gives the normal behaviour - the log
            // scrolls under the pointer, the page scrolls everywhere else - without this class
            // guessing how many pixels a notch is worth.
            Application.AddMessageFilter(new WheelFilter(this, _page, _logBox, _keyBox));

            // Wrapping follows the window: the page reflows to what is visible instead of
            // keeping a fixed width and clipping the right-hand end of a long value.
            ClientSizeChanged += (_, _) => ApplyWrap();
            ApplyWrap();

            Load += async (_, _) => await RefreshAsync("read the files on disk");
        }

        /// <summary>
        /// Narrow everything that wraps to the width the window can actually show, so a small
        /// window reflows the page - a long path takes two lines and the group gets taller -
        /// instead of cutting a line at the right edge. Only the vertical scrollbar is ever
        /// needed, and nothing leaves the page.
        /// </summary>
        private void ApplyWrap()
        {
            var w = PageWrap.For(ClientSize.Width);
            foreach (var (control, natural, isValueColumn) in _wrap)
                control.MaximumSize = new Size(Math.Min(natural, isValueColumn ? w.ValueColumn : w.Page), 0);
            _content.MinimumSize = new Size(w.Content, 0);
            if (_keyBox != null)
            {
                // Min and Max, not Width: the box sits in a wrapping flow panel, and that panel
                // would otherwise squeeze it when the row runs out of room.
                _keyBox.MinimumSize = new Size(w.KeyBox, _keyBox.Height);
                _keyBox.MaximumSize = new Size(w.KeyBox, _keyBox.Height);
            }
        }

        /// <summary>
        /// The wheel's pixel arithmetic, apart from the system settings and apart from a window:
        /// a notch toward the top is negative, because AutoScrollPosition counts how far the page
        /// has been scrolled down, and a negative MouseWheelScrollLines means a whole screen per
        /// notch. Checked by --selftest, which is the half of the wheel story a screenshot cannot
        /// settle on its own.
        /// </summary>
        internal static int WheelPageDelta(int wheelTicks, int scrollDelta, int scrollLines, int viewHeight, int fontHeight)
        {
            var notch = scrollDelta == 0 ? 120 : scrollDelta;
            var notches = wheelTicks / notch;
            if (scrollLines < 0) return -notches * Math.Max(1, viewHeight);
            return -notches * scrollLines * Math.Max(12, fontHeight);
        }

        /// <summary>Where a scroll of <paramref name="delta"/> lands, clamped to the page.</summary>
        internal static int ScrollTo(int scrolled, int delta, int max) => ClampTo(scrolled + delta, max);

        /// <summary>Clamp a scroll to the page: setting AutoScrollPosition past the end
        /// overscrolls, which would leave the last group above the top of the window with blank
        /// space below it, and past the top does the same the other way.</summary>
        internal static int ClampTo(int scrolled, int max) =>
            Math.Min(Math.Max(0, max), Math.Max(0, scrolled));

        /// <summary>The page's scroll keys. Arrow keys and PageUp/PageDown, plus Home and End for
        /// the ends of the page.</summary>
        internal enum PageScroll { None, Up, Down, PageUp, PageDown, Top, Bottom }

        internal static PageScroll PageScrollOf(Keys keyData) => (keyData & Keys.KeyCode) switch
        {
            Keys.Up => PageScroll.Up,
            Keys.Down => PageScroll.Down,
            Keys.PageUp => PageScroll.PageUp,
            Keys.PageDown => PageScroll.PageDown,
            Keys.Home => PageScroll.Top,
            Keys.End => PageScroll.Bottom,
            _ => PageScroll.None,
        };

        /// <summary>
        /// Whether that key scrolls the page instead of doing what the focused control does with
        /// it. A text box owns the caret - arrows and PageUp/PageDown move it through the log -
        /// and arrow keys move focus between the buttons, so the page takes the arrows only when
        /// nothing focusable is focused. PageUp, PageDown, Home and End scroll whenever no text
        /// box has the focus.
        /// </summary>
        internal static bool PageScrollApplies(PageScroll scroll, Control focused)
        {
            if (scroll == PageScroll.None) return false;
            if (focused is TextBox) return false;
            var arrow = scroll == PageScroll.Up || scroll == PageScroll.Down;
            if (arrow && focused != null && focused is not Form && focused is not Panel) return false;
            return true;
        }

        /// <summary>How far a key moves the page: three lines for an arrow, a screen for a
        /// page key. Lines are the font's own height, floored at 12 px so a tiny font still
        /// moves a readable amount.</summary>
        internal static int PageScrollDistance(PageScroll scroll, int viewHeight, int fontHeight)
        {
            var line = Math.Max(12, fontHeight) * 3;
            return scroll switch
            {
                PageScroll.Up => -line,
                PageScroll.Down => line,
                PageScroll.PageUp => -Math.Max(1, viewHeight),
                PageScroll.PageDown => Math.Max(1, viewHeight),
                _ => 0,
            };
        }

        /// <summary>Arrows, PageUp/PageDown, Home and End scroll the page when the control with
        /// the focus is not something you type into. WinForms hands these keys to the focused
        /// control otherwise, and the page has no focus of its own - it is a scrollable panel
        /// with TabStop off - so without this the scrollbar is the only way down on a machine
        /// without a wheel.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var scroll = PageScrollOf(keyData);
            if (scroll != PageScroll.None && _page != null && PageScrollApplies(scroll, ActiveControl))
            {
                var max = Math.Max(0, _page.DisplayRectangle.Height - _page.ClientSize.Height);
                var scrolled = Math.Abs(_page.AutoScrollPosition.Y);
                var to = scroll switch
                {
                    PageScroll.Top => 0,
                    PageScroll.Bottom => max,
                    _ => ScrollTo(scrolled, PageScrollDistance(scroll, _page.ClientSize.Height, _page.Font.Height), max),
                };
                _page.AutoScrollPosition = new Point(0, ClampTo(to, max));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>
        /// The widths a window of a given client width gets. Pure, so --selftest can check the
        /// arithmetic without a window: nothing here may go below its floor, and nothing may
        /// exceed what it was built with.
        /// </summary>
        internal static class PageWrap
        {
            // 24 off for the scrollbar the page grows when the page gets tall.
            public const int ScrollbarAllowance = 24;
            public const int PageFloor = 520;
            public const int ValueColumnFloor = 300;
            public const int KeyBoxFloor = 220;
            public const int KeyBoxNatural = 360;
            public const int GroupMargin = 40;

            public readonly struct Widths
            {
                public int Content { get; init; }      // the whole page
                public int Page { get; init; }         // what spans a group's full width
                public int ValueColumn { get; init; }  // what sits in the value column
                public int KeyBox { get; init; }
            }

            public static Widths For(int clientWidth)
            {
                // The page has a built width and stops there: a bigger window gets no wider
                // page, only more room around it.
                var content = Math.Min(PageWidth, Math.Max(PageFloor, clientWidth - ScrollbarAllowance));
                var page = content - GroupMargin;
                var value = Math.Max(ValueColumnFloor, content - GroupMargin - NameColWidth);
                var key = Math.Max(KeyBoxFloor, Math.Min(KeyBoxNatural, value - 12));
                return new Widths { Content = content, Page = page, ValueColumn = value, KeyBox = key };
            }
        }

        /// <summary>Routes WM_MOUSEWHEEL to the scrollable control under the pointer: the page
        /// itself unless the pointer is over a control that scrolls on its own.</summary>
        internal sealed class WheelFilter : IMessageFilter
        {
            private const int WM_MOUSEWHEEL = 0x020A;

            [StructLayout(LayoutKind.Sequential)]
            private struct POINT
            {
                public int X;
                public int Y;
            }

            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

            [DllImport("user32.dll")]
            private static extern IntPtr WindowFromPoint(POINT pt);

            private readonly Form _form;
            private readonly ScrollableControl _page;   // ScrollableControl, for AutoScrollPosition
            private readonly Control[] _inner;

            public WheelFilter(Form form, ScrollableControl page, params Control[] inner)
            {
                _form = form;
                _page = page;
                _inner = inner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL) return false;
                if (_form.IsDisposed || !_form.Visible) return false;

                var target = ScrollTarget(ControlAt(Cursor.Position));
                if (target == null) return false;

                if (target == _page)
                {
                    // A WinForms AutoScroll panel does not scroll on the wheel: ScrollableControl
                    // hands the message to a child that has a scrollbar of its own, and the page
                    // has none - its scrollbar is the panel's. AutoScrollPosition is that scroll,
                    // so moving it by hand is what makes the wheel move the page. It is clamped
                    // here because setting it past the end does overscroll, which would leave the
                    // last group above the top of the window with blank space below.
                    var scrolled = Math.Abs(_page.AutoScrollPosition.Y);
                    // ScrollableHeight is not public, so the page's own height is what bounds
                    // the scroll: DisplayRectangle is the scrollable content, ClientSize the view.
                    var max = Math.Max(0, _page.DisplayRectangle.Height - _page.ClientSize.Height);
                    _page.AutoScrollPosition = new Point(0, ScrollTo(scrolled, PageDelta(m.WParam), max));
                    return true;
                }

                if (!target.IsHandleCreated) return false;
                // WinForms sends this message to the control with the focus. If that control is
                // the one that should scroll, it is already handling it and re-sending would
                // scroll twice.
                if (_form.ActiveControl == target) return false;

                SendMessage(target.Handle, WM_MOUSEWHEEL, m.WParam, IntPtr.Zero);
                return true;
            }

            /// <summary>How many pixels the wheel in wParam asks the page to move. The lines come
            /// from the same system setting Windows uses; the arithmetic itself is in
            /// <see cref="WheelPageDelta"/>, which --selftest checks without a window.</summary>
            private int PageDelta(IntPtr wParam)
            {
                var delta = (short)((ushort)((ulong)wParam.ToInt64() >> 16));   // the wheel's high word
                return WheelPageDelta(delta, SystemInformation.MouseWheelScrollDelta,
                    SystemInformation.MouseWheelScrollLines, _page.ClientSize.Height, _page.Font.Height);
            }

            private static Control ControlAt(Point screen)
            {
                var hwnd = WindowFromPoint(new POINT { X = screen.X, Y = screen.Y });
                if (hwnd == IntPtr.Zero) return null;
                return Control.FromChildHandle(hwnd) ?? Control.FromHandle(hwnd);
            }

            private Control ScrollTarget(Control at)
            {
                for (var c = at; c != null; c = c.Parent)
                    foreach (var s in _inner)
                        if (c == s) return s;
                return _page;
            }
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
            Row(t, "build", _lBackend);
            Row(t, "mod files", _lDeploy);
            Row(t, "BepInEx", _lBepInEx);
            Row(t, "plugin dll", _lPlugin);
            Row(t, "game folder files", _lFiles);
            Row(t, "mod config", _lConfig);
            Row(t, "log", _lLog);

            var flow = Buttons();
            _btnBrowse = Button("Change game folder…", async (_, _) => await ChangeGameDirAsync());
            _btnOpenDeploy = Button("Open mod folder", (_, _) => Say(ModTasks.OpenFolder(_st?.DeployDir) ?? "opened " + _st?.DeployDir));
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

        private GroupBox BuildInstallGroup()
        {
            var g = Group("Install");
            var t = TwoColumn();

            _lSwitch = Value();
            _lSource = Value();
            Row(t, "next launch", _lSwitch);
            Row(t, "throw source", _lSource);

            var flow = Buttons();
            _btnInstall = Button("Install", async (_, _) => await RunAsync("install",
                (p, ct) => ModTasks.InstallAsync(_st.ToolsDir, _st.GameDir, p, ct), needsGameClosed: true));
            _btnUninstall = Button("Uninstall", async (_, _) => await UninstallAsync());
            _btnBuild = Button("Rebuild plugin", async (_, _) => await BuildAsync());
            _btnRefresh = Button("Refresh", async (_, _) => await RefreshAsync("refreshed"));
            _btnStartGame = Button("Start the game", (_, _) => StartGame(false));
            _btnStartSteam = Button("Start via Steam", (_, _) => StartGame(true));
            foreach (var b in new[] { _btnInstall, _btnUninstall, _btnBuild, _btnRefresh, _btnStartGame, _btnStartSteam })
                flow.Controls.Add(b);
            Span(t, flow);

            var note = Note(
                "Install gives the game folder the two files that load the mod, and it is then working: " +
                "from the next launch your " +
                "Tech Disc throws the disc. There is no switch to turn it on, and none to turn it off - " +
                "Uninstall takes the two files out and the game starts exactly as shipped. An install made " +
                "by TechDiscMod-Setup.exe is removed completely by that setup program's own Uninstall, which " +
                "knows every file it put down.\n" +
                "A running game holds the loader it loaded, so uninstall with the game closed. If a file " +
                "cannot be deleted, the run says so and fails rather than leaving the folder half " +
                "uninstalled: the banner then reads NOT FULLY UNINSTALLED and Uninstall again finishes it.");
            Span(t, note);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildLoaderGroup()
        {
            // The shared mod loader's own page: what loads through this loader, and the loader's
            // verbs for each mod on it. The other mod is never touched by this panel's Uninstall -
            // its enable, disable and uninstall go through tools\loader.ps1, on its id.
            var g = Group("Mods on this loader");
            var t = TwoColumn();

            _lLoader = Value();
            Row(t, "loader", _lLoader);

            _flowLoaderMods = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 2, 0, 2),
            };
            Span(t, _flowLoaderMods);

            var flow = Buttons();
            _btnLoaderStatus = Button("Loader status", async (_, _) => await LoaderRunAsync("loader status", "status", ""));
            _btnLoaderAdopt = Button("Adopt an old install", async (_, _) => await LoaderRunAsync("adopt", "adopt", ""));
            flow.Controls.Add(_btnLoaderStatus);
            flow.Controls.Add(_btnLoaderAdopt);
            Span(t, flow);

            var note = Note(
                "One loader loads both mods: doorstop_config.ini and winhttp.dll in the game folder, " +
                "BepInEx and the .NET runtime, belong to the mod loader, not to either mod. Each mod is " +
                "switched off by renaming its own plugin dll, and each mod's Uninstall removes only that " +
                "mod's files - the loader goes only when the last mod is gone. Course Studio's courses, " +
                "imported maps and editor are its player's data and no uninstall deletes them.");
            Span(t, note);

            g.Controls.Add(t);
            return g;
        }

        /// One row per mod the loader recorded: its name, its version, what the next launch loads,
        /// what an uninstall of it would remove, and the loader's verbs for it. Rebuilt on every
        /// refresh, because what sits in the plugin folder is the truth and it can change between
        /// refreshes.
        private void RebuildLoaderRows(ModState st)
        {
            _flowLoaderMods.Controls.Clear();
            var mods = st.LoaderMods;
            if (mods.Count == 0)
            {
                _flowLoaderMods.Controls.Add(Note(st.LoaderRegistryPresent
                    ? "the loader recorded no mod in it"
                    : "no loader registry here. If this loader was put in before the mod loader repo " +
                      "existed, press 'Adopt an old install' - it takes the ini over without breaking " +
                      "the install and writes the registry."));
                return;
            }
            foreach (var m in mods)
            {
                var own = m.Id == ModState.OwnModId;
                var row = new FlowLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Margin = new Padding(0, 1, 0, 1),
                };
                var label = new Label
                {
                    AutoSize = true,
                    Text = m.Line,
                    ForeColor = m.DllPresent ? Color.FromArgb(18, 120, 40)
                        : m.DisabledOnDisk ? Color.FromArgb(140, 105, 20)
                        : Color.Firebrick,
                    Margin = new Padding(0, 4, 12, 2),
                };
                row.Controls.Add(label);
                row.Controls.Add(Button(m.DllPresent ? "Switch off" : "Switch on",
                    async (_, _) => await LoaderRunAsync(m.DllPresent ? $"switch off {m.Id}" : $"switch on {m.Id}",
                        m.DllPresent ? "disable" : "enable", m.Id)));
                // This mod's own install and uninstall stay the buttons above, so there is one path
                // each way for it; the other mod is reached only through the loader's verb, which is
                // what keeps its files out of this mod's uninstall.
                if (!own)
                    row.Controls.Add(Button($"Uninstall {m.Name}",
                        async (_, _) =>
                        {
                            if (MessageBox.Show(this,
                                "This is the mod loader's own uninstall of " + (string.IsNullOrEmpty(m.Name) ? m.Id : m.Name) + ": " +
                                "it removes that mod's plugin and the files it recorded, and keeps its player's data" +
                                (m.Keep.Count == 0 ? "" : " (" + string.Join(", ", m.Keep) + ")") + ".\n\n"
                                + "This mod's own files stay, and the loader stays as long as a mod loads through "
                                + "it.\n\nThe game has to be closed. Uninstall it?",
                                "Uninstall " + (string.IsNullOrEmpty(m.Name) ? m.Id : m.Name),
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                            { Say("left " + m.Id + " alone"); return; }
                            await LoaderRunAsync($"uninstall {m.Id}", "uninstall", m.Id);
                        }));
                _flowLoaderMods.Controls.Add(row);
                _flowLoaderMods.Controls.Add(Note(m.RemovalLine + (own ? "; this mod's Install and Uninstall are the buttons above" : "")));
            }
        }

        private GroupBox BuildSource()
        {
            var g = Group("What the mod does in game");
            var t = TwoColumn();

            // One control per option, each with the one line under it that says what the click
            // writes. The words are the shortest that still say the thing, and no control is wider
            // than the narrowest page, so nothing is cut off at a window's edge - which is what the
            // long labels and the one long paragraph under them used to be.
            _chkHud = new CheckBox
            {
                AutoSize = true,
                Text = HudLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkHud.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("Debug", "ShowStatusHud", _chkHud.Checked); };
            Span(t, Option(_chkHud, HudHelp()));

            // Which engine flies a disc: four radio options, one key. Radio rather than boxes
            // because the four are alternatives - a disc flies one engine at a time - and boxes a
            // person can tick together are how the file used to hold SimulatedFlight and
            // TunedFlight at once. The order is FlightRule.Options' order, so the panel and the
            // plugin cannot list the four differently, and the one checked before a config is read
            // is FlightRule.DefaultOption.
            _rbEngine = new RadioButton[FlightRule.Options.Length];
            var engines = WrapAt(new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                MaximumSize = new Size(ValueColWidth, 0),
                Margin = new Padding(0, 2, 0, 2),
            }, ValueColWidth, false);
            for (var i = 0; i < FlightRule.Options.Length; i++)
            {
                var option = FlightRule.Options[i];
                var rb = new RadioButton
                {
                    AutoSize = true,
                    Text = EngineOptionLabel(option),
                    Margin = new Padding(0, 3, 0, 3),
                    Tag = option,
                };
                if (option == FlightRule.DefaultOption) rb.Checked = true;    // until a config is read
                rb.CheckedChanged += async (_, _) =>
                {
                    // Only the radio being switched on has anything to say: choosing an option
                    // takes the choice off exactly one other radio, and that one writes nothing.
                    if (_suppress || _busy || !rb.Checked) return;
                    await SetConfigStringAsync("TechDisc", "FlightEngine", FlightRule.Key(option));
                    // The key is written and no radio but this one is checked, so the selection is
                    // the radio's own answer now, whatever the file held when it was last read.
                    _engineKeyWritten = true;
                    ShowEngineOption();
                };
                _rbEngine[i] = rb;
                engines.Controls.Add(rb);
            }
            Span(t, GrayLabel(EngineSelectionLabel()));
            Span(t, engines);
            // The plugin's own sentence for the option in hand: what the panel says a disc flies is
            // what the log says it flew, and the wind box below changes that sentence the same way
            // it changes the flight.
            _lblEngine = Value();
            Span(t, _lblEngine);
            Span(t, Help(EngineSelectionHelp()));
            ShowEngineOption();

            // The wind, off, whatever the selection asks for. Its own box because it is not a fifth
            // engine: it overrides the four about the air alone.
            _chkWindOff = new CheckBox
            {
                AutoSize = true,
                Text = WindOffLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkWindOff.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("TechDisc", "ForceDisableWind", _chkWindOff.Checked); ShowEngineOption(); };
            Span(t, Option(_chkWindOff, WindOffHelp()));

            // The override on the rule about which discs the selection may take: a decision about
            // the rule, not a fifth engine, and the one box that reaches your own swings.
            _chkAlwaysEngine = new CheckBox
            {
                AutoSize = true,
                Text = AlwaysEngineLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkAlwaysEngine.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("TechDisc", "AlwaysUseSelectedEngine", _chkAlwaysEngine.Checked); };
            Span(t, Option(_chkAlwaysEngine, AlwaysEngineHelp()));

            // The putting box: the game's own putting mode, or the throw the Tech Disc reported.
            // Off is how the game ships - a putt's speed comes from the distance to the basket -
            // and it is a box of its own rather than part of the box above because it asks for one
            // kind of throw, not for every disc.
            _chkPutting = new CheckBox
            {
                AutoSize = true,
                Text = PuttingLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkPutting.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("TechDisc", "PuttingUsesSelectedEngine", _chkPutting.Checked); };
            Span(t, Option(_chkPutting, PuttingHelp()));

            // The driving range, in the plugin's own words: the sentence the report line prints is
            // DrivingRange.PanelSentence, which the plugin also logs at startup, so the panel cannot
            // offer a course the game does not build.
            _chkRange = new CheckBox
            {
                AutoSize = true,
                Text = RangeCourseLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkRange.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("TechDisc", "DrivingRangeCourse", _chkRange.Checked); };
            Span(t, Option(_chkRange, RangeCourseHelp()));

            _chkRangeOnHole = new CheckBox
            {
                AutoSize = true,
                Text = RangeOnHoleLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkRangeOnHole.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("Debug", "DrivingRangeOnHole", _chkRangeOnHole.Checked); };
            Span(t, Option(_chkRangeOnHole, RangeOnHoleHelp()));

            // Which air a field flies in when nothing named a layout. The layout pressed on the card
            // brings its own wind with it and this box never overwrites that press: it is the
            // fallback for the hole a measurement run flattens with Debug.DrivingRangeOnHole, which
            // reaches a field without ever pressing a card.
            _rangeLayoutBox = new TextBox
            {
                AutoSize = false,
                Width = 160,
                Height = 24,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 2, 8, 2),
            };
            Span(t, BoxOption(RangeLayoutLabel(), _rangeLayoutBox,
                              Button("Save range wind", async (_, _) => await SetConfigStringAsync("TechDisc", "DrivingRangeLayout", _rangeLayoutBox.Text)),
                              RangeLayoutHelp()));
            Span(t, Note(RangeLayoutsNote()));

            // The key that changes the selection without leaving the hole, and the wind a test run
            // throws: a named box with its save button under it, so a narrow window drops the
            // button to a second row instead of cutting the name off.
            _engineKeyBox = new TextBox
            {
                AutoSize = false,
                Width = 120,
                Height = 24,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 2, 8, 2),
            };
            Span(t, BoxOption(EngineKeyLabel(), _engineKeyBox,
                              Button("Save key", async (_, _) => await SetConfigStringAsync("Controls", "EngineKey", _engineKeyBox.Text)),
                              EngineKeyHelp()));

            _replayKeyBox = new TextBox
            {
                AutoSize = false,
                Width = 120,
                Height = 24,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 2, 8, 2),
            };
            Span(t, BoxOption(ReplayKeyLabel(), _replayKeyBox,
                              Button("Save repeat key", async (_, _) => await SetConfigStringAsync("Controls", "ReplayKey", _replayKeyBox.Text)),
                              ReplayKeyHelp()));

            _chkDebugControls = new CheckBox
            {
                AutoSize = true,
                Text = DebugControlsLabel(),
                Margin = new Padding(0, 3, 20, 2),
            };
            _chkDebugControls.CheckedChanged += async (_, _) => { if (!_suppress && !_busy) await SetConfigAsync("Debug", "EnableDebugControls", _chkDebugControls.Checked); };
            Span(t, Option(_chkDebugControls, DebugControlsHelp()));

            _windBox = new TextBox
            {
                AutoSize = false,
                Width = 220,
                Height = 24,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 2, 8, 2),
            };
            Span(t, BoxOption(WindOverrideLabel(), _windBox,
                              Button("Save wind", async (_, _) => await SetConfigStringAsync("Debug", "WindOverride", _windBox.Text)),
                              WindOverrideHelp()));

            Span(t, Note(RemovedSettingsNote()));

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
                Anchor = AnchorStyles.Left,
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

            var keyRow = WrapAt(new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                MaximumSize = new Size(ValueColWidth, 0),
                Margin = new Padding(0, 2, 0, 2),
            }, ValueColWidth, false);
            keyRow.Controls.Add(_keyBox);
            keyRow.Controls.Add(_btnSaveKey);
            keyRow.Controls.Add(_btnPasteKey);
            keyRow.Controls.Add(_btnRemoveKey);
            keyRow.Controls.Add(_chkShowKey);
            Span(t, keyRow);

            _lKeyState = Value();
            _lKeyExpiry = Value();
            Row(t, "stored key", _lKeyState);
            Row(t, "expiry", _lKeyExpiry);

            var flow = Buttons();
            flow.Controls.Add(_btnCheckKey);
            Span(t, flow);

            var hint = Note(
                "Get a Play token from the TechDisc web or mobile app (it needs the loadLastThrow permission). " +
                "It is stored in the game's own data folder, not in the mod's config file, and a running plugin " +
                "re-reads it within about a second - saving a new one needs no restart and no rebuild. The key " +
                "itself is never shown here or written to the log: only its length, its fingerprint and its expiry.");
            Span(t, hint);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildOutput()
        {
            var g = new GroupBox
            {
                Text = "What happened",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 4),
                Padding = new Padding(10, 6, 10, 8),
            };
            // The log keeps a height of its own and scrolls inside itself: it is the one
            // control here that grows with its content rather than with the page.
            var panel = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, 4, 0, 0),
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, LogHeight));

            var flow = Buttons();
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
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Dock = DockStyle.Fill,
                MinimumSize = new Size(240, LogHeight),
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
                    : !st.IsIl2Cpp ? Color.Firebrick
                    : st.LoadsAtNextLaunch ? Color.FromArgb(18, 120, 40)
                    : (st.Installed || st.NotFullyUninstalled) ? Color.FromArgb(140, 105, 20)
                    : SystemColors.ControlText;

                _lGame.Text = st.HasGame ? st.GameDir : "none found - pick the folder with 'Change game folder…', or run TechDiscMod-Setup.exe";
                _lBackend.Text = st.BackendText();
                _lDeploy.Text = OrMissing(st.DeployDir, st.DeployPresent);
                _lBepInEx.Text = st.BepInExPresent ? st.BepInExCorePath : "not staged - a build will fetch it";
                _lPlugin.Text = st.PluginPresent
                    ? $"{Path.GetFileName(st.PluginDllPath)}  built {st.PluginBuiltUtc.ToLocalTime():yyyy-MM-dd HH:mm}"
                    : "not staged - use 'Rebuild plugin'";
                // The game folder's state in ModState's own words, so the panel and the report a
                // person copies out of it cannot describe one folder two different ways.
                _lFiles.Text = st.HasGame ? st.GameFilesText() : "-";
                _lSwitch.Text = st.LoadsAtNextLaunch
                    ? "the mod loads, and a throw on your Tech Disc throws the disc"
                    : st.Installed
                        ? "installed, but this folder's doorstop_config.ini says it does not load - press Install"
                        : st.NotFullyUninstalled
                            ? "nothing loads, but a file of this mod is still in the game folder - press Uninstall"
                            : "nothing installed - press Install";
                _lSource.Text = "TECH DISC - a throw on your Tech Disc throws the disc" +
                    (st.StaleSourceKey == null
                        ? ""
                        : $" (the config still holds a TechDisc.Enabled = {st.StaleSourceKey} key that the plugin no longer reads)") +
                    (st.LoadsAtNextLaunch ? "" : ", and the mod is not loaded at all");
                _lConfig.Text = OrMissing(st.ConfigPath, st.ConfigPresent);
                _lLoader.Text = st.LoaderModsText();
                RebuildLoaderRows(st);
                _lLog.Text = st.LogPresent
                    ? $"{st.LogPath}  ({st.LogBytes} bytes, {st.LogLastWriteUtc.ToLocalTime():yyyy-MM-dd HH:mm})"
                    : OrMissing(st.LogPath, false);

                _chkHud.Checked = st.ShowStatusHud;
                CheckEngineOption(st.FlightOption);
                _chkWindOff.Checked = st.ForceDisableWind;
                _chkAlwaysEngine.Checked = st.AlwaysUseSelectedEngine;
                _chkPutting.Checked = st.PuttingUsesSelectedEngine;
                _windBox.Text = st.WindOverride ?? "";
                _engineKeyBox.Text = st.EngineKey ?? "";
                _replayKeyBox.Text = st.ReplayKey ?? "";
                _chkDebugControls.Checked = st.DebugControls;
                _chkRange.Checked = st.DrivingRangeCourse;
                _chkRangeOnHole.Checked = st.DrivingRangeOnHole;
                _rangeLayoutBox.Text = st.DrivingRangeLayout ?? "";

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
            var hasWork = st != null && st.HasRepo && st.SupportedInstall;
            foreach (var b in new[] { _btnInstall, _btnUninstall })
                b.Enabled = !_busy && hasWork;
            // a rebuild needs the repo's build script, which an install made by the setup
            // program does not carry
            _btnBuild.Enabled = !_busy && hasWork && st.HasBuildScript;
            _btnRefresh.Enabled = !_busy;
            _btnStartGame.Enabled = !_busy && st != null && st.HasGame;
            _btnStartSteam.Enabled = !_busy && st != null && st.HasGame;
            _btnBrowse.Enabled = !_busy;
            // the loader's verbs need the repo's tools and a closed game, and they are offered even
            // when this mod is not installed: a loader the other mod brought in is still this mod's
            // loader to install onto
            _btnLoaderStatus.Enabled = !_busy && st != null && st.HasRepo;
            _btnLoaderAdopt.Enabled = !_busy && st != null && st.HasRepo && !st.GameRunning;
            _btnSaveKey.Enabled = _btnPasteKey.Enabled = _btnRemoveKey.Enabled = _btnCheckKey.Enabled = !_busy && st != null && st.HasRepo;
            _btnCancel.Enabled = _busy;
        }

        // ---- actions -------------------------------------------------------------------

        /// <summary>Run one of the mod's own scripts, with its output in the log pane.</summary>
        private async Task RunAsync(string label, Func<IProgress<string>, CancellationToken, Task<RunResult>> body, bool needsGameClosed)
        {
            if (_busy) return;
            if (_st == null || !_st.HasRepo)
            {
                Say("nothing to act on yet: no mod tools folder next to this panel");
                return;
            }
            if (!_st.SupportedInstall)
            {
                Say(_st.GameDir + " is not the shipped IL2CPP build of Disc Golf Masters: it holds no GameAssembly.dll, " +
                    "and this mod loads that build only. Pick the folder Steam installed into with 'Change game folder…'.");
                return;
            }
            if (needsGameClosed && _st.GameRunning)
            {
                Say($"{label} needs the game closed: the loader holds the plugin dll and the shim this would " +
                    "copy or delete. Close it, then try again.");
                return;
            }
            await GuardAsync(label, async (progress, ct) =>
            {
                AppendLog("");
                AppendLog("--- " + label + " ---");
                var r = await body(progress, ct);
                if (!r.Started) AppendLog("! " + r.Error);
                else if (r.ExitCode == 0) AppendLog("--- " + label + ": done ---");
                else if (label == "uninstall")
                    // A delete that failed must not read as a finished uninstall: the banner below
                    // says NOT FULLY UNINSTALLED and this says why the button did not finish.
                    AppendLog($"--- uninstall: NOT finished (exit {r.ExitCode}) - the game folder still " +
                              "holds a file of this mod's. Whatever is holding it, close it and press " +
                              "Uninstall again: it takes out what is left ---");
                else AppendLog("--- " + label + ": exit code " + r.ExitCode + " ---");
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
            var leftover = _st != null && _st.ShimLeftBehind
                ? "\n\nThe game folder is in that state already: winhttp.dll is there and its " +
                  "doorstop_config.ini is gone, from an uninstall that could not delete the loader. " +
                  "This takes that file out too."
                : "";
            var answer = MessageBox.Show(this,
                "Uninstall removes exactly the two files this mod added to the game folder - winhttp.dll and " +
                "doorstop_config.ini - and nothing else. BepInEx and the plugin stay where they are, in the " +
                "mod's own folder." + leftover +
                "\n\nIf TechDiscMod-Setup.exe installed this mod, its own Uninstall takes out every file it added." +
                "\n\nClose the game first, or the files may be held by it. A file that cannot be deleted is " +
                "reported as a failed uninstall and left in place - the panel then says the mod is not fully " +
                "uninstalled, and Uninstall again once the game is closed finishes it.",
                "Uninstall", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) { Say("uninstall cancelled"); return; }
            await RunAsync("uninstall", (p, ct) => ModTasks.UninstallAsync(_st.ToolsDir, _st.GameDir, p, ct), needsGameClosed: true);
        }

        /// <summary>One verb of the shared mod loader, on one mod's id, with its output in the log
        /// pane. Nothing here is done in C#: the loader's PowerShell tool is the only thing that
        /// rewrites the loader's files, so the panel and the command line cannot disagree.</summary>
        private Task LoaderRunAsync(string label, string verb, string modId) =>
            RunAsync(label, (p, ct) => ModTasks.LoaderAsync(_st.ToolsDir, verb, modId, _st.GameDir, p, ct),
                     needsGameClosed: true);

        private async Task BuildAsync()
        {
            if (_st.GameRunning)
            {
                Say("a rebuild needs the game closed: BepInEx holds the plugin dll while it loads.");
                return;
            }
            if (!_st.HasBuildScript)
            {
                Say("this panel came from TechDiscMod-Setup.exe, which installs a built plugin and no build script. " +
                    "Rebuilding needs the repo's tools\\build-deploy-il2cpp.ps1.");
                return;
            }
            await RunAsync("rebuild the plugin",
                (p, ct) => ModTasks.BuildAsync(_st.ToolsDir, _st.RepoDir, _st.GameDir, _st.DeployDir, p, ct),
                needsGameClosed: false);
        }

        private async Task SetConfigAsync(string section, string key, bool value)
        {
            if (_suppress || _busy) return;
            var path = _st?.ConfigPath;
            if (string.IsNullOrEmpty(path))
            {
                Say("no mod folder to write a config to yet - install or rebuild first");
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
                (_st.GameRunning ? "  - a running game rewrites its config when it exits, so write it while the game is closed" : "") +
                ". It takes effect on the next launch.");
        }

        private void Revert(ModState st)
        {
            _suppress = true;
            if (st != null) { _chkHud.Checked = st.ShowStatusHud; CheckEngineOption(st.FlightOption); _chkWindOff.Checked = st.ForceDisableWind; _chkAlwaysEngine.Checked = st.AlwaysUseSelectedEngine; _chkPutting.Checked = st.PuttingUsesSelectedEngine; _windBox.Text = st.WindOverride ?? ""; _engineKeyBox.Text = st.EngineKey ?? ""; _replayKeyBox.Text = st.ReplayKey ?? ""; _chkDebugControls.Checked = st.DebugControls; _chkRange.Checked = st.DrivingRangeCourse; _chkRangeOnHole.Checked = st.DrivingRangeOnHole; _rangeLayoutBox.Text = st.DrivingRangeLayout ?? ""; }
            _suppress = false;
        }

        /// <summary>Write a config key that holds text rather than a switch. Debug.WindOverride is
        /// the only one this panel writes, and an empty box writes an empty value - which is the
        /// switch off, the hole's own wind back in every flight.</summary>
        private async Task SetConfigStringAsync(string section, string key, string value)
        {
            if (_suppress || _busy) return;
            var path = _st?.ConfigPath;
            if (string.IsNullOrEmpty(path))
            {
                Say("no mod folder to write a config to yet - install or rebuild first");
                Revert(_st);
                return;
            }
            var text = (value ?? "").Trim();
            var wrote = await Task.Run(() => IniFile.TrySet(path, section, key, text));
            if (!wrote)
            {
                Say($"could not write {key} to {path}");
                Revert(_st);
                return;
            }
            var said = text.Length == 0
                       ? (key == "FlightEngine"
                            ? "(empty - no choice: a switch an older build wrote decides, and where none is on the app's default does)"
                            : "(empty - the hole's own wind)")
                       : text;
            Say($"{section}.{key} = {said} written to {path}" +
                (_st.GameRunning ? "  - a running game rewrites its config when it exits, so write it while the game is closed" : "") +
                ". It takes effect on the next launch.");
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
            AppendLog("  In game a small box on the left edge says TECH DISC, with the link's state and the");
            AppendLog("  throw's numbers under it - the launch angle with the aim it is added to - and the side");
            AppendLog("  step's keys (Z, X, Backspace) on its last line.");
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
            if (!File.Exists(Path.Combine(dlg.SelectedPath, "GameAssembly.dll")))
            {
                Say(dlg.SelectedPath + " holds no GameAssembly.dll, so it is not the shipped IL2CPP build this mod " +
                    "loads - the game folder was not changed");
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

        // ---- what each option says -------------------------------------------------------
        //
        // Every control's text in one place. A control names the key or the value its click writes
        // in its own text rather than in the line under it, because a box that renames a setting
        // without saying what it wrote leaves a person guessing which of the file's keys moved.
        // --selftest reads these for both halves of that, and for every one of them fitting the
        // narrowest page this window can be drawn in, which is what keeps a label off an edge.

        /// <summary>The on-screen lines checkbox: the box that shows or hides the Tech Disc's own
        /// lines, and the entry its click writes.</summary>
        internal static string HudLabel() => "Show the Tech Disc line on screen (Debug.ShowStatusHud)";

        internal static string HudHelp() =>
            "The lines at the bottom left: the last throw's numbers, your aim, the engine in use.";

        /// <summary>The radios' name. The key is named here rather than on each of the four,
        /// because the four are the four values of that one key.</summary>
        internal static string EngineSelectionLabel() => "Which engine flies a disc (TechDisc.FlightEngine):";

        internal static string EngineSelectionHelp() =>
            "The engine you pick flies a Tech Disc throw. Your own swings and every putt fly the game's own " +
            "engine, unless a box below says otherwise, and a disc goes back to the game's engine the moment " +
            "it touches anything. The engine key box further down is the key that moves this choice on the " +
            "tee without leaving the hole.";

        /// <summary>
        /// One line per option: what it flies, and the value its click writes into
        /// TechDisc.FlightEngine. The words are here rather than read out of FlightRule's sentence
        /// for an option because that sentence carries the wind as well, and a radio label that
        /// rewrote itself when the wind box moved would read as the option having changed.
        /// </summary>
        internal static string EngineOptionLabel(FlightEngineOption o)
        {
            var key = FlightRule.OptionKey + " = " + FlightRule.Key(o);
            switch (o)
            {
                case FlightEngineOption.BaseGameEngine:
                    return "Game engine as installed (" + key + ")";
                case FlightEngineOption.TunedBaseGameEngine:
                    return "Game engine + fitted numbers (" + key + ")";
                case FlightEngineOption.TechDiscNoWind:
                    return "TechDisc path, no wind (" + key + ")";
                case FlightEngineOption.TechDiscWithWind:
                    return "TechDisc path, with wind (" + key + ")";
                default:
                    return FlightRule.Key(o) + " (" + key + ")";
            }
        }

        internal static string WindOffLabel() => "Wind off for the selected engine (TechDisc.ForceDisableWind)";

        internal static string WindOffHelp() =>
            "Calm air for whichever engine is picked: the game's wind samples answer calm, and no wind term " +
            "goes on a simulated path. A hole's breeze is part of the game as shipped, so leave this off to play.";

        internal static string AlwaysEngineLabel() => "Selected engine for every throw (TechDisc.AlwaysUseSelectedEngine)";

        internal static string AlwaysEngineHelp() =>
            "The engine you pick flies every disc, even for in-game controls throws and putts. Without it the " +
            "selection is put on a Tech Disc throw only, and a disc still goes back to the game's engine at " +
            "the first touch of anything.";

        /// <summary>The putting box. It is its own box rather than part of the one above because it
        /// asks about one kind of throw: a Tech Disc thrown while the game is putting.</summary>
        internal static string PuttingLabel() => "No in-game putting mode (TechDisc.PuttingUsesSelectedEngine)";

        internal static string PuttingHelp() =>
            "Off, the default, is the game's putting mode: a Tech Disc thrown while the game is putting throws " +
            "a game putt - its speed comes from the distance to the basket, none of the Tech Disc's numbers go " +
            "on it, and the game's engine flies it. On, that throw is thrown as the throw it was reported: its " +
            "own speed, spin and angles on the disc, on the engine you picked. A putt you swing with the " +
            "game's own controls stays the game's either way.";

        /// <summary>The engine cycle key's own text: the entry its Save button writes. "empty = no
        /// key" is in the label because an empty box is a choice a person makes, not a field left
        /// half-filled.</summary>
        internal static string EngineKeyLabel() => "Engine key (" + FlightRule.EngineKeyKey + "; empty = no key):";

        internal static string EngineKeyHelp() =>
            "One press on the tee moves the selection above to the next of the four and writes it, so the " +
            "panel, the next throw and the next launch all read that engine. A key this build already uses is " +
            "refused, and the game's log says what that key does.";

        /// <summary>The repeat key's own text, named as the entry its Save button writes, with
        /// "empty = no key" in the label for the same reason the engine key's has it: an empty box is
        /// a choice rather than a field left half-filled.</summary>
        internal static string ReplayKeyLabel() => "Repeat key (" + FlightRule.ReplayKeyKey + "; empty = no key):";

        internal static string ReplayKeyHelp() =>
            "One press throws the last throw again: the speed, spin, hyzer, nose, release angle above the aim and " +
            "the arm the last disc left with - whether that throw was made with the game's own controls or with " +
            "your Tech Disc, and whether or not the mod wrote anything onto that disc. It flies the engine the " +
            "selection above holds at that moment, not the engine that throw flew: pick an engine, throw, move the " +
            "selection, press this, and the same throw flies the other engine - which is how one throw is read on " +
            "two physics engines. A key the game binds is refused, because this press swings a disc, and the " +
            "game's log says what that key does. Debug.EnableDebugControls below is the switch on it.";

        internal static string DebugControlsLabel() => "Debug controls (" + FlightRule.DebugControlsKey + ")";

        internal static string DebugControlsHelp() =>
            "The switch on the keys that exist to measure the game rather than play it: F9 (hold = one scripted " +
            "throw), F10 (the launch-override line), F12 (the UI driver and the game's debug UI) and the repeat key " +
            "above. On is the default, because those keys are how a session is driven unattended. Off reads none of " +
            "them, so only the game's own controls, the arrow keys, the side step and a Tech Disc throw reach the " +
            "game. The engine key stays live either way: moving the selection is a play control, and a repeat needs " +
            "it. A measurement run's own switches (Debug.ThrowScriptFile, Debug.RecordFlight, Debug.NoWind) keep " +
            "doing what a run's file asks with this off - they are a run's setup, not a press.";

        internal static string WindOverrideLabel() => "Wind override (Debug.WindOverride):";

        /// <summary>How the wind box is used, because a box that reads as a weather dial is the
        /// wrong thing to reach for: it is a measurement run's condition, and the wind-off box above
        /// it answers even a named wind calm.</summary>
        internal static string WindOverrideHelp() =>
            "The wind a measurement run throws, as along/across/up metres per second against each throw's own " +
            "aim: -5/0/0 is a 5 m/s headwind, 0/5/0 a wind blowing to the thrower's right. Steady, no gust, so " +
            "a row thrown twice lands the same way. It bites only while a harness key is armed - Debug.NoWind, " +
            "Debug.TestFlightEngine, Debug.RecordFlight, Debug.ThrowScriptFile, Debug.FixDisc - and a row's own " +
            "wind column outranks it. Leave it empty to play the hole's own wind, and remember that Wind off " +
            "above answers even a named wind calm.";

        /// <summary>The Driving Range checkbox's own text, with the line under it saying what the
        /// course is. The selftest reads the two together to be sure a box cannot say one key and
        /// write another, the way the engine labels are read.</summary>
        internal static string RangeCourseLabel() => "Offer the Driving Range course (TechDisc.DrivingRangeCourse)";

        internal static string RangeCourseHelp() =>
            "One flat field of " + DrivingRange.FieldSpanM.ToString("0") + " m, cleared of what stands in its " +
            "way and basket " + DrivingRange.MetresToFeet(DrivingRange.TargetDistanceM).ToString() + " ft out, " +
            "offered in " + DrivingRange.LayoutOptions.Length + " layouts over that one field that differ only " +
            "in the air over it: " + DrivingRange.LayoutListText() + ", the first of them with no wind at all. " +
            "The ground every engine here is measured against, and the winds to throw into it. On by " +
            "default, and it only adds a card to the game's course lists - playing that card and its layout " +
            "is your choice, and no hole is touched. Off leaves the menus exactly as the game ships them.";

        internal static string RangeOnHoleLabel() => "Loaded hole becomes that field (Debug.DrivingRangeOnHole)";

        internal static string RangeOnHoleHelp() =>
            "The harness's version of the same field: the hole you loaded becomes it, whatever course it " +
            "belongs to - its terrain off, its trees and props gone, its air the one the box below names. " +
            "A measurement run's field, not a hole to play.";

        /// <summary>The layout box's own text, naming the key its button writes. It says what the box
        /// does not do - overwrite a layout pressed on the card - because a box under the card's own
        /// checkbox reads as a choice of course otherwise.</summary>
        internal static string RangeLayoutLabel() =>
            "Range wind, no layout named (TechDisc.DrivingRangeLayout):";

        internal static string RangeLayoutHelp() =>
            "One of the course's layouts, matched loosely: " + DrivingRange.LayoutListText() + ", named by " +
            "id, by card name or by the wind it carries - calm, light, moderate, strong all answer. It only " +
            "reaches a hole whose round names no layout, which in practice is a Debug.DrivingRangeOnHole " +
            "run flattening somebody else's hole; a layout pressed on the Driving Range card brings its own " +
            "air with it and this key does not overwrite that press. Empty is " +
            DrivingRange.WindText(DrivingRange.DefaultLayoutIndex) + ", the calm field every flight record " +
            "here was thrown in, and a word that names none of them is said in the log.";

        /// <summary>The line under the range's boxes: what the game offers when the card is played.
        /// Said on the page rather than left to the plugin's log, because the layouts are pressed in
        /// the game's own menu and a person choosing one there should know what choosing it asks for.</summary>
        internal static string RangeLayoutsNote() =>
            "Play the Driving Range card and the game offers " + DrivingRange.LayoutOptions.Length +
            " layouts of it over the one field, differing only in the air over it: " +
            DrivingRange.LayoutListText() + ". The wind is the layout's own weather, put on the hole and " +
            "into the game's weather manager, so the wind on the screen, the round's weather line and a " +
            "flight record's wind column all say the same air - and the game's own gust and swing run on " +
            "it, so two throws into a wind are not one flight unless Debug.WindOverride names the wind " +
            "that repeats.";

        /// <summary>The line under the whole group: what the page writes, and the two settings it no
        /// longer offers. Said on the page rather than left out, because a person who used to find
        /// those two boxes here should learn where they went from the page they are missing from.</summary>
        internal static string RemovedSettingsNote() =>
            "These boxes write the plugin's config file, and a running game rewrites that file when it " +
            "exits - change them while the game is closed. Two settings are no longer on this page and " +
            "nothing here changes them: the disc release when a Tech Disc throw arrives " +
            "(TechDisc.AutoThrow) and the negating of the reported nose angle (TechDisc.InvertNose). " +
            "Both stay as the plugin defaults them, which is how they are meant to be: the Tech Disc " +
            "gives nose-up as positive while the game's nose field tilts the nose DOWN for a positive " +
            "value, so written as it came a nose-up throw pitched into its own climb.";

        /// <summary>The option the radios hold, or the app's default when none is checked - which is
        /// only ever before a config has been read.</summary>
        private FlightEngineOption SelectedEngineOption()
        {
            if (_rbEngine != null)
                foreach (var rb in _rbEngine)
                    if (rb.Checked && rb.Tag is FlightEngineOption o) return o;
            return FlightRule.DefaultOption;
        }

        /// <summary>The plugin's own sentence for the option in hand and the wind box as it stands.
        /// Printed under the radios rather than left to the log because the wind box changes the
        /// flight, and the sentence should be seen changing with it.</summary>
        private void ShowEngineOption()
        {
            if (_lblEngine == null) return;
            var option = SelectedEngineOption();
            var text = FlightRule.OptionText(option, _chkWindOff != null && _chkWindOff.Checked);
            var source = _engineKeyWritten ? null : _st?.FlightOptionSource;
            // Said when the config's own key did not choose the engine, because the radio then shows
            // what an old switch in the file is what flies - and a person who reads "base game
            // engine" and gets a simulated path reaches the wrong conclusion about the mod.
            if (source != null && _st != null && _st.FlightOption == option)
                text += "  -  taken from " + source + ", because " + FlightRule.OptionKey + " names nothing";
            _lblEngine.Text = text;
        }

        /// <summary>Move the radio that holds `option`, which is the config's selection rather than
        /// whatever was checked before the file was read.</summary>
        private void CheckEngineOption(FlightEngineOption option)
        {
            _engineKeyWritten = false;      // this option came from the file, so the file is what is said
            if (_rbEngine == null) return;
            foreach (var rb in _rbEngine)
                rb.Checked = rb.Tag is FlightEngineOption o && o == option;
            ShowEngineOption();
        }

        private static GroupBox Group(string text) => new()
        {
            Text = text,
            // AutoSize both ways: the group is as tall as its content, and the AutoSize row it
            // sits in takes that height, so nothing is cut off and the page grows instead.
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 4),
            Padding = new Padding(10, 8, 10, 8),
        };

        private static TableLayoutPanel TwoColumn() => new()
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 0),
            ColumnCount = 2,
            // The name column is a fixed width and the value column takes the rest, so a long
            // path wraps inside its own row instead of pushing the group wider than the page.
            ColumnStyles = { new ColumnStyle(SizeType.Absolute, NameColWidth), new ColumnStyle(SizeType.Percent, 100f) },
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

        private Label Value() => WrapAt(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(ValueColWidth, 0),
            Margin = new Padding(0, 3, 0, 3),
            Font = new Font("Consolas", 9f),
        }, ValueColWidth, true);

        private Label Note(string text) => WrapAt(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(ValueColWidth, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 4, 0, 0),
            Text = text,
        }, ValueColWidth, false);

        /// <summary>One option: its control, and the one line under it that says what the control
        /// does. Stacked rather than side by side, so a narrow window reflows the line under the
        /// control instead of cutting the control's own text at the page's edge.</summary>
        private FlowLayoutPanel Option(Control control, string help)
        {
            var p = WrapAt(new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                MaximumSize = new Size(ValueColWidth, 0),
                Margin = new Padding(0, 2, 0, 2),
            }, ValueColWidth, false);
            p.Controls.Add(control);
            if (!string.IsNullOrEmpty(help)) p.Controls.Add(Help(help));
            return p;
        }

        /// <summary>The gray line under an option. A Label, so it wraps inside the page instead of
        /// running past it.</summary>
        private Label Help(string text) => WrapAt(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(ValueColWidth, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 6),
            Text = text,
        }, ValueColWidth, false);

        /// <summary>A gray name for a row of controls. Short by design - --selftest holds every
        /// option's text to the narrowest page - so it needs no wrap of its own.</summary>
        private static Label GrayLabel(string text) => new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 6, 0, 0),
            Text = text,
        };

        /// <summary>A named box with its save button, and the line that says what saving does. The
        /// button is in a wrapping row under the name, so a window too narrow for both drops the
        /// button to a second row rather than cutting the name off.</summary>
        private FlowLayoutPanel BoxOption(string name, TextBox box, Button save, string help)
        {
            var row = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0, 2, 0, 2),
            };
            row.Controls.Add(box);
            row.Controls.Add(save);
            var p = WrapAt(new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                MaximumSize = new Size(ValueColWidth, 0),
                Margin = new Padding(0, 2, 0, 2),
            }, ValueColWidth, false);
            p.Controls.Add(GrayLabel(name));
            p.Controls.Add(row);
            if (!string.IsNullOrEmpty(help)) p.Controls.Add(Help(help));
            return p;
        }

        /// <summary>A row of buttons that wraps inside the visible width instead of running off
        /// the right edge of a narrow window.</summary>
        private FlowLayoutPanel Buttons() => WrapAt(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            MaximumSize = new Size(ValueColWidth, 0),
            Margin = new Padding(0, 6, 0, 0),
        }, ValueColWidth, false);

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
