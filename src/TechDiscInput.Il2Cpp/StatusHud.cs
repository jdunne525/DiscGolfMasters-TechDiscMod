// The on-screen status panel: what the TechDisc link is doing right now, and the Tech Disc
// throw's numbers as plain labels and numbers.
//
// It is a narrow box against the LEFT edge of the screen, centred vertically. The bottom-left
// corner belongs to the game - the "hold to replay" prompt and the course sign are there, and
// the game's own launch-angle gauge is at the middle of the screen - so the panel covers
// neither: it is one column of short words and numbers with its own dark backing, and it shows
// only while a hole is loaded.
//
// Six things, all visible in the game rather than only in the log:
//
//   * which physics engine the mod is loaded with - the app's flight selection, in the few
//     words the box has room for (`FlightRule.PanelEngineLine`), with the wind the option asks
//     for and `TechDisc.ForceDisableWind` taken into account; this is the pane's answer to
//     "what is flying my discs", and the cycle key moves it while the hole is loaded, so the
//     line is a live reading of the selection rather than what the launch settled on;
//   * what the link is doing, in one line: listening to which address, a throw detected, an
//     attempt too slow to be a throw, no play token, a request failing. This is the line that
//     answers "is it hearing my Tech Disc at all";
//   * and under the link's line, in the same small type and in amber, the one warning the box
//     carries: a Tech Disc throw whose throwing hand is not the hand the game throws with. The
//     mod does not move that setting on a throw's behalf, so the line names the mismatch and
//     points at the settings screen rather than fixing it (`TechDiscThrowState.HandMismatchLine`);
//   * the release angle - the aim you hold, what the Tech Disc adds, and the sum. It is the
//     live aim while a shot is being lined up, which is the number the dash beside the
//     crosshairs carries;
//   * the Tech Disc throw's numbers, one line per input, as a label and a number at a size that
//     reads across a room: `speed 53.4 mph`, `hyzer +13.8°`. They are what Tech Disc recorded,
//     with nothing beside them: what the game's engine was finally given for a number - a
//     spin's magnitude, a flipped sign, a value left to the game, an aim added to the launch
//     angle - is this mod's arithmetic, is in the throw's log line, and is not something the
//     person playing has to read. Under them, the distance the game scored for the disc that
//     flew with these numbers, once it has landed: the pane says what the last throw did.
//     Which disc the game is holding is not on this box at all: the disc is the hole's, and the
//     launch log line names it when it matters;
//   * and at the bottom, in the smallest type on the box, the keys of the three controls the box
//     belongs to: `arrows aim  z/x/backspace = the lie  P engine`. It is the one line here that
//     offers an action rather than reporting a state - the others are readings, and the two
//     readings the arrows and the side step used to have on the box (`aim keys ...` and
//     `sidestep ...`) are gone: their keys are still this line, and what a step or a turn did is in
//     the throw's log line. The last two words name the key that moves the `engine` line above;
//     they come from Controls.EngineKey and are left off the line when that key names nothing.
//
// The launch-angle gauge this panel used to carry is gone. It was 240 px tall, it sat beside
// the game's own gauge, and the three numbers on the angle line say the same thing in one line.
// The 0-degree reference the numbers are read against is drawn across the aiming view instead,
// in AngleLines.cs - a dash at the level direction of the aim, so the game's crosshairs read as
// an offset from level rather than as a number someone has to look up in a box. The angle line
// here and that dash read the same number, and both use up-positive angles: an aim above level
// is positive, an aim below it negative.
//
// The throw-stats lines themselves are written by TechDiscThrowState.PanelBlock, which is
// where the API-value-to-game-value mapping lives and where tools\panel-test.cmd checks them.
// The block and the two lines above it - the engine and the angle - are nine lines at most,
// which is what the body rect holds; a tenth line is drawn past the rect and cut off, and the
// line that used to be cut off was the launch angle.
//
// It is UGUI (Canvas + Text + RawImage) built from code, because the game has no HUD slot
// a mod can fill and injected mouse input cannot reach its own UI. The legacy Text needs a
// font, which is taken from the build's built-in resources; if that font is not in the
// shipped build the HUD falls back to IMGUI (GUI.Label + GUI.DrawTexture), which needs no
// font asset at all. Which path it took is logged, so a blank HUD is diagnosable.
//
// Everything it prints is read from the config entries, from LaunchState, from
// TechDiscThrowState and from FlightEngine's selection - it changes nothing. With
// Debug.ShowStatusHud = false the canvas is disabled and the mod draws nothing.

