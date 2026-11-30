// The direction arithmetic behind the launch angle: what elevation a vector carries, the
// same aim tilted to a given elevation, the level (0 degrees) direction of that aim, and how
// far one azimuth is turned from another.
//
// It is doubles only, with no Unity types, for two reasons. The shipped build is IL2CPP and
// its Il2CppInterop proxies are thin, so the trigonometry goes through System.Math rather than
// Mathf (Mathf.Deg2Rad is not in the proxy at all). And `tools\panel-test.cmd` compiles this
// file, so the arithmetic the throw and the on-screen 0-degree line both use is checked
// without the game.
//
// That sharing is the point. `LaunchTuner.WithElevation` tilts the vector a disc flies with,
// and `AngleLines` draws the level twin of that same vector on screen. Both call here, so the
// line on the screen cannot describe a different angle from the one the physics received - the
// same rule the panel's angle line follows (StatusHud.ReleaseDeg).
//
// The convention is the game's: elevation is `Throw.direction.y` read as an angle above the
// horizontal, up positive, with the horizontal aim kept (aim pitch + the hole's tilt is what
// the game builds, and the Tech Disc's launchAngle is added on top of it unless
// Launch.LaunchAngleMode is Replace).

using System;

namespace TechDiscInput
{
    /// <summary>
    /// Elevation as the game carries it: inside a direction vector, with the horizontal aim
    /// kept and the vector tilted.
    /// </summary>
    internal static class AngleProjection
    {
        private const double Deg2Rad = Math.PI / 180.0;
        private const double Rad2Deg = 180.0 / Math.PI;

        /// A vector this short carries no direction; the aim azimuth is taken from +z instead.
        private const double FlatEpsilon = 1e-8;
        private const double ZeroEpsilon = 1e-6;

        /// <summary>
        /// The angle above the horizontal a vector points at, in degrees, up positive.
        /// NaN for a vector with no length - a caller prints that as "unknown" rather than
        /// as 0, because 0 is an angle someone can throw.
        /// </summary>
        internal static double ElevationDeg(double x, double y, double z)
        {
            var m = Math.Sqrt(x * x + y * y + z * z);
            if (m < ZeroEpsilon) return double.NaN;
            var s = y / m;
            if (s > 1.0) s = 1.0;
            if (s < -1.0) s = -1.0;
            return Math.Asin(s) * Rad2Deg;
        }

        /// <summary>
        /// The same horizontal aim, tilted to <paramref name="deg"/> above the horizontal, as
        /// a unit vector: the azimuth is what survives, the elevation is what is replaced.
        /// A degenerate aim (straight up or down, or no vector at all) takes +z as its aim,
        /// which is what the game's own aim holder is when nothing is pointed anywhere.
        /// </summary>
        internal static void WithElevation(double x, double y, double z, double deg,
                                          out double ox, out double oy, out double oz)
        {
            var hx = x;
            var hz = z;
            var hm = Math.Sqrt(hx * hx + hz * hz);
            if (hm < FlatEpsilon)
            {
                hx = 0.0;
                hz = 1.0;
                hm = 1.0;
            }
            else
            {
                hx /= hm;
                hz /= hm;
            }

            var r = deg * Deg2Rad;
            var c = Math.Cos(r);
            var s = Math.Sin(r);
            ox = hx * c;
            oy = s;
            oz = hz * c;
        }

        /// <summary>
        /// The 0-degree direction of the same aim: level, whatever the aim is pitched at.
        /// This is what the line on the screen is drawn along.
        /// </summary>
        internal static void Level(double x, double y, double z,
                                  out double ox, out double oy, out double oz)
        {
            WithElevation(x, y, z, 0.0, out ox, out oy, out oz);
        }

        /// <summary>The azimuth of a direction, in degrees, so a check can say the aim did not
        /// turn when its elevation was replaced. NaN when the direction has no horizontal part.
        /// It grows toward the right - the aim's right, the way `Rotate(up, +deg)` turns it -
        /// which is what makes a positive turn a turn right wherever a turn is reported.</summary>
        internal static double AzimuthDeg(double x, double y, double z)
        {
            if (Math.Sqrt(x * x + z * z) < FlatEpsilon) return double.NaN;
            return Math.Atan2(x, z) * Rad2Deg;
        }

        /// <summary>
        /// How far one azimuth is turned from another, in degrees, wrapped to +-180 so a turn
        /// through north says 2 degrees rather than -358. Positive is a turn right, whatever
        /// way round the compass the hole happens to face. NaN when either azimuth is unknown,
        /// which is what keeps an unread aim from being reported as a turn of 0.
        /// </summary>
        internal static double TurnDeg(double fromAzimuth, double toAzimuth)
        {
            if (double.IsNaN(fromAzimuth) || double.IsNaN(toAzimuth)) return double.NaN;
            var d = toAzimuth - fromAzimuth;
            while (d > 180.0) d -= 360.0;
            while (d < -180.0) d += 360.0;
            return d;
        }
    }
}
