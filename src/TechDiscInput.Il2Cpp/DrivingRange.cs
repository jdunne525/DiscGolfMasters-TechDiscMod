// The driving range: a course that is one huge flat field, with no wind, for testing the
// flight engines on.
//
// Every physics tune in this repo is measured against a flight that has nothing in it but the
// disc and the air: the tuned engine (`TechDisc.TunedFlight`), the simple tune
// (`SimpleTunedBaseGame`), the simulated path (`TechDiscNoWind`, `TechDiscWithWind`) and the
// wind terms (`WindDrift.cs`) are all compared with a TechDisc flight whose ground is a flat
// plane at a still-air release. On a real hole none of that can be read cleanly: Canon Park's
// fairway tilts, Minoka Springs' fairway is open but wooded at the edges, every hole's wind
// gusts and swings 53 degrees (plans\game-physics-vs-techdisc.md's R4), and a throw that meets a
// trunk or a branch is discarded by `FlightRecorder` rather than measured. `Debug.NoWind` takes
// the air away and nothing else; the terrain, the trees and the out-of-bounds lines stay in the
// flight, which is why analysis\flight-comparison\flight-comparison-report.md says the game's
// carry repeats to centimetres on level ground and 2.89 m elsewhere.
//
// So this file is a course of one field: flat ground at one height, nothing standing on it, no
// air moving in it, and no boundary a disc can be out of. It is what the tune tests are thrown
// on, and the numbers in it are the whole of the course, so the panel and the checks read the
// same course the game builds.
//
// The decisions the task left open, and what this file settled on:
//
//   * The field is built in a course scene the shipped build already has, not in a scene of its
//     own. A new scene cannot be added to a shipped IL2CPP build from outside Unity - the scene
//     list is in `globalgamemanagers` and this build ships three course scenes
//     (`Canon_Park`, `MapleHill_Unified`, `Nothern Pine`, read out of that file). So the range
//     borrows one scene's hole - its tee pad, its basket, its par - and replaces everything
//     about the ground and everything standing on it. `BuiltInCourseScenes` is that list in the
//     order a range wants them: Canon Park first, because that is the scene this repo has
//     measured loading in the offline solo game.
//   * Perfectly flat means one height, not a flattened hillside. The height is the ground under
//     the tee pad (`DrivingRangeWorld` reads it with a raycast, because `Terrain.SampleHeight`
//     is the seam this course patches and a height read from it after the patch would be the
//     patch's own answer). The course's own terrain is switched off as ground and as paint, and
//     a plane of `FieldSpanM` metres across is put in its place at that height. The game's three
//     reads of the ground - `Terrain.SampleHeight`, `TerrainData.GetInterpolatedHeight` and the
//     surface texture `SurfaceMapper.GetMainTexture` - are answered with that one height and one
//     texture, so a disc's grounding, its resting lie and its roll cannot disagree with the
//     plane it is actually flying over. One texture is the point: a fairway that is rough where
//     the disc lands would make a roll differ by where it landed, which is a physics difference
//     nobody put in the tune.
//   * No wind is the course's own weather, not a patch. The range's `CourseCondition` says
//     `windSpeed = 0`, so the game's aerodynamics are handed calm air by the hole itself and a
//     telemetry row reads `wind_course: Calm 0.0 m/s`. `Debug.NoWind` and `Debug.WindOverride`
//     stay exactly the switches they are: a tune test that wants a headwind still names one and
//     gets it at the range, which is why the calm is not a fifth wind patch in front of
//     `GetWindAtPos`.
//   * Nothing is out of bounds, because a field has no edge that matters. `FieldSpanM` is 2 km
//     across - a 70 mph drive carries about 150 m and rolls further, so a disc that leaves the
//     course's own terrain lands on the field, not on nothing - and the out-of-bounds checks are
//     answered "inside" so a throw is never penalized for the field's boundary.
//   * Nothing stands on the field. Terrain trees and ground detail are cleared, and every object
//     on a vegetation, obstacle or water layer is switched off. The basket and chains are NOT in
//     that list: the hole still has to be completable, and the target is what a driving range
//     throws at. A throw that hits the basket is still discarded as a data point by
//     `FlightRecorder`, which is the honest reading of that row either way.
//   * The course is offered, not forced. `TechDisc.DrivingRangeCourse` puts the card in the
//     game's course lists and off is the game exactly as installed; `Debug.DrivingRangeOnHole`
//     is the harness's version of the same field on whatever hole is loaded, for a run that
//     cannot reach the card (the offline solo front end is the game's own, and this mod can only
//     ask it for a card, not insist).