using BepInEx.Configuration;
using Dgm;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace TechDiscInput
{
    /// <summary>
    /// The launch angle of the throw the mod last released, and of the aim the player is
    /// pointing at now. The HUD and the angle lines read it; LaunchTuner writes it at the
    /// release, and StatusHud.LiveAim writes the aim every frame.
    /// </summary>
    internal static class LaunchState
    {
        /// The game's own launch angle input (the aim pitch), in the convention every angle in
        /// this mod uses: degrees above the horizontal, up positive, down negative, 0 = level.
        /// float.NaN when no player is in the scene. The game's own aim angle
        /// (PlayerBehaviour.GetAimUpAngle, the aim holder's local euler x) is the other way
        /// round - Unity tilts a transform downward for a positive X - so it is not what is
        /// stored here; the pitch is read out of the direction the disc will fly along.
        /// While a shot is being lined up it is the aim the holder points at; once a disc is
        /// away it is the aim that disc was released along, from the release record. It is not
        /// read during a throw: the game turns this transform over the throw and re-points it at
        /// the basket for the next lie, so what it carries then is not the aim of a shot.
        internal static float AimPitchDeg = float.NaN;
        /// Whether a shot is being lined up right now: the player is in a state the game
        /// releases a disc from (ReadyToThrow, RunupOngoing). AngleLines draw while it is true
        /// and go away the moment the disc is thrown, until the next lie. It is also what says
        /// whether AimPitchDeg is a live aim or the aim of the disc that flew.
        internal static bool LiningUp;
        /// Whether AimPitchDeg holds the aim of the disc now releasing rather than the aim of the
        /// last one the release record stood behind. `LaunchTuner.Prefix` notes it for every throw
        /// it sees, before anything decides whether to touch the disc, because the release record is
        /// taken there and a read after it would be the aim of some earlier disc. ThrowReplay reads
        /// it: what a repeat carries is an angle above an aim, so an aim from a previous lie would
        /// carry the wrong angle onto the next disc.
        internal static bool ReleaseAimKnown;
        /// The direction the aim holder points, in world space, unit length - the azimuth the
        /// disc throws along as well as its pitch. NaN components when no player is in the scene.
        /// AngleLines draws the level twin of this and the tilt of it; the throw flies along it.
        /// It follows the same rule as AimPitchDeg: live while lining up, the released direction
        /// while a disc is away.
        internal static Vector3 AimDirWorld = new Vector3(float.NaN, float.NaN, float.NaN);
        /// The aim the disc just released was pointed along, as the game itself passed it to
        /// PlayerBehaviour.ThrowDisc - the vector the Throw's direction was built from, before
        /// the hole's own tilt was turned onto it. Recorded by the ThrowDisc hook and taken by
        /// LaunchTuner, which runs when the throwing sequence finishes: the aim holder is not a
        /// record of an aim, because the game turns it over the throw and re-points it for the
        /// next lie, so the base has to come from this record and not from a read. NaN when
        /// nothing has been released.
        internal static Vector3 ReleaseAimDirWorld = new Vector3(float.NaN, float.NaN, float.NaN);
        internal static float ReleaseAimPitchDeg = float.NaN;
        /// Time.unscaledTime of that record: the throwing sequence is a fraction of a second, so
        /// a record older than ReleaseAimValidSec belongs to a disc that is already gone.
        internal static float ReleaseAimAt = -1f;
        private const float ReleaseAimValidSec = 5f;

        /// The distance the game scored for the disc that last finished its flight, in metres,
        /// and the Tech Disc throw that disc was released with - null for a swing made with the
        /// game's own controls. Recorded at `Throw.ThrowComplete` and read by the panel's
        /// distance line, which pairs it with `ThrownThrowId` so the line can only ever name the
        /// disc whose numbers are on the block, and cleared by the next release so a distance
        /// never outlives the throw it belongs to.
        internal static float LandedDistanceM = float.NaN;
        internal static string LandedThrowId;

        /// <summary>
        /// Note the distance the game gave a finished throw, called from the ThrowComplete hook
        /// with `Throw.distance`. The throw it belongs to is the one this mod released the disc
        /// with (`ThrownThrowId`), which is null for the game's own swing - and a game-controls
        /// disc has no Tech Disc numbers on the box for a distance to sit under.
        /// </summary>
        internal static void NoteLanding(float distanceM)
        {
            LandedDistanceM = distanceM;
            LandedThrowId = ThrownThrowId;
        }

        /// <summary>A disc is leaving: whatever distance is on the panel belongs to the disc that
        /// flew before this one, so it goes with that disc.</summary>
        internal static void NoteRelease()
        {
            LandedDistanceM = float.NaN;
            LandedThrowId = null;
        }

        /// <summary>
        /// Note the direction the game released a disc along, called from the
        /// PlayerBehaviour.ThrowDisc hook with the vector the game itself handed over. A vector
        /// with no length is not an aim and is not recorded.
        /// </summary>
        internal static void RecordReleaseAim(Vector3 dir)
        {
            if (float.IsNaN(dir.x) || float.IsNaN(dir.y) || float.IsNaN(dir.z)) return;
            if (dir.sqrMagnitude < 1e-8f) return;
            ReleaseAimDirWorld = dir;
            ReleaseAimPitchDeg = (float)AngleProjection.ElevationDeg(dir.x, dir.y, dir.z);
            ReleaseAimAt = Time.unscaledTime;
        }

        /// <summary>
        /// The aim of the disc just released, read without taking the record: the panel shows it
        /// while the disc is in the air, so the aim on the screen is the aim on the disc. False
        /// when no release stands behind it, or one too old to be the disc in front of us.
        /// </summary>
        internal static bool PeekReleaseAim(out float pitchDeg, out Vector3 dir)
        {
            pitchDeg = ReleaseAimPitchDeg;
            dir = ReleaseAimDirWorld;
            if (float.IsNaN(pitchDeg)) return false;
            return Time.unscaledTime - ReleaseAimAt <= ReleaseAimValidSec;
        }

        /// <summary>
        /// The aim of the disc about to be thrown, or false when no release stands behind it -
        /// a disc thrown before this hook was in place, or one left to the game's own release a
        /// few seconds ago. Taken once and cleared with it: the record describes one disc, not
        /// every disc after it.
        /// </summary>
        internal static bool TakeReleaseAim(out float pitchDeg, out Vector3 dir)
        {
            var taken = PeekReleaseAim(out pitchDeg, out dir);
            ReleaseAimPitchDeg = float.NaN;
            ReleaseAimDirWorld = new Vector3(float.NaN, float.NaN, float.NaN);
            return taken;
        }
        /// What the game adds by itself on this hole (the PlayerDrive's launchAngleModifier). NaN when not measured yet.
        internal static float CourseModDeg = float.NaN;
        /// The elevation the game built into the throw before the mod touched it.
        internal static float GameElevDeg = float.NaN;
        /// The Tech Disc launch angle armed for the next throw, NaN when none is armed.
        internal static float TechDeg = float.NaN;
        /// The elevation the physics actually received on the last throw.
        internal static float TotalDeg = float.NaN;
        /// "game" or "techdisc <id>" - which launch state the last throw used.
        internal static string Source = "game controls";
        /// The Tech Disc throw the last released disc flew with, null when it flew with the
        /// game's own values. The panel uses it to say "these numbers flew" rather than
        /// "these numbers are armed".
        internal static string ThrownThrowId;
    }

    public class StatusHud : MonoBehaviour
    {
        // Handed to the HUD by TechDiscInputPlugin.Load. It reads them; it never writes.
        internal static ConfigEntry<bool> LaunchOn;
        internal static ConfigEntry<bool> ShowHud;
        internal static ConfigEntry<float> TechLaunchDeg;
        internal static ConfigEntry<bool> KeepCourseAngle;
        internal static ConfigEntry<string> LaunchMode;

        // Geometry: a box against the left edge, centred vertically, clear of the game's
        // bottom-left prompt and of its throw gauge at the middle of the screen. The throw's
        // numbers are the reason it is this size: they are the thing a person reads off the
        // screen mid-throw, so they are set at a size that reads at arm's length rather than at
        // 12 px. The box is sized for the longest body it can hold - the engine line, the angle
        // line and the throw's seven lines (its state, the five inputs and the distance the game
        // scored), nine lines at the body font's 23 px pitch - because a Text clips to its rect
        // rather than growing, and the key note below that block is its own line at the status
        // font.
        private const float PanelX = 16f;                 // from the left edge of the screen
        private const float PanelW = 430f;
        // The box holds the title, the link's line, the hand warning, the nine body lines and the
        // key note. The warning's line is what took this from 328 to 350 px; the nine body lines
        // are the engine line, the angle line and the throw's seven, and they are what made the
        // body rect 228 px.
        private const float PanelH = 350f;
        private const float Pad = 10f;
        // ~41 characters at the body font (the build's font sets a digit at 0.556 em), which
        // is what tools\panel-test.cmd keeps the throw block under.
        private const float TextW = PanelW - 2 * Pad;     // 410 px
        private const float TitleH = 28f;
        private const float StatusH = 19f;
        private const float WarnH = 19f;                  // the hand warning, one line at the status font
        private const float BodyH = 228f;                 // nine lines at the body font
        private const float HintH = 20f;                  // the key note, one line
        // The body's font is the throw's numbers, and they are what the eye is looking for:
        // speed, spin, hyzer, nose, launch, and the angle line above them. The key note is at
        // the status font: it is a reminder of a key, not another reading to take off the box.
        private const int BodyFont = 20;
        private const int TitleFont = 22;
        private const int StatusFont = 14;
        // Where each block sits, measured DOWN from the panel's top edge.
        private const float TitleY = Pad;
        private const float StatusY = TitleY + TitleH + 1f;
        // The hand warning sits between the link's line and the numbers: it is a state of the game,
        // read in the same small type as the link's line, and it belongs beside the arm and hand
        // words that line carries. It is drawn whether or not there is a warning to show, so the
        // numbers below it do not jump when a throw arrives with the wrong hand.
        private const float WarnY = StatusY + StatusH + 3f;
        private const float BodyY = WarnY + WarnH + 4f;
        // 8 px under the body's rect: the longest body the box holds is nine lines - the engine
        // line, the angle line and the throw's seven - and this build's font puts a 20 px line on
        // a 23 px pitch (measured on a screenshot: two body lines 23 rows apart), so nine lines
        // end well inside the rect and the note begins clear of them.
        private const float HintY = BodyY + BodyH + 8f;
        // The note is dimmer than the readings above it: it is a reminder of a key, not another
        // reading to take off the box.
        private static readonly Color HintColor = new Color(0.68f, 0.74f, 0.8f);
        // The warning is amber: the one colour on this box that is not a reading. Same small type
        // as the link's line, so the box says "this is wrong" without adding a number to read.
        private static readonly Color WarnColor = new Color(1f, 0.78f, 0.35f);

        private static GameObject _root;
        private static Text _title, _statusText, _body, _hint, _warn;
        private static GameObject _panelGo;
        // Whether a hole is loaded right now: the panel says what is throwing a disc, so it
        // shows while one can be thrown and not in the menus.
        private static bool _havePlayer;
        private static bool _imgui;
        private static Texture2D _white;
        private static string _lastTitle = "", _lastStatus = "", _lastBody = "", _lastHint = "", _lastWarn = "";
        // The status line carries the link's retry timer and the throw's age, both of which
        // move on their own. Re-read them a few times a second rather than every frame, so a
        // registered throw does not rebuild the text mesh for a number that changes once a second.
        private static float _nextRead;

        public StatusHud(IntPtr ptr) : base(ptr) { }

        private void OnEnable()
        {
            if (_root == null) Build();
        }

        private void Update()
        {
            var title = Title();
            var hint = KeyHint();
            LiveAim();

            // Only while a hole is actually loaded. What the panel says only matters when a
            // disc is about to leave your hand, and leaving it out of the menus keeps the
            // game's own screens entirely its own.
            var show = (ShowHud == null || ShowHud.Value) && _havePlayer;
            if (_root != null) _root.SetActive(show);
            if (!show) return;

            if (title != _lastTitle)
            {
                _lastTitle = title;
                if (_title != null)
                {
                    _title.text = title;
                    _title.color = TitleColor();
                }
            }

            // The note names the keys of the three controls the box belongs to, including the one
            // that moves the engine line above it; the engine key is the only part that can move, so
            // it is read on every frame and written only when it differs from what is on screen.
            if (hint != _lastHint)
            {
                _lastHint = hint;
                if (_hint != null) _hint.text = hint;
            }

            if (Time.unscaledTime >= _nextRead)
            {
                _nextRead = Time.unscaledTime + 0.25f;
                var status = Status();
                var body = Body();
                var warn = WarnLine();
                if (status != _lastStatus)
                {
                    _lastStatus = status;
                    if (_statusText != null) _statusText.text = status;
                }
                if (warn != _lastWarn)
                {
                    _lastWarn = warn;
                    if (_warn != null) _warn.text = warn;
                }
                if (body != _lastBody)
                {
                    _lastBody = body;
                    if (_body != null) _body.text = body;
                }
            }
        }

        // ---- what is shown --------------------------------------------------------------

        /// <summary>The box's name: the Tech Disc throws, which is all it can be now that there
        /// is no other source to name. It says the plugin is in the game and listening.</summary>
        private static string Title() => "TECH DISC";

        /// <summary>Green, the colour of a Tech Disc throw. There is no grey state to draw: a
        /// game with the plugin taken out has no box on it at all.</summary>
        private static Color TitleColor() => new Color(0.2f, 1f, 0.45f);

        /// <summary>
        /// The one line of connection and state: what the link is doing, the arm the game is lined
        /// up to throw with, and the hand the game throws with.
        ///
        /// Both words are the game's own state - `Dgm.InputHandler.CurrentInputStyle` read through
        /// ArmStyleRule, and `Dgm.SettingsManager.LeftyMode` - so a word changing IS the game moving
        /// into that arm or that hand, whether this mod made the switch for a Tech Disc throw or the
        /// person made it with the F key or the settings screen. They are said on this line rather
        /// than in the throw block because they are states of the game and not numbers Tech Disc
        /// reported, and the block is the throw's lines of numbers.
        ///
        /// The order of the words and the width arithmetic are TechDiscThrowState.StatusLine, which
        /// is what tools\panel-test.cmd measures: the link's words give way before the arm and the
        /// hand are cut, because those two are what a throw that flew wrong is looked for here.
        /// </summary>
        private static string Status() =>
            TechDiscThrowState.StatusLine(TechDiscLink.HudStatus(), ThrowStyle.ArmWord(), ThrowStyle.HandWord());

        /// <summary>
        /// The hand warning under the status line, empty when the throw's hand and the game's hand
        /// agree or either is unknown. It is drawn for as long as such a throw is registered -
        /// including after its disc has flown, which is when the player is wondering why the flight
        /// looked wrong - and it goes the moment the game is in the throw's hand, because what the
        /// box prints is the mismatch and not the throw.
        ///
        /// Nothing here moves the setting: the mod never calls `SetLeftyMode` for a throw. The one
        /// call in the plugin is behind the harness key in LeftyHarness.cs, and this line points at
        /// the game's settings screen instead of touching it.
        /// </summary>
        private static string WarnLine()
        {
            // Only for a throw whose numbers went onto a disc. A throw that arrived late, or a
            // below-10 mph attempt, or a drive the game threw a putt over is on the box as
            // "not armed" and will not fly with those numbers at all, so saying its hand is the
            // wrong one would warn about a flight nobody is about to see.
            if (!TechDiscThrowState.WrittenToDisc) return "";
            return TechDiscThrowState.HandMismatchLine(TechDiscThrowState.Lefty,
                LeftyHarness.ReadGameLefty()) ?? "";
        }

        /// <summary>
        /// The one line that offers an action rather than a reading: the keys of the controls the
        /// box belongs to. The step moves the lie you throw from, the arrows turn the direction you
        /// throw along, one key moves the flight selection this box's `engine` line reports, and one
        /// key throws the last throw again on the engine that line now reports - the box's answer to
        /// "how do I change that line, or throw this throw on the other engine, without leaving the
        /// hole". None of them has a control of the game's own to point at, and the box no longer
        /// prints where a step left you or how far the arrows turned the aim, so this note is the
        /// only place on the screen those keys are named. It is written by
        /// TechDiscThrowState.KeyHintLine, which is what keeps it inside the box's width at the
        /// status font and drops a key's half of the line when that key names nothing - a note that
        /// named a key doing nothing, or a key Debug.EnableDebugControls is not reading, would be the
        /// box saying something false about itself.
        /// </summary>
        private static string KeyHint() =>
            TechDiscThrowState.KeyHintLine(FlightEngine.KeyWord(), FlightEngine.ReplayKeyWord());

        private static bool AddMode() =>
            LaunchMode == null || !LaunchMode.Value.Trim().StartsWith("Replace", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The body of the box, in the order it is read: which physics engine is loaded, the
        /// release angle the aim and the armed launch angle add up to, and the Tech Disc throw's
        /// numbers with the distance the game scored for the disc that flew with them.
        ///
        /// The arrow keys' turn of the aim and the side step's shift of the lie used to be lines
        /// here. They are readings of the game's state rather than of a throw, what a throw did
        /// with them is in its own log line (`aimkeys=` and `sidestep=`), and the keys themselves
        /// are named by the note under the block.
        /// </summary>
        private static string Body()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(EngineLine());
            sb.Append('\n').Append(AngleLine());

            var stats = Stats();
            if (!string.IsNullOrEmpty(stats)) sb.Append('\n').Append(stats);
            return sb.ToString();
        }

        /// <summary>
        /// Which physics engine the mod is loaded with: the app's flight selection
        /// (`TechDisc.FlightEngine`, or the switch a build before the selection left holding one)
        /// with the wind its option asks for, as `TechDisc.ForceDisableWind` overrides it. The
        /// selection, not the engine one particular disc flew: the rule in FlightRule hands a
        /// game-controls swing and every putt back to the game's own engine, and the first thing a
        /// disc touches hands a borrowed engine back - both are said in the throw's log line.
        ///
        /// It is read again on the box's own redraw, so a press of the cycle key shows up here: the
        /// press writes the selection this line reads, which is the pane's side of that key.
        ///
        /// The tuned option is told with the tuning it actually has, because with no tuned-flight.cfg
        /// read it flies the game's aerodynamics exactly as the option that moves nothing does - the
        /// one case where the line would otherwise name an engine and give a flight the person cannot
        /// tell apart from another option's. Under the tuned word goes the tier that disc's numbers
        /// came from - correction, its own section, class, law or base - because two discs of one class
        /// can fly different numbers from one file, and a disc that landed on the base flies nothing
        /// fitted on it. It is the tier of the disc that last flew on this option, the same disc the
        /// panel's distance and angle lines are about; before a throw there is none to name.
        /// </summary>
        private static string EngineLine() =>
            FlightRule.PanelEngineLine(FlightEngine.Effective(out _), FlightEngine.ForceDisableWind(),
                                       TunedFlight.HasTuning, TunedFlight.LastTier);

        /// <summary>
        /// The release angle in one line - the aim the mouse holds, what the Tech Disc adds,
        /// and the angle the disc leaves at - and under it the throw's numbers. This is the
        /// same base LaunchTuner throws at, so the number on the line is the number on the
        /// disc; the only difference would otherwise be the hole's tilt, which is about 5
        /// degrees on Canon Park 1. It is the live aim while a shot is being lined up, the same
        /// number the two dashes across the aiming view are drawn from; the throw's own numbers
        /// under it are not live.
        /// </summary>
        private static string AngleLine()
        {
            var game = GameBaseDeg();
            var tech = ArmedTechDeg();

            if (float.IsNaN(tech)) return $"angle  aim {Deg(game)}  (the game's own)";
            if (!AddMode()) return $"angle  {Deg(tech)}  (the whole angle)";
            var total = ReleaseDeg();
            return $"angle  aim {Deg(game)} + tech {Deg(tech)} = {Deg(total)}";
        }

        /// <summary>
        /// The elevation the disc would leave at if it were released now: the aim the player
        /// holds plus what a Tech Disc throw armed, or the armed value alone in
        /// `LaunchAngleMode = Replace`. NaN when the aim cannot be read or nothing is armed -
        /// which is the game's own angle, and the case where AngleLines draws no release line.
        /// The panel's angle line and the line on the screen are read from here, so the number
        /// beside the crosshairs and the number in the box are the same number.
        /// </summary>
        internal static float ReleaseDeg()
        {
            var tech = ArmedTechDeg();
            if (float.IsNaN(tech)) return float.NaN;
            if (!AddMode()) return tech;
            var game = GameBaseDeg();
            return float.IsNaN(game) ? float.NaN : game + tech;
        }

        internal static string Deg(float v) =>
            float.IsNaN(v) ? "?" : v.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// The throw stats the Tech Disc registered - every number it reported for this throw -
        /// printed by TechDiscThrowState.PanelBlock, which is where those lines are written and
        /// where tools\panel-test.cmd checks them. They show as soon as the throw is registered,
        /// before any disc has flown with them, because the question on the tee is "what will this
        /// disc leave with", not "what flew last"; and once the disc that left with them has
        /// landed, the block carries the distance the game scored for it.
        /// </summary>
        private static string Stats()
        {
            var age = TechDiscThrowState.HasTime && ServerClock.HasAnchor
                ? TechDiscLink.AgeText(Math.Round(ServerClock.AgeSec(TechDiscThrowState.ThrowTimeMs)))
                : null;

            var thrownNow = LaunchState.ThrownThrowId != null &&
                            LaunchState.ThrownThrowId == TechDiscThrowState.ThrowId;

            // The distance the game scored, and only for the disc that flew with the numbers on
            // this block: a release clears the record, so a distance standing here is this disc's,
            // and a throw that has not landed yet - or a swing the game threw with its own
            // controls - gets no distance line rather than the previous disc's.
            double? landedM = null;
            if (thrownNow && LaunchState.LandedThrowId == TechDiscThrowState.ThrowId &&
                !float.IsNaN(LaunchState.LandedDistanceM))
                landedM = LaunchState.LandedDistanceM;

            return TechDiscThrowState.PanelBlock(age, thrownNow, landedM);
        }

        /// <summary>
        /// The angle the Tech Disc's launchAngle is added to: the aim pitch the mouse sets,
        /// in the up-positive convention (a downhill aim is negative, because that is what the
        /// disc leaves at), and 0 = level because the hole's own tilt is dropped unless
        /// KeepCourseLaunchAngle asks for it. NaN when no player is in the scene, printed as "?".
        /// It is the number the `angle` line above prints and the base the `0°` dash on the
        /// aiming view is measured from; the throw's launch line says only the throw's number.
        /// </summary>
        private static float GameBaseDeg()
        {
            var aim = LaunchState.AimPitchDeg;
            if (float.IsNaN(aim)) return float.NaN;
            return KeepCourseAngle != null && KeepCourseAngle.Value && !float.IsNaN(LaunchState.CourseModDeg)
                ? aim + LaunchState.CourseModDeg
                : aim;
        }

        /// <summary>
        /// The launch angle sitting on the override now: what a Tech Disc throw armed (in
        /// memory, for the disc that flies with it), or the config value a harness run set.
        /// NaN when nothing is armed - printed as "the game's own" rather than as 0, because
        /// 0 is a real angle someone could throw. Nothing is armed until a Tech Disc throw
        /// arrives, or Launch.Enabled puts a config value on the override, which is the panel
        /// saying the game throws its own angle.
        /// </summary>
        private static float ArmedTechDeg()
        {
            var tuneOn = LaunchOn != null && LaunchOn.Value;
            // The two putt arguments are false: the angle line says what a throw would go to,
            // and whether the next swing is a putt is only known when the disc leaves.
            if (!LaunchOverride.Writes(tuneOn, false, false)) return float.NaN;
            var deg = LaunchOverride.Effective(LaunchOverride.LaunchAngle,
                                               tuneOn && TechLaunchDeg != null ? TechLaunchDeg.Value : LaunchOverride.Unset);
            return deg == LaunchOverride.Unset ? float.NaN : deg;
        }

        /// <summary>
        /// The aim the player is holding for the shot being lined up, from the game's own aim
        /// holder, and whether they are holding it for a shot. The pitch is the elevation of the
        /// holder's forward - the direction the game passes to ThrowDisc - read with the same
        /// AngleProjection.ElevationDeg the launch line reads the thrown vector with, so the
        /// aim's angle and the thrown angle are in the one convention: up positive, down
        /// negative, 0 level. The game's own GetAimUpAngle is the aim holder's local euler x,
        /// which Unity tilts downward for a positive value, so reading it directly would say a
        /// downhill aim is a positive angle - and LaunchTuner would tilt the disc upward for it.
        /// This transform is only ever read, never written: the game recomputes its rotation from
        /// its own aim state as a throw runs (measured: a pitch written into it is gone by the
        /// release), so a pitch given to it is not an aim the disc is thrown with, and a pitch
        /// read from it after the release is not the aim of the throw that flew. What stands
        /// through a throw and the flight after it is the aim taken from the release record.
        /// </summary>
        private static void LiveAim()
        {
            try
            {
                var p = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                _havePlayer = p != null;
                if (p == null) {
                    LaunchState.AimPitchDeg = float.NaN;
                    LaunchState.AimDirWorld = new Vector3(float.NaN, float.NaN, float.NaN);
                    LaunchState.LiningUp = false;
                    return;
                }
                // The two states the game releases a disc from - the same pair
                // TechDiscLink.ReleaseForTechDiscThrow will release into. InFlight,
                // ThrowComplete and the rest are the disc flying and the camera following it:
                // no shot is being lined up, so nothing is aimed and the lines on the view go.
                LaunchState.LiningUp = p.playerState == PlayerState.ReadyToThrow ||
                                      p.playerState == PlayerState.RunupOngoing;
                // The throwing direction the game itself passes to ThrowDisc is this transform's
                // forward, so the line on the screen is drawn along what the disc flies with,
                // and its elevation is the pitch the angle line prints.
                var holder = p.GetAimHolder();
                if (holder == null) {
                    LaunchState.AimPitchDeg = float.NaN;
                    LaunchState.AimDirWorld = new Vector3(float.NaN, float.NaN, float.NaN);
                    return;
                }
                var fwd = holder.forward;
                // Read only while a shot is being lined up. After the release this transform is
                // not anybody's aim: the game turns it through the throw and, for the next lie,
                // points it at the basket plus Vector3.down * 0.15f (PlayerBehaviour.MoveToLie),
                // a pitch of about -8.5 degrees at any distance. A read taken there is the number
                // a person sees jump at the moment of the throw, so the aim of the disc that flew
                // stands instead: the release record while it stands, and after it what LaunchTuner
                // wrote on the disc.
                if (!LaunchState.LiningUp)
                {
                    if (LaunchState.PeekReleaseAim(out var releasedPitch, out var releasedDir))
                    {
                        LaunchState.AimPitchDeg = releasedPitch;
                        LaunchState.AimDirWorld = releasedDir;
                    }
                    return;
                }
                LaunchState.AimDirWorld = fwd;
                LaunchState.AimPitchDeg = (float)AngleProjection.ElevationDeg(fwd.x, fwd.y, fwd.z);
            }
            catch (Exception e)
            {
                Log($"the aim angle could not be read ({e.Message}); the angle line shows ?");
                LaunchState.AimPitchDeg = float.NaN;
                LaunchState.AimDirWorld = new Vector3(float.NaN, float.NaN, float.NaN);
                LaunchState.LiningUp = false;
            }
        }

        // IMGUI fallback: no font asset, no UGUI. Used when the built-in font is not in
        // this build, which is the only way this HUD can fail to be built. The rectangles are
        // the same box as the UGUI panel, measured from the top-left as IMGUI wants them, and
        // the styles carry the panel's own sizes so the fallback says the numbers as loudly as
        // the canvas does.
        private GUIStyle _imguiTitle, _imguiStatus, _imguiBody;

        private GUIStyle ImGuiStyle(int size)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size };
            return s;
        }

        private void OnGUI()
        {
            if (!_imgui || !_havePlayer || (ShowHud != null && !ShowHud.Value)) return;

            if (_white == null)
            {
                _white = new Texture2D(1, 1);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }
            if (_imguiBody == null)
            {
                _imguiTitle = ImGuiStyle(TitleFont);
                _imguiStatus = ImGuiStyle(StatusFont);
                _imguiBody = ImGuiStyle(BodyFont);
            }
            var hint = KeyHint();

            var top = (UnityEngine.Screen.height - PanelH) / 2f;   // centred vertically, as the canvas box is

            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(PanelX, top, PanelW, PanelH), _white);

            var title = Title();
            var status = Status();
            var body = Body();

            GUI.color = TitleColor();
            GUI.Label(new Rect(PanelX + Pad, top + TitleY, TextW, TitleH), title, _imguiTitle);
            GUI.color = new Color(0.75f, 0.8f, 0.85f);
            GUI.Label(new Rect(PanelX + Pad, top + StatusY, TextW, StatusH), status, _imguiStatus);
            GUI.color = WarnColor;
            // The same style as the link's line: the warning is the box's second line of small
            // type, and this path has no components to update, so it reads what it draws.
            GUI.Label(new Rect(PanelX + Pad, top + WarnY, TextW, WarnH), WarnLine(), _imguiStatus);
            GUI.color = Color.white;
            GUI.Label(new Rect(PanelX + Pad, top + BodyY, TextW, BodyH), body, _imguiBody);
            GUI.color = HintColor;
            // The status style, because the note is the same size as the link's line: it is the
            // small type on the box, and the two are read alike.
            GUI.Label(new Rect(PanelX + Pad, top + HintY, TextW, HintH), hint, _imguiStatus);
            GUI.color = Color.white;
            // The fallback has no text components to update, so it reads what it draws on each
            // repaint. IMGUI repaints every frame anyway, and this path exists only for a build
            // with no font asset.
        }

        // ---- building it --------------------------------------------------------------

        private void Build()
        {
            try
            {
                _root = new GameObject("TechDiscStatusHud");
                UnityEngine.Object.DontDestroyOnLoad(_root);
                var canvas = _root.AddComponent<Canvas>();
                canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1000;

                var font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font == null) throw new InvalidOperationException("no built-in font in this build");

                // The backing panel first, so the text sits on dark rather than on the scene,
                // and only on this box - the rest of the screen stays the game's.
                // pivot (0, 0.5) at anchor (0, 0.5) puts its left edge PanelX px from the
                // screen's left edge and its middle at the screen's height, whatever the
                // window is.
                _panelGo = new GameObject("panel");
                _panelGo.transform.SetParent(_root.transform, false);
                var backing = _panelGo.AddComponent<RawImage>();
                var tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                backing.texture = tex;
                backing.color = new Color(0f, 0f, 0f, 0.45f);
                var prt = backing.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0f, 0.5f);
                prt.anchorMax = new Vector2(0f, 0.5f);
                prt.pivot = new Vector2(0f, 0.5f);
                prt.anchoredPosition = new Vector2(PanelX, 0f);
                prt.sizeDelta = new Vector2(PanelW, PanelH);

                _title = MakeText("title", font, TitleFont, TitleColor(), TitleY, TitleH);
                _statusText = MakeText("link-status", font, StatusFont, new Color(0.75f, 0.8f, 0.85f), StatusY, StatusH);
                _warn = MakeText("hand-warning", font, StatusFont, WarnColor, WarnY, WarnH);
                _body = MakeText("numbers", font, BodyFont, Color.white, BodyY, BodyH);
                _hint = MakeText("sidestep-key-note", font, StatusFont, HintColor, HintY, HintH);

                Log("status HUD built (UGUI text with the build's own font: the Tech Disc as the " +
                    "source, the link's state, the arm and hand the game throws with, the physics " +
                    "engine the app is loaded with, the release angle and the throw's numbers with " +
                    "the distance the game scored, at " + BodyFont + " px, with the keys of the " +
                    "arrows and the side step under them, in a box on the left edge)");
            }
            catch (Exception e)
            {
                // IMGUI draws without any font asset; the same information, less pretty.
                _imgui = true;
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
                _title = _statusText = _body = _hint = _warn = null;
                _panelGo = null;
                Log($"the UGUI status HUD could not be built ({e.Message}); drawing it with IMGUI instead");
            }
        }

        /// <summary>
        /// A line of text inside the panel, measured down from the panel's top edge. The
        /// children are anchored to the panel rather than to the screen, so the box moves as
        /// one piece if its position ever changes.
        /// </summary>
        private Text MakeText(string name, Font font, int size, Color color, float yOffset, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_panelGo.transform, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            // Best Fit would resize the block when a line is long; a fixed size keeps the
            // panel's height honest, and the lines are checked to fit by tools\panel-test.cmd.
            t.resizeTextForBestFit = false;
            var rt = t.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(Pad, -yOffset);
            rt.sizeDelta = new Vector2(TextW, height);
            return t;
        }

        private static void Log(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogInfo(line);
        }
    }
}
