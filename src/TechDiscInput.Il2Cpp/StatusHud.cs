// The on-screen status line: which throw source is in use, the launch angle compared to
// 0, and the Tech Disc throw that is registered - every input it gave the game.
//
// Three things the person asked for, all visible in the game rather than only in the log:
//
//   * which source is throwing - TECH DISC or IN GAME CONTROLS - named on screen, in a
//     colour, so there is no guessing whether the mod is driving the throw or not;
//   * the launch angle as a gauge whose neutral position IS 0: a tick marks 0 degrees,
//     a marker shows the game's own launch angle (the aim you set, which starts at 0),
//     and a second marker shows the angle the disc will actually leave at once the Tech
//     Disc's launch angle is added. Both numbers are printed beside it.
//   * the throw stats the Tech Disc sent, shown as soon as the throw is registered - not
//     only once a disc has flown with them. One line per input: what the Tech Disc
//     reported and what went onto the disc, so the panel says what the disc will leave
//     with while you stand on the tee. What a throw did not report, and what the mod does
//     not take from it, is said rather than left blank.
//
// It is UGUI (Canvas + Text + RawImage) built from code, because the game has no HUD slot
// a mod can fill and injected mouse input cannot reach its own UI. The legacy Text needs a
// font, which is taken from the build's built-in resources; if that font is not in the
// shipped build the HUD falls back to IMGUI (GUI.Label + GUI.DrawTexture), which needs no
// font asset at all. Which path it took is logged, so a blank HUD is diagnosable.
//
// Everything it prints is read from the config entries, from LaunchState and from
// TechDiscThrowState - it changes nothing. With Debug.ShowStatusHud = false the canvas is
// disabled and the mod draws nothing.

using BepInEx.Configuration;
using Dgm;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace TechDiscInput
{
    /// <summary>
    /// The launch angle of the throw the mod last released, and of the aim the player is
    /// pointing at now. The HUD reads it; LaunchTuner writes it at the release.
    /// </summary>
    internal static class LaunchState
    {
        /// The game's own launch angle input right now (the aim pitch). 0 = level. float.NaN when no player is in the scene.
        internal static float AimPitchDeg = float.NaN;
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
        internal static ConfigEntry<bool> TechOn;
        internal static ConfigEntry<bool> LaunchOn;
        /// Debug.LaunchOverrideInGameControls: the harness's permission to write while the
        /// source is IN GAME CONTROLS. It only moves what the gauge may say is armed; with it
        /// off and the source on the game's controls, nothing is armed and nothing is written.
        internal static ConfigEntry<bool> HarnessLaunch;
        internal static ConfigEntry<bool> ShowHud;
        internal static ConfigEntry<float> TechLaunchDeg;
        internal static ConfigEntry<bool> KeepCourseAngle;
        internal static ConfigEntry<string> LaunchMode;

        // Gauge geometry: the neutral position is 0 degrees, and the window is +-30 degrees.
        // Everything sits in a bottom-left panel: the game's own UI owns the top-left (the
        // hole card and the teepad markers) and the bottom-right (the shot telemetry), so the
        // panel goes where nothing else is, and it has its own dark backing so the text stays
        // readable over the 3D scene. It is tall enough for the throw stats as well as the
        // angle line: three stacked texts to the right of the gauge, the gauge column left.
        private const float GaugeHalfDeg = 30f;
        private const float GaugeHalfPx = 120f;
        private const float PanelX = 30f;
        private const float PanelY = 40f;
        private const float PanelW = 760f;
        // Tall enough for the throw stats as well as the angle line: the stats block is one
        // line per input - nine at most - and a Text clips to its rect, so the rect is sized
        // for the whole block rather than left to whatever the component defaults to.
        private const float PanelH = 340f;
        private const float GaugeY = PanelY + PanelH * 0.5f;   // the 0 degree line
        private const float GaugeX = PanelX + 30f;
        private const float MarkX = GaugeX + 30f;
        // The text column, clear of the gauge marks (the widest reaches MarkX + 12 + 22).
        private const float TextX = PanelX + 120f;
        private const float TitleY = PanelY + PanelH - 10f;
        private const float DetailY = PanelY + PanelH - 42f;
        private const float StatsY = PanelY + PanelH - 120f;
        private const float TextW = 630f;

        private static GameObject _root;
        private static Text _title, _detail, _stats;
        private static RectTransform _trackRt, _zeroRt, _gameRt, _totalRt;
        private static GameObject _gameGo, _totalGo;
        // Whether a hole is loaded right now: the panel says what is throwing a disc, so it
        // shows while one can be thrown and not in the menus.
        private static bool _havePlayer;
        private static bool _imgui;
        private static Texture2D _white;
        private static string _lastTitle = "", _lastDetail = "", _lastStats = "";
        // The stats block carries the throw's age, which moves on its own. Re-read it a few
        // times a second rather than every frame, so a registered throw does not rebuild the
        // text mesh for a number that changes once a second.
        private static float _nextStatsRead;

        public StatusHud(IntPtr ptr) : base(ptr) { }

        private void OnEnable()
        {
            if (_root == null) Build();
        }

        private void Update()
        {
            var title = Title();
            var detail = Detail();
            var stats = Stats();
            LiveAim();

            // Only while a hole is actually loaded. The panel sits bottom-left, which is
            // where the course cards' own labels are in the menus, and what it says only
            // matters when a disc is about to leave your hand.
            var show = (ShowHud == null || ShowHud.Value) && _havePlayer;
            if (_root != null) _root.SetActive(show);
            if (!show) return;

            if (title != _lastTitle || detail != _lastDetail)
            {
                _lastTitle = title;
                _lastDetail = detail;
                if (_title != null) _title.text = title;
                if (_detail != null) _detail.text = detail;
            }

            if (stats != _lastStats && Time.unscaledTime >= _nextStatsRead)
            {
                _nextStatsRead = Time.unscaledTime + 0.25f;
                _lastStats = stats;
                if (_stats != null) _stats.text = stats;
            }

            if (!_imgui) MoveGauge();
        }

        // ---- what is shown --------------------------------------------------------------

        /// <summary>The source line: named, in a colour, before anything else.</summary>
        private static string Title()
        {
            var on = TechOn != null && TechOn.Value;
            return on ? "THROWING WITH: TECH DISC" : "THROWING WITH: IN GAME CONTROLS";
        }

        private static bool AddMode() =>
            LaunchMode == null || !LaunchMode.Value.Trim().StartsWith("Replace", StringComparison.OrdinalIgnoreCase);

        private static string Detail()
        {
            var on = TechOn != null && TechOn.Value;
            var sb = new System.Text.StringBuilder();

            var gameShown = GameBaseDeg();
            var tech = ArmedTechDeg();
            float total = AddMode() ? gameShown + tech : tech;

            sb.Append("launch angle  game ");
            sb.Append(float.IsNaN(gameShown) ? "?" : gameShown.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture));
            sb.Append("°  tech disc ");
            sb.Append(float.IsNaN(tech) ? "not armed" : tech.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture) + "°");
            sb.Append("  -> ");
            if (float.IsNaN(tech))
                sb.Append("throwing at the game's own angle");
            else
            {
                sb.Append("throwing at ");
                sb.Append(float.IsNaN(total) ? "?" : total.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture));
                sb.Append("°");
            }
            sb.Append("   (the white tick is 0°)\n");

            if (on)
                sb.Append(TechDiscLink.HudStatus());
            else
                sb.Append("the mod changes nothing: your swing gives the game its own speed, spin, hyzer, nose and angle");

            if (!float.IsNaN(LaunchState.TotalDeg))
                sb.Append($"\nlast disc: {LaunchState.Source} at {LaunchState.TotalDeg:+0.0;-0.0;0.0}°");

            return sb.ToString();
        }

        /// <summary>
        /// The throw stats the Tech Disc registered - every input the game takes from it -
        /// printed by TechDiscThrowState.PanelBlock, which is where those lines are written
        /// and where tools\panel-test.cmd checks them. They show as soon as the throw is
        /// registered, before any disc has flown with them, because the question on the tee
        /// is "what will this disc leave with", not "what flew last".
        /// </summary>
        private static string Stats()
        {
            if (TechOn == null || !TechOn.Value) return "";

            var age = TechDiscThrowState.HasTime && ServerClock.HasAnchor
                ? TechDiscLink.AgeText(Math.Round(ServerClock.AgeSec(TechDiscThrowState.ThrowTimeMs)))
                : null;

            return TechDiscThrowState.PanelBlock(
                TechDiscLink.AutoThrow != null && TechDiscLink.AutoThrow.Value,
                age,
                LaunchState.ThrownThrowId != null && LaunchState.ThrownThrowId == TechDiscThrowState.ThrowId);
        }

        /// <summary>
        /// The angle the Tech Disc's launchAngle is added to: the aim pitch the mouse sets
        /// (0 = level, because the hole's own tilt is dropped unless KeepCourseLaunchAngle
        /// asks for it). This is the same base LaunchTuner throws at, so the number on the
        /// line and the mark on the gauge are the one number - the only difference would
        /// otherwise be the hole's tilt, which is about 5 degrees on Canon Park 1.
        /// NaN when no player is in the scene, printed and drawn as "?".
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
        /// NaN when nothing is armed - which the HUD prints as "not armed" rather than as 0,
        /// because 0 is a real angle someone could throw. With the throw source on IN GAME
        /// CONTROLS nothing is ever armed here, which is the panel saying the game throws its
        /// own angle.
        /// </summary>
        private static float ArmedTechDeg()
        {
            var techOn = TechOn != null && TechOn.Value;
            var harness = HarnessLaunch != null && HarnessLaunch.Value;
            var tuneOn = LaunchOn != null && LaunchOn.Value;
            // The two putt arguments are false: the gauge says what a throw would go to, and
            // whether the next swing is a putt is only known when the disc leaves.
            if (!LaunchOverride.Writes(techOn, harness, tuneOn, false, false)) return float.NaN;
            var deg = LaunchOverride.Effective(LaunchOverride.LaunchAngle,
                                               tuneOn && TechLaunchDeg != null ? TechLaunchDeg.Value : LaunchOverride.Unset);
            return deg == LaunchOverride.Unset ? float.NaN : deg;
        }

        /// <summary>
        /// The aim pitch the player is holding right now, from the game's own aim holder.
        /// Its euler x wraps at 360, so a downward aim reads as 350 and is reported as -10.
        /// </summary>
        private static void LiveAim()
        {
            try
            {
                var p = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                _havePlayer = p != null;
                if (p == null) { LaunchState.AimPitchDeg = float.NaN; return; }
                var a = p.GetAimUpAngle();
                if (a > 180f) a -= 360f;
                LaunchState.AimPitchDeg = a;
            }
            catch (Exception e)
            {
                Log($"the aim angle could not be read ({e.Message}); the gauge shows the last throw's angle");
                LaunchState.AimPitchDeg = float.NaN;
            }
        }

        private static float PixelOf(float deg)
        {
            var k = Mathf.Clamp(deg, -GaugeHalfDeg, GaugeHalfDeg) / GaugeHalfDeg;
            return k * GaugeHalfPx;
        }

        private static void MoveGauge()
        {
            if (_trackRt == null) return;
            var game = GameBaseDeg();
            var tech = ArmedTechDeg();
            var total = float.IsNaN(game) ? float.NaN : (AddMode() ? game + tech : tech);

            if (_gameRt != null)
            {
                var show = !float.IsNaN(game);
                if (_gameGo != null) _gameGo.SetActive(show);
                if (show) _gameRt.anchoredPosition = new Vector2(MarkX, GaugeY + PixelOf(game));
            }
            if (_totalRt != null)
            {
                var show = !float.IsNaN(total);
                if (_totalGo != null) _totalGo.SetActive(show);
                if (show) _totalRt.anchoredPosition = new Vector2(MarkX + 12f, GaugeY + PixelOf(total));
            }
        }

        // IMGUI fallback: no font asset, no UGUI. Used when the built-in font is not in
        // this build, which is the only way this HUD can fail to be built.
        private void OnGUI()
        {
            if (!_imgui || !_havePlayer || (ShowHud != null && !ShowHud.Value)) return;
            var title = Title();
            var detail = Detail();
            if (title != _lastTitle || detail != _lastDetail)
            {
                _lastTitle = title;
                _lastDetail = detail;
            }
            GUI.color = (TechOn != null && TechOn.Value) ? new Color(0.2f, 1f, 0.45f) : new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(TextX, UnityEngine.Screen.height - TitleY, TextW, 28), title);
            GUI.color = Color.white;
            GUI.Label(new Rect(TextX, UnityEngine.Screen.height - DetailY, TextW, 80), detail);
            // The throw stats, in the same pale blue the UGUI panel uses. Update() keeps
            // _lastStats current at four reads a second, which is more than enough for a
            // number that moves once a second.
            GUI.color = new Color(0.8f, 0.92f, 1f);
            GUI.Label(new Rect(TextX, UnityEngine.Screen.height - StatsY, TextW, 190), _lastStats);
            GUI.color = Color.white;

            if (_white == null)
            {
                _white = new Texture2D(1, 1);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }
            var mid = UnityEngine.Screen.height - GaugeY;
            GUI.color = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            GUI.DrawTexture(new Rect(GaugeX - 5, mid - GaugeHalfPx, 10, GaugeHalfPx * 2), _white);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(GaugeX - 24, mid - 1, 48, 2), _white);      // the 0 degree tick

            var game = GameBaseDeg();
            var tech = ArmedTechDeg();
            if (!float.IsNaN(game))
            {
                GUI.color = new Color(0.4f, 0.8f, 1f);
                GUI.DrawTexture(new Rect(GaugeX - 18, mid - PixelOf(game) - 2, 36, 3), _white);
            }
            if (!float.IsNaN(tech) && !float.IsNaN(game))
            {
                GUI.color = new Color(1f, 0.85f, 0.2f);
                GUI.DrawTexture(new Rect(GaugeX - 22, mid - PixelOf(AddMode() ? game + tech : tech) - 2, 44, 4), _white);
            }
            GUI.color = Color.white;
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

                // The backing panel first, so the text sits on dark rather than on the scene.
                // pivot (0,0) means anchoredPosition is the panel's own lower-left corner.
                MakeBar("panel", new Color(0f, 0f, 0f, 0.5f), PanelX, PanelW, PanelH,
                        new Vector2(0, 0), PanelY);

                _title = MakeText("title", font, 21, new Color(0.2f, 1f, 0.45f), TextAnchor.UpperLeft,
                                  new Vector2(TextX, TitleY), new Vector2(TextW, 28));
                _detail = MakeText("detail", font, 13, Color.white, TextAnchor.UpperLeft,
                                   new Vector2(TextX, DetailY), new Vector2(TextW, 80));
                // The throw stats, in pale blue: what the Tech Disc reported and what the
                // game took from it, one line per input.
                _stats = MakeText("tech-disc-stats", font, 13, new Color(0.8f, 0.92f, 1f), TextAnchor.UpperLeft,
                                  new Vector2(TextX, StatsY), new Vector2(TextW, 190));

                _trackRt = MakeBar("track", new Color(0.55f, 0.55f, 0.55f, 0.8f), GaugeX, 10, GaugeHalfPx * 2,
                                   new Vector2(0.5f, 0.5f), GaugeY);
                _zeroRt = MakeBar("zero-tick", Color.white, MarkX, 48, 2, new Vector2(0.5f, 0.5f), GaugeY);
                _gameRt = MakeBar("game-angle", new Color(0.4f, 0.8f, 1f, 0.95f), MarkX, 36, 3, out _gameGo);
                _totalRt = MakeBar("total-angle", new Color(1f, 0.85f, 0.2f, 0.95f), MarkX + 12, 44, 4, out _totalGo);

                Log("status HUD built (UGUI text with the build's own font, gauge neutral at 0°, throw stats block)");
            }
            catch (Exception e)
            {
                // IMGUI draws without any font asset; the same information, less pretty.
                _imgui = true;
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
                Log($"the UGUI status HUD could not be built ({e.Message}); drawing it with IMGUI instead");
            }
        }

        private Text MakeText(string name, Font font, int size, Color color, TextAnchor anchor,
                              Vector2 pos, Vector2 size2)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            var rt = t.GetComponent<RectTransform>();
            // anchored to the bottom-left corner and measured up from it, so the panel stays
            // put whatever the window's height is
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size2;
            return t;
        }

        private RectTransform MakeBar(string name, Color color, float x, float w, float h) =>
            MakeBar(name, color, x, w, h, new Vector2(0.5f, 0.5f), 0f, out _);

        private RectTransform MakeBar(string name, Color color, float x, float w, float h, Vector2 pivot, float y) =>
            MakeBar(name, color, x, w, h, pivot, y, out _);

        private RectTransform MakeBar(string name, Color color, float x, float w, float h, out GameObject goOut) =>
            MakeBar(name, color, x, w, h, new Vector2(0.5f, 0.5f), 0f, out goOut);

        private RectTransform MakeBar(string name, Color color, float x, float w, float h, Vector2 pivot, float y, out GameObject goOut)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            goOut = go;
            var img = go.AddComponent<RawImage>();
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            img.texture = tex;
            img.color = color;
            var rt = img.GetComponent<RectTransform>();
            // the same corner as the text: everything in the panel is measured from the
            // bottom-left of the screen
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0, 0);
            rt.pivot = pivot;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static void Log(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogInfo(line);
        }
    }
}
