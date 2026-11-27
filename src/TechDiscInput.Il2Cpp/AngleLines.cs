// The launch angle, on the aiming view rather than only in words: a dash at the crosshairs at
// the 0-degree direction, so the game's target crosshairs can be read as an offset from level.
//
// The ask was the crosshairs in the middle of the screen with a mark under them for 0 degrees.
// The crosshairs point where the aim points; a mark along the level direction of that same aim
// is where a throw at 0 degrees would leave, so the gap between the crosshairs and that mark IS
// the launch angle: aim the mouse uphill and the dash drops below the crosshairs, hold a Tech
// Disc throw at +15 degrees and the disc leaves 15 degrees above where the dash says level is.
//
// Two dashes, both horizontal, both only while a shot is being lined up:
//
//   * the 0-degree dash, pale: the level direction of the aim the player is holding, projected
//     through the game's own camera. It is the horizon in the direction being thrown at, which
//     is what "the orientation of 0 degrees" means on a screen;
//   * the release dash, green, only when something is armed to write the launch angle: the
//     angle the disc would leave at if it were released this instant, which is the same number
//     the panel's angle line prints (StatusHud.ReleaseDeg) and the same vector the prefix tilts
//     (AngleProjection.WithElevation). With nothing armed it is not drawn at all, because then
//     the game throws its own angle and the crosshairs are already that dash.
//
// They are dashes, not bars: three characters of the label's own font wide, which is enough to
// read as a mark at the crosshairs and leaves the rest of the view to the game. A line across
// the middle of the screen was a band of pixels the game's view no longer had, and it was long
// enough to be mistaken for something the game drew.
//
// They belong to lining up, so they go when the disc goes: they are drawn while the player is
// in a state the game lets a disc be released from (LaunchState.LiningUp, the same two states
// TechDiscLink.ReleaseForTechDiscThrow will release into), and they are hidden from the moment
// the disc is thrown - InFlight, ThrowComplete, the camera following the flight - until the
// next lie puts the player back in that state. Nothing is aimed during a flight, and a 0-degree
// dash hanging over a flying disc is a mark about a shot nobody is making.
//
// Nothing is assumed about where the crosshairs sit or how the camera is pitched: both dashes
// are the game's camera projecting the game's own aim holder, so they land where the game's own
// view says level and the throw direction are, at any window size, FOV or camera angle. When
// the camera cannot be found, or the direction is behind it, neither dash is drawn - a mark
// drawn from a projection nobody checked would be a mark that lies.
//
// It is its own ScreenSpaceOverlay Canvas at sortingOrder 1001, above the status box, with two
// thin semi-transparent RawImages and a label each. The bottom-left corner and the game's own
// dial are untouched, and Debug.ShowAngleLines = false draws nothing - independently of
// Debug.ShowStatusHud, because they answer two different questions.