using System;

namespace TechDiscInput
{
    /// The driving range course, as numbers and words only. Everything here is readable by the
    /// control panel and by the checks without Unity in the process, the way `FlightRule.cs`
    /// states the engine rule; `DrivingRangeWorld.cs` is the half that puts it into a scene.
    internal static class DrivingRange
    {
        // ---- the course's identity ----

        /// CourseLayout.CourseID has 10..80 for the eight shipped courses. 90 is the value this
        /// course carries, which no shipped layout holds, and is cast to the enum by the world
        /// half rather than being a name this file can write.
        internal const int CourseIdValue = 90;

        /// What the card and the course line say.
        internal const string DisplayName = "Driving Range";
        internal const string LayoutDisplayName = "Driving Range";
        internal const string SoloCourseName = "Driving Range";

        /// The two ids this course is known by. A hand-edited config or a look-up matches on
        /// these, so they are lower-case ASCII with no spaces.
        internal const string LayoutId = "driving_range";
        internal const string SoloCourseId = "driving_range";
        internal const string ConditionId = "driving_range_calm";

        /// The weather the course ships with: no air moving. `conditionName` is what the HUD's
        /// wind label reads, `windSpeedName` is the name the condition's own wind speed maps to.
        internal const string ConditionName = "Calm";
        internal const string ConditionWindName = "No Wind";
        internal const float ConditionWindSpeed = 0f;
        internal const string ConditionDescriptor =
            "The driving range has no air moving in it: windSpeed 0 means the game's aerodynamics " +
            "are handed calm air by the hole itself, so a throw repeated at the tee repeats and a " +
            "flight can be compared with a simulation that has no wind in it. Debug.NoWind and " +
            "Debug.WindOverride are untouched by this course - a run that wants a wind at the " +
            "range names one and gets it.";
        internal const string Description =
            "One huge flat field, nothing on it, no wind. The course the flight engines are " +
            "tested on: the game's own aerodynamics, the tuned engine, the simple tune or a " +
            "TechDisc path, flown over ground at one height and air that does not move.";

        /// The hole the range plays is the borrowed scene's own - par and distance are that
        /// hole's, so they are not numbers this file invents. These two are the course's display
        /// numbers only, and they say what the field is rather than what a scorecard says.
        internal const int CoursePar = 3;
        internal const int CourseLengthM = 200;
        internal const int Difficulty = 1;
        internal const float ScratchScore = 3f;
        internal const float PointsPerThrow = 9f;

        // ---- the field ----

        /// Side of the flat square the field is, in metres. Chosen so that no throw the game
        /// makes can reach its edge: the longest drive in this repo's rows is about 250 m of
        /// carry plus a roll, and the field is 2 km across centred on the tee.
        internal const float FieldSpanM = 2000f;

        /// Unity's Plane primitive is 10 m across at scale 1, which is what the world half
        /// multiplies to cover FieldSpanM.
        internal const float PlanePrimitiveM = 10f;

        /// The layer the field is on. `Terrain` is the layer the game's own ground checks read:
        /// `DiscBehaviour.GroundAction` and the player's footing raycast both ask for it, and
        /// `FlightRecorder` counts a touch of it as a landing rather than a hit worth discarding.
        internal const string GroundLayerName = "Terrain";

        /// The field's paint. URP Lit is what this build's materials use; `Standard` is the
        /// fallback if the shader was not carried into the build, and the plane keeps whatever
        /// material Unity gave the primitive if neither is there.
        internal const string GroundShader = "Universal Render Pipeline/Lit";
        internal const string GroundShaderFallback = "Standard";

