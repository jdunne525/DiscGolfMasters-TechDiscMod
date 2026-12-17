// The driving range, put into a running game.
//
// `DrivingRange.cs` is the course as numbers and words; this file is the half that needs Unity:
// it makes the CourseLayout and its calm CourseCondition out of nothing, adds them to the lists
// the game's own course look-ups read, and - when a hole of that course is loaded, or when
// `Debug.DrivingRangeOnHole` asks for the field on whatever hole is loaded - turns the scene into
// the field: one plane at one height, the course's terrain off as ground, as foliage and as paint,
// its target moved a thousand metres down the fairway, every object the scene holds judged against
// `DrivingRange.Decide` with everything in the play area that draws a mesh or blocks a disc switched
// off, and the three reads the game makes of the ground answered with that one plane.
//
// Why the course is made at runtime instead of shipped as an asset: a `.asset` here is a text file
// in a project that no `.meta` belongs to, and this mod is installed into somebody else's game. A
// course that arrives with the dll needs nothing from the install - no StreamingAssets path, no
// addressables key, no catalog line - and it is the same course whether the game was started from
// a Steam copy or from a copy of the install that has no Addressables folder of its own.
//
// The scene is borrowed, not created: `globalgamemanagers` of this build lists three course scenes
// and no new scene can be added to a shipped IL2CPP build from outside Unity. The layout therefore
// carries the scene name and the hole of the layout it borrows (`TechDisc.DrivingRangeBaseLayout`,
// empty means the preference in `DrivingRange.BuiltInCourseScenes`), and everything the field is
// made of is put over that hole's ground.
//
// Every step counts what it moved and says it. A field that came out half-built - a plane with the
// course's terrain still collidable under it, a stand of trees still in the way - would be read as
// a physics result rather than as a course that did not finish, which is the failure mode this file
// most has to avoid.

using System;
using System.Collections.Generic;
using Dgm;
using Dgm.EnvironmentSystem;
using Dgm.Modules.Services.CourseConfig;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechDiscInput
{
    /// <summary>The Driving Range course: offered as a card when `TechDisc.DrivingRangeCourse` is
    /// on, and put onto the loaded hole when `Debug.DrivingRangeOnHole` is on.</summary>
    internal static class DrivingRangeWorld
    {
        /// Whether the course card is added to the game's lists. Off is the game's menu exactly as
        /// installed: nothing here touches a hole that is not being played as the range.
        internal static bool OfferCourse;

        /// The harness's version of the field: make the hole that is loaded the range, whatever
        /// course it belongs to. A measurement run cannot always reach the card - the offline solo
        /// front end is the game's own - and a run of the engines is the reason the course exists.
        internal static bool ForceOnHole;

        /// Which layout lends the range its scene and hole. Empty is `DrivingRange.ChooseBase`'s
        /// own preference; anything else is matched loosely, so `Canon` names Canon Park's layout.
        internal static string WantedBase = "";

        /// Which of the range's own layouts the air over the field comes from, when the round names
        /// none - a `Debug.DrivingRangeOnHole` run, or a hole whose readings say the range without
        /// saying which layout of it. Empty is the calm field, and the layout a card was pressed for
        /// beats this key: the option played is the air the person playing it asked for.
        internal static string WantedLayout = "";

        /// Log what the loaded scene holds, root by root, before the field clears it. This is how
        /// the clearing rule is written against the scene rather than against a guess: what names,
        /// what layers, what components and how far from the tee each thing standing there is.
        internal static bool Probe;

        /// Whether the field is in the scene right now. The patches below answer the range only
        /// while this is true, and it is false the moment the scene changes: leaving a hole leaves
        /// the field with it.
        internal static bool Active => _applied;

        /// The one height the field is at, in world metres, while `Active`.
        internal static float FieldY => _fieldY;

        /// The layouts this offer made - the Driving Range card's own, in the order the card lists
        /// them - for the auto-run's own start call on the solo controller: null until the card is
        /// offered, because the layouts are built with it.
        internal static CourseLayout[] Layouts => _layouts;

        /// What the range is at now, for the HUD line and the log.
        internal static DrivingRange.Stage Stage
        {
            get
            {
                if (_applied) return _forced ? DrivingRange.Stage.ForcedOnHole : DrivingRange.Stage.Played;
                if (_offered) return DrivingRange.Stage.Offered;
                return DrivingRange.Stage.Off;
            }
        }

        /// The offer's answer, in the words the log and the panel read: what the range borrowed,
        /// or why it has not been added yet.
        internal static string OfferNote => _offerNote;

        /// One line for the log pane and the HUD, from the stage this session reached.
        internal static string StatusLine()
        {
            var s = DrivingRange.StageText(Stage, _scene, _weatherIndex);
            if (!string.IsNullOrEmpty(_offerNote)) s += "; " + _offerNote;
            if (_applied)
                s += "; the air over it is " + DrivingRange.WindText(_weatherIndex) + " ("
                     + DrivingRange.LayoutAt(_weatherIndex).DisplayName + "), from " + _weatherReason +
                     "; field at y " + _fieldY.ToString("0.00") + ", " + _clearedCount + " objects off in the " +
                     "play area, " + _trees + " terrain trees and " + _details + " detail patches off with the " +
                     "terrain's foliage drawing and its painting off, " +
                     _movers + " tee and basket objects set to the field" +
                     (_targetMoved > 0 ? " and the basket " + DrivingRange.TargetDistanceM.ToString("0") + " m out"
                                       : " but the basket did not move") +
                     (string.IsNullOrEmpty(_namedBy) ? "" : ", recognised as this course from " + _namedBy);
            return s;
        }

        private static bool _offered;
        /// Whether the course is in the course picker's own list - the menu manager's master course
        /// list, which is the list the COURSES grid draws cards from. Kept apart from `_offered`,
        /// because the list is read before this mod's frame-loop offer runs.
        /// Whether the line saying the course went into the course list as a scene loaded has been
        /// said. Scenes load often enough in a session that the line belongs to the first of them.
        private static bool _pickerTold;
        /// Whether the course is in the master course list - what quickplay and the course pages read -
        /// and how many times that list was asked for and answered nothing, for the one line that says
        /// it never reached the menu. Kept apart from the offer, because the offer waits for the game's
        /// layout lists and this waits for the menu.
        private static bool _masterAdded;
        private static int _masterTries;
        /// When the master course list is next asked for. Its own timer, because the offer above waits
        /// for the game's layout lists and this waits for the menu.
        private static float _masterNextTry;

        /// Whether the line that says the read could not take the card has been said, for the same reason.
        private static bool _pickerFailedTold;
        private static bool _forced;
        private static bool _applied;
        private static string _offerNote = "";
        private static string _scene = "";
        private static string _appliedScene = "";

        private static CourseLayout[] _layouts;
        private static CourseCondition[] _conditions;
        private static string _baseId = "";
        private static string _baseScene = "";

        /// Which layout's air the field is flown in, and why that one. Set from the round's readings
        /// before the field is built, and said in the lines that report the field: a flight read back
        /// after a run has to be read against the wind it was thrown into, and a range that offered
        /// four of them cannot say which one a row was flown in from the row alone.
        private static int _weatherIndex = DrivingRange.DefaultLayoutIndex;
        private static string _weatherReason = "";
        /// A `TechDisc.DrivingRangeLayout` key that names no layout is said once per session: it is
        /// a wrong word in a file, not something the field can retry out of.
        private static bool _layoutKeyTold;

        private static float _fieldY;
        private static float _terrainPivotY;
        private static float _terrainSizeY;
        private static int _groundTexIndex;
        private static int _alphamapLayers;
        // What the field is painted with, said in the line that reports the field: a clone of the
        // course's own ground material or a flat colour, which is the difference between a field that
        // reads as ground and one that reads as a white sheet.
        private static string _fieldMaterialNote = "";

        /// The scene's ground-like materials, named in the log. The field's paint has to come from
        /// something the course already ships, and which of them reads as a field is not knowable
        /// from here - the first run borrowed `M_Teepad_Grass`, which turned out to be a wooden deck
        /// texture - so the candidates are listed and the choice is said in words.
        private static readonly List<string> _materialCandidates = new List<string>();
        private static string _airNote = "";

        private static GameObject _field;
        private static Terrain _terrain;

        // The play area the clearing rule measures against: the line from the tee to where the
        // target was put, thickened by `DrivingRange.ClearRadiusM`.
        private static float _teeX, _teeZ, _targetX, _targetZ;

        // What the field replaced, kept so that leaving the range hole can put the hole back. A
        // course change reloads the scene and the hole comes back on its own, but a session can
        // reach another hole without a reload, and a terrain left with its collider off and its
        // props hidden is a hole whose ground and fairway have gone - which would be read as a
        // physics difference by whoever plays it next.
        private static UnityEngine.TerrainCollider _collider;
        private static bool _colliderWas;
        private static bool _foliageWas;
        // Whether the `Terrain` component was drawing before the field took it out. The component is
        // what paints the hillside - a terrain's surface is not a `Renderer` in the hierarchy, so
        // hiding renderers never hid it and a plane laid over a terrain still showed the terrain.
        private static bool _terrainWas = true;
        private static readonly List<GameObject> _cleared = new List<GameObject>();
        private static CourseCondition _conditionWas;
        private static int _conditionSeed;
        private static string _readingsNote = "";

        private static int _clearedCount;
        private static int _trees;
        private static int _details;
        private static int _movers;
        private static int _objectsRead;
        private static int _targetMoved;

        /// The target that was put out to `DrivingRange.TargetDistanceM`, and where it stood before.
        /// The scene reloads on a course change and the basket comes back with it, but a session can
        /// reach another hole without one, and a hole left with its basket a kilometre away is a hole
        /// somebody else would play wrong.
        private static UnityEngine.Transform _basketTransform;
        private static Vector3 _basketWasPos;
        // What stays on the field that still draws something, for the line that says the field is
        // built: a swingset that survived the clearing shows up here by its own name.
        private static readonly List<string> _keptDrawers = new List<string>();

        private static float _nextTry;
        // The field's own retry clock. It is separate from `_nextTry` because the two share a frame
        // and not a job: while the card is offered and no field is built, `_nextTry` is spent on
        // keeping the card in the game's lists, and a field that asked the same clock found it
        // already spent on every single second - which is how a picked card came to load the course
        // it borrowed, with nothing said about it.
        private static float _fieldNextTry;
        private static float _introNextTry;
        private static DrivingRange.Stage _lastStage = DrivingRange.Stage.Off;
        private const float RetrySec = 1f;

        // The course the course-introduction screen showed last time it was up. That screen is the
        // one that loads a hole's scene, so it is the player's pick of a course, read from the game
        // rather than guessed at. It is cleared when another course's screen is shown and when the
        // field is handed back, so a pick belongs to the round it was made for.
        private static string _introLayout = "";
        private static bool _introIsRange;
        private static int _introLayoutIndex = -1;

        // What the field was recognised from, for the line that says the field is built, and the
        // last hole whose round said it was not the range - said once per hole, not once a frame.
        private static string _namedBy = "";
        private static string _notRangeToldFor = "";
        private static string _notBuiltToldFor = "";
        private static string _watchedScene = "";
        private static string _probeScene = "";
        private static bool _readErrTold;
        private static bool _introErrTold;

        /// <summary>Called every frame from the plugin's loop. The offer waits for the game's own
        /// layouts to arrive (they come from addressables, asynchronously), and the field waits for
        /// a hole that has finished loading.</summary>
        internal static void Tick(float unscaledTime)
        {
            try
            {
                if (OfferCourse && !_offered && unscaledTime >= _nextTry)
                {
                    _nextTry = unscaledTime + RetrySec;
                    TryOffer();
                }
                else if (_offered && !_applied && unscaledTime >= _nextTry)
                {
                    // A layout list the game rebuilt after the offer would have dropped the card;
                    // putting it back is the same offer, so the card cannot vanish mid-session.
                    _nextTry = unscaledTime + RetrySec;
                    if (!IsInGameLists()) TryOffer();
                }

                if (OfferCourse && _offered && !_masterAdded && unscaledTime >= _masterNextTry)
                {
                    // The master course list is the menu's, and the menu arrives after the layout lists
                    // do, so a course offered on the splash scene is not yet in the list quickplay and
                    // the course pages read. This has its own timer because the offer retry above waits
                    // for something else, and it is not given up on.
                    _masterNextTry = unscaledTime + RetrySec;
                    AddToMasterList();
                }

                KeepField(unscaledTime);

                // Say the stage whenever it moves: a card added, a hole become the field, a hole
                // left. The startup line says what the keys asked for; this says what the session
                // actually reached, which is what a flight read afterwards has to be read against.
                var now = Stage;
                if (now != _lastStage)
                {
                    _lastStage = now;
                    TechDiscInputPlugin.Log.LogInfo("driving range: " + StatusLine());
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the course could not be kept up: " + e.Message);
            }
        }

        // ---- the course, added to the game's own lists ----

        /// <summary>Build the layout and add it where the game's course look-ups read. Returns
        /// whether the card is in, and says what it borrowed either way.</summary>
        private static void TryOffer()
        {
            // A layout to borrow a scene from. The addressable list is the one this offer normally
            // reads; the course picker's own list is the other place the shipped layouts are, and the
            // picker is asked for its list before this offer runs, so a borrow has to be possible from
            // whichever of the two holds them at the moment the asking happens.
            var borrow = BorrowableLayouts(out var borrowedFrom);
            if (borrow == null)
            {
                _offerNote = "waiting for the game's own course layouts to load, because the range " +
                             "borrows one of their scenes";
                return;
            }

            var ids = new string[borrow.Length];
            var names = new string[borrow.Length];
            var scenes = new string[borrow.Length];
            for (int i = 0; i < borrow.Length; i++)
            {
                var l = borrow[i];
                ids[i] = l == null ? "" : l.layoutID;
                names[i] = l == null ? "" : l.displayName;
                scenes[i] = l == null ? "" : l.sceneName;
            }

            int pick = DrivingRange.ChooseBase(ids, names, scenes, WantedBase);
            if (pick < 0)
            {
                _offerNote = "not added: no loaded layout is " +
                             (string.IsNullOrWhiteSpace(WantedBase)
                                 ? "in a scene this build can load - the layouts loaded are " + Join(scenes)
                                 : "the layout TechDisc.DrivingRangeBaseLayout names (" + WantedBase +
                                   "); the layouts loaded are " + Join(scenes) + ")");
                TechDiscInputPlugin.Log.LogError("driving range: " + _offerNote);
                _offered = true;      // said once; a wrong key is fixed in the file, not retried
                return;
            }

            var baseLayout = borrow[pick];
            _baseId = baseLayout.layoutID;
            _baseScene = baseLayout.sceneName;

            if (_layouts == null) BuildCourse(baseLayout);

            AddToGameLists();
            _offered = true;
            _offerNote = "card added as " + DrivingRange.DisplayName + " (CourseID " + DrivingRange.CourseIdValue +
                         ") with " + _layouts.Length + " layouts over one field ("
                         + DrivingRange.LayoutListText() + "), borrowing " + (_baseId ?? "?") + "'s scene " +
                         (_baseScene ?? "?") + " and its hole from " + borrowedFrom +
                         "; the layout played brings its air with it";
            TechDiscInputPlugin.Log.LogInfo("driving range: " + _offerNote + ". " + DrivingRange.TerrainSentence() +
                                            ". " + DrivingRange.LayoutsSentence(WantedLayout) + ". " +
                                            DrivingRange.WindSentence(DrivingRange.DefaultLayoutIndex) + ". " +
                                            DrivingRange.WindSentence(DrivingRange.LayoutOptions.Length - 1) + ".");
        }

        /// The course's own objects, built once per session: one weather record per layout, then one
        /// layout per option over the borrowed scene. The conditions come first because a layout
        /// carries its own weather as its default, and a card played from the menu should bring its
        /// air into the hole before any patch of this mod runs.
        private static void BuildCourse(CourseLayout baseLayout)
        {
            var options = DrivingRange.LayoutOptions;
            var conditions = new CourseCondition[options.Length];
            for (int i = 0; i < options.Length; i++) conditions[i] = BuildCondition(options[i]);
            var layouts = new CourseLayout[options.Length];
            for (int i = 0; i < options.Length; i++) layouts[i] = BuildLayout(options[i], baseLayout, conditions);
            _conditions = conditions;
            _layouts = layouts;
        }

        /// The layout one option is, built over the layout it borrows. The borrowed fields are the
        /// ones that make a card playable - the scene, the hole, the country, the art, the modes -
        /// and the ones the range is about are its own: the weather, the field's words and the
        /// difficulty the card's slider shows for the wind. Everything else is the same under every
        /// option, which is what makes two throws on two of them comparable.
        private static CourseLayout BuildLayout(DrivingRange.LayoutOption o, CourseLayout baseLayout,
                                                CourseCondition[] conditions)
        {
            var l = UnityEngine.ScriptableObject.CreateInstance<CourseLayout>();

            l.name = o.DisplayName;
            l.courseID = (CourseLayout.CourseID)DrivingRange.CourseIdValue;
            l.layoutID = o.LayoutId;
            l.displayName = o.DisplayName;
            // The card's own words. `curiosaText` is the one text field a layout carries in this
            // build, and it is what the card and the teesign read - so each option says the wind it
            // flies rather than the course's general line.
            l.curiosaText = o.Description;

            // The scene this build can load, and the hole the field is put onto. `sceneName` is
            // the unified scene name the game loads and reads the hole out of, so it is the
            // borrowed layout's own; there is no scene path on a layout in this build.
            l.sceneName = baseLayout.sceneName;
            l.holePinVariants = baseLayout.holePinVariants;

            l.country = baseLayout.country;
            l.courseLogo = baseLayout.courseLogo;
            l.layoutPreviewImageTexture = baseLayout.layoutPreviewImageTexture;
            l.coursePreviewImageTexture = baseLayout.coursePreviewImageTexture;
            l.coursePreviewDictionary = baseLayout.coursePreviewDictionary;
            l.layoutColor = baseLayout.layoutColor;
            l._nonCompetitiveModes = baseLayout._nonCompetitiveModes;
            l.teesignHolePrefixText = baseLayout.teesignHolePrefixText;

            l.coursePar = DrivingRange.CoursePar;
            l.courseLength = DrivingRange.CourseLengthM;
            l.difficulty = o.Difficulty;
            l.scratchScore = DrivingRange.ScratchScore;
            l.pointsPerThrow = DrivingRange.PointsPerThrow;

            // The weather the card brings with it: an option played from the menu is flown in its own
            // air before any patch of this mod runs, because the hole itself says that wind.
            int i = o.Index;
            l.defaultCourseCondition = conditions != null && i >= 0 && i < conditions.Length
                                       ? conditions[i] ?? BuildCondition(o)
                                       : BuildCondition(o);

            return l;
        }

        /// One layout's weather. It is a `CourseCondition` rather than a patch in front of
        /// `GetWindAtPos` so the hole is the thing that blows: the HUD's wind label, the round setup
        /// line and the telemetry row's wind column all read this asset and all say the same thing as
        /// the flight. `windDescriptor` is the sentence the round-setup panel prints for it, so the
        /// wind is stated where a person reads the weather, not only in the log.
        private static CourseCondition BuildCondition(DrivingRange.LayoutOption o)
        {
            var c = UnityEngine.ScriptableObject.CreateInstance<CourseCondition>();
            c.id = o.ConditionId;
            c.conditionName = o.ConditionName;
            c.windSpeed = o.WindSpeed;
            c.windSpeedName = o.ConditionWindName;
            c.windDescriptor = o.ConditionDescriptor;
            // The wind arrow the HUD draws for a condition. Calm has nothing to point at, so it
            // carries no colour rather than the colour of some other condition's wind; a wind layout
            // draws its arrow, because there is a direction to point at.
            c.windIndicatorColor = new UnityEngine.Color(0.55f, 0.75f, 0.85f, o.WindSpeed > 0f ? 1f : 0f);
            return c;
        }

        /// Put the layouts and their weather where the game's own look-ups read them:
        /// `CourseLayout.layout_dict` and `layout_list`, `CourseLayout.LayoutOrder` (the layouts a
        /// course id is offered as - one entry here, holding all four), `CourseManager.courseLayouts`,
        /// `CourseCondition`'s own two lists, and `SoloConfiguration.courses` - the solo mode's list,
        /// which is how this build's offline front end reaches a course card at all and the list that
        /// offers a course's layouts as the options it is played at.
        private static void AddToGameLists()
        {
            var added = 0;
            if (_layouts == null || _conditions == null) return;

            try
            {
                var dict = CourseLayout.layout_dict;
                if (dict != null)
                    for (int i = 0; i < _layouts.Length; i++)
                        if (_layouts[i] != null && !dict.ContainsKey(_layouts[i].layoutID))
                        {
                            dict.Add(_layouts[i].layoutID, _layouts[i]);
                            added++;
                        }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: layout_dict could not take the card: " + e.Message);
            }

            try
            {
                var list = CourseLayout.layout_list;
                if (list != null)
                    for (int i = 0; i < _layouts.Length; i++)
                        if (_layouts[i] != null && !list.Contains(_layouts[i]))
                        {
                            list.Add(_layouts[i]);
                            added++;
                        }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: layout_list could not take the card: " + e.Message);
            }

            try
            {
                // One course id, four layouts: this is the entry the game's course list groups a
                // course's options from, so writing only the calm one would offer a course of one
                // layout and leave the three winds in no list at all.
                var cid = (CourseLayout.CourseID)DrivingRange.CourseIdValue;
                var order = CourseLayout.LayoutOrder;
                if (order != null && !order.ContainsKey(cid))
                {
                    var ids = new Il2CppStringArray(_layouts.Length);
                    for (int i = 0; i < _layouts.Length; i++) ids[i] = _layouts[i].layoutID;
                    order.Add(cid, ids);
                    added++;
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: LayoutOrder could not take the card: " + e.Message);
            }

            // The weather in the condition lists too, so a look-up of `driving_range_wind_strong`
            // finds it: the round-setup panel reads conditions by id and a condition the round picked
            // has to be in the list the panel reads.
            try
            {
                var conditions = CourseCondition.condition_list;
                var cdict = CourseCondition.condition_dict;
                for (int i = 0; i < _conditions.Length; i++)
                {
                    var c = _conditions[i];
                    if (c == null) continue;
                    if (conditions != null && !conditions.Contains(c))
                    {
                        conditions.Add(c);
                        added++;
                    }
                    if (cdict != null && !cdict.ContainsKey(c.id))
                    {
                        cdict.Add(c.id, c);
                        added++;
                    }
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the range's conditions could not be added to " +
                                                 "the game's condition lists: " + e.Message);
            }

            var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
            if (cm != null)
            {
                try
                {
                    var arr = cm.courseLayouts;
                    if (arr != null)
                    {
                        var kept = new List<CourseLayout>();
                        for (int i = 0; i < arr.Length; i++)
                            if (arr[i] != null) kept.Add(arr[i]);
                        int grownBy = 0;
                        for (int i = 0; i < _layouts.Length; i++)
                        {
                            bool has = false;
                            for (int k = 0; k < kept.Count; k++)
                                if (SameHandle(kept[k], _layouts[i])) { has = true; break; }
                            if (!has) { kept.Add(_layouts[i]); grownBy++; }
                        }
                        if (grownBy > 0)
                        {
                            var grown = new Il2CppReferenceArray<CourseLayout>(kept.Count);
                            for (int i = 0; i < kept.Count; i++) grown[i] = kept[i];
                            cm.courseLayouts = grown;
                            added += grownBy;
                        }
                    }
                }
                catch (Exception e)
                {
                    TechDiscInputPlugin.Log.LogError("driving range: CourseManager.courseLayouts could not take " +
                                                     "the card: " + e.Message);
                }
            }

            try
            {
                // The solo list is not a field of a scene object: the asset comes from the game's
                // own resource service, which is where `SoloModeViewController` reads it from too.
                var svc = Dgm.Modules.Services.Core.ServiceResourceManager.Instance;
                var solo = svc == null ? null : svc.SoloConfiguration;
                if (solo != null && solo.courses != null)
                {
                    var courses = solo.courses;
                    bool has = false;
                    for (int i = 0; i < courses.Count; i++)
                    {
                        var c = courses[i];
                        if (c != null && c.courseId == DrivingRange.SoloCourseId) has = true;
                    }
                    if (!has)
                    {
                        // Every layout of the course, in the order the course lists them, and none of
                        // them behind a score: a range is not unlocked, it is the field you throw on,
                        // and an option the solo front end hid behind `challengeScore` would be a
                        // wind nobody can reach from a card.
                        var layouts = new Il2CppReferenceArray<SoloConfiguration.SoloLayout>(_layouts.Length);
                        for (int i = 0; i < _layouts.Length; i++)
                            layouts[i] = new SoloConfiguration.SoloLayout
                            {
                                layout = _layouts[i],
                                challengeScore = 0,
                                reward = 0,
                            };
                        var course = new SoloConfiguration.SoloCourse
                        {
                            courseId = DrivingRange.SoloCourseId,
                            name = DrivingRange.SoloCourseName,
                            description = DrivingRange.CourseDescription,
                            previewImage = _layouts[0] != null ? _layouts[0].courseLogo : null,
                            courseLogoImage = _layouts[0] != null ? _layouts[0].courseLogo : null,
                            layouts = layouts,
                        };
                        courses.Add(course);
                        added++;
                        TechDiscInputPlugin.Log.LogInfo("driving range: the solo course list now holds " +
                                                       DrivingRange.DisplayName + " with " + _layouts.Length +
                                                       " layouts, which is how the offline game's own front " +
                                                       "end reaches the card and the wind it is played at");
                    }
                }
            }
            catch (Exception e)
            {
                // The solo list is one of the ways to a card, not the only one: a session that
                // cannot add it can still take the field onto its hole with Debug.DrivingRangeOnHole.
                TechDiscInputPlugin.Log.LogError("driving range: the solo course list could not take the card " +
                                                 "(" + e.Message + "); the card is still playable wherever the " +
                                                 "game's course lists are the way to a tee, and " +
                                                 "Debug.DrivingRangeOnHole reaches the field without a card");
            }

            if (added == 0 && _offered)
                TechDiscInputPlugin.Log.LogInfo("driving range: the card is already in the game's lists; nothing added");
        }

        /// <summary>Put the course in the master course list as a scene loads, before that scene's own
        /// Start calls run.
        /// `DGMMenuManager.CoursesData` - the master course list - is what quickplay, the course pages
        /// and any screen that builds itself from the course list read, so a course missing from it is a
        /// course those screens cannot reach. The scene-loaded event falls between a scene's Awake calls
        /// and its Start calls, which is the last moment before a scene's own screens are built: the
        /// frame loop's offer runs in an Update, a frame after those Starts, and a screen built from a
        /// list is built once and kept.
        ///
        /// No Harmony patch reaches this moment either, and each of the three that were tried is said in
        /// `Plugin`, so this is the seam the list is written through rather than a preference.
        ///
        /// Called for every scene and cheap after the first: once the course is in the list it answers at
        /// once and does nothing.</summary>
        internal static void OfferForScene(string sceneName)
        {
            if (!OfferCourse || _masterAdded) return;
            try
            {
                // The offer, made here if the frame loop has not made it yet. A scene that loads brings
                // its own shipped layouts with it, and one of those is a scene to borrow, so an offer can
                // be made at this moment even before the addressable list has arrived.
                if (!_offered) TryOffer();
                if (!_offered) return;          // still loading; the frame loop keeps asking
                AddToMasterList();
                if (_masterAdded && !_pickerTold)
                {
                    _pickerTold = true;
                    TechDiscInputPlugin.Log.LogInfo("driving range: " + DrivingRange.DisplayName + " is in the " +
                                                    "course list as the scene " + (sceneName ?? "?") + " loads, " +
                                                    "which is the list quickplay, the course pages and any screen " +
                                                    "built from the course list reads");
                }
            }
            catch (Exception e)
            {
                // The list is one way to a hole, not the only one: a session that cannot put the course in
                // it still has the solo list, and still has Debug.DrivingRangeOnHole. Said once, because
                // this runs on every scene load and a build fact is not something to log forty times.
                SayPickerFailedOnce(e.Message);
            }
        }

        /// <summary>Put the course in the master course list, which is the menu manager's own list and
        /// the menu manager belongs to the menu scene - so this is retried from `Tick` for a session that
        /// reaches the offer before the menu exists, as well as from the scene-loaded hook.
        ///
        /// One entry, not four: the screens that read this list take a course per entry, and the four
        /// layouts are the options on the course's own page, which reads them out of `CourseLayout`'s
        /// order for the course id. The calm layout is the entry, because it is the course's first layout
        /// and the one its id names.
        ///
        /// Written outside any hook on the game's own UI building: this lengthens a list a caller may be
        /// part-way through walking, and a frame-loop tick and a scene-loaded handler are not inside such
        /// a caller.
        ///
        /// Returns whether the course is in that list now.</summary>
        private static bool AddToMasterList()
        {
            if (_masterAdded) return true;
            try
            {
                var menu = UnityEngine.Object.FindAnyObjectByType<Dgm.UI.Managers.DGMMenuManager>();
                // The manager's own static `Instance` is what the game's code uses, but a plugin can be
                // handed a substitute class wrapper by the interop layer - this build logs
                // `Class::Init signatures have been exhausted, using a substitute!` - so the live
                // component is looked for in the scene, which answers whether the static does.
                if (menu == null)
                {
                    // Say it once after a minute of trying, so a session whose course never reached the
                    // menu's list says why rather than leaving a course with no word about it.
                    _masterTries++;
                    if (_masterTries == 20)
                        TechDiscInputPlugin.Log.LogWarning("driving range: the master course list has not been " +
                                                           "reached - no Dgm.UI.Managers.DGMMenuManager object is " +
                                                           "in the scene yet, so the " + DrivingRange.DisplayName +
                                                           " card is in the game's layout lists and the solo list " +
                                                           "only, and a hole is reached with " +
                                                           "Debug.DrivingRangeOnHole");
                    return false;
                }
                var master = menu.CoursesData;
                if (master == null) return false;
                for (int i = 0; i < master.Count; i++)
                {
                    var cl = master[i];
                    if (cl != null && DrivingRange.IsRangeLayout(cl.layoutID, cl.displayName))
                    {
                        _masterAdded = true;      // something already put it there; nothing to add
                        return true;
                    }
                }
                if (_layouts == null || _layouts[0] == null) return false;
                master.Add(_layouts[0]);
                _masterAdded = true;
                TechDiscInputPlugin.Log.LogInfo("driving range: the master course list now holds " +
                                                DrivingRange.DisplayName + ", which is what quickplay, the " +
                                                "course pages and any screen built from the course list reads");
                return true;
            }
            catch (Exception e)
            {
                SayPickerFailedOnce(e.Message);
                return false;
            }
        }

        /// The layouts a scene can be borrowed from, in the order the two places that hold them are
        /// tried: the addressable list the game keeps, then the list the course picker draws its cards
        /// from. Both hold the shipped `CourseLayout` assets. Returns null when neither has arrived,
        /// which is the loading case, and says which one answered.
        private static CourseLayout[] BorrowableLayouts(out string from)
        {
            var list = CourseLayout.layout_list;
            if (list != null && list.Count > 0)
            {
                var a = new CourseLayout[list.Count];
                for (int i = 0; i < list.Count; i++) a[i] = list[i];
                from = "the game's layout list";
                return a;
            }

            var menu = UnityEngine.Object.FindAnyObjectByType<Dgm.UI.Managers.DGMMenuManager>();
            var master = menu == null ? null : menu.CoursesData;
            if (master != null && master.Count > 0)
            {
                var a = new CourseLayout[master.Count];
                for (int i = 0; i < master.Count; i++) a[i] = master[i];
                from = "the course picker's own course list";
                return a;
            }
            from = "";
            return null;
        }

        private static void SayPickerFailedOnce(string why)
        {
            if (_pickerFailedTold) return;
            _pickerFailedTold = true;
            TechDiscInputPlugin.Log.LogError("driving range: the course picker's course list could not take " +
                                             "the card (" + why + "); the layouts are still in the game's layout " +
                                             "lists and the solo list, so the card is offered wherever those are " +
                                             "the way to a tee, and Debug.DrivingRangeOnHole reaches the field " +
                                             "without a card");
        }

        /// Whether the layouts are still where they were put. The game reloads its layout list from
        /// addressables, and a reload that dropped the card is worth putting it back for. Every
        /// layout id answers, because a reload that took the three wind layouts and left the calm one
        /// would leave a course whose card offers one option of four.
        private static bool IsInGameLists()
        {
            try
            {
                var dict = CourseLayout.layout_dict;
                if (dict == null || _layouts == null) return true;    // a look-up that threw is not evidence the card went away
                for (int i = 0; i < _layouts.Length; i++)
                    if (_layouts[i] != null && !dict.ContainsKey(_layouts[i].layoutID)) return false;
                return true;
            }
            catch (Exception)
            {
                return true;    // a look-up that threw is not evidence the card went away
            }
        }

        private static string Join(string[] a)
        {
            if (a == null || a.Length == 0) return "none";
            var s = "";
            for (int i = 0; i < a.Length && i < 12; i++) s += (i > 0 ? ", " : "") + (string.IsNullOrEmpty(a[i]) ? "?" : a[i]);
            return s + (a.Length > 12 ? " (and " + (a.Length - 12) + " more)" : "");
        }

        // ---- the field, put onto the hole that is loaded ----

        /// <summary>Keep the scene as the field while the range is being played, and stop saying so
        /// the moment it is not. A round restart is a course load (`HoleHarness` says the scene is
        /// reloaded and its colliders rebuilt), so the field is rebuilt whenever it has gone.</summary>
        private static void KeepField(float unscaledTime)
        {
            var sceneName = ActiveSceneName();

            // A scene that is not the one the field was built in is a scene the field is not in.
            if (_applied && sceneName != _appliedScene) Reset();
            _scene = sceneName;

            if (!OfferCourse && !ForceOnHole) { if (_applied) Reset(); return; }

            var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
            var round = RoundManager.currentRound;
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();

            // Say once per course scene that the range is offered, that this scene is the one being
            // looked at, and what the scene answers to the three lookups the field needs. A hole
            // whose objects are not there yet and a scene that has none of them are different things,
            // and both look the same from outside: a fairway that stayed a fairway.
            if (OfferCourse && !_applied && DrivingRange.SceneIsBuiltIn(sceneName) && sceneName != _watchedScene)
            {
                _watchedScene = sceneName;
                TechDiscInputPlugin.Log.LogInfo("driving range: the loaded scene is " + sceneName + ", one of the " +
                                                "course scenes this build can hold a field in, and " +
                                                DrivingRange.DisplayName + " is offered. PlayerBehaviour: " +
                                                (player == null ? "none" : player.playerState.ToString()) +
                                                "; CourseManager: " + (cm == null ? "none" : "in the scene") +
                                                "; RoundManager.currentRound: " +
                                                (round == null ? "empty" : round.GetType().Name) + ". " +
                                                PlayerStateSentence());
            }

            if (Probe && !_applied && sceneName != _probeScene && player != null &&
                player.playerState == PlayerState.ReadyToThrow)
            {
                _probeScene = sceneName;
                DumpWorld(sceneName);
            }

            // The field stands while the scene it was built in is loaded, and what decided it is
            // not asked again. A running round answers some of those readings with the layout its
            // gameplay scene was authored with - the borrowed course, whatever the player picked -
            // so asking a field mid-round whether it is still the range would take the ground out
            // from under a disc that is flying it.
            if (_applied)
            {
                if (cm == null) { Reset(); return; }
                // A hole load or a round restart destroys the scene's objects, and the plane goes
                // with them. Putting it back is the same build, on the same one height, and on the
                // same condition: a hole that has not finished loading has a tee pad to put nothing
                // under.
                if (_field == null && player != null && player.playerState == PlayerState.ReadyToThrow &&
                    unscaledTime >= _fieldNextTry)
                {
                    _fieldNextTry = unscaledTime + RetrySec;
                    Apply(cm, sceneName);
                }
                return;
            }

            // The course-introduction screen is only up for the seconds between picking a card and
            // loading a hole, so it is read on its own clock rather than on the build's.
            if (unscaledTime >= _introNextTry)
            {
                _introNextTry = unscaledTime + RetrySec;
                ReadCourseIntroduction();
            }

            var readings = ReadReadings(cm, round, sceneName);
            _forced = !readings.SaysRange && ForceOnHole;

            // Nothing is built yet, so wait for a hole that has finished loading: the game
            // instantiates the hole prefabs after the scene loads, and flattening before that would
            // put the field under a tee pad that has not been placed yet. `ReadyToThrow` is the state
            // a hole is in once its basket and player exist, which is what `HoleHarness.TeeReady`
            // waits for on the same reason.
            // A menu has no player, no round and no course manager, and has nothing to say about a
            // field. Any one of the three is enough to be in a round, because a scene whose hole is
            // still loading can hold two of them and not the third - and which of the three is
            // missing is the thing the waiting line has to name.
            if (player == null && cm == null && round == null)
            {
                SayNothingInScene(sceneName);
                return;
            }
            if (player == null || player.playerState != PlayerState.ReadyToThrow)
            {
                SayNotBuiltYet(sceneName, player, readings);
                return;
            }
            if (!readings.SaysRange && !ForceOnHole) { SayNotTheRange(sceneName, readings); return; }

            // Building needs the course manager: it is what the calm weather is loaded onto.
            if (cm == null) { SayNotBuiltYet(sceneName, player, readings); return; }

            if (unscaledTime < _fieldNextTry) return;
            _fieldNextTry = unscaledTime + RetrySec;
            _namedBy = readings.NamedBy();
            _readingsNote = readings.Explain();
            // The air is settled from the readings before the field is built, so the build line and
            // the weather it puts on the hole name the same layout: the option this round is played
            // at, or - with no layout named - the one the config key says, or the calm field.
            _weatherIndex = DrivingRange.WeatherLayoutIndex(readings.RangeLayoutIndex, WantedLayout);
            _weatherReason = DrivingRange.WeatherLayoutReason(readings.RangeLayoutIndex, WantedLayout);
            SayUnknownLayoutKeyOnce();
            Apply(cm, sceneName);
        }

        /// A `TechDisc.DrivingRangeLayout` that names none of the layouts is a word in a file that no
        /// field can retry out of, so it is said once and it says what was flown instead.
        private static void SayUnknownLayoutKeyOnce()
        {
            if (_layoutKeyTold || string.IsNullOrWhiteSpace(WantedLayout) ||
                DrivingRange.LayoutIndexFromKey(WantedLayout) >= 0) return;
            _layoutKeyTold = true;
            TechDiscInputPlugin.Log.LogError("driving range: TechDisc.DrivingRangeLayout names " +
                                             WantedLayout.Trim() + ", which is none of the " +
                                             DrivingRange.LayoutOptions.Length + " layouts of " +
                                             DrivingRange.DisplayName + " - they are " +
                                             DrivingRange.LayoutListText() + ", by id, by card name or by " +
                                             "the weather each carries. A hole made into a field with no " +
                                             "layout named is flown in " +
                                             DrivingRange.WindText(DrivingRange.DefaultLayoutIndex) + "; " +
                                             "a layout pressed on the card still brings its own air.");
        }

        /// Every place the game says what course this round plays. None of them is the whole answer
        /// on its own - see `DrivingRange.CourseReadings` - so all are read and any one of them
        /// naming the range is enough. Each reading is asked inside the same guard because a layout
        /// the game has not finished loading answers nothing rather than throwing.
        private static DrivingRange.CourseReadings ReadReadings(CourseManager cm, RoundManager round, string sceneName)
        {
            var r = DrivingRange.CourseReadings.Nothing(sceneName);
            try
            {
                r.ManagerFound = cm != null;
                r.RoundKind = round == null ? "" : round.GetType().Name;
                var props = round != null ? round.roundProperties : null;
                if (props != null)
                {
                    r.RoundLayout = NameOf(props.layout);
                    r.RoundLayoutIsRange = IsRangeLayout(props.layout);
                    TakeLayoutIndex(ref r, LayoutIndexFor(props.layout));
                    var cond = props.conditions;
                    if (cond != null)
                        r.Condition = (string.IsNullOrEmpty(cond.id) ? (cond.conditionName ?? "") : cond.id) +
                                      " at " + cond.windSpeed.ToString("0.0") + " m/s";
                    // Only this course's own weather records say the range. A shipped course whose
                    // wind happens to be 0 is calm and is not the range.
                    int ci = ConditionIndexFor(cond);
                    r.ConditionIsCalm = ci == 0;
                    r.ConditionIsRangeWind = ci > 0;
                    // A round carrying one of this course's weathers says which layout of the course
                    // it plays even where no reading carries a layout at all.
                    if (ci >= 0) TakeLayoutIndex(ref r, ci);
                }

                var offlineLayout = (round as OfflineRoundManager)?.selectedCourseLayout;
                r.OfflineLayout = NameOf(offlineLayout);
                r.OfflineLayoutIsRange = IsRangeLayout(offlineLayout);
                TakeLayoutIndex(ref r, LayoutIndexFor(offlineLayout));

                var course = (round as SoloRoundManager)?.selectedCourse;
                if (course != null)
                {
                    r.SoloCourse = CourseNameOf(course);
                    r.SoloCourseIsRange = DrivingRange.IsRangeCourse(course.courseId, course.name) ||
                                          CourseHoldsRangeLayout(course);
                }

                var toPlay = cm == null ? null : cm.layoutToPlay;
                r.LayoutToPlay = NameOf(toPlay);
                r.LayoutToPlayIsRange = IsRangeLayout(toPlay);

                r.CourseIntro = _introLayout;
                r.CourseIntroIsRange = _introIsRange;
                TakeLayoutIndex(ref r, _introLayoutIndex);
                // `layoutToPlay` is asked last of the layout readings: a running round answers it with
                // the layout its gameplay scene was authored with, which is the borrowed course, so it
                // decides the air only where nothing the player picked says anything.
                TakeLayoutIndex(ref r, LayoutIndexFor(toPlay));

                if (r.RangeLayoutIndex >= 0)
                {
                    var o = DrivingRange.LayoutAt(r.RangeLayoutIndex);
                    r.RangeLayout = o.LayoutId + " (" + o.DisplayName + ")";
                    r.RangeLayoutWind = DrivingRange.WindText(r.RangeLayoutIndex);
                }
            }
            catch (Exception e)
            {
                if (!_readErrTold)
                {
                    _readErrTold = true;
                    TechDiscInputPlugin.Log.LogError("driving range: what the round says its course is could " +
                                                     "not be read (" + e.Message + "); the field is built only " +
                                                     "when a reading names this course, or when " +
                                                     "Debug.DrivingRangeOnHole is on");
                }
            }
            return r;
        }

        /// The course-introduction screen is the one that loads a hole's scene, so the layout it
        /// carries is the player's pick of a course. Only a screen that is up is believed, and a
        /// screen showing another course clears the pick - the field is for the course that was
        /// chosen and for no other hole.
        private static void ReadCourseIntroduction()
        {
            try
            {
                foreach (var ci in UnityEngine.Object.FindObjectsOfType<CourseIntroduction>())
                {
                    if (ci == null) continue;
                    var go = ci.gameObject;
                    if (go == null || !go.activeInHierarchy) continue;
                    var l = ci.courseLayout;
                    if (l == null) continue;
                    _introLayout = NameOf(l);
                    _introIsRange = IsRangeLayout(l);
                    _introLayoutIndex = LayoutIndexFor(l);
                }
            }
            catch (Exception e)
            {
                if (!_introErrTold)
                {
                    _introErrTold = true;
                    TechDiscInputPlugin.Log.LogError("driving range: the course screen's layout could not be " +
                                                     "read (" + e.Message + "); the pick is read from the round " +
                                                     "instead");
                }
            }
        }

        /// What `PlayerState.ReadyToThrow` is asked for, in the words the log and a person share.
        private static string PlayerStateSentence()
        {
            return "PlayerState.ReadyToThrow is what says a hole has finished loading - building on a " +
                   "hole whose tee pad is not placed yet would put the plane under nothing.";
        }

        /// Say once per scene that a course scene is loaded and nothing in it says a round is being
        /// played. This is the last silent path in the watcher, and the one that leaves a person
        /// staring at a fairway with no word in the log: a player the scene has none of, a
        /// `CourseManager` the scene has none of and no round at all are three different failures, so
        /// all three are named.
        private static void SayNothingInScene(string sceneName)
        {
            var key = sceneName + "|nothing";
            if (key == _notBuiltToldFor) return;
            _notBuiltToldFor = key;
            TechDiscInputPlugin.Log.LogInfo("driving range: scene " + sceneName + " is loaded and " +
                                            DrivingRange.DisplayName + " is offered, and nothing in the scene " +
                                            "says a round is being played: no PlayerBehaviour, no CourseManager " +
                                            "and RoundManager.currentRound is empty. The field needs a finished " +
                                            "hole to build on and a CourseManager to load its calm weather onto, " +
                                            "so nothing is built. " + PlayerStateSentence());
        }

        /// Say once per hole that the card is offered and a hole is loaded, but the game does not
        /// say that hole is the range, and say what it did say. Silence here is what made a picked
        /// card read as a course that does nothing: the borrowed hole loaded, the field did not,
        /// and nothing in the log explained which reading was the one that said Canon.
        private static void SayNotTheRange(string sceneName, DrivingRange.CourseReadings readings)
        {
            var key = sceneName + "|" + readings.Explain();
            if (key == _notRangeToldFor) return;
            _notRangeToldFor = key;
            TechDiscInputPlugin.Log.LogInfo("driving range: a hole is loaded in scene " + sceneName + " and the " +
                                            "Driving Range card is offered, but the round does not say it is " +
                                            "the range - " + readings.Explain() + ". " + DrivingRange.DisplayName +
                                            " is built only when one of those readings names it; " +
                                            "Debug.DrivingRangeOnHole makes the hole this session loads the " +
                                            "field without the card being the way to a tee.");
        }

        /// Say once per hole that a hole is loaded and the field is not on it yet, and say what the
        /// session holds at that moment. A hole still loading, a scene with no `CourseManager` and a
        /// round the game has not built are three different waits, and a run that ends with no field
        /// and no word about it leaves a person to guess which of them it was.
        private static void SayNotBuiltYet(string sceneName, PlayerBehaviour player,
                                          DrivingRange.CourseReadings readings)
        {
            var state = player == null ? "no PlayerBehaviour in the scene" : player.playerState.ToString();
            var key = sceneName + "|" + state + "|" + readings.Explain();
            if (key == _notBuiltToldFor) return;
            _notBuiltToldFor = key;
            TechDiscInputPlugin.Log.LogInfo("driving range: the hole is in scene " + sceneName + " and the " +
                                            DrivingRange.DisplayName + " card is offered, and the field is not " +
                                            "built yet: " + state + ". " + PlayerStateSentence() + " " +
                                            readings.Explain() + ".");
        }

        /// A layout as a person reads it: its id, and the name the card shows.
        private static string NameOf(CourseLayout l)
        {
            if (l == null) return "";
            var id = l.layoutID ?? "";
            var name = l.displayName ?? "";
            if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(name)) return "?";
            return string.IsNullOrEmpty(name) ? id : id + " (" + name + ")";
        }

        private static string CourseNameOf(SoloConfiguration.SoloCourse c)
        {
            if (c == null) return "";
            var id = c.courseId ?? "";
            var name = c.name ?? "";
            if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(name)) return "?";
            return string.IsNullOrEmpty(name) ? id : id + " (" + name + ")";
        }

        /// Whether a layout is this course: one of the layouts this session built, or a name that
        /// says the range. The built objects count because a hand-written layout could carry the
        /// range's name and not this session's ids, and the layouts this session built are the ones
        /// whose weather and borrowed scene the field is made of.
        private static bool IsRangeLayout(CourseLayout l)
        {
            if (l == null) return false;
            return LayoutIndexFor(l) >= 0 || DrivingRange.IsRangeLayoutName(l.displayName);
        }

        /// Which of this course's layouts a layout record is: the object this session built answers
        /// by its native pointer, and after that its id or the name its card shows. -1 when it is
        /// some other course's layout, which is the answer that keeps a borrowed hole's own layout
        /// from deciding what air the field flies in.
        private static int LayoutIndexFor(CourseLayout l)
        {
            if (l == null) return -1;
            if (_layouts != null)
                for (int i = 0; i < _layouts.Length; i++)
                    if (_layouts[i] != null && SameHandle(l, _layouts[i])) return i;
            return DrivingRange.LayoutIndexOf(l.layoutID, l.displayName);
        }

        /// Which of this course's weather records a condition is, by pointer first and by id after;
        /// -1 when it is another course's breeze. The pointer answers first because a condition read
        /// back from a round is the same asset under a different wrapper each time it is read.
        private static int ConditionIndexFor(CourseCondition c)
        {
            if (c == null) return -1;
            if (_conditions != null)
                for (int i = 0; i < _conditions.Length; i++)
                    if (_conditions[i] != null && SameHandle(c, _conditions[i])) return i;
            return DrivingRange.ConditionIndexOf(c.id);
        }

        /// The first reading that names a layout of this course decides the air, so the readings are
        /// asked in the order a person's pick outranks the scene's default: the round's own layout,
        /// the offline round's layout, the condition the round carries, the course screen, and
        /// `layoutToPlay` last of all.
        private static void TakeLayoutIndex(ref DrivingRange.CourseReadings r, int index)
        {
            if (index >= 0 && r.RangeLayoutIndex < 0) r.RangeLayoutIndex = index;
        }

        /// Whether a solo course holds this course's layout. The solo list's entry is what a card
        /// is built from, so a round built from that entry is a round playing this course even when
        /// the round itself carries no layout at all.
        private static bool CourseHoldsRangeLayout(SoloConfiguration.SoloCourse c)
        {
            var layouts = c == null ? null : c.layouts;
            if (layouts == null) return false;
            for (int i = 0; i < layouts.Length; i++)
                if (IsRangeLayout(layouts[i] == null ? null : layouts[i].layout)) return true;
            return false;
        }

        /// Whether two game objects are the one object. The interop wrappers are not stable across
        /// reads, so the native pointer is what says it - `==` on a wrapper compares the wrapper,
        /// which would call the same course two different things.
        private static bool SameHandle(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase a,
                                       Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase b)
        {
            if (a == null || b == null) return false;
            return a.Pointer == b.Pointer;
        }

        /// Turn the loaded hole into the field. Each step counts what it moved; the line at the end
        /// is what a run reads to know the flight was thrown over a flat field.
        private static void Apply(CourseManager cm, string sceneName)
        {
            if (Probe) { _probeScene = sceneName; DumpWorld(sceneName); }

            _clearedCount = _trees = _details = _movers = _objectsRead = _targetMoved = 0;
            _cleared.Clear();
            _keptDrawers.Clear();
            _basketTransform = null;
            _collider = null;
            _foliageWas = true;
            _terrainWas = true;
            _conditionWas = null;
            _conditionSeed = 0;
            _notRangeToldFor = "";
            _notBuiltToldFor = "";

            var hole = CurrentHoleSettings(cm);
            Transform tee = hole?.ActiveTeepad?.transform;
            Transform basket = hole?.ActiveBasket?.transform;

            _terrain = FirstTerrain();

            // The field's height, measured before anything is moved or switched off. A raycast on
            // the terrain's own layer, because `Terrain.SampleHeight` is one of the reads this
            // course answers: asking it here would be asking the patch its own answer.
            float teeY = GroundYUnder(tee != null ? tee.position : Vector3.zero);
            float basketY = GroundYUnder(basket != null ? basket.position : Vector3.zero);
            float pivotY = _terrain != null ? _terrain.transform.position.y : 0f;
            _terrainPivotY = pivotY;
            var data = _terrain != null ? _terrain.terrainData : null;
            _terrainSizeY = data != null ? data.size.y : 0f;
            _alphamapLayers = data != null ? data.alphamapLayers : 0;

            _fieldY = DrivingRange.PickFieldHeight(teeY, basketY, pivotY);
            if (!DrivingRange.IsUsableHeight(_fieldY)) _fieldY = pivotY;

            // One surface under every landing: whatever texture the tee stands on is the texture
            // the whole field reports, so a roll cannot depend on where the disc happened to land.
            _groundTexIndex = ReadGroundTexture(tee != null ? tee.position : Vector3.zero);

            // Where the target goes, worked out before anything moves: the line from the tee to it is
            // the play area the clearing rule measures against, so it has to be known before the
            // sweep and not after the basket has gone.
            Vector3 teePos = tee != null ? tee.position : Vector3.zero;
            Vector3 basketPos = basket != null ? basket.position : teePos;
            var far = DrivingRange.TargetPositionFor(teePos.x, teePos.z, basketPos.x, basketPos.z);
            _teeX = teePos.x; _teeZ = teePos.z; _targetX = far[0]; _targetZ = far[1];

            BuildFieldPlane(tee, basket);
            SwitchTerrainOff();
            ClearVegetation();
            SetObjectsToField(tee, teeY);
            _targetMoved = MoveTargetFar(basket, teePos, basketPos, basketY, teeY);
            ClearPlayArea();
            // Said before the weather is put on, so the line that reports the air also says whether
            // something in front of `GetWindAtPos` is answering the samples instead of it. A run
            // that names a headwind at the range is a run that wants air moving over a flat field,
            // and the wind a layout carries is not meant to silence it.
            _airNote = WindHarness.Calm
                       ? "Debug.NoWind or TechDisc.ForceDisableWind is on, so the wind samples are answered " +
                         "calm by the harness rather than by this hole's weather"
                       : WindHarness.OverrideParsed
                         ? "Debug.WindOverride = " + WindHarness.OverrideSpec.Trim() + " is the air a disc flies " +
                           "here, in place of the " + DrivingRange.WindText(_weatherIndex) + " this layout " +
                           "carries - a headwind at a flat field is a test the range " +
                           "is for"
                         : "nothing else is in front of GetWindAtPos, so the air is the hole's own " +
                           DrivingRange.WindText(_weatherIndex);
            SetWeather(cm);

            _applied = true;
            _appliedScene = sceneName;

            TechDiscInputPlugin.Log.LogInfo("driving range: field built in scene " + sceneName +
                                            " at y " + _fieldY.ToString("0.00") + " over " +
                                            DrivingRange.FieldSpanM.ToString("0") + " m; terrain " +
                                            (_terrain != null ? _terrain.name : "none") + " off as ground, as " +
                                            "foliage and as paint; " + _trees + " terrain trees and " + _details +
                                            " detail patches gone with it; " + _clearedCount + " objects switched " +
                                            "off out of " + _objectsRead + " read, and " + _keptDrawers.Count +
                                            " objects that still draw something stayed" +
                                            (_keptDrawers.Count == 0 ? "" : ": " + string.Join("; ", _keptDrawers)) +
                                            "; " + _movers + " tee and basket objects set to the field and the " +
                                            "basket put " + DrivingRange.TargetDistanceM.ToString("0") + " m (" +
                                            DrivingRange.MetresToFeet(DrivingRange.TargetDistanceM) + " ft) out" +
                                            (_targetMoved > 0 ? "" : " - it did not move, so the hole still ends " +
                                             "after a short throw") +
                                            "; ground texture index " + _groundTexIndex + ", field material " +
                                            _fieldMaterialNote + "; the air over the field is " +
                                            DrivingRange.WindText(_weatherIndex) + " of layout " +
                                            DrivingRange.LayoutAt(_weatherIndex).DisplayName + ", from " +
                                            _weatherReason + "; " + DrivingRange.ClearedSentence() + ". " +
                                            (_forced ? "This hole is the field because Debug.DrivingRangeOnHole " +
                                                       "is on, and the hole's round says it is playing " +
                                                       _readingsNote + "."
                                                     : "The course being played is " + DrivingRange.DisplayName +
                                                       ", read from " + _namedBy + "; what the round says: " +
                                                       _readingsNote + "."));
        }

        /// Take the field out and hand the hole back: the plane destroyed, the terrain back as
        /// ground and as paint, its foliage drawing again, the props that were switched off switched
        /// back on, and the hole's own weather handed back to the weather manager the way the round
        /// handed it at the start. A course change reloads the scene and the hole comes back on its
        /// own, but a session can reach another hole without a reload, and a hole left with its
        /// collider off and its trees hidden is a hole somebody else would play broken.
        private static void Reset()
        {
            bool wasApplied = _applied;
            _applied = false;
            _appliedScene = "";
            _forced = false;
            _namedBy = "";
            _readingsNote = "";
            _weatherIndex = DrivingRange.DefaultLayoutIndex;
            _weatherReason = "";
            _notRangeToldFor = "";
            _notBuiltToldFor = "";
            // The pick of a course belongs to the round it was made for: a course screen showing
            // this course was the way into this field, and it says nothing about the next round.
            _introLayout = "";
            _introIsRange = false;
            _introLayoutIndex = -1;
            var plane = _field;
            _field = null;
            var terrain = _terrain;
            _terrain = null;
            if (!wasApplied) return;

            try
            {
                if (plane != null) UnityEngine.Object.Destroy(plane);
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the field's plane could not be taken out: " + e.Message);
            }

            try
            {
                if (_collider != null) _collider.enabled = _colliderWas;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the terrain's collider could not be put back: " + e.Message);
            }

            try
            {
                if (terrain != null) terrain.enabled = _terrainWas;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the terrain's painting could not be put back: " +
                                                 e.Message);
            }

            try
            {
                if (terrain != null) terrain.drawTreesAndFoliage = _foliageWas;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the terrain's foliage could not be put back: " + e.Message);
            }

            try
            {
                if (_basketTransform != null)
                {
                    _basketTransform.position = _basketWasPos;
                    TechDiscInputPlugin.Log.LogInfo("driving range: the basket is back where the borrowed hole " +
                                                   "put it, at y " + _basketWasPos.y.ToString("0.00"));
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the basket could not be put back where the " +
                                                 "borrowed hole had it: " + e.Message);
            }
            _basketTransform = null;

            int handed = 0;
            try
            {
                foreach (var go in _cleared)
                {
                    if (go != null && !go.activeSelf) { go.SetActive(true); handed++; }
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the objects that were switched off could not be " +
                                                 "put back: " + e.Message);
            }

            bool weatherBack = false;
            try
            {
                if (_conditionWas != null)
                {
                    var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
                    if (cm != null) cm.courseConditionToPlay = _conditionWas;
                    var round = RoundManager.currentRound;
                    if (round != null && round.roundProperties != null)
                        round.roundProperties.conditions = _conditionWas;
                    var wm = WeatherManager.Instance;
                    if (wm != null) wm.SetCourseConditions(_conditionWas, _conditionSeed);
                    weatherBack = wm != null;
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the hole's own weather could not be put back: " +
                                                 e.Message);
            }

            _cleared.Clear();
            _keptDrawers.Clear();
            _collider = null;
            _conditionWas = null;

            TechDiscInputPlugin.Log.LogInfo("driving range: the field was taken out and the hole handed back - " +
                                            "its terrain as ground and as paint again, " + handed +
                                            " objects back on" +
                                            (weatherBack ? " and its own weather back on it" : ""));
        }

        /// Every root object of every loaded scene, with what stands under it: its layer, whether
        /// it is on, how many renderers and colliders its subtree carries, how big and how far from
        /// the tee, and the component types it holds. The clearing rule below is written from this,
        /// so a run that says a field still holds a swingset can be read against what the scene
        /// actually named it.
        private static void DumpWorld(string sceneName)
        {
            try
            {
                var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
                var tee = CurrentHoleSettings(cm)?.ActiveTeepad?.transform;
                Vector3 from = tee != null ? tee.position : Vector3.zero;
                int roots = 0, renderers = 0, colliders = 0;
                for (int s = 0; s < SceneManager.sceneCount; s++)
                {
                    var scene = SceneManager.GetSceneAt(s);
                    if (!scene.IsValid() || !scene.isLoaded) continue;
                    var arr = scene.GetRootGameObjects();
                    if (arr == null) continue;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var go = arr[i];
                        if (go == null) continue;
                        roots++;
                        string line = Describe(go, from, ref renderers, ref colliders);
                        TechDiscInputPlugin.Log.LogInfo("range world: scene " + scene.name + " [" + i + "] " + line);
                    }
                }
                TechDiscInputPlugin.Log.LogInfo("range world: scene " + sceneName + " holds " + roots +
                                              " root objects, " + renderers + " renderers and " + colliders +
                                              " colliders under them");
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("range world: the loaded scene could not be read: " + e.Message);
            }
        }

        /// One root object, on one line: name, layer, active, position, subtree counts, the size of
        /// what it draws, its distance from the tee and its component types.
        private static string Describe(GameObject go, Vector3 from, ref int renderers, ref int colliders)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("'").Append(go.name).Append("' layer=");
            try { sb.Append(LayerMask.LayerToName(go.layer)); } catch (Exception) { sb.Append("?"); }
            sb.Append(go.activeSelf ? " on" : " off");
            var p = go.transform.position;
            sb.Append(" pos=").Append(p.x.ToString("0")).Append(",").Append(p.y.ToString("0"))
              .Append(",").Append(p.z.ToString("0"))
              .Append(" dist=").Append(Mathf.Round(Vector3.Distance(new Vector3(p.x, 0f, p.z),
                                                                    new Vector3(from.x, 0f, from.z))));
            int r = 0, c = 0;
            var types = new List<string>();
            var mats = new List<string>();
            try
            {
                var ren = go.GetComponentsInChildren<Renderer>(true);
                if (ren != null)
                    for (int i = 0; i < ren.Length; i++)
                    {
                        r++;
                        try { if (ren[i] != null && ren[i].material != null) AddOnce(mats, ren[i].material.name); }
                        catch (Exception) { }
                    }
                var col = go.GetComponentsInChildren<Collider>(true);
                if (col != null) c = col.Length;
                var comps = go.GetComponentsInChildren<Component>(true);
                if (comps != null)
                    foreach (var cp in comps)
                        if (cp != null) AddOnce(types, cp.GetType().Name);
            }
            catch (Exception e)
            {
                sb.Append(" unreadable(").Append(e.Message).Append(")");
            }
            renderers += r;
            colliders += c;
            sb.Append(" rend=").Append(r).Append(" coll=").Append(c);
            sb.Append(" types=").Append(JoinSome(types, 12));
            if (mats.Count > 0) sb.Append(" mats=").Append(JoinSome(mats, 5));
            return sb.ToString();
        }

        private static void AddOnce(List<string> list, string s)
        {
            if (string.IsNullOrEmpty(s) || list.Contains(s)) return;
            list.Add(s);
        }

        private static string JoinSome(List<string> a, int max)
        {
            if (a == null || a.Count == 0) return "none";
            var s = "";
            for (int i = 0; i < a.Count && i < max; i++) s += (i > 0 ? "," : "") + a[i];
            return s + (a.Count > max ? "(+" + (a.Count - max) + ")" : "");
        }

        /// The plane the field is. `Terrain` is the layer the game's ground checks ask for:
        /// `DiscBehaviour.GroundAction` and the disc's landing raycast both read it, and
        /// `PlayerBehaviour`'s footing raycast asks for `Terrain` too (its mask is Terrain,
        /// Obstacles, Default and Water), so a disc rests here and a person walks on it rather than
        /// through it.
        private static void BuildFieldPlane(Transform tee, Transform basket)
        {
            var go = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Plane);
            go.name = DrivingRange.FieldObjectName;

            Vector3 centre = tee != null ? tee.position : (basket != null ? basket.position : Vector3.zero);
            go.transform.position = new Vector3(centre.x, _fieldY, centre.z);
            float scale = DrivingRange.PlaneScaleFor(DrivingRange.FieldSpanM);
            go.transform.localScale = new Vector3(scale, 1f, scale);

            int layer = UnityEngine.LayerMask.NameToLayer(DrivingRange.GroundLayerName);
            if (layer >= 0) go.layer = layer;
            else TechDiscInputPlugin.Log.LogError("driving range: this build has no layer named " +
                                                  DrivingRange.GroundLayerName + "; the field is left on the " +
                                                  "primitive's own layer and the game's ground checks will not " +
                                                  "read it as ground");

            PaintField(go);
            _field = go;
        }

        /// The field's paint. A material the course already ships is what makes a surface look like
        /// ground in this build - lighting, shader graph, the works - so the first material in the
        /// scene whose name says grass, fairway or turf is cloned and tiled over the plane. Failing
        /// that, URP Lit in fairway green; failing that, the primitive keeps the material Unity gave
        /// it, which is still a field at one height and that is what is measured.
        private static void PaintField(GameObject go)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null)
            {
                _fieldMaterialNote = "none - the plane has no renderer";
                return;
            }

            var borrowed = FindFieldMaterial();
            if (borrowed != null)
            {
                try
                {
                    var mat = UnityEngine.Object.Instantiate(borrowed);
                    mat.name = "TechDisc Driving Range Ground";
                    r.material = mat;
                    Matte(mat);
                    Tile(mat, DrivingRange.FieldTextureTilingFor(DrivingRange.FieldSpanM));
                    _fieldMaterialNote = "a clone of the course's own '" + borrowed.name + "' tiled " +
                                         DrivingRange.FieldTextureTilingFor(DrivingRange.FieldSpanM).ToString("0.#") +
                                         " times over the plane, matte";
                    return;
                }
                catch (Exception e)
                {
                    TechDiscInputPlugin.Log.LogError("driving range: the course's ground material '" +
                                                     borrowed.name + "' could not be cloned onto the field: " +
                                                     e.Message + "; the plane falls back to a flat colour");
                }
            }

            var shader = UnityEngine.Shader.Find(DrivingRange.GroundShader) ??
                         UnityEngine.Shader.Find(DrivingRange.GroundShaderFallback);
            if (shader != null)
            {
                var mat = new UnityEngine.Material(shader);
                mat.color = new UnityEngine.Color(DrivingRange.FieldR, DrivingRange.FieldG, DrivingRange.FieldB);
                Matte(mat);
                r.material = mat;
                var stripes = FieldTexture();
                if (stripes != null)
                {
                    foreach (var prop in new[] { "_BaseMap", "_MainTex", "_Tex", "_Albedo" })
                    {
                        try
                        {
                            if (!mat.HasProperty(prop)) continue;
                            mat.SetTexture(prop, stripes);
                            break;
                        }
                        catch (Exception) { }
                    }
                    Tile(mat, DrivingRange.FieldTextureTilingFor(DrivingRange.FieldSpanM));
                    _fieldMaterialNote = "mown stripes of fairway green, one stripe every " +
                                         DrivingRange.FieldStripeM.ToString("0") + " m, matte, on " +
                                         DrivingRange.GroundShader;
                }
                else
                {
                    _fieldMaterialNote = "flat fairway green on " + DrivingRange.GroundShader;
                }
            }
            else
            {
                _fieldMaterialNote = "the primitive's own material - neither " + DrivingRange.GroundShader +
                                     " nor " + DrivingRange.GroundShaderFallback + " is in this build";
            }

            // What the course had to offer is said even when none of it was fit to paint a field,
            // because the reason a range looks like a boardwalk is a material choice, and a material
            // choice is only checkable once the candidates are in the log.
            if (_materialCandidates.Count > 0)
                _fieldMaterialNote += "; the course's ground-like materials were " +
                                      string.Join(", ", _materialCandidates);
        }

        /// Take the shine off the field. `Universal Render Pipeline/Lit` ships at a smoothness that
        /// mirrors the sky, and a 3 km mirror reads as a lake: measured, the cloud deck showed up as
        /// pale lines drawn across the field and the horizon had no ground in it.
        private static void Matte(UnityEngine.Material mat)
        {
            if (mat == null) return;
            try { mat.SetFloat("_Smoothness", DrivingRange.FieldSmoothness); } catch (Exception) { }
            try { mat.SetFloat("_Metallic", 0f); } catch (Exception) { }
            try { mat.SetFloat("_SpecularHighlights", 0f); } catch (Exception) { }
            try { mat.SetFloat("_GlossyEnvironmentReflection", 0f); } catch (Exception) { }
        }

        /// The field's paint, drawn here: one stripe per pixel row, so the plane reads as mown ground
        /// and a drive has something to judge its roll against. Nothing in the shipped course scene is
        /// fit for this - the only ground-named material is the tee pad's wooden deck - and a plane
        /// with no texture at all reflects the sky instead of showing grass.
        private static UnityEngine.Texture2D FieldTexture()
        {
            try
            {
                var tex = new UnityEngine.Texture2D(DrivingRange.FieldTexturePixels,
                                                    DrivingRange.FieldTexturePixels,
                                                    UnityEngine.TextureFormat.RGBA32, false);
                tex.name = "TechDisc Driving Range Stripes";
                tex.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                tex.filterMode = UnityEngine.FilterMode.Bilinear;
                var light = new UnityEngine.Color(DrivingRange.FieldR, DrivingRange.FieldG,
                                                  DrivingRange.FieldB, 1f);
                var dark = new UnityEngine.Color(DrivingRange.FieldStripeR, DrivingRange.FieldStripeG,
                                                 DrivingRange.FieldStripeB, 1f);
                for (int y = 0; y < DrivingRange.FieldTexturePixels; y++)
                    for (int x = 0; x < DrivingRange.FieldTexturePixels; x++)
                        tex.SetPixel(x, y, (y % 2) == 0 ? light : dark);
                tex.Apply();
                return tex;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the field's stripe texture could not be " +
                                                 "drawn: " + e.Message + "; the plane stays a flat colour");
                return null;
            }
        }

        /// Tile the borrowed texture over the plane. A material painted for a tee pad a few metres
        /// across would be one blur stretched over 3 km, and a field that reads as one smudge is read
        /// as a broken course rather than as a flat one.
        private static void Tile(UnityEngine.Material mat, float tiling)
        {
            foreach (var prop in new[] { "_BaseMap", "_MainTex", "_Tex", "_Albedo" })
            {
                try
                {
                    if (!mat.HasProperty(prop)) continue;
                    mat.SetTextureScale(prop, new Vector2(tiling, tiling));
                    return;
                }
                catch (Exception) { }
            }
        }

        /// The scene's own ground material, in the order `DrivingRange.FieldMaterialWords` prefers,
        /// with anything `FieldMaterialRejects` names passed over. Read from the course scene's
        /// renderers, because the ground a course paints is not a material this plugin can name in
        /// advance: it is whatever the shipped prefabs are painted with, on objects of every layer.
        private static UnityEngine.Material FindFieldMaterial()
        {
            UnityEngine.Material best = null;
            int bestWord = int.MaxValue;
            _materialCandidates.Clear();

            try
            {
                for (int s = 0; s < SceneManager.sceneCount; s++)
                {
                    var scene = SceneManager.GetSceneAt(s);
                    if (!scene.IsValid() || !scene.isLoaded) continue;
                    if (!DrivingRange.SceneIsBuiltIn(scene.name)) continue;
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        if (root == null) continue;
                        Renderer[] ren;
                        try { ren = root.GetComponentsInChildren<Renderer>(true); }
                        catch (Exception) { continue; }
                        if (ren == null) continue;
                        for (int i = 0; i < ren.Length; i++)
                        {
                            var m = SafeMaterial(ren[i]);
                            if (m == null) continue;
                            int word = MaterialWordRank(m.name);
                            if (word < 0) continue;
                            if (_materialCandidates.Count < 12 && !_materialCandidates.Contains("'" + m.name + "'"))
                                _materialCandidates.Add("'" + m.name + "' rank " + word);
                            if (word < bestWord) { bestWord = word; best = m; }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the scene's materials could not be read for the " +
                                                 "field's paint: " + e.Message + "; the plane falls back to a " +
                                                 "flat colour");
            }
            return best;
        }

        /// Which of `FieldMaterialWords` a material name matches, as a rank: 0 is the most field-like.
        /// -1 for a material that says nothing about ground, or that `FieldMaterialRejects` names -
        /// `M_Teepad_Grass` says grass and is the wooden deck the tee pad is built from.
        private static int MaterialWordRank(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return -1;
            var n = materialName.ToLowerInvariant();
            for (int r = 0; r < DrivingRange.FieldMaterialRejects.Length; r++)
                if (n.IndexOf(DrivingRange.FieldMaterialRejects[r], StringComparison.Ordinal) >= 0) return -1;
            for (int w = 0; w < DrivingRange.FieldMaterialWords.Length; w++)
                if (n.IndexOf(DrivingRange.FieldMaterialWords[w], StringComparison.Ordinal) >= 0) return w;
            return -1;
        }

        private static UnityEngine.Material SafeMaterial(Renderer r)
        {
            if (r == null) return null;
            try { return r.material; }
            catch (Exception) { return null; }
        }

        /// Take the course's terrain out as ground, as foliage and as paint.
        ///
        /// The `Terrain` component itself is what is switched off, and that is the step an earlier
        /// build of this course was missing: a terrain's surface is not a `Renderer` in the hierarchy
        /// - it is drawn by the component - so hiding the renderers under the terrain object hid
        /// nothing and the hillside kept painting itself through the plane laid over it. The
        /// component is switched off rather than its object destroyed or deactivated, because
        /// `DiscBehaviour` looks a `Terrain` up and reads its height: a disc that finds no terrain at
        /// all is a disc whose grounding code has nothing to ask, and the patch below answers the ask
        /// with the plane.
        private static void SwitchTerrainOff()
        {
            if (_terrain == null)
            {
                TechDiscInputPlugin.Log.LogError("driving range: no Terrain in the loaded scene, so there is no " +
                                                 "hillside to take out; the field's plane is the only ground a " +
                                                 "disc can meet");
                return;
            }

            try
            {
                var col = _terrain.GetComponent<UnityEngine.TerrainCollider>();
                if (col != null)
                {
                    _collider = col;
                    _colliderWas = col.enabled;
                    col.enabled = false;
                }
                else TechDiscInputPlugin.Log.LogError("driving range: this terrain has no TerrainCollider; its " +
                                                      "ground may still be under the field's plane");
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the terrain's collider could not be switched off: " +
                                                 e.Message);
            }

            try
            {
                _terrainWas = _terrain.enabled;
                _terrain.enabled = false;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the terrain could not be switched off as paint: " +
                                                 e.Message + "; the hillside may still show through the field");
            }
        }

        /// How much vegetation the terrain holds, said so a run knows what was standing. The foliage is
        /// taken out with the terrain itself: `drawTreesAndFoliage` stops the drawing and, once
        /// `SwitchTerrainOff` has taken the collider out, nothing carries a tree or detail hit.
        /// `TerrainData` hands its tree instances and prototypes out read-only in this build, so they
        /// are counted rather than rewritten.
        ///
        /// The count matters: Canon Park hole 1's terrain carries 20750 tree instances, and a brush of
        /// one of them ends a flight in `FlightRecorder` as a hit rather than as a landing.
        private static void ClearVegetation()
        {
            if (_terrain == null) return;
            var data = _terrain.terrainData;

            try
            {
                _trees = data == null || data.treeInstances == null ? 0 : data.treeInstances.Length;
                _details = data == null || data.detailPrototypes == null ? 0 : data.detailPrototypes.Length;
                // `drawTreesAndFoliage` has no getter in this build's metadata, so the restore
                // hands back what a shipped course has: foliage drawn. The terrain's own toggle is
                // only ever off while the field is up.
                _foliageWas = true;
                _terrain.drawTreesAndFoliage = false;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the terrain's foliage could not be switched off: " +
                                                 e.Message);
            }
        }

        /// Switch out everything in the play area that draws a mesh or blocks a disc, and leave what
        /// `DrivingRange.Decide` says is part of the game or background.
        ///
        /// This replaced a sweep by layer name, and the scene read is why: Canon Park's swingset,
        /// river, rocks, curbs, park furniture and tree colliders are all on `Default` - the layer the
        /// player and the disc are on - under 99 root objects with names a vegetation list could never
        /// reach. Reading the tree and asking what each node *is* works on the next course too, which
        /// a list of this course's names would not.
        ///
        /// Only the course scene is walked. A menu or HUD scene is full of `CanvasRenderer` objects
        /// that are not scenery, and switching the interface off would leave a field nobody can read.
        private static void ClearPlayArea()
        {
            try
            {
                for (int s = 0; s < SceneManager.sceneCount; s++)
                {
                    var scene = SceneManager.GetSceneAt(s);
                    if (!scene.IsValid() || !scene.isLoaded) continue;
                    if (!DrivingRange.SceneIsBuiltIn(scene.name)) continue;
                    foreach (var root in scene.GetRootGameObjects())
                        WalkNode(root);
                }
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the scene could not be read to clear the play " +
                                                 "area: " + e.Message + "; objects may still stand in the field");
            }
        }

        /// One node: measure its subtree, ask the rule, and act. A node the rule clears goes with
        /// everything under it; a node that keeps itself has its children judged one by one, which is
        /// how `Course Manager` holds this course's plane and the borrowed hole's baskets while the
        /// scenery beside them goes; a node that keeps its subtree is not descended into at all, which
        /// is what leaves a player's body and a basket's chains in one piece.
        private static void WalkNode(GameObject go)
        {
            if (go == null) return;
            // An object the hole shipped switched off stays switched off: it is not the field's doing
            // and nothing under it is in a disc's way.
            if (!go.activeSelf) return;

            var node = Measure(go);
            var c = DrivingRange.Decide(in node);

            if (c == DrivingRange.Clearance.Clear)
            {
                try
                {
                    go.SetActive(false);
                    _cleared.Add(go);
                    _clearedCount++;
                }
                catch (Exception e)
                {
                    TechDiscInputPlugin.Log.LogError("driving range: '" + node.Name + "' could not be switched off: " +
                                                     e.Message);
                }
                return;
            }

            if (node.Drawers > 0 && !node.IsFieldObject && _keptDrawers.Count < 14)
                _keptDrawers.Add("'" + node.Name + "' (" + node.Drawers + " drawers, " +
                                 DrivingRange.ReasonFor(in node, c) + ")");

            if (c == DrivingRange.Clearance.KeepSelf)
            {
                var t = go.transform;
                for (int i = 0; i < t.childCount; i++) WalkNode(t.GetChild(i).gameObject);
            }
        }

        /// What one node and everything under it is: how much it draws, how much it blocks, how close
        /// the nearest of those comes to the play area, and whether anything in it is a part of the
        /// game the rule keeps.
        private static DrivingRange.WorldNode Measure(GameObject go)
        {
            var n = new DrivingRange.WorldNode();
            n.Name = go.name ?? "";
            n.IsFieldObject = n.Name == DrivingRange.FieldObjectName;
            n.IsTargetName = !n.IsFieldObject && DrivingRange.IsTargetName(n.Name);
            n.NearestM = float.MaxValue;
            _objectsRead++;

            try
            {
                var ren = go.GetComponentsInChildren<Renderer>(true);
                if (ren != null)
                    foreach (var r in ren)
                    {
                        if (r == null) continue;
                        if (TypeName(r) == "CanvasRenderer") n.CanvasDrawers++;
                        else n.Drawers++;
                        n.NearestM = Math.Min(n.NearestM, NearestToPlayArea(SafeBounds(r)));
                    }

                var col = go.GetComponentsInChildren<Collider>(true);
                if (col != null)
                    foreach (var c in col)
                    {
                        if (c == null) continue;
                        n.Colliders++;
                        n.NearestM = Math.Min(n.NearestM, NearestToPlayArea(SafeBounds(c)));
                    }

                // What this node carries is asked separately from what hangs somewhere below it: a
                // node that *is* an actor or a piece of round logic keeps itself for the reason in its
                // name, and a node that only holds one has its children judged on their own. That is
                // how a basket is kept whole and the fence beside it is not.
                foreach (var cp in go.GetComponents<Component>())
                {
                    if (cp == null) continue;
                    var tn = TypeName(cp);
                    if (tn == null) continue;
                    if (!n.CarriesActor)
                        for (int i = 0; i < DrivingRange.ActorComponents.Length; i++)
                            if (DrivingRange.ActorComponents[i] == tn) { n.CarriesActor = true; n.ActorName = tn; break; }
                    if (!n.CarriesLogic)
                        for (int i = 0; i < DrivingRange.LogicComponents.Length; i++)
                            if (DrivingRange.LogicComponents[i] == tn) { n.CarriesLogic = true; n.LogicName = tn; break; }
                }

                if (!n.CarriesActor && !n.CarriesLogic && !n.IsFieldObject && !n.IsTargetName)
                {
                    var below = go.GetComponentsInChildren<Component>(true);
                    if (below != null)
                        foreach (var cp in below)
                        {
                            if (cp == null || n.HoldsActorBelow) continue;
                            var tn = TypeName(cp);
                            if (tn == null) continue;
                            for (int i = 0; i < DrivingRange.ActorComponents.Length; i++)
                                if (DrivingRange.ActorComponents[i] == tn) { n.HoldsActorBelow = true; break; }
                        }
                }
            }
            catch (Exception e)
            {
                // A node whose contents cannot be read is treated as being in the way: an object that
                // might be scenery staying in the play area is the failure this course must not make.
                TechDiscInputPlugin.Log.LogError("driving range: '" + n.Name + "' could not be read: " + e.Message);
                n.NearestM = 0f;
            }

            // Nothing measurable and nothing kept by a rule above: inside the area, so it goes.
            if (float.IsInfinity(n.NearestM) || n.NearestM == float.MaxValue) n.NearestM = 0f;
            return n;
        }

        /// How close a collider's or renderer's box comes to the tee-to-target line, in metres. The
        /// half-extent comes off, so a rock whose centre is 600 m away but whose face reaches the
        /// fairway is inside the play area and goes with it.
        private static float NearestToPlayArea(UnityEngine.Bounds b)
        {
            float half = Math.Max(b.size.x, b.size.z) * 0.5f;
            float d = DrivingRange.DistanceToSegmentM(b.center.x, b.center.z, _teeX, _teeZ, _targetX, _targetZ);
            return d - half;
        }

        private static UnityEngine.Bounds SafeBounds(UnityEngine.Object o)
        {
            try
            {
                var r = o as Renderer;
                if (r != null) return r.bounds;
                var c = o as Collider;
                if (c != null) return c.bounds;
            }
            catch (Exception) { }
            return new UnityEngine.Bounds(Vector3.zero, Vector3.zero);
        }

        /// A component's or renderer's own type name, or nothing when the wrapper cannot answer. The
        /// rule matches on names rather than on `is` checks because the shipped types are reached
        /// through interop wrappers and a name is what the log can print as well.
        private static string TypeName(object o)
        {
            if (o == null) return null;
            try { return o.GetType().Name; }
            catch (Exception) { return null; }
        }

        /// Put the tee pad on the field. It keeps the height it had above the ground under it, which is
        /// the field's own height, so it sits on the plane the disc is thrown from.
        private static void SetObjectsToField(Transform tee, float teeY)
        {
            _movers += MoveToField(tee, teeY);
        }

        private static int MoveToField(Transform t, float groundY)
        {
            if (t == null || !DrivingRange.IsUsableHeight(groundY)) return 0;
            float delta = _fieldY - groundY;
            if (Math.Abs(delta) < 1e-4f) return 0;
            t.position = new Vector3(t.position.x, t.position.y + delta, t.position.z);
            return 1;
        }

        /// Move the target out to `DrivingRange.TargetDistanceM` along the line the hole already
        /// throws at, and down to the field. That is what makes the hole a range: a drive carries about
        /// 150 m, so a hole is a dozen throws and the round goes on, where a borrowed par-3 of 90 m
        /// ends after two. The game reads the distance on the screen from the lie to the basket
        /// (`PlayerBehaviour.GetLieDistanceToBasket`), so the number follows the basket here too.
        ///
        /// Only the basket's own transform is moved: the chains, the flag and the trigger are under it,
        /// and moving a parent moves them once rather than twice.
        private static int MoveTargetFar(Transform basket, Vector3 teePos, Vector3 basketPos,
                                        float basketGroundY, float teeGroundY)
        {
            if (basket == null)
            {
                TechDiscInputPlugin.Log.LogError("driving range: this hole has no basket to put a thousand " +
                                                 "metres out, so the field is flat but the hole still ends " +
                                                 "where the borrowed hole ended");
                return 0;
            }

            float[] p = DrivingRange.TargetPositionFor(teePos.x, teePos.z, basketPos.x, basketPos.z);
            float groundY = DrivingRange.IsUsableHeight(basketGroundY) ? basketGroundY : teeGroundY;
            float dy = DrivingRange.IsUsableHeight(groundY) ? _fieldY - groundY : 0f;

            try
            {
                var now = basket.position;
                _basketTransform = basket;
                _basketWasPos = now;
                basket.position = new Vector3(p[0], now.y + dy, p[1]);
                TechDiscInputPlugin.Log.LogInfo("driving range: the basket is " +
                                                DrivingRange.TargetDistanceM.ToString("0") + " m (" +
                                                DrivingRange.MetresToFeet(DrivingRange.TargetDistanceM) + " ft) from " +
                                                "the tee, at y " + basket.position.y.ToString("0.00") +
                                                " over a field at y " + _fieldY.ToString("0.00") + ", so the hole " +
                                                "reads " + DrivingRange.MetresToFeet(DrivingRange.TargetDistanceM) +
                                                " ft and a drive down it is one throw of a dozen. " +
                                                "PlayerBehaviour.GetLieDistanceToBasket reads the lie against this " +
                                                "basket, so the distance on the screen is this distance.");
                return 1;
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: the basket could not be put out to " +
                                                 DrivingRange.TargetDistanceM.ToString("0") + " m: " + e.Message);
                return 0;
            }
        }

        

        /// The round's weather, replaced with the weather of the layout the field is flown at, in the
        /// three places the game keeps a condition. The layout's card brings its own weather with it
        /// when the range is the course played; this is the same asset put onto a hole that came in
        /// with a wind of its own, which is what `Debug.DrivingRangeOnHole` asks for, and onto a hole
        /// whose round named the range without naming a layout of it.
        ///
        /// `CourseManager.courseConditionToPlay` is what the HUD's wind label and the mod's own
        /// `WindHarness.ReadCourseWind` read, and `RoundProperties.conditions` is what
        /// `RoundManager.GetCourseConditions` answers - but neither of them is what flies the disc.
        /// `_sandbox\decomp2\all\Dgm\StarterObject.cs:104` shows the chain: at round start the game
        /// calls `WeatherManager.SetCourseConditions(round.GetCourseConditions(), round.GetRoundSeed())`,
        /// and `WeatherManager` keeps the condition it was handed there in a private field that
        /// `GetWindAtPos` samples every physics step. A hole loaded with a breeze therefore flies on
        /// that breeze until the layout's condition is pushed into the weather manager itself, which
        /// is the one write that moves the air - and it is done with the round's own seed so nothing
        /// else about the round's randomisation moves.
        private static void SetWeather(CourseManager cm)
        {
            var cond = WeatherForField();
            if (cond == null) return;

            try
            {
                var was = cm.courseConditionToPlay;
                // A field rebuilt after a hole load finds its own weather already loaded on the hole.
                // Recording that as what to hand back would leave the hole's real weather gone, so
                // only a condition that is not one of this course's own is kept as the hole's own.
                if (was != null && ConditionIndexFor(was) < 0) _conditionWas = was;
                var round = RoundManager.currentRound;
                if (round != null)
                {
                    _conditionSeed = round.GetRoundSeed();
                    if (round.roundProperties != null) round.roundProperties.conditions = cond;
                }
                cm.courseConditionToPlay = cond;

                var wm = WeatherManager.Instance;
                int seed = round != null ? round.GetRoundSeed() : 0;
                if (wm != null) wm.SetCourseConditions(cond, seed);

                var o = DrivingRange.LayoutAt(_weatherIndex);
                TechDiscInputPlugin.Log.LogInfo("driving range: this hole's weather is " +
                                                DrivingRange.WindText(_weatherIndex) +
                                                ", the weather layout " + o.DisplayName + " carries" +
                                                (was != null ? " (it came in as " + (was.conditionName ?? was.name) +
                                                 " at " + was.windSpeed.ToString("0.0") + " m/s)" : " (nothing was loaded on it)") +
                                                (wm != null ? "; WeatherManager now reports " + wm.windSpeed.ToString("0.0") +
                                                 " m/s, which is what GetWindAtPos is multiplied by" +
                                                 (o.WindSpeed <= 0f
                                                      ? " - the shipped step's own 0.001 m/s floor is the most " +
                                                        "any sample answers" + " (" + _airNote + ")"
                                                      : " - the shipped step gusts and swings that wind from its " +
                                                        "average, so two throws here are not one flight" +
                                                        " (" + _airNote + ")")
                                               : "; no WeatherManager in this scene, so the wind the aerodynamics " +
                                                 "read is whatever the hole's own step asks for"));
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogError("driving range: " + DrivingRange.WindText(_weatherIndex) +
                                                 " could not be put on this hole: " + e.Message);
            }
        }

        /// The weather record the field flies in: the one this session built for `_weatherIndex`,
        /// built here if the offer has not run - a `Debug.DrivingRangeOnHole` session with
        /// `TechDisc.DrivingRangeCourse` off reaches a field without ever building a card, and its
        /// hole still has to be told what air it has.
        private static CourseCondition WeatherForField()
        {
            if (_conditions == null || _weatherIndex < 0 || _weatherIndex >= _conditions.Length)
            {
                var built = new CourseCondition[DrivingRange.LayoutOptions.Length];
                for (int i = 0; i < built.Length; i++)
                    built[i] = BuildCondition(DrivingRange.LayoutAt(i));
                _conditions = built;
            }
            return _conditions[_weatherIndex];
        }

        // ---- the reads the field answers ----

        /// The ground under a point, on the terrain's own layer, measured with a raycast rather
        /// than with `Terrain.SampleHeight`: that method is one of the reads this course answers,
        /// and a height taken from it after the field is built is the patch's own answer.
        private static float GroundYUnder(Vector3 p)
        {
            var names = new Il2CppStringArray(1);
            names[0] = DrivingRange.GroundLayerName;
            int mask = UnityEngine.LayerMask.GetMask(names);
            if (mask == 0) return float.NaN;     // no such layer, so nothing to measure against

            UnityEngine.RaycastHit hit;
            if (UnityEngine.Physics.Raycast(new Vector3(p.x, p.y + 40f, p.z), UnityEngine.Vector3.down,
                                            out hit, 80f, mask))
                return hit.point.y;
            return float.NaN;
        }

        /// The surface index the whole field reports, read at the tee before the field is built.
        private static int ReadGroundTexture(Vector3 at)
        {
            try
            {
                var sm = SurfaceMapper.instance;
                if (sm == null) return 0;
                return sm.GetMainTexture(at);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// The field's one texture at full weight, every other layer at none.
        private static Il2CppStructArray<float> FieldTextureMix()
        {
            int n = _alphamapLayers > 0 ? _alphamapLayers : 1;
            if (_groundTexIndex < 0 || _groundTexIndex >= n) _groundTexIndex = 0;
            var mix = new Il2CppStructArray<float>(n);
            for (int i = 0; i < n; i++) mix[i] = i == _groundTexIndex ? 1f : 0f;
            return mix;
        }

        private static Terrain FirstTerrain()
        {
            try
            {
                var arr = Terrain.activeTerrains;
                if (arr != null && arr.Length > 0) return arr[0];
            }
            catch (Exception)
            {
            }
            return UnityEngine.Object.FindAnyObjectByType<Terrain>();
        }

        private static HoleSettings CurrentHoleSettings(CourseManager cm)
        {
            try
            {
                var round = RoundManager.currentRound;
                int nr = round != null && round.CurrentHole != null ? round.CurrentHole.holeNumber : 1;
                return cm.GetHoleSettings(nr);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string ActiveSceneName()
        {
            try
            {
                var s = SceneManager.GetActiveScene();
                return s.IsValid() ? s.name : "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        // ---- what the game reads about the ground, answered with the field ----
        //
        // Three reads, because the game asks about the ground in three places and all three have
        // to say the same thing as the plane the disc is flying over:
        //   * `Terrain.SampleHeight`, which `DiscBehaviour.GroundAction` compares with the disc's
        //     height to decide it is grounded, and `PlayerActionChaseDolly` compares with the lie;
        //   * `TerrainData.GetInterpolatedHeight`, which `SurfaceMapper` uses for the same surface
        //     decision on a terrain sampled by height rather than by collider;
        //   * `SurfaceMapper.GetMainTexture`, which decides the surface the disc rests on, and so
        //     which friction and roll rules `DiscBehaviour.RestOnGround` reaches for.
        // A field the game reads three different ways is a field whose landings differ by which
        // read happened to answer, which is a difference in the physics nobody put in the tune.
        //
        // Each prefix answers only while `Active` and hands the original back otherwise, so a hole
        // of another course reads its own terrain exactly as it does with this mod not installed.
        // The plugin registers them by method, the way it registers every other patch, because a
        // patch that does not bind on IL2CPP is invisible at build time.
        internal static class DrivingRangeGroundPatches
        {
            /// The height of the ground, everywhere, at the field's one height.
            internal static bool SampleHeightPrefix(ref float __result)
            {
                if (!Active) return true;
                __result = _fieldY;
                return false;
            }

            /// The same height in the heightmap's own 0..1 units, for the read that works on the
            /// terrain's normalized scale rather than on world metres.
            internal static bool InterpolatedHeightPrefix(ref float __result)
            {
                if (!Active) return true;
                __result = DrivingRange.NormalizedHeightFor(_fieldY, _terrainPivotY, _terrainSizeY);
                return false;
            }

            /// One surface everywhere: whatever texture the tee stood on before the field was
            /// built, so a landing and a roll read the same ground wherever they happen.
            internal static bool MainTexturePrefix(ref int __result)
            {
                if (!Active) return true;
                __result = _groundTexIndex;
                return false;
            }

            /// The same answer in the layer-mix form the surface mapper also reads: the field's one
            /// texture at full weight and every other layer at none. Left to the terrain, a fairway
            /// of several layers would give a landing its friction from wherever it landed, which is
            /// a physics difference the field never said it had.
            internal static bool TextureMixPrefix(ref Il2CppStructArray<float> __result)
            {
                if (!Active) return true;
                __result = FieldTextureMix();
                return false;
            }
        }

        // ---- the field has no boundary a disc can be out of ----
        //
        // `OutOfBoundsManager.IsInOBAreaCheck` decides a throw is penalized, and the game's own
        // answer depends on which OB areas the borrowed scene happens to hold - Canon Park hole 1
        // has them, and a drive thrown at the range would be scored against a fairway that is not
        // there any more. A field answers "inside".
        internal static class DrivingRangeBoundsPatches
        {
            internal static bool ObCheckPrefix(ref OBArea __result)
            {
                if (!Active) return true;
                __result = null;
                return false;
            }

            internal static bool InsidePlayAreaPrefix(ref bool __result)
            {
                if (!Active) return true;
                __result = true;
                return false;
            }
        }
    }
}