using BepInEx.Configuration;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace TechDiscInput
{
    /// <summary>
    /// The 0-degree reference dash at the crosshairs, and the dash of the angle the disc would
    /// leave at. It reads LaunchState and the panel's angle arithmetic; it writes nothing.
    /// </summary>
    public class AngleLines : MonoBehaviour
    {
        // Handed to the lines by TechDiscInputPlugin.Load. It reads it; it never writes.
        internal static ConfigEntry<bool> ShowLines;

        // Geometry. The mark at the crosshairs is a dash, not a line across the view: the gap
        // to the crosshairs is the thing being read, and three characters of the label's font
        // say "there is a level direction here" without taking the game's pixels away.
        private const float Thickness = 3f;
        private const int LabelFont = 12;
        // The dash is this many characters of that font wide. The build's font (LegacyRuntime,
        // Liberation Sans in all but name) sets a digit at 0.556 em, so a character is taken as
        // 0.6 of the font size: three of them at font 12 is ~22 px.
        private const float DashChars = 3f;
        private const float CharWidthEm = 0.6f;
        private const float DashWidth = DashChars * CharWidthEm * LabelFont;
        private const float LabelW = 120f;
        private const float LabelH = 18f;
        // Metres out along the direction it points at. Only the direction is projected - from
        // the camera's eye, where a direction appears on screen does not depend on how far along
        // it the point was taken - but the number has to be far enough out that the difference
        // between the camera's eye and the player's hand is not visible.
        private const float ProjDist = 100f;
        // A direction further back than this is not on the screen at all, and WorldToScreenPoint
        // would answer with a mirrored point rather than with "no".
        private const float FacingDot = 0.1f;

        private static readonly Color ZeroColor = new Color(0.88f, 0.92f, 0.96f, 0.8f);
        private static readonly Color ReleaseColor = new Color(0.2f, 1f, 0.45f, 0.9f);

        private static GameObject _root;
        private static bool _tried;
        private static RawImage _zeroLine, _releaseLine;
        private static Text _zeroLabel, _releaseLabel;
        private static Texture2D _white;

        public AngleLines(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            if (_root == null && !_tried) Build();
            if (_root == null) return;

            var aim = LaunchState.AimDirWorld;
            // Only while a shot is being lined up. Once the disc is thrown the player is in
            // flight, then at the next lie, and the aim on screen is not anyone's shot.
            var want = (ShowLines == null || ShowLines.Value) && LaunchState.LiningUp &&
                       !float.IsNaN(aim.x) && !float.IsNaN(aim.y) && !float.IsNaN(aim.z);
            var cam = want ? ViewCamera() : null;

            float zeroY = cam == null ? float.NaN : ScreenY(cam, LevelOf(aim));
            float releaseY = float.NaN;
            string releaseText = "";
            var release = StatusHud.ReleaseDeg();
            if (cam != null && !float.IsNaN(release))
            {
                releaseY = ScreenY(cam, TiltedTo(aim, release));
                releaseText = StatusHud.Deg(release) + "°";
            }

            Place(_zeroLine, _zeroLabel, zeroY, DashWidth, "0°");
            Place(_releaseLine, _releaseLabel, releaseY, DashWidth, releaseText);
        }

        // ---- where the lines go -------------------------------------------------------

        /// <summary>
        /// The camera the player is looking through. Camera.main is the gameplay camera; the
        /// walk over allCameras is for a build where that tag is not set, and it takes an
        /// enabled, active, perspective camera so a UI or orthographic camera is not mistaken
        /// for the view the throw is seen through.
        /// </summary>
        private static Camera ViewCamera()
        {
            var cam = Camera.main;
            if (Usable(cam)) return cam;

            var all = Camera.allCameras;
            if (all == null) return null;
            for (var i = 0; i < all.Length; i++)
                if (Usable(all[i])) return all[i];
            return null;
        }

        private static bool Usable(Camera cam)
        {
            return cam != null && cam.enabled && cam.gameObject != null &&
                   cam.gameObject.activeInHierarchy && !cam.orthographic;
        }

        /// <summary>The level direction of the aim being held: the same azimuth at 0 degrees.</summary>
        private static Vector3 LevelOf(Vector3 aim)
        {
            AngleProjection.Level(aim.x, aim.y, aim.z, out double x, out double y, out double z);
            return new Vector3((float)x, (float)y, (float)z);
        }

        /// <summary>The aim tilted to the angle the disc would leave at - the same tilt
        /// LaunchTuner puts on the vector the disc flies with.</summary>
        private static Vector3 TiltedTo(Vector3 aim, float deg)
        {
            AngleProjection.WithElevation(aim.x, aim.y, aim.z, deg, out double x, out double y, out double z);
            return new Vector3((float)x, (float)y, (float)z);
        }

        /// <summary>
        /// Where a direction appears on the screen, in Unity screen pixels from the bottom -
        /// or NaN when it cannot be answered. Projected from the camera's own eye, so what comes
        /// back is the horizon in that direction: where a level throw would go, at whatever FOV,
        /// pitch and window size the game is using.
        /// </summary>
        private static float ScreenY(Camera cam, Vector3 dir)
        {
            if (float.IsNaN(dir.x) || float.IsNaN(dir.y) || float.IsNaN(dir.z)) return float.NaN;
            var fwd = cam.transform.forward;
            if (float.IsNaN(fwd.x) || Vector3.Dot(dir, fwd) < FacingDot) return float.NaN;

            var p = cam.WorldToScreenPoint(cam.transform.position + dir * ProjDist);
            if (float.IsNaN(p.x) || float.IsNaN(p.y)) return float.NaN;
            return p.y;
        }

        /// <summary>
        /// Put one line, and its label, at a screen height. NaN hides it: a line the projection
        /// could not answer is not drawn rather than guessed at.
        /// </summary>
        private static void Place(RawImage line, Text label, float screenY, float width, string text)
        {
            if (line == null) return;

            var go = line.gameObject;
            if (float.IsNaN(screenY))
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }

            if (!go.activeSelf) go.SetActive(true);

            // The canvas is a ScreenSpaceOverlay one, so a child anchored at its centre sits
            // screen-width/2, screen-height/2 from the bottom-left: the offset from the middle
            // of the view is the screen height taken from the bottom, minus half the screen.
            var offset = screenY - UnityEngine.Screen.height * 0.5f;

            var rt = line.rectTransform;
            rt.sizeDelta = new Vector2(width, Thickness);
            rt.anchoredPosition = new Vector2(0f, offset);

            if (label != null)
            {
                // The label is a child of the line, so its anchor is the line's own rect: the
                // line's centre. Half a width plus a gap puts it past the line's right end,
                // and it moves with the line when the window is resized.
                var lr = label.rectTransform;
                lr.sizeDelta = new Vector2(LabelW, LabelH);
                lr.anchoredPosition = new Vector2(width * 0.5f + 8f, 0f);
                if (label.text != text) label.text = text;
            }
        }

        // ---- building it --------------------------------------------------------------

        private void Build()
        {
            _tried = true;
            try
            {
                _root = new GameObject("TechDiscAngleLines");
                UnityEngine.Object.DontDestroyOnLoad(_root);
                var canvas = _root.AddComponent<Canvas>();
                canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay;
                // Above the status box: a line that crosses it stays visible rather than
                // disappearing behind the panel's backing.
                canvas.sortingOrder = 1001;

                _white = new Texture2D(1, 1);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();

                // The labels need the build's font, the same one the status box reads. Without
                // it the lines are still drawn - it is the gap between them and the crosshairs
                // that carries the angle, and a missing font asset should not cost that.
                Font font = null;
                try { font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (Exception) { font = null; }

                _zeroLine = MakeLine("zero-line", ZeroColor);
                _zeroLabel = MakeLabel(_zeroLine, font, "0°", ZeroColor);
                _releaseLine = MakeLine("release-line", ReleaseColor);
                _releaseLabel = MakeLabel(_releaseLine, font, "", ReleaseColor);

                Log("angle lines built: a dash at the crosshairs marking 0 degrees, so the " +
                    "aim reads as an offset from level" +
                    (font == null ? " (no font in this build, so the lines carry no labels)" : "") +
                    "; the dash at the angle the disc leaves at appears when a launch angle is armed, " +
                    "and both show only while a shot is being lined up");
            }
            catch (Exception e)
            {
                Log($"the angle lines could not be built ({e.Message}); nothing is drawn on the aiming view");
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
                _zeroLine = _releaseLine = null;
                _zeroLabel = _releaseLabel = null;
                _white = null;
            }
        }

        private static RawImage MakeLine(string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var img = go.AddComponent<RawImage>();
            img.texture = _white;
            img.color = color;
            var rt = img.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, Thickness);
            go.SetActive(false);
            return img;
        }

        /// <summary>The label at the right end of a line, a child of it so one SetActive
        /// covers both. Null when this build has no font asset.</summary>
        private static Text MakeLabel(RawImage line, Font font, string text, Color color)
        {
            if (font == null) return null;

            var go = new GameObject("label");
            go.transform.SetParent(line.transform, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = LabelFont;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.resizeTextForBestFit = false;
            var rt = t.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(8f, 0f);   // moved to the line's right end on every frame
            rt.sizeDelta = new Vector2(LabelW, LabelH);
            t.text = text;
            return t;
        }

        private static void Log(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogInfo(line);
        }
    }
}