        /// Fairway green, so the field reads as a field and not as a white sheet.
        internal const float FieldR = 0.24f;
        internal const float FieldG = 0.42f;
        internal const float FieldB = 0.21f;

        /// The layers whose objects are switched off, so the field has nothing on it. `Terrain`
        /// is deliberately absent - that is the ground. `Chains` and `Basket` are absent too:
        /// the hole needs its target. Anything a shipped course uses that is not named here is
        /// left standing, and the world half says which of these names the build does not have.
        internal static readonly string[] LayersCleared =
        {
            "TerrainTrees", "TerrainTree", "Trees", "Tree", "Foliage", "Grass",
            "Obstacles", "Obstacle", "Water", "WaterHazard", "Hazard",
        };

        /// The three course scenes this build can load, read out of the shipped
        /// `globalgamemanagers` (`Assets/_DLC/Courses/Canon Park/Canon_Park.unity`,
        /// `Assets/_DLC/Courses/MapleHill/MapleHill_Unified.unity`,
        /// `Assets/_DLC/Courses/Northern Pine/Nothern Pine.unity` - the last name is the game's
        /// own spelling). In the order a range wants them: Canon Park first, because that is the
        /// scene a measurement run of this repo reached in the offline solo game, and its hole 1
        /// is the tee every flight comparison row was thrown from.
        internal static readonly string[] BuiltInCourseScenes =
        {
            "Canon_Park", "MapleHill_Unified", "Nothern Pine",
        };

        // ---- the arithmetic of the field ----

        /// Scale a Plane primitive needs to cover `spanM` metres.
        internal static float PlaneScaleFor(float spanM)
        {
            return spanM <= 0f ? 0f : spanM / PlanePrimitiveM;
        }

        /// The height a `TerrainData` reports for a flat field at world height `flatY`, as the
        /// 0..1 value a heightmap answers. A terrain outside the field's range answers 0 rather
        /// than a negative, which is what a heightmap holds anyway.
        internal static float NormalizedHeightFor(float flatY, float terrainPivotY, float terrainSizeY)
        {
            if (terrainSizeY <= 0f) return 0f;
            float h = (flatY - terrainPivotY) / terrainSizeY;
            if (float.IsNaN(h) || float.IsInfinity(h)) return 0f;
            return h < 0f ? 0f : (h > 1f ? 1f : h);
        }

        /// Whether a height is usable as the field's height. NaN and infinity are not heights: a
        /// raycast that hit nothing and a `SampleHeight` of an unloaded heightmap both answer
        /// those, and the field would be built at a height nothing can stand on.
        internal static bool IsUsableHeight(float y)
        {
            return !float.IsNaN(y) && !float.IsInfinity(y);
        }

        /// The field's height, from the readings the world half has: the ground under the tee
        /// first (so the pad the disc is thrown from sits on the field), then the ground under
        /// the basket, then the terrain's own pivot. The first usable one wins.
        internal static float PickFieldHeight(float groundUnderTee, float groundUnderBasket, float terrainPivotY)
        {
            if (IsUsableHeight(groundUnderTee)) return groundUnderTee;
            if (IsUsableHeight(groundUnderBasket)) return groundUnderBasket;
            return IsUsableHeight(terrainPivotY) ? terrainPivotY : 0f;
        }

        // ---- what counts as this course ----

        /// Whether a layout is the driving range. The id is the answer; a layout somebody made
        /// by hand with the range's name is accepted too, because the world half looks at the
        /// layout the round loaded rather than at the one it built.
        internal static bool IsRangeLayout(string layoutId, string displayName)
        {
            if (Matches(layoutId, LayoutId)) return true;
            return Matches(displayName, DisplayName);
        }

        /// Whether a solo course's id and name are this course's. The solo list keys a course by
        /// `courseId` and shows it by `name`, and this course writes the same two words into both,
        /// so the loose match that recognises a layout recognises a course too.
        internal static bool IsRangeCourse(string courseId, string name)
        {
            return IsRangeLayout(courseId, name);
        }

