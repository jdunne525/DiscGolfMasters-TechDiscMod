using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    //
    // The understable disc pack: fourteen understable molds added to the round's bag.
    //
    // TechDisc.UnderstableDiscPack on, and once a round is loaded - a PlayerBehaviour with a
    // bag - one disc per mold below goes into the bag the round deals, beside the discs the
    // game dealt. The game's own disc swap (InputHandler.onSwapToNextDisc) and its shot-setup
    // selector then reach them like any disc of the bag: the selector reads the disc's mold, so
    // the mold's name and its speed/glide/turn/fade are what the screen prints for each disc,
    // and the throw the game builds reads the same numbers for its aerodynamics.
    //
    // The molds are built at runtime, not loaded from the game's asset bundles - none of these
    // molds ships in this build - so each one is a DiscMold created here with the flight numbers
    // below, the mass/diameter/inertia and the flight-curve asset borrowed from the game's own
    // mold of the same class (a putter flies on a putter's curves, a distance driver on a
    // distance driver's), and a DiscPrototype carrying a unique id, the plastic of a prototype
    // the game already has and a colourway of its own so the pack discs are tellable apart in
    // the hand. No artwork is shipped or fetched: the manufacturer's disc art is not this
    // mod's to carry, so what labels each disc is the game's own selector reading the mold -
    // the name and the four flight numbers - and the log's pack line, which names every disc
    // with its numbers at startup and again when the bag takes them.
    //
    // The bag's own discs are never touched: the pack discs are added, and the game's bag
    // object is remembered so a bag is only ever fed once however many frames ask. A new round
    // deals a new bag, and the new bag is fed too. Off - the default - nothing is built and
    // nothing is added, and the bag is exactly what the round dealt.
    //
    // The molds join the game's mold list, and a mold name the game does not already hold joins
    // the mold dictionary too, so a lookup by name finds the pack's mold - while a name the game
    // already holds (Bolt ships with different numbers) keeps the game's entry, and the pack disc
    // carries its own mold by reference. The prototype list and dictionary take the pack's
    // prototypes under ids of their own (understable-<mold>), so a lookup by id finds a pack disc
    // while the game's own prototypes and their ids stay untouched.
    //
    // Debug.FixDisc with Debug.FixDiscMold naming one of these molds reaches a pack disc the
    // same way it reaches any mold: the pin looks in the prototype list, and the pack's
    // prototypes are in it.
    //
    internal static class UnderstablePack
    {
        /// <summary>One mold of the pack: manufacturer, mold name and the four flight
        /// numbers, exactly as the pack was asked for.</summary>
        internal sealed class PackMold
        {
            public string Manufacturer;
            public string Mold;
            public float Speed;
            public float Glide;
            public float Turn;
            public float Fade;

            public PackMold(string manufacturer, string mold, float speed, float glide, float turn, float fade)
            {
                Manufacturer = manufacturer;
                Mold = mold;
                Speed = speed;
                Glide = glide;
                Turn = turn;
                Fade = fade;
            }

            /// The four flight numbers in the words the game's own lines use.
            public string Numbers()
            {
                return F(Speed) + "/" + F(Glide) + "/" + F(Turn) + "/" + F(Fade);
            }

            private static string F(float v)
            {
                // 13 not 13.0, -2 not -2.0: the numbers are whole on the pack, and the log
                // line reads like the flight numbers a person knows them as.
                return v.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        /// The pack itself: fourteen understable molds.
        internal static readonly PackMold[] Molds =
        {
            new PackMold("Latitude 64", "Bolt", 13, 6, -2, 3),
            new PackMold("Latitude 64", "Diamond", 8, 6, -3, 1),
            new PackMold("Latitude 64", "Keystone", 2, 5, -1, 1),
            new PackMold("Westside Discs", "Underworld", 7, 6, -3, 1),
            new PackMold("Westside Discs", "Seer", 7, 5, -2, 1),
            new PackMold("Westside Discs", "Queen", 14, 5, -3, 2),
            new PackMold("Westside Discs", "Swan 1 Reborn", 3, 3, -2, 0),
            new PackMold("Discraft", "Nuke SS", 13, 5, -3, 3),
            new PackMold("Discraft", "Scorch", 11, 6, -2, 2),
            new PackMold("Discraft", "Fierce", 3, 4, -2, 0),
            new PackMold("Discraft", "Comet", 4, 5, -2, 1),
            new PackMold("Discraft", "Meteor", 5, 5, -3, 1),
            new PackMold("Discraft", "Buzzz SS", 5, 4, -2, 1),
            new PackMold("Discraft", "APX", 2, 2, -1, 1),
        };

        /// TechDisc.UnderstableDiscPack. Off by default: the bag is what the round dealt.
        internal static bool Enabled;

        // What has been built and fed. The prototypes once, and every bag fed once - a bag is
        // fed by reference, so a new round's new bag is fed when it appears and the same bag
        // is never fed twice, however many frames ask.
        private static List<DiscPrototype> _prototypes;
        private static bool _syncSaid;
        private static readonly List<DiscBag> _fedBags = new List<DiscBag>();
        private static string _buildWhy = "";

        /// The startup line: what the pack is and what goes into the bag, with every disc's
        /// name and numbers, said at Awake so a session says which discs it may throw.
        internal static string StartupText()
        {
            if (!Enabled)
                return "off - the round's bag holds only the discs the round deals (TechDisc.UnderstableDiscPack)";
            var sb = new StringBuilder();
            sb.Append("on - ").Append(Molds.Length).Append(" understable molds go into the round's bag once a ");
            sb.Append("round is loaded, beside the discs it dealt: ");
            for (int i = 0; i < Molds.Length; i++)
            {
                if (i > 0) sb.Append("; ");
                sb.Append(Molds[i].Mold).Append(" (").Append(Molds[i].Manufacturer).Append(") ")
                  .Append(Molds[i].Numbers());
            }
            sb.Append(". The game's own disc selector prints each disc's mold name and its ");
            sb.Append("speed/glide/turn/fade, and no artwork is carried - the discs are labelled by ");
            sb.Append("those numbers and their own colourways.");
            return sb.ToString();
        }

        /// Called from the frame loop with the game's player, like the disc harness's dump.
        /// Off, it looks at nothing. A round not loaded yet, or a bag not readable yet, is
        /// asked again on a later frame; a bag that failed once is not retried every frame.
        internal static void Tick(PlayerBehaviour player)
        {
            if (!Enabled) return;
            try
            {
                var bag = player == null ? null : player.GetCurrentBag();
                var discs = bag == null ? null : bag.discs;
                if (bag == null || discs == null) return;   // no round yet; asked again later
                if (_prototypes == null) Build();
                // The list a lookup reads is the list the hole holds, which is not the list the
                // feed went into, so the pack's prototypes go into whichever list the game holds
                // now, every tick - ahead of the fed check, because the bag is fed once and the
                // list can still be replaced after that.
                SyncPrototypes();
                if (_fedBags.Contains(bag)) return;         // this bag already holds the pack
                if (_prototypes == null || _prototypes.Count == 0)
                {
                    // Build() said why, once; do not retry every frame.
                    return;
                }

                int was = discs.Count;
                foreach (var proto in _prototypes)
                {
                    if (proto == null) continue;
                    discs.Add(new Disc(proto));
                }
                _fedBags.Add(bag);
                TechDiscInputPlugin.Log.LogInfo(
                    "understable disc pack: " + _prototypes.Count + " discs added to the round's bag '" +
                    (bag.bagName ?? "?") + "' - " + was + " became " + discs.Count +
                    (bag.slots > 0 && discs.Count > bag.slots
                        ? " (the bag's own slot count is " + bag.slots + ", and the game shows what its " +
                          "selector shows; every disc of the bag is still swappable to)"
                        : "") +
                    "; select one with the game's own disc swap and throw it");
            }
            catch (Exception e)
            {
                // Said once: a bag that cannot be fed is not fed every frame behind a warning.
                if (_buildWhy != "feed failed")
                {
                    _buildWhy = "feed failed";
                    TechDiscInputPlugin.Log.LogWarning(
                        "understable disc pack: the pack could not be put into the round's bag (" +
                        e.GetType().Name + ": " + e.Message + ") - the bag stays what the round dealt");
                }
            }
        }

        /// The game's prototype list is replaced when a hole loads - the list a menu session holds
        /// is not the list a hole holds - so the pack's prototypes go into whichever list the game
        /// holds now, by id, every tick while the pack is on. Without this a lookup by id or by
        /// name (the pin's, the flight request's) finds nothing the pack built, while the bag still
        /// holds the discs: a pack disc thrown from a bag whose list lost its prototypes.
        private static void SyncPrototypes()
        {
            var protoList = SafeProtoList();
            var protoDict = SafeProtoDict();
            if (protoList == null || _prototypes == null) return;
            int added = 0;
            try
            {
                foreach (var proto in _prototypes)
                {
                    if (proto == null) continue;
                    bool held = false;
                    foreach (var p in protoList)
                    {
                        if (p != null && p.id == proto.id)
                        {
                            held = true;
                            break;
                        }
                    }
                    if (!held)
                    {
                        protoList.Add(proto);
                        added++;
                    }
                    if (protoDict != null && !protoDict.ContainsKey(proto.id))
                    {
                        protoDict.Add(proto.id, proto);
                    }
                }
            }
            catch (Exception e)
            {
                if (!_syncSaid)
                {
                    _syncSaid = true;
                    TechDiscInputPlugin.Log.LogWarning(
                        "understable disc pack: the prototype list sync could not run (" +
                        e.GetType().Name + ": " + e.Message + ") - lookups by id or by name will miss the pack");
                }
                return;
            }
            if (added > 0)
                TechDiscInputPlugin.Log.LogInfo(
                    "understable disc pack: " + added + " prototypes re-joined the game's prototype list (" +
                    protoList.Count + " entries now) - lookups by id and by name find them");
        }

        /// Build the pack's molds and prototypes once. Every step borrows from the game's own
        /// lists where it can, because the flight reads what the game's own assets carry - the
        /// curve asset per class above all - and falls back to constants only where the game
        /// holds nothing of that class to borrow from.
        private static void Build()
        {
            var protos = new List<DiscPrototype>();
            var problems = new List<string>();

            var moldList = SafeMoldList();
            var protoList = SafeProtoList();
            var protoDict = SafeProtoDict();

            // A plastic and a prototype to borrow shape from: the game's own first entries.
            Material borrowPlastic = null;
            DiscPrototype borrowProto = null;
            if (protoList != null)
            {
                foreach (var p in protoList)
                {
                    if (p == null) continue;
                    borrowProto = p;
                    if (borrowPlastic == null) borrowPlastic = p.plastic;
                    if (borrowPlastic != null && borrowProto != null) break;
                }
            }

            foreach (var want in Molds)
            {
                int packIndex = Array.IndexOf(Molds, want);
                try
                {
                    var type = TypeOf(want.Speed);
                    var template = FindTemplate(moldList, type);

                    var mold = ScriptableObject.CreateInstance<DiscMold>();
                    mold.moldName = want.Mold;
                    mold.moldType = type;
                    mold.speed = want.Speed;
                    mold.glide = want.Glide;
                    mold.turn = want.Turn;
                    mold.fade = want.Fade;

                    // Mass, diameter and the two inertias, from the game's own mold of the same
                    // class where it has one - the flight reads them, and a guessed number is a
                    // flight nobody measured. The measured defaults (a 175 g disc, 0.21 m) are
                    // the fallback for a class the game holds no mold of.
                    var src = template != null ? template : FindAnyMold(moldList);
                    mold.mass = src != null ? src.mass : 0.175f;
                    mold.diameter = src != null ? src.diameter : 0.211f;
                    mold.jxy = src != null ? src.jxy : 0.00386f;
                    mold.jz = src != null ? src.jz : 0.0077f;

                    // The class's own curve asset and ground behaviour: what the game's
                    // aerodynamics reads for a disc of this class. A null here would leave the
                    // flight reading nothing, so a class with no template of its own borrows
                    // any mold's curves rather than flying without them.
                    mold.flightCurves = template != null ? template.flightCurves
                                       : (src != null ? src.flightCurves : null);
                    mold.groundProfile = template != null ? template.groundProfile
                                       : (src != null ? src.groundProfile : null);
                    if (template != null && template.runs != null && template.runs.Length > 0)
                        mold.runs = template.runs;

                    if (moldList != null) moldList.Add(mold);
                    // The mold dictionary keeps the game's entries: a name the game already
                    // holds (Bolt ships with different numbers) is not put over, and the pack
                    // disc carries its own mold by reference. A name the game does not hold
                    // goes in, so a lookup by name finds the pack's mold rather than nothing.
                    var moldDict = SafeMoldDict();
                    if (moldDict != null && !moldDict.ContainsKey(mold.moldName))
                        moldDict.Add(mold.moldName, mold);

                    var proto = new DiscPrototype();
                    proto.id = "understable-" + Slug(want.Mold);
                    proto.mold = mold;
                    proto.plastic = borrowPlastic;
                    proto.stampSize = 1.0f;
                    // Custom with no stamp asset: the disc draws its class mesh and the
                    // plastic, with no stamp texture load - the game's own stamp assets belong
                    // to the discs they name.
                    proto.stampType = DiscPrototype.StampType.Custom;
                    proto.colorway = MakeColorway(want, packIndex);
                    if (borrowProto != null) proto.run = borrowProto.run;

                    if (protoList != null) protoList.Add(proto);
                    if (protoDict != null && !protoDict.ContainsKey(proto.id)) protoDict.Add(proto.id, proto);

                    protos.Add(proto);
                }
                catch (Exception e)
                {
                    problems.Add(want.Mold + " (" + e.GetType().Name + ": " + e.Message + ")");
                }
            }

            _prototypes = protos;
            if (problems.Count > 0)
            {
                _buildWhy = "build had problems";
                TechDiscInputPlugin.Log.LogWarning(
                    "understable disc pack: " + problems.Count + " of " + Molds.Length +
                    " molds could not be built: " + string.Join("; ", problems) +
                    (protos.Count > 0 ? " - the " + protos.Count + " that built go into the bag" : ""));
            }
            if (protos.Count > 0)
            {
                TechDiscInputPlugin.Log.LogInfo(
                    "understable disc pack: " + protos.Count + " molds built from the game's own " +
                    (FindAnyMold(moldList) != null ? "mold assets (curve, mass, inertia per class)" : "defaults") +
                    ", each with its own colourway and no stamp - the selector labels them by the mold's " +
                    "name and flight numbers");
            }
        }

        /// The class a speed belongs to, in the game's own five classes: the mapping the
        /// flight numbers are known by - putter to 3, midrange to 6, fairway to 8, control
        /// to 11, distance from 12. It decides which of the game's curve assets and collider
        /// the disc flies and lands with.
        internal static DiscMold.MouldType TypeOf(float speed)
        {
            if (speed <= 3.5f) return DiscMold.MouldType.Putter;
            if (speed <= 6.5f) return DiscMold.MouldType.Midrange;
            if (speed <= 8.5f) return DiscMold.MouldType.FairwayDriver;
            if (speed <= 11.5f) return DiscMold.MouldType.ControlDriver;
            return DiscMold.MouldType.DistanceDriver;
        }

        /// The game's own mold of one class, for the numbers and curves to borrow. Null when
        /// the list is not readable or holds no mold of that class. The game's collections are
        /// Il2Cpp's own, so these helpers are typed to them rather than to the BCL's.
        private static DiscMold FindTemplate(Il2CppSystem.Collections.Generic.List<DiscMold> list, DiscMold.MouldType type)
        {
            if (list == null) return null;
            foreach (var m in list)
                if (m != null && m.moldType == type) return m;
            return null;
        }

        private static DiscMold FindAnyMold(Il2CppSystem.Collections.Generic.List<DiscMold> list)
        {
            if (list == null) return null;
            foreach (var m in list)
                if (m != null) return m;
            return null;
        }

        /// A colourway of its own per pack disc, so the discs are tellable apart in the hand:
        /// the colour comes from the mold's name, stable across sessions. The game's colorway
        /// is plain colour data, so a created one asks nothing of the asset bundles.
        private static readonly Color[] Palette =
        {
            new Color(0.85f, 0.30f, 0.15f),  // burnt orange
            new Color(0.90f, 0.70f, 0.10f),  // amber
            new Color(0.55f, 0.75f, 0.20f),  // leaf green
            new Color(0.15f, 0.65f, 0.35f),  // forest
            new Color(0.15f, 0.55f, 0.75f),  // lake blue
            new Color(0.20f, 0.30f, 0.70f),  // deep blue
            new Color(0.55f, 0.25f, 0.70f),  // violet
            new Color(0.80f, 0.20f, 0.45f),  // magenta
            new Color(0.75f, 0.55f, 0.35f),  // tan
            new Color(0.45f, 0.45f, 0.50f),  // slate
            new Color(0.85f, 0.45f, 0.55f),  // rose
            new Color(0.30f, 0.75f, 0.70f),  // teal
            new Color(0.65f, 0.15f, 0.15f),  // brick
            new Color(0.90f, 0.85f, 0.70f),  // cream
        };

        private static Colorway MakeColorway(PackMold want, int packIndex)
        {
            var cw = ScriptableObject.CreateInstance<Colorway>();
            // One colour per disc of the pack, by its place in the list: every pack disc is
            // tellable apart in the hand, and the same disc is the same colour in every round.
            var main = Palette[((packIndex % Palette.Length) + Palette.Length) % Palette.Length];
            cw.mainColor = main;
            cw.secondColor = new Color(main.r * 0.6f, main.g * 0.6f, main.b * 0.6f, 1f);
            cw.stampColor = main;
            cw.stampColor2 = cw.secondColor;
            cw.stampColor3 = main;
            return cw;
        }

        private static string Slug(string mold)
        {
            var sb = new StringBuilder();
            foreach (char c in mold.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }

        private static Il2CppSystem.Collections.Generic.List<DiscMold> SafeMoldList()
        {
            try { return DiscMold.mold_list; } catch (Exception) { return null; }
        }

        private static Il2CppSystem.Collections.Generic.List<DiscPrototype> SafeProtoList()
        {
            try { return DiscPrototype.prototypeList; } catch (Exception) { return null; }
        }

        private static Il2CppSystem.Collections.Generic.Dictionary<string, DiscPrototype> SafeProtoDict()
        {
            try { return DiscPrototype.prototypeDict; } catch (Exception) { return null; }
        }

        private static Il2CppSystem.Collections.Generic.Dictionary<string, DiscMold> SafeMoldDict()
        {
            try { return DiscMold.mold_dict; } catch (Exception) { return null; }
        }
    }
}