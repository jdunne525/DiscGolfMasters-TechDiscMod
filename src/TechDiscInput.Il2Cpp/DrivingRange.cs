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
//   * Perfectly flat means one height, and one ground. The height is the ground under the tee pad
//     (`DrivingRangeWorld` reads it with a raycast, because `Terrain.SampleHeight` is the seam this
//     course patches and a height read from it after the patch would be the patch's own answer).
//     The course's own terrain is switched off as ground and as paint - its collider, its foliage
//     and the `Terrain` component that draws it, which is what leaves a hillside showing through a
//     plane laid over it - and a plane of `FieldSpanM` metres is put in its place at that height.
//     The game's three reads of the ground - `Terrain.SampleHeight`,
//     `TerrainData.GetInterpolatedHeight` and the surface texture `SurfaceMapper.GetMainTexture` -
//     are answered with that one height and one texture, so a disc's grounding, its resting lie and
//     its roll cannot disagree with the plane it is actually flying over. One texture is the point:
//     a fairway that is rough where the disc lands would make a roll differ by where it landed,
//     which is a physics difference nobody put in the tune.
//   * No wind is the course's own weather, not a patch. The range's `CourseCondition` says
//     `windSpeed = 0`, so the game's aerodynamics are handed calm air by the hole itself and a
//     telemetry row reads `wind_course: Calm 0.0 m/s`. `Debug.NoWind` and `Debug.WindOverride`
//     stay exactly the switches they are: a tune test that wants a headwind still names one and
//     gets it at the range, which is why the calm is not a fifth wind patch in front of
//     `GetWindAtPos`.
//   * Nothing is out of bounds, because a field has no edge that matters. `FieldSpanM` is 3 km
//     across - the target is `TargetDistanceM` out and a drive carries past it - so a disc that
//     leaves the course's own terrain lands on the field, not on nothing, and the out-of-bounds
//     checks are answered "inside" so a throw is never penalized for the field's boundary.
//   * The target is put `TargetDistanceM` out along the line the hole throws at, which is what makes
//     it a range rather than a hole: a drive carries about 150 m, so a hole is a dozen throws, you
//     throw, walk to the disc, throw again, and it does not end after two. The game reads a hole's
//     distance from the lie to the basket (`PlayerBehaviour.GetLieDistanceToBasket`), so the number
//     on the screen moves with the basket rather than disagreeing with where it stands.
//   * Nothing stands in the play area. An earlier build of this course switched off the objects on a
//     list of layer names, and that is what left a swingset, a river and rocks standing: read root by
//     root out of Canon Park, its scenery sits on `Default` - the layer the player and the disc are
//     on - under roots named `BasketBall`, `Rocks/Cliffs`, `Water`, `Park Stuff`, `Curb` and
//     `TreeColliders`, so a layer list cannot reach it and a list of those names would be a guess
//     about the next course. `Decide` answers instead by what an object is: a node carrying an actor
//     the game plays with keeps everything hung off it, a node carrying the round's logic keeps
//     itself while its children are judged one by one, a node that draws nothing and blocks nothing
//     is left alone, and anything whose nearest point is outside `ClearRadiusM` of the line being
//     thrown down is background. Everything else that draws a mesh or stands in a disc's way is
//     switched off. A throw that hits the basket is still discarded as a data point by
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
        internal const string SoloCourseName = "Driving Range";

        // The four words each layout's box reads: the wind it flies and nothing else. A layout's
        // box in the shipped front end holds a word - `Gold`, `Moderate` - so the course's name in
        // front of a wind band (`Driving Range Moderate Breeze`) ran out of it, and the card's own
        // text ran out of its box too. Each option now says its wind in two words; the speed stays
        // where it was read from, in the HUD's wind label, the condition's number and the log's
        // sentence, which still say `Moderate Breeze 8.0 m/s`.
        internal const string CalmLayoutDisplayName = "No wind";
        internal const string LightLayoutDisplayName = "Light wind";
        internal const string ModerateLayoutDisplayName = "Moderate wind";
        internal const string StrongLayoutDisplayName = "Strong wind";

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
        /// The course's own sentence about the calm field - the log's and the panel's words, not a
        /// card's: a layout's card text is its wind and nothing else, so this is not what a box
        /// reads. The card's line over the four options is `CourseDescription`.
        internal const string Description =
            "One huge flat field, nothing on it, no wind. The course the flight engines are " +
            "tested on: the game's own aerodynamics, the tuned engine, the simple tune or a " +
            "TechDisc path, flown over ground at one height and air that does not move, with its " +
            "basket 1000 m (3281 ft) out so a hole is many throws rather than two.";

        // ---- the layouts of the range ----
        //
        // A course in this game carries several layouts and the solo screen offers them as the
        // options you play that course at: Canon Park ships Bronze, Silver and Gold, Minoka Springs
        // Black, Blue, Red and Yellow, read out of the shipped layout assets
        // (`Canon_Bronze_CourseLayout.asset`, `Summer_YellowLayout.asset`, ...). The Driving Range
        // carries four layouts over the one field, and the air over the field is all that differs
        // between them. That is the whole of the choice: a layout can carry a scene, a hole, a
        // par, a length, a difficulty and one weather record, and of those only the weather -
        // `CourseCondition.windSpeed`, an average wind speed in m/s over a 0..25 range - moves a
        // disc without moving the field. So the layouts are degrees of wind, and the ground, the
        // cleared play area, the one height and the basket a kilometre out are the same under all
        // four, which is what makes a throw at one of them comparable with a throw at another.
        //
        // The wind names are the game's own, and so are the speeds they belong to.
        // `CourseCondition.windSpeed` is an average speed over `Range(0f, 25f)`, and
        // `_sandbox\decomp2\all\Dgm\CourseCondition.cs:26`'s `UpdateWindName` names a speed:
        // under 3 `Calm`, 3 to under 5 `Light Breeze`, 5 to under 7 `Gentle breeze`, 7 to under 10
        // `Moderate Breeze`, 10 and above `Strong Breeze`. The speeds below are the middle of three
        // of those bands - 4.0, 8.0 and 12.0 m/s - so a layout's own `windSpeedName` is the word the
        // game would write for that speed, and the HUD's label, the condition's number and the
        // mod's log say one wind rather than two. `Gentle breeze` is left unheld: it is a band a
        // degree wide, and a range that offered four winds four metres apart would be read as the
        // difference between its layouts being a gust.

        /// One of the range's layouts: the same flat field and the same borrowed hole, with a
        /// different amount of air moving over it. `ConditionName` and `WindSpeed` are what the
        /// weather record says - and `ConditionWindName` is the name the game's own `UpdateWindName`
        /// writes for that speed, so the label on the screen and the number on the record are one
        /// wind - `DisplayName` the wind its box reads and `Description` the same words on the card,
        /// short enough to stay inside the shipped boxes, `Difficulty` the card's own slider: the
        /// same field is a harder round the more air moves.
        internal struct LayoutOption
        {
            /// Its place in the course, which is the order the game lists the layouts in.
            internal int Index = 0;
            /// `CourseLayout.layoutID`, matched by hand-edited files and by the game's look-ups.
            internal string LayoutId = "";
            /// The name the option is listed under.
            internal string DisplayName = "";
            /// `CourseCondition.id`, the id the round's weather is looked up by.
            internal string ConditionId = "";
            /// `CourseCondition.conditionName`, the weather's name.
            internal string ConditionName = "";
            /// `CourseCondition.windSpeedName`, what the HUD's wind label reads.
            internal string ConditionWindName = "";
            /// `CourseCondition.windSpeed`, the average wind speed in m/s. 0 is calm.
            internal float WindSpeed = 0f;
            /// `CourseLayout.difficulty`, 1..5, the card's slider.
            internal int Difficulty = 1;
            /// The name this option's card read before its box was shortened to the wind alone.
            /// A config line or a layout record written then names the layout by that whole name,
            /// and it must still answer the same wind: `Driving Range Moderate Breeze` is the
            /// moderate field, not the calm one whose id sits inside that name.
            internal string LegacyName = "";
            /// The card's text for this option: the wind it flies, in the two words its box reads.
            /// The shipped card and teesign boxes hold a line about as long as a layout name, so
            /// this is the wind and nothing beside it - the speed is the HUD's label, the weather
            /// record's number and the log's sentence.
            internal string Description = "";
            /// The round-setup panel's sentence for this option's weather.
            internal string ConditionDescriptor = "";

            /// Written out because a struct with field initializers has to declare a constructor,
            /// and because the panel and the checks compile this file without the world half.
            public LayoutOption()
            {
            }
        }

        /// The four layouts, in the order a range wants them offered: the calm field first, because
        /// that is the course every flight comparison and every fit of this repo was thrown on and
        /// what a round that names no layout gets, then the three winds. Their ids keep the calm
        /// layout's own `driving_range` as the first, so a config or a saved solo progress line
        /// written before these layouts existed still names the same course and the same field.
        internal static readonly LayoutOption[] LayoutOptions =
        {
            new LayoutOption
            {
                Index = 0,
                LayoutId = LayoutId,
                DisplayName = CalmLayoutDisplayName,
                ConditionId = ConditionId,
                ConditionName = ConditionName,
                ConditionWindName = ConditionWindName,
                WindSpeed = ConditionWindSpeed,
                Difficulty = Difficulty,
                Description = CalmLayoutDisplayName,
                LegacyName = "Driving Range",
                ConditionDescriptor = ConditionDescriptor,
            },
            new LayoutOption
            {
                Index = 1,
                LayoutId = "driving_range_light",
                DisplayName = LightLayoutDisplayName,
                ConditionId = "driving_range_wind_light",
                ConditionName = "Light Breeze",
                ConditionWindName = "Light Breeze",
                WindSpeed = 4.0f,
                Difficulty = 2,
                Description = LightLayoutDisplayName,
                LegacyName = "Driving Range Light Breeze",
                ConditionDescriptor =
                    "The driving range's light-breeze layout: windSpeed 4.0 m/s over flat ground, " +
                    "the hole's own weather rather than a patch in front of GetWindAtPos, so the " +
                    "game's aerodynamics are handed it every step and the HUD reads it. The shipped " +
                    "step gusts and swings a condition's wind, so two throws at this layout are not " +
                    "one flight - Debug.WindOverride is the wind that repeats.",
            },
            new LayoutOption
            {
                Index = 2,
                LayoutId = "driving_range_moderate",
                DisplayName = ModerateLayoutDisplayName,
                ConditionId = "driving_range_wind_moderate",
                ConditionName = "Moderate Breeze",
                ConditionWindName = "Moderate Breeze",
                WindSpeed = 8.0f,
                Difficulty = 3,
                Description = ModerateLayoutDisplayName,
                LegacyName = "Driving Range Moderate Breeze",
                ConditionDescriptor =
                    "The driving range's moderate-breeze layout: windSpeed 8.0 m/s over flat " +
                    "ground, the hole's own weather rather than a patch in front of GetWindAtPos, " +
                    "so the game's aerodynamics are handed it every step and the HUD reads it. The " +
                    "shipped step gusts and swings a condition's wind, so two throws at this layout " +
                    "are not one flight - Debug.WindOverride is the wind that repeats.",
            },
            new LayoutOption
            {
                Index = 3,
                LayoutId = "driving_range_strong",
                DisplayName = StrongLayoutDisplayName,
                ConditionId = "driving_range_wind_strong",
                ConditionName = "Strong Breeze",
                ConditionWindName = "Strong Breeze",
                WindSpeed = 12.0f,
                Difficulty = 4,
                Description = StrongLayoutDisplayName,
                LegacyName = "Driving Range Strong Breeze",
                ConditionDescriptor =
                    "The driving range's strong-breeze layout: windSpeed 12.0 m/s over flat " +
                    "ground, the hole's own weather rather than a patch in front of GetWindAtPos, " +
                    "so the game's aerodynamics are handed it every step and the HUD reads it. The " +
                    "shipped step gusts and swings a condition's wind, so two throws at this layout " +
                    "are not one flight - Debug.WindOverride is the wind that repeats.",
            },
        };

        /// The layout the range is played at when nothing names one: the calm field. A measurement
        /// run of this repo - `Debug.DrivingRangeOnHole`, a scripted throw - is thrown on it, so a
        /// row written before these layouts existed and a row written after are the same air.
        internal const int DefaultLayoutIndex = 0;

        /// What the course's card says about it: the field, and the four options over it. The
        /// layout's own `Description` is what a pressed option's screen reads; this is the course's
        /// line in the list.
        internal static readonly string CourseDescription =
            "One huge flat field, nothing on it, offered in " + LayoutOptions.Length + " layouts " +
            "that differ only in the air over it: " + LayoutListText() + ". The course the flight " +
            "engines are tested on - the game's own aerodynamics, the tuned engine, the simple tune " +
            "or a TechDisc path, flown over ground at one height, with the calm layout's still air " +
            "and with three layouts that have wind on it.";

        /// The four options as one list of names with their wind, the way the course line and the
        /// startup line read them.
        internal static string LayoutListText()
        {
            var s = "";
            for (int i = 0; i < LayoutOptions.Length; i++)
                s += (i > 0 ? ", " : "") + LayoutOptions[i].DisplayName + " (" + WindText(i) + ")";
            return s;
        }

        /// The hole the range plays is the borrowed scene's own, apart from its distance: the target
        /// is moved out to `TargetDistanceM`, so the card's length says that rather than the borrowed
        /// hole's 2949 ft. Par stays a par-3's number because a range is not scored. `Difficulty` is
        /// the calm layout's number, and each wind layout raises it - the same field is a harder
        /// round the more air moves over it, which is what the card's slider is for.
        internal const int CoursePar = 3;
        internal const int CourseLengthM = 1000;
        internal const int Difficulty = 1;
        internal const float ScratchScore = 3f;
        internal const float PointsPerThrow = 9f;

        // ---- the field ----

        /// Side of the flat square the field is, in metres. It has to reach past the target: the
        /// basket is `TargetDistanceM` from the tee, the field is centred on the tee, and a drive
        /// that carries past the basket still has field under it.
        internal const float FieldSpanM = 3000f;

        /// How far the target is put from the tee, in metres. 1000 m is 3281 ft: a drive carries
        /// about 150 m, so a hole on the range is a dozen throws and the round keeps going, which is
        /// what a driving range is for and what a borrowed par-3 of 90 m is not.
        internal const float TargetDistanceM = 1000f;

        /// How wide the cleared area is, in metres either side of the line from the tee to the
        /// target. A drive and its roll stay inside it, so everything that could stand in a disc's
        /// way is switched off; what is outside it is far enough to be background - the shipped
        /// skyline and the far ridge stay standing, and the sky is not part of the scene at all.
        internal const float ClearRadiusM = 500f;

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

        /// What the field's own object is called. The clearing rule keeps an object by this name and
        /// nothing else, so the plane the field is cannot be switched off by its own rule.
        internal const string FieldObjectName = "TechDisc Driving Range Field";

        /// The field's own paint, drawn here rather than borrowed: a course's ground materials turned
        /// out to be either the tee pad's wooden deck or nothing at all, and the shipped course scene
        /// offers no material whose name says fairway. The texture is one stripe per pixel row, tiled
        /// so a stripe is `FieldStripeM` across - the mown lines a range is kept with - which gives a
        /// drive something to judge its roll against. Measured: a plane with no texture at all mirrored
        /// the sky so hard that the cloud deck read as lines drawn on the field.
        internal const int FieldTexturePixels = 8;

        /// How wide one mown stripe of the field is, in metres.
        internal const float FieldStripeM = 8f;

        /// How many times the stripe texture is tiled across a field of `spanM` metres: the texture
        /// covers `FieldTexturePixels * FieldStripeM` metres of ground in one repeat.
        internal static float FieldTextureTilingFor(float spanM)
        {
            return spanM / (FieldTexturePixels * FieldStripeM);
        }

        /// A field that reflects the sky reads as water, so the plane is made matte. Measured: at the
        /// default smoothness of `Universal Render Pipeline/Lit` the horizon mirrored the clouds and
        /// the field looked like a flooded lake rather than as mown ground.
        internal const float FieldSmoothness = 0f;

        /// Fairway green, so the field reads as a field and not as a white sheet.
        internal const float FieldR = 0.24f;
        internal const float FieldG = 0.42f;
        internal const float FieldB = 0.21f;

        /// The darker of the field's two mown stripes.
        internal const float FieldStripeR = 0.18f;
        internal const float FieldStripeG = 0.33f;
        internal const float FieldStripeB = 0.16f;

        /// The components whose object is something the game plays with. An object that carries one
        /// keeps everything hung off it: the player's body and the disc it holds, the basket's cage
        /// and chains and its trigger, the tee pad and its sign. These are the parts of a hole a
        /// driving range still needs, and they are what a layer list cannot tell from - a chain and a
        /// park bench are both just renderers.
        internal static readonly string[] ActorComponents =
        {
            "PlayerBehaviour", "DiscBehaviour", "DiscCollider", "DiscCollision",
            "BasketBehaviour", "ChainManager", "Chain", "BasketFlag", "CompleteHoleTrigger",
            "BasketMarkerArrow", "BasketIndicator", "ChainProximityTrigger", "TeePadBehaviour",
        };

        /// The words in an object's name that say it is the target or the tee, for the shipped
        /// prefabs that hold a basket's chain or a tee sign as their own object rather than under the
        /// component that points at them. Every word is matched as a whole word, because the scene's
        /// own names are compound: Canon Park's basketball court is `BasketBall`, and a substring match
        /// on `basket` kept its backboard and its fence standing in the play area.
        internal static readonly string[] TargetNameWords =
        {
            "basket", "chain", "chains", "teepad", "tee_pad", "teesign", "tee_sign", "pin",
        };

        /// The components that run a round from a node. The node itself stays and its children are
        /// judged one by one: `Course Manager` holds this course's own plane as well as the borrowed
        /// hole's tee pads, baskets and scenery, so keeping its whole subtree would keep the scenery.
        internal static readonly string[] LogicComponents =
        {
            "CourseManager", "HoleSettings", "HoleData", "RoundManager", "RoundProperties",
            "WeatherManager", "SurfaceMapper", "OutOfBoundsManager", "PlayerInput",
            "CourseIntroduction", "StarterObject",
        };

        /// What an object is, measured out of the scene by the world half, and all `Decide` needs. A
        /// struct rather than a GameObject so the checks can hand the rule shapes a scene cannot give
        /// a unit test.
        internal struct WorldNode
        {
            // Each field is written where it is measured, in `DrivingRangeWorld.Measure`. The
            // defaults are written out because the panel and the checks compile this file without
            // the world half, and a field they never see assigned is a warning about a struct that
            // is only ever filled in by the scene.
            /// What the object is called, in the scene's own words.
            internal string Name = "";
            /// Renderers below it that draw a mesh or particles - as opposed to interface pixels.
            internal int Drawers = 0;
            /// Interface renderers below it, which belong to the game's own HUD.
            internal int CanvasDrawers = 0;
            /// Colliders below it, whether or not anything is drawn.
            internal int Colliders = 0;
            /// How close the nearest thing it draws or blocks comes to the play area, in metres.
            internal float NearestM = 0f;
            /// An `ActorComponents` component on this node itself, and its name for the log. The node
            /// an actor is written on keeps its subtree: the player's body, the basket's cage and
            /// chains, the tee pad's deck.
            internal bool CarriesActor = false;
            internal string ActorName = "";
            /// An `ActorComponents` component somewhere below it, on a node this one only holds. The
            /// group stays and its children are judged one by one: Canon Park's `Course Manager` holds
            /// the tee pads and baskets of every hole and a thousand-odd renderers of scenery beside
            /// them, and keeping its whole subtree on the strength of one `TeePadBehaviour` three
            /// levels down is what left a fence and a fairway's worth of props in the play area.
            internal bool HoldsActorBelow = false;
            /// A `LogicComponents` component on this node itself.
            internal bool CarriesLogic = false;
            internal string LogicName = "";
            /// Whether its name says basket, chain, tee pad or pin.
            internal bool IsTargetName = false;
            /// Whether this is the field's own plane.
            internal bool IsFieldObject = false;

            /// A struct whose fields carry initializers has to declare a constructor. It says
            /// nothing: a node begins as a thing that draws nothing, blocks nothing and is kept by
            /// nothing, and `DrivingRangeWorld.Measure` fills it in from the scene.
            public WorldNode()
            {
            }
        }

        /// What `Decide` answered: switch the object off, leave it and judge its children, or leave
        /// it and everything below it.
        internal enum Clearance
        {
            /// Switched off; its children go with it.
            Clear,
            /// Left on, with its children judged one by one.
            KeepSelf,
            /// Left on, with everything below it left on too.
            KeepSubtree,
        }

        /// The distance from a point to the line from `a` to `b`, in the horizontal plane. The play
        /// area is that line thickened by `ClearRadiusM`, so a drive down the fairway and a drive that
        /// hooks wide of it are both inside it, and a skyline off to the side is outside it.
        internal static float DistanceToSegmentM(float px, float pz, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            float len2 = dx * dx + dz * dz;
            float t = len2 <= 0f ? 0f : ((px - ax) * dx + (pz - az) * dz) / len2;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            float ex = px - (ax + t * dx), ez = pz - (az + t * dz);
            return (float)Math.Sqrt((double)(ex * ex + ez * ez));
        }

        /// Whether a horizontal point is inside the play area.
        internal static bool InsidePlayArea(float teeX, float teeZ, float targetX, float targetZ,
                                           float x, float z)
        {
            return DistanceToSegmentM(x, z, teeX, teeZ, targetX, targetZ) <= ClearRadiusM;
        }

        /// Where the target goes: `TargetDistanceM` from the tee along the line the hole already throws
        /// at. A basket sitting on the tee gives no direction, and straight north is then the answer -
        /// any direction is a fairway on a field with nothing on it.
        internal static float[] TargetPositionFor(float teeX, float teeZ, float basketX, float basketZ)
        {
            float dx = basketX - teeX, dz = basketZ - teeZ;
            float len = (float)Math.Sqrt((double)(dx * dx + dz * dz));
            if (len < 1f) { dx = 0f; dz = 1f; len = 1f; }
            return new float[] { teeX + dx / len * TargetDistanceM, teeZ + dz / len * TargetDistanceM };
        }

        /// Whether the name of an object says it is the target or the tee pad. A word only counts as a
        /// whole word, so `Pin 2` is the basket's pin and `Pine Tree` is a tree, and `BasketBall` is a
        /// basketball court rather than the basket the hole throws at.
        internal static bool IsTargetName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            var n = name.ToLowerInvariant();
            foreach (var w in TargetNameWords)
            {
                int at = n.IndexOf(w, StringComparison.Ordinal);
                while (at >= 0)
                {
                    if (IsWholeWord(n, at, w)) return true;
                    at = n.IndexOf(w, at + 1, StringComparison.Ordinal);
                }
            }
            return false;
        }

        /// Whether the word at `at` is bounded by a non-letter or by the end of the name. Letters are
        /// the only binders, so `TeePad_Bronze`, `Pin 2` and `Outer Chains` read as the target while
        /// `BasketBall` and `Spine Marker` do not.
        internal static bool IsWholeWord(string lower, int at, string word)
        {
            bool before = at == 0 || !char.IsLetter(lower[at - 1]);
            int after = at + word.Length;
            bool ends = after >= lower.Length || !char.IsLetter(lower[after]);
            return before && ends;
        }

        /// Whether an object stays, in the order the reasons are worth asking. Nothing here is a layer
        /// name: Canon Park's swingset, river and rocks are on `Default`, the layer the player and the
        /// disc are on, so the layer says nothing about whether a thing is in a disc's way.
        internal static Clearance Decide(in WorldNode n)
        {
            if (n.IsFieldObject) return Clearance.KeepSubtree;
            if (n.IsTargetName) return Clearance.KeepSubtree;
            if (n.CarriesActor) return Clearance.KeepSubtree;
            if (n.Drawers == 0 && n.CanvasDrawers > 0) return Clearance.KeepSubtree;
            if (n.Drawers == 0 && n.Colliders == 0) return Clearance.KeepSubtree;
            if (n.CarriesLogic || n.HoldsActorBelow) return Clearance.KeepSelf;
            if (n.NearestM > ClearRadiusM) return Clearance.KeepSubtree;
            return Clearance.Clear;
        }

        /// Why an object stayed, in the words the log line reads. Nothing for an object that went.
        internal static string ReasonFor(in WorldNode n, Clearance c)
        {
            if (c == Clearance.Clear) return null;
            if (n.IsFieldObject) return "the field itself";
            if (n.IsTargetName) return "the target or the tee pad, by its name";
            if (n.CarriesActor) return "a part of the hole you play" +
                                       (string.IsNullOrEmpty(n.ActorName) ? "" : " (" + n.ActorName + ")");
            if (n.Drawers == 0 && n.CanvasDrawers > 0) return "the game's own interface";
            if (n.Drawers == 0 && n.Colliders == 0) return "nothing it draws or blocks";
            if (n.CarriesLogic) return "the round's own logic" +
                                       (string.IsNullOrEmpty(n.LogicName) ? "" : " (" + n.LogicName + ")");
            if (n.HoldsActorBelow) return "the group its baskets and tee pads sit in, whose own " +
                                          "children were judged one by one";
            return "background, " + (int)n.NearestM + " m outside the play area";
        }

        /// The materials the field takes its paint from, in the order they are looked for. A field
        /// painted with a material the course already ships renders the way this build's ground
        /// renders, and Canon Park's tee pad stands on a grass material that is on `Default`.
        internal static readonly string[] FieldMaterialWords =
        {
            "fairway", "field", "lawn", "meadow", "turf", "grass", "ground", "terrain",
        };

        /// Words that say a material is not a field's ground, whatever else its name says. Measured:
        /// the first material this search found was the tee pad's own `M_Teepad_Grass`, whose texture
        /// is the wooden deck the tee is built from, and the 3 km plane came out striped like a
        /// boardwalk. A name carrying one of these is not painted over a driving range.
        internal static readonly string[] FieldMaterialRejects =
        {
            "tee", "pad", "wood", "plank", "deck", "board", "curb", "road", "path", "walk",
            "sand", "rock", "stone", "cliff", "water", "river", "snow", "gravel", "concrete",
            "asphalt", "sign", "fence",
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

        // ---- the layouts, and which one's air the field carries ----

        /// A layout by index, with the calm field answering an index out of range: a reading that
        /// named nothing is the calm field, and a line that said index 7's wind would be a number
        /// this course does not have.
        internal static LayoutOption LayoutAt(int index)
        {
            return index >= 0 && index < LayoutOptions.Length ? LayoutOptions[index]
                                                              : LayoutOptions[DefaultLayoutIndex];
        }

        /// "Moderate Breeze 8.0 m/s" - the air of one layout, in the words a log line, the panel
        /// and the HUD's own wind label share.
        internal static string WindText(int index)
        {
            var o = LayoutAt(index);
            return o.ConditionName + " " + o.WindSpeed.ToString("0.0") + " m/s";
        }

        /// A wind speed as the mph the HUD prints beside it. The shipped label converts the
        /// condition's metres per second; this is the same conversion, so a log line and the screen
        /// cannot name two different winds.
        internal static double WindMph(float metresPerSecond)
        {
            return (double)metresPerSecond * 2.2369363;
        }

        /// Whether a layout's field has air moving over it at all.
        internal static bool WindFlies(int index)
        {
            return LayoutAt(index).WindSpeed > 0f;
        }

        /// The wind line the game draws over the tee for a layout, in mph: `13 - 27 mph`. It is not
        /// the layout's own number, and saying the average as though it were the screen is how a log
        /// line and a screenshot end up naming two winds. `WindAndElevationSection.UpdateWind` prints
        /// `GetWindMinSpeed()` to `GetWindMaxSpeed()`, and `WeatherManager` answers the max as the
        /// condition's `windSpeed` and the min as `CeilToInt(windSpeed * 0.5)`, each converted to mph
        /// and printed to a whole number - so a 12.0 m/s layout is 12.0 m/s over the field and reads
        /// `13 - 27 mph` on the tee. Calm reads `0 - 0 mph`.
        internal static string HudWindBandText(int index)
        {
            var o = LayoutAt(index);
            float lo = (float)Math.Ceiling((double)o.WindSpeed * 0.5);
            return WindMph(lo).ToString("0") + " - " + WindMph(o.WindSpeed).ToString("0") + " mph";
        }

        /// Which layout a layout record is, by its id or by the name its card shows - the name it
        /// shows now, or the whole name it showed before its box was shortened to the wind - and -1
        /// when it is none of the range's. The id answers first: a layout this session built carries
        /// it, and a layout the game loaded from the lists this session wrote carries the same one.
        internal static int LayoutIndexOf(string layoutId, string displayName)
        {
            for (int i = 0; i < LayoutOptions.Length; i++)
            {
                if (Matches(layoutId, LayoutOptions[i].LayoutId)) return i;
                if (Matches(displayName, LayoutOptions[i].DisplayName)) return i;
                if (Matches(displayName, LayoutOptions[i].LegacyName)) return i;
            }
            return -1;
        }

        /// Whether a name says this course at all: one of this course's own layout names, or
        /// anything that begins "Driving Range". A layout added to the course list by hand still
        /// names the course, and a field must not be withheld from a hole whose round says it is
        /// the range.
        internal static bool IsRangeLayoutName(string displayName)
        {
            var n = Normalize(displayName);
            return n.StartsWith("drivingrange", StringComparison.Ordinal);
        }

        /// Whether a config key names one of the range's layouts, matched loosely the way the
        /// base-layout key is: the layout's own id, the name its card shows (the wind it is called
        /// now, or the whole name it was called before the boxes were shortened), its condition's id
        /// or its condition's name. `light`, `moderate`, `strong`, `strong breeze`,
        /// `driving_range_strong`, `calm`, `Light wind` and `Driving Range Moderate Breeze` each name
        /// one layout. A key written whole answers first, because a key spelling a layout's own name
        /// must not be settled by the shortest id sitting inside it - `Driving Range Moderate Breeze`
        /// contains `driving_range`, which is another layout. After that the ids and the weather
        /// answers are swept before the box's words, so a word that says a wind reaches a layout that
        /// blows before it reaches the calm field, whose box reads `No wind` and holds the word
        /// without meaning it; the first layout the word reaches then answers, so `breeze` is the
        /// lightest of the three rather than a coin toss. -1 when the key names nothing.
        internal static int LayoutIndexFromKey(string wanted)
        {
            if (string.IsNullOrWhiteSpace(wanted)) return -1;
            var w = Wanted(wanted);
            if (w.Length == 0) return -1;
            for (int i = 0; i < LayoutOptions.Length; i++)
            {
                var o = LayoutOptions[i];
                if (Normalize(o.LayoutId) == w || Normalize(o.DisplayName) == w ||
                    Normalize(o.ConditionId) == w || Normalize(o.ConditionName) == w ||
                    Normalize(o.LegacyName) == w) return i;
            }
            for (int i = 0; i < LayoutOptions.Length; i++)
            {
                var o = LayoutOptions[i];
                if (BaseMatches(wanted, o.LayoutId) || BaseMatches(wanted, o.ConditionId) ||
                    BaseMatches(wanted, o.ConditionName) || BaseMatches(wanted, o.LegacyName)) return i;
            }
            for (int i = 0; i < LayoutOptions.Length; i++)
                if (BaseMatches(wanted, LayoutOptions[i].DisplayName)) return i;
            return -1;
        }

        /// Which layout's air the field carries. The layout the round is being played at answers
        /// first - that is the option a person pressed - and a config key names one only where no
        /// layout was named: the harness route, or a round that says it is the range without saying
        /// which layout of it it is. Neither, the calm field, which is the air every measurement of
        /// this repo was thrown on and the one a row written before these layouts existed flew.
        internal static int WeatherLayoutIndex(int playedFromRound, string wantedKey)
        {
            if (playedFromRound >= 0) return playedFromRound;
            int k = LayoutIndexFromKey(wantedKey);
            return k >= 0 ? k : DefaultLayoutIndex;
        }

        /// Why that layout's air is the field's air, in the words the build line prints. A field
        /// whose wind came from somewhere nobody chose is the failure this sentence exists to rule out.
        internal static string WeatherLayoutReason(int playedFromRound, string wantedKey)
        {
            if (playedFromRound >= 0)
                return "the layout this round is played at: " + LayoutAt(playedFromRound).DisplayName;
            int k = LayoutIndexFromKey(wantedKey);
            if (k >= 0)
                return "TechDisc.DrivingRangeLayout names " + (wantedKey ?? "").Trim() + ", and no layout " +
                       "of the range was named by the round";
            return "nothing named a layout, so the field is the calm one";
        }

        /// The weather one layout carries, said as the sentence a round-setup panel prints for it.
        internal static string ConditionDescriptorFor(int index)
        {
            return LayoutAt(index).ConditionDescriptor;
        }

        // ---- what counts as this course ----

        /// Whether a layout is the driving range: any of this course's own layouts by id or by the
        /// name its card shows, or a name that begins "Driving Range" - the world half looks at the
        /// layout the round loaded rather than at the ones it built.
        internal static bool IsRangeLayout(string layoutId, string displayName)
        {
            if (LayoutIndexOf(layoutId, displayName) >= 0) return true;
            return IsRangeLayoutName(displayName);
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

        /// Which of this course's weather records a condition id is, and -1 when it is some other
        /// course's breeze. The pointer answers first in the world half, because a condition read
        /// back from a round is the same asset under a different wrapper.
        internal static int ConditionIndexOf(string conditionId)
        {
            for (int i = 0; i < LayoutOptions.Length; i++)
                if (Matches(conditionId, LayoutOptions[i].ConditionId)) return i;
            return -1;
        }

        /// Whether a condition is one of this course's own - the calm one or any of the three winds.
        /// A hole that came in carrying one of these is a hole of this course, and handing it back
        /// its own weather means handing back the field's air rather than somebody's fairway breeze.
        internal static bool IsRangeCondition(string conditionId)
        {
            return ConditionIndexOf(conditionId) >= 0;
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
        ///   * the condition a round carries is one of this course's own weather records only when
        ///     the round came from this course's card - and which of them it is says which layout of
        ///     the course the round is played at, which matters because the solo front end can build
        ///     a round from a `SoloCourse` and hand no layout at all.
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
            /// Which of this course's own layouts the round is being played at, read out of the
            /// three readings that can hold a layout, or -1 when none of them names one. This is the
            /// answer the field's air comes from: the same field under every layout, so the only
            /// thing a played layout decides is how much air moves over it.
            internal int RangeLayoutIndex = -1;
            /// That layout as a person reads it, for the line that says what a round answered.
            internal string RangeLayout = "";
            /// And its air, `Moderate Breeze 8.0 m/s`, said beside it.
            internal string RangeLayoutWind = "";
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
            /// The round's condition is one of this course's other layouts' weather - a wind the
            /// course itself carries, which says this round is the range as surely as its calm does.
            internal bool ConditionIsRangeWind;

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
                RangeLayoutIndex = -1;
                RangeLayout = "";
                RangeLayoutWind = "";
                RoundLayoutIsRange = false;
                OfflineLayoutIsRange = false;
                SoloCourseIsRange = false;
                LayoutToPlayIsRange = false;
                CourseIntroIsRange = false;
                ConditionIsCalm = false;
                ConditionIsRangeWind = false;
            }

            /// None of these is the whole answer on its own, so one naming the range is enough.
            internal bool SaysRange
            {
                get
                {
                    return RoundLayoutIsRange || OfflineLayoutIsRange || SoloCourseIsRange ||
                           LayoutToPlayIsRange || CourseIntroIsRange || ConditionIsCalm ||
                           ConditionIsRangeWind;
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
                if (ConditionIsRangeWind)
                    s = Add(s, "the round's weather, which is this course's own"
                              + (string.IsNullOrEmpty(RangeLayoutWind) ? "" : " (" + RangeLayoutWind + ")"));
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
                       "; the range's own layout " + Or(RangeLayout) +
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
                   "height, with nothing on it, offered in " + LayoutOptions.Length + " layouts that " +
                   "differ only in the air over them (" + LayoutListText() + "), and its basket " +
                   TargetDistanceM.ToString("0") + " m (" + MetresToFeet(TargetDistanceM) + " ft) out so a " +
                   "hole is many throws rather than two. The ground is a plane, the game's three height " +
                   "reads are answered with that one height, one surface texture is under every landing " +
                   "so a roll does not depend on where the disc landed, nothing is out of bounds, and a " +
                   "brush of foliage cannot end a flight because there is nothing in the way";
        }

        /// Metres as the feet a scorecard reads, which is the unit this game's HUD shows.
        internal static int MetresToFeet(float m)
        {
            return (int)Math.Round((double)m * 3.2808399);
        }

        /// The terrain half of it, in the words a record needs: what is flat, and what the game
        /// is being told about the ground.
        internal static string TerrainSentence()
        {
            return "flat field: the course's terrain is off as ground, as foliage and as paint - its " +
                   "collider off, its foliage drawing off and the `Terrain` component that draws the " +
                   "hillside off, because a plane laid over a terrain still shows the terrain through it - " +
                   "and a " + FieldSpanM.ToString("0") + " m plane on the " + GroundLayerName + " layer is the " +
                   "ground, with Terrain.SampleHeight, TerrainData.GetInterpolatedHeight and " +
                   "SurfaceMapper.GetMainTexture all answering that one plane";
        }

        /// The wind half of it, for one layout. It is the layout's own weather, so `Debug.NoWind`
        /// stays the harness switch it is and a named wind is still answerable at the range.
        internal static string WindSentence(int index = DefaultLayoutIndex)
        {
            var o = LayoutAt(index);
            if (o.WindSpeed <= 0f)
                return "no wind by default: the course's own CourseCondition says " + o.ConditionName + " " +
                       o.WindSpeed.ToString("0.0") + " m/s, and that condition is put into WeatherManager as " +
                       "well - the copy the aerodynamics sample every step, not only the label on the HUD - so " +
                       "GetWindAtPos answers calm because the hole is calm. The shipped step keeps a 0.001 m/s " +
                       "floor on a still hole, which is the most any sample answers here. Debug.NoWind and " +
                       "Debug.WindOverride are untouched - a tune test that wants a headwind names one at the " +
                       "range and gets it";
            return "air moving over a flat field: the layout's own CourseCondition says " + o.ConditionName +
                   " " + o.WindSpeed.ToString("0.0") + " m/s (" + WindMph(o.WindSpeed).ToString("0.0") +
                   " mph as its average; the wind line over the tee prints the band the shipped step " +
                   "works in, " + HudWindBandText(index) + "), and that condition is put into " +
                   "WeatherManager as well - the copy the aerodynamics sample every step, not only the " +
                   "label - so GetWindAtPos answers that wind because the hole blows it. The direction " +
                   "is the borrowed hole's own wind zone, which the field does not move. The shipped " +
                   "step gusts and swings a condition's wind - plans\\game-physics-vs-techdisc.md's R4 " +
                   "measured the gust factor between about 0.56 and 1.75 times the average and the " +
                   "direction swung 53 degrees - so two throws at this layout are not one flight, and " +
                   "Debug.WindOverride is the wind that repeats when a flight has to be compared twice";
        }

        /// The air of one layout, in as few words as say it: `no wind` or `Moderate Breeze 8.0 m/s`.
        /// For the HUD and the log lines that name a field rather than a course.
        internal static string FieldAirText(int index)
        {
            return WindFlies(index) ? WindText(index) : "no wind";
        }

        /// What is taken off the field, and what is deliberately left.
        internal static string ClearedSentence()
        {
            return "nothing in the way: everything within " + ClearRadiusM.ToString("0") + " m of the " +
                   TargetDistanceM.ToString("0") + " m line from tee to basket that draws a mesh or blocks a " +
                   "disc is switched off, whatever layer it is on - terrain trees and ground detail, the " +
                   "tree colliders, the water, the park furniture, the rocks - and what stays is the plane, " +
                   "the tee pad, the basket and its chains, the player and the disc, the game's interface " +
                   "and the background past that line. The field's own boundary is never out of bounds";
        }

        /// Say the range once at startup, the way `WindHarness.StartupText` says the wind: a
        /// session whose holes are flat fields is the wrong conclusion if the key that made them
        /// that way was never said, and a session whose range flew in a wind it never picked is the
        /// wrong conclusion if the layouts and the key that names one were never said.
        internal static string StartupText(bool offerCourse, bool forceOnHole, string wantedBase,
                                           string wantedLayout = "")
        {
            if (forceOnHole)
                // The air said here is the air that hole will be flown in, which for a hole made into a
                // field is the layout the key names - nothing was played, so the key is the whole answer.
                return "DRIVING RANGE ON THIS HOLE - " + Sentence() + ". Debug.DrivingRangeOnHole is on, so " +
                       "the hole you load is made into the range whatever course it belongs to. " +
                       ClearedSentence() + ". " + LayoutsSentence(wantedLayout) + ". " +
                       WindSentence(WeatherLayoutIndex(-1, wantedLayout)) + ". " +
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
                       ClearedSentence() + ". " + LayoutsSentence(wantedLayout) + "." +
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

        /// The layouts and the air they carry, said once. A range with several winds is only
        /// comparable run to run if the run says which wind it threw into, so the line names the
        /// options, the key that picks one where nothing is played, and the order the answer comes
        /// from - the layout being played first, the key only where no layout was named.
        internal static string LayoutsSentence(string wantedLayout = "")
        {
            var s = "The course is offered in " + LayoutOptions.Length + " layouts over the one field, " +
                    "and the air over it is all that differs: " + LayoutListText() + ". A wind is the " +
                    "layout's own CourseCondition, put on the hole and into WeatherManager when the " +
                    "field is built, so the HUD's wind label, the round's weather line and the wind " +
                    "column of a flight read the same air. The layout played answers first; " +
                    "TechDisc.DrivingRangeLayout";
            if (string.IsNullOrWhiteSpace(wantedLayout))
                return s + " is empty, so a hole made into a field without a layout named - a " +
                           "Debug.DrivingRangeOnHole run - is flown in " +
                           WindText(DefaultLayoutIndex) + ", the calm field every measurement of " +
                           "this repo was thrown on";
            int k = LayoutIndexFromKey(wantedLayout);
            return k >= 0
                ? s + " names " + wantedLayout.Trim() + ", so such a hole is flown in " + WindText(k) +
                  " (" + LayoutAt(k).DisplayName + ")"
                : s + " names " + wantedLayout.Trim() + ", which is none of the layouts, so such a " +
                  "hole is flown in " + WindText(DefaultLayoutIndex) + " and the key is said in the log";
        }

        /// What the panel reports for the range, from the config alone: the panel cannot see the
        /// scene, so it says what the keys ask for.
        internal static string PanelSentence(bool offerCourse, bool forceOnHole, string wantedBase,
                                             string wantedLayout = "")
        {
            var s = offerCourse
                ? "The Driving Range card is added to the game's course lists with " + LayoutOptions.Length +
                  " layouts over one flat field " + FieldSpanM.ToString("0") + " m across, differing only in " +
                  "the air over it (" + LayoutListText() + "), cleared of everything within " +
                  ClearRadiusM.ToString("0") + " m of the line it throws down and with its basket " +
                  TargetDistanceM.ToString("0") + " m (" + MetresToFeet(TargetDistanceM) + " ft) out."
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
            s += string.IsNullOrWhiteSpace(wantedLayout)
                ? " No layout is named by TechDisc.DrivingRangeLayout, so a hole made into a field without " +
                  "one named is flown in " + WindText(DefaultLayoutIndex) + "; a layout picked on the " +
                  "Driving Range card brings its own air with it."
                : " TechDisc.DrivingRangeLayout names " + wantedLayout.Trim() + ": " +
                  (LayoutIndexFromKey(wantedLayout) >= 0
                       ? LayoutAt(LayoutIndexFromKey(wantedLayout)).DisplayName + ", " +
                         WindText(LayoutIndexFromKey(wantedLayout)) + ", for a hole made into a field " +
                         "without a layout named"
                       : "none of the " + LayoutOptions.Length + " layouts, so such a hole is flown in " +
                         WindText(DefaultLayoutIndex) + " and the key is said in the log") + ".";
            return s;
        }

        /// The stage the range is at, for the HUD and the log: nothing offered, offered, the
        /// range being played, or the field put onto somebody else's hole. The wind said with the
        /// field is the air that field is flown in, so a HUD line naming a calm field over a hole
        /// blowing in a breeze is the mistake this argument exists to rule out.
        internal enum Stage
        {
            Off,
            Offered,
            Played,
            ForcedOnHole,
        }

        internal static string StageText(Stage stage, string sceneName, int layoutIndex = DefaultLayoutIndex)
        {
            var air = FieldAirText(layoutIndex);
            switch (stage)
            {
                case Stage.Offered: return "driving range offered (" + LayoutOptions.Length + " layouts, " +
                                           LayoutListText() + "); no range hole loaded yet";
                case Stage.Played: return "driving range hole flown - flat field, " + air +
                                          (string.IsNullOrEmpty(sceneName) ? "" : " (scene " + sceneName + ")");
                case Stage.ForcedOnHole: return "the loaded hole is the driving range - flat field, " + air +
                                                ", nothing in its way" +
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