        /// Whether a condition is the range's calm one. The id is the answer; any condition that
        /// says 0 m/s is calm enough to be called the range's weather, which is what the world
        /// half asks when it reads the condition a round came in with.
        internal static bool IsCalmCondition(string conditionId, float windSpeed)
        {
            if (Matches(conditionId, ConditionId)) return true;
            return windSpeed <= 0f;
        }

        // ---- what the game says the round is playing ----

        /// What the game says a round is playing, read from every place it says so.
        ///
        /// Asking one place is not enough, and asking only one is what made a picked card load the
        /// course it borrowed:
        ///
        ///   * `RoundProperties.layout` is a layout only when the game chose to hand one on. The
        ///     solo front end builds a round out of a `SoloCourse` and can leave it empty, and an
        ///     empty answer falls back to `CourseManager.layoutToPlay`, which is the layout the
        ///     gameplay scene was authored with - the borrowed course, whatever was picked;
        ///   * `OfflineRoundManager.selectedCourseLayout` is the layout an offline round was
        ///     constructed with;
        ///   * `SoloRoundManager.selectedCourse` is the solo course a solo round was constructed
        ///     with, which is the entry this mod added to the solo list when its card was picked;
        ///   * the course-introduction screen carries the layout of the card that was chosen, and
        ///     it is that screen which loads the hole's scene;
        ///   * the condition a round carries is this course's own calm asset only when the round
        ///     came from this course's card.
        ///
        /// So the range is the course being played when any of them names it. `Explain` says what
        /// each one answered: when the field is not built, the reason has to be in the log rather
        /// than absent from it, which is the difference between "the driving range doesn't work"
        /// and "the driving range didn't work because the round said X".
        internal struct CourseReadings
        {
            /// The scene the loaded hole is in.
            internal string Scene = "";
            /// `RoundProperties.layout`, as a person reads it.
            internal string RoundLayout = "";
            /// `OfflineRoundManager.selectedCourseLayout`, when the round is an offline one.
            internal string OfflineLayout = "";
            /// `SoloRoundManager.selectedCourse`, when the round is a solo one.
            internal string SoloCourse = "";
            /// `CourseManager.layoutToPlay` - what the scene was authored to play.
            internal string LayoutToPlay = "";
            /// The layout the course-introduction screen last showed while it was up.
            internal string CourseIntro = "";
            /// The weather the round carries.
            internal string Condition = "";
            /// The round manager the game built, by its own name: `SoloRoundManager`,
            /// `OfflineRoundManager`, `HotseatRoundManager`. Said because which one it is decides
            /// which of the readings below can hold anything at all, and because no round at all
            /// is an answer worth seeing.
            internal string RoundKind = "";
            /// Whether a `CourseManager` was found in the loaded scene - the object the calm
            /// weather is loaded onto, so a field cannot be built without it.
            internal bool ManagerFound;

            internal bool RoundLayoutIsRange;
            internal bool OfflineLayoutIsRange;
            internal bool SoloCourseIsRange;
            internal bool LayoutToPlayIsRange;
            internal bool CourseIntroIsRange;
            /// The round's condition is the calm asset this course ships with.
            internal bool ConditionIsCalm;

            /// Every place answers `nothing` until the world half fills one in. A struct written
            /// with initializers needs its own constructor, and a reading nobody filled is the
            /// empty one rather than a null that a log line would print as a blank.
            public CourseReadings()
            {
                Scene = "";
                RoundLayout = "";
                OfflineLayout = "";
                SoloCourse = "";
                LayoutToPlay = "";
                CourseIntro = "";
                Condition = "";
                RoundKind = "";
                ManagerFound = false;
                RoundLayoutIsRange = false;
                OfflineLayoutIsRange = false;
                SoloCourseIsRange = false;
                LayoutToPlayIsRange = false;
                CourseIntroIsRange = false;
                ConditionIsCalm = false;
            }

            /// None of these is the whole answer on its own, so one naming the range is enough.
            internal bool SaysRange
            {
                get
                {
                    return RoundLayoutIsRange || OfflineLayoutIsRange || SoloCourseIsRange ||
                           LayoutToPlayIsRange || CourseIntroIsRange || ConditionIsCalm;
                }
            }

            /// Which readings named the range, for the line that says the field is being built.
            internal string NamedBy()
            {
                var s = "";
                if (RoundLayoutIsRange) s = Add(s, "the round's own layout");
                if (OfflineLayoutIsRange) s = Add(s, "the offline round's layout");
                if (SoloCourseIsRange) s = Add(s, "the solo course the round was built from");
                if (LayoutToPlayIsRange) s = Add(s, "the layout the game is set to play");
                if (CourseIntroIsRange) s = Add(s, "the course screen that loaded this hole");
                if (ConditionIsCalm) s = Add(s, "the round's calm weather");
                return s.Length == 0 ? "nothing" : s;
            }

            /// What each reading answered, in the order they are asked, saying `nothing` where it
            /// answered nothing. This is the line a person reads when the field did not appear.
            internal string Explain()
            {
                return "scene " + Or(Scene) +
                       "; the round's own layout " + Or(RoundLayout) +
                       "; the offline round's layout " + Or(OfflineLayout) +
                       "; the solo course " + Or(SoloCourse) +
                       "; the layout the game is set to play " + Or(LayoutToPlay) +
                       "; the course screen " + Or(CourseIntro) +
                       "; the round's weather " + Or(Condition) +
                       "; the round is " + Or(RoundKind) +
                       "; the course manager " + (ManagerFound ? "in the scene" : "none");
            }

            /// The same readings for a hole whose round could not be read at all.
            internal static CourseReadings Nothing(string sceneName)
            {
                var r = new CourseReadings();
                r.Scene = sceneName;
                return r;
            }

            private static string Add(string s, string part) => s.Length == 0 ? part : s + ", " + part;

            private static string Or(string s) => string.IsNullOrEmpty(s) ? "nothing" : s;
        }

        /// Whether a layout is the base the range borrows its scene from: what
        /// `TechDisc.DrivingRangeBaseLayout` names, matched loosely so `Canon`, `canon_bronze`
        /// and `Canon_Bronze_CourseLayout.asset` all name the same layout. Either side can be the
        /// longer half - a key names a layout by part of its id, and an id names a key written as
        /// the card reads it - but a name under three characters is refused, because one letter is
        /// inside every layout in the list and would pick a course nobody asked for.
        internal static bool BaseMatches(string wanted, string candidate)
        {
            if (string.IsNullOrWhiteSpace(wanted) || string.IsNullOrWhiteSpace(candidate)) return false;
            var w = Wanted(wanted);
            var c = Normalize(candidate);
            if (w.Length < 3 || c.Length == 0) return false;
            return Contains(c, w) || Contains(w, c);
        }

        /// Which of the loaded layouts the range borrows: the one the key names where it names
        /// one, otherwise the first whose scene this build can load - and otherwise the first
        /// layout at all. -1 when nothing is loaded, which is what the world half waits for.
        /// `displayName` is passed in with the ids because a person names a course the way the
        /// card reads it.
        internal static int ChooseBase(string[] layoutIds, string[] displayNames, string[] sceneNames, string wanted)
        {
            int n = layoutIds == null ? 0 : layoutIds.Length;
            if (n == 0) return -1;

            if (!string.IsNullOrWhiteSpace(wanted))
            {
                for (int i = 0; i < n; i++)
                {
                    if (BaseMatches(wanted, layoutIds[i])) return i;
                    if (displayNames != null && i < displayNames.Length && BaseMatches(wanted, displayNames[i])) return i;
                    // A scene is named too, because a person who knows this build names the scene
                    // the course loads rather than the layout record inside it.
                    if (sceneNames != null && i < sceneNames.Length && BaseMatches(wanted, sceneNames[i])) return i;
                }
                return -1;
            }

            foreach (var scene in BuiltInCourseScenes)
            {
                for (int i = 0; i < n; i++)
                {
                    if (sceneNames == null || i >= sceneNames.Length) continue;
                    if (Matches(sceneNames[i], scene)) return i;
                }
            }
            return 0;
        }

        /// Whether a scene name is one of the scenes this build ships. A layout whose scene is
        /// not here cannot be played offline, so its card would be a course that loads nothing.
        internal static bool SceneIsBuiltIn(string sceneName)
        {
            foreach (var scene in BuiltInCourseScenes)
                if (Matches(sceneName, scene)) return true;
            return false;
        }

        // ---- the words the log, the panel and the HUD say ----

        /// What the course is, in one sentence. Said at startup, under the prefix the three states
        /// need, so a flight that repeats where another run's did not is read as the field rather
        /// than as a changed tune.
        internal static string Sentence()
        {
            return "a course of one flat field " + FieldSpanM.ToString("0") + " m across at one " +
                   "height, with nothing on it and no wind (" + ConditionName + " " +
                   ConditionWindSpeed.ToString("0.0") + " m/s). The ground is a plane, the game's three " +
                   "height reads are answered with that one height, one surface texture is under every " +
                   "landing so a roll does not depend on where the disc landed, nothing is out of bounds, " +
                   "and a brush of foliage cannot end a flight because there is no foliage";
        }

        /// The terrain half of it, in the words a record needs: what is flat, and what the game
        /// is being told about the ground.
        internal static string TerrainSentence()
        {
            return "flat field: the course's terrain is off as ground and as paint, a " +
                   FieldSpanM.ToString("0") + " m plane on the " + GroundLayerName + " layer is the ground, and " +
                   "Terrain.SampleHeight, TerrainData.GetInterpolatedHeight and SurfaceMapper.GetMainTexture " +
                   "all answer that one plane";
        }

        /// The wind half of it. It is the course's own weather, so `Debug.NoWind` stays the
        /// harness switch it is and a named wind is still answerable at the range.
        internal static string WindSentence()
        {
            return "no wind by default: the course's own CourseCondition says " + ConditionName + " " +
                   ConditionWindSpeed.ToString("0.0") + " m/s, and that condition is put into WeatherManager as " +
                   "well - the copy the aerodynamics sample every step, not only the label on the HUD - so " +
                   "GetWindAtPos answers calm because the hole is calm. The shipped step keeps a 0.001 m/s " +
                   "floor on a still hole, which is the most any sample answers here. Debug.NoWind and " +
                   "Debug.WindOverride are untouched - a tune test that wants a headwind names one at the " +
                   "range and gets it";
        }

        /// What is taken off the field, and what is deliberately left.
        internal static string ClearedSentence()
        {
            return "nothing on the field: terrain trees and ground detail are cleared and objects on " +
                   string.Join(", ", LayersCleared) + " are switched off; the basket and chains stay, so the " +
                   "hole can still be finished, and the field's own boundary is never out of bounds";
        }

        /// Say the range once at startup, the way `WindHarness.StartupText` says the wind: a
        /// session whose holes are flat fields is the wrong conclusion if the key that made them
        /// that way was never said.
        internal static string StartupText(bool offerCourse, bool forceOnHole, string wantedBase)
        {
            if (forceOnHole)
                return "DRIVING RANGE ON THIS HOLE - " + Sentence() + ". Debug.DrivingRangeOnHole is on, so " +
                       "the hole you load is made into the range whatever course it belongs to. " +
                       ClearedSentence() + ". " + WindSentence() + ". " +
                       (offerCourse ? "TechDisc.DrivingRangeCourse also puts the Driving Range card in the " +
                                      "game's course lists."
                                    : "TechDisc.DrivingRangeCourse is off, so no Driving Range card is added - " +
                                      "this session takes the field onto the hole it loads instead.");
            if (offerCourse)
                return "DRIVING RANGE OFFERED - " + Sentence() + ". It is a course card, not a switch on your " +
                       "holes: play it and the hole is the field, play any other course and nothing here moves. " +
                       "Which course a round is playing is read from every place the game says it - the round's " +
                       "own layout, the layout or solo course the round was built with, the course screen that " +
                       "loaded the hole, and the round's weather - because none of them says it on its own, and a " +
                       "hole whose round names another course is left alone with what it said in the log. " +
                       ClearedSentence() + ". " + WindSentence() + "." +
                       (string.IsNullOrWhiteSpace(wantedBase)
                            ? " The scene and the hole it borrows are chosen from the layouts the game loaded, " +
                              "preferring " + BuiltInCourseScenes[0] + " because that is the scene this repo has " +
                              "measured loading offline."
                            : " The scene and the hole it borrows are the layout TechDisc.DrivingRangeBaseLayout " +
                              "names: " + wantedBase + ".");
            return "DRIVING RANGE OFF - no course card is added to the game's menus and no loaded hole is " +
                   "made into a field (TechDisc.DrivingRangeCourse, Debug.DrivingRangeOnHole); every hole is the " +
                   "course it is";
        }

        /// What the panel reports for the range, from the config alone: the panel cannot see the
        /// scene, so it says what the keys ask for.
        internal static string PanelSentence(bool offerCourse, bool forceOnHole, string wantedBase)
        {
            var s = offerCourse
                ? "The Driving Range card is added to the game's course lists, and playing it plays a flat field " +
                  FieldSpanM.ToString("0") + " m across with no wind (" + ConditionName + " " +
                  ConditionWindSpeed.ToString("0.0") + " m/s)."
                : "No Driving Range card is added; the game's course lists are the courses it ships with.";
            s += forceOnHole
                ? " Debug.DrivingRangeOnHole is on, so the hole this session loads is made into that field " +
                  "whatever course it belongs to - which is how a measurement run reaches the field when the " +
                  "course card is not the way it gets to a tee."
                : " Debug.DrivingRangeOnHole is off, so a hole is only the field when the Driving Range is the " +
                  "course being played.";
            s += string.IsNullOrWhiteSpace(wantedBase)
                ? " The scene and hole it borrows are chosen from the layouts the game loaded, preferring " +
                  BuiltInCourseScenes[0] + "."
                : " The scene and hole it borrows are the layout named by TechDisc.DrivingRangeBaseLayout: " +
                  wantedBase + ".";
            return s;
        }

        /// The stage the range is at, for the HUD and the log: nothing offered, offered, the
        /// range being played, or the field put onto somebody else's hole.
        internal enum Stage
        {
            Off,
            Offered,
            Played,
            ForcedOnHole,
        }

        internal static string StageText(Stage stage, string sceneName)
        {
            switch (stage)
            {
                case Stage.Offered: return "driving range offered (card added); no range hole loaded yet";
                case Stage.Played: return "driving range hole flown - flat field, no wind" +
                                          (string.IsNullOrEmpty(sceneName) ? "" : " (scene " + sceneName + ")");
                case Stage.ForcedOnHole: return "the loaded hole is the driving range - flat field, no wind, " +
                                                "nothing in its way" +
                                                (string.IsNullOrEmpty(sceneName) ? "" : " (scene " + sceneName + ")");
                default: return "no driving range: nothing offered and no hole made into a field";
            }
        }

        // ---- matching helpers ----

        /// The form a name is matched in: lower case, with spaces and underscores removed, so
        /// `Canon Park`, `canon_park` and `CanonPark` are one name and `Driving Range` is
        /// `driving_range`'s own key.
        private static string Normalize(string s)
        {
            if (s == null) return "";
            var lower = s.ToLowerInvariant();
            return lower.Replace(" ", "").Replace("_", "").Replace("-", "");
        }

        private static string Wanted(string w)
        {
            var n = Normalize(w.Trim());
            // A base layout is often named after the file the asset is in, which carries a suffix
            // nobody types: `Canon_Bronze` and `Canon_Bronze_CourseLayout.asset` are the same ask.
            var dot = n.IndexOf('.');
            if (dot > 0) n = n.Substring(0, dot);
            const string decoration = "courselayout";
            if (n.Length > decoration.Length && n.EndsWith(decoration, StringComparison.Ordinal))
                n = n.Substring(0, n.Length - decoration.Length);
            return n;
        }

        private static bool Matches(string a, string b)
        {
            return Normalize(a).Length > 0 && Normalize(a) == Normalize(b);
        }

        private static bool Contains(string haystack, string needle)
        {
            return needle.Length > 0 && haystack.IndexOf(needle, StringComparison.Ordinal) >= 0;
        }
    }
}
