// What else loads through this loader, and what a throw that never finished means.
//
// Two mods load through one BepInEx on purpose: TechDiscInput.Il2Cpp.dll here and Course Studio's
// CustomCourseLoader\CustomCourseLoader.dll beside it. That is only safe while the other plugin
// keeps its patches off the game's own throw lifecycle. It did not: a prefix on
// DiscBehaviour.FixedUpdate that threw a MissingMethodException (its own body asked for
// Rigidbody.velocity, which this build's generated interop does not answer) left the prefix before
// the game's FixedUpdate body ran, so the disc never landed, Throw.ThrowComplete never fired, the
// hole never took the next lie, and the log filled with 24,915 copies of the exception. The box on
// the left edge still said the throw was armed, so from inside the game it read as a bad throw
// rather than as another plugin breaking the game.
//
// This file is the guard for that, and it is a guard rather than a shrug in two ways:
//   * at load it names every other plugin on this loader, from the loader's registry and from the
//     plugin folder, and every patch of another assembly that sits on a method the throw runs
//     through;
//   * it watches the throw it launched: launch: is written by our postfix on DiscBehaviour.Throw,
//     throw landed: by our postfix on Throw.ThrowComplete. A disc launched and not completed within
//     Coexistence.TimeoutSeconds is said out loud, with the plugin whose patch is on those methods
//     named and the one command that takes it out.
// Nothing here changes game state. It reads and logs, and it never patches anything.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    internal static class Coexistence
    {
        // How long a disc may fly without the game's own Throw.ThrowComplete firing before this is
        // said. The longest measured flight on a shipped course is about 10 s, so 25 s is well past
        // any throw that is simply still in the air, and short enough to say while the round is.
        public const float TimeoutSeconds = 25f;

        // The methods a throw runs through. A patch from another assembly on any of these can
        // decide whether a disc lands: FixedUpdate is the game's aerodynamic step, Throw the
        // release, GroundAction the ground contact that takes the next lie, ThrowComplete the
        // completion itself.
        private static readonly string[] LifecycleTypes =
            { "DiscBehaviour", "DiscFlightBehaviour", "DiscGroundContact", "Throw", "PlayerBehaviour" };

        private static readonly string[] LifecycleMethods =
            { "FixedUpdate", "Update", "Throw", "GroundAction", "ThrowComplete", "OnCollisionEnter", "OnCollisionStay" };

        private static string _others = "none";
        private static string _patchers = "";
        private static string _registryNote = "no loader registry here";

        private static float _launchedAt = float.NaN;
        private static string _launchNote = "";
        private static bool _stallSaid;

        // ---- at load ---------------------------------------------------------------------------

        /// <summary>
        /// Say what else is loaded here, before any throw is thrown. Called from Load, after this
        /// plugin's own patches are on. Reads only: the plugin folder, the loader's registry, and the
        /// attributes on the assemblies already loaded.
        /// </summary>
        internal static void ReportAtLoad()
        {
            try
            {
                _others = DescribePluginFolder();
                _registryNote = DescribeRegistry();
                _patchers = DescribeLifecyclePatchers();
                TechDiscInputPlugin.Log.LogInfo($"coexistence: plugins in this loader's folder - {_others}");
                TechDiscInputPlugin.Log.LogInfo($"coexistence: loader registry - {_registryNote}");
                if (_patchers.Length > 0)
                    TechDiscInputPlugin.Log.LogWarning($"coexistence: another plugin patches the game's throw lifecycle: {_patchers} " +
                                   "- if a thrown disc never lands, that is the first thing to disable: " +
                                   "tools\\loader.cmd disable -Mod <that mod>, then launch again");
            }
            catch (Exception e)
            {
                // A guard that cannot read is worth nothing, but it must not be the thing that
                // stops the plugin loading.
                TechDiscInputPlugin.Log.LogWarning($"coexistence check could not read the loader: {e.Message}");
            }
        }

        // Every dll in the plugin folder that is not this plugin's, including a plugin that sits in
        // its own subfolder the way Course Studio does. A dll renamed to X.dll.disabled is a mod
        // that is installed and switched off - it still says so, because the registry and the folder
        // then disagree and that disagreement is worth seeing.
        private static string DescribePluginFolder()
        {
            var root = BepInEx.Paths.PluginPath;
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return "plugin folder not readable";
            var names = new List<string>();
            foreach (var dll in Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(dll);
                if (string.Equals(name, "TechDiscInput.Il2Cpp.dll", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("TechDiscModGui", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase))
                {
                    names.Add(Path.GetFileName(name.Substring(0, name.Length - ".disabled".Length)) + " (disabled)");
                    continue;
                }
                names.Add(name);
            }
            return names.Count == 0 ? "only TechDiscInput.Il2Cpp.dll" : string.Join(", ", names);
        }

        // The loader's registry of mods installed on it. Whichever mod brought the loader writes it
        // at the loader's root; <loader>\BepInEx\loader-mods.json is read too, because a mod that
        // deployed BepInEx inside the game folder has its root there.
        private static string DescribeRegistry()
        {
            var root = BepInEx.Paths.BepInExRootPath ?? "";
            foreach (var candidate in new[]
            {
                ParentFile(root, "loader-mods.json"),
                PathCombine(root, "loader-mods.json"),
                ParentFile(BepInEx.Paths.PluginPath ?? "", "loader-mods.json"),
            })
            {
                if (string.IsNullOrEmpty(candidate) || !File.Exists(candidate)) continue;
                var parsed = MiniJson.ParseObject(File.ReadAllText(candidate));
                if (parsed == null) continue;
                var mods = parsed["mods"] as List<object>;
                if (mods == null) continue;
                var parts = new List<string>();
                foreach (var item in mods)
                {
                    var m = item as Dictionary<string, object>;
                    if (m == null) continue;
                    var id = MiniJson.Text(m, "id") ?? "?";
                    var version = MiniJson.Text(m, "version") ?? "no version";
                    var plugin = MiniJson.Text(m, "pluginPath") ?? "";
                    var onDisk = plugin.Length > 0 && File.Exists(plugin);
                    var offDisk = File.Exists(plugin + ".disabled");
                    parts.Add($"{id} v{version} {(onDisk ? "enabled" : offDisk ? "disabled" : "dll not found")}");
                }
                return parts.Count == 0 ? $"{candidate} (no mod registered)"
                                        : $"{candidate}: {string.Join("; ", parts)}";
            }
            return "no loader registry here (this mod wrote the loader itself; tools\\loader.cmd adopt brings it under the loader)";
        }

        // Another assembly's patch on a method the throw runs through. Read from the attributes on
        // the loaded assemblies rather than from Harmony's patch tables: the attribute is what says
        // what a patch would sit on, and reading attributes cannot compile a body that throws.
        private static string DescribeLifecyclePatchers()
        {
            var found = new List<string>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name;
                try { name = assembly.GetName().Name; } catch { continue; }
                if (string.Equals(name, "TechDiscInput.Il2Cpp", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("System", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("Il2Cpp", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(name, "0Harmony", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(name, "BepInEx.Core", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "BepInEx.Unity.IL2CPP", StringComparison.OrdinalIgnoreCase)) continue;
                // The game's own assemblies carry no mod patch, and reading the attributes of every
                // type in them is seconds of load time for nothing: a patch a mod declares lives in
                // the mod's own dll.
                if (string.Equals(name, "Assembly-CSharp", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase)) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch { continue; }
                foreach (var type in types)
                {
                    if (type == null) continue;
                    string hits;
                    try { hits = TypePatchTargets(type); }
                    catch { continue; }
                    if (hits.Length > 0) found.Add($"{name} ({type.Name}: {hits})");
                }
            }
            return found.Count == 0 ? "" : string.Join("; ", found);
        }

        private static string TypePatchTargets(Type type)
        {
            var hits = new List<string>();
            foreach (var attribute in CustomAttributeData.GetCustomAttributes(type))
            {
                var line = PatchTarget(attribute);
                if (line.Length > 0) hits.Add(line);
            }
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                                  BindingFlags.Static | BindingFlags.Instance))
            {
                foreach (var attribute in CustomAttributeData.GetCustomAttributes(method))
                {
                    var line = PatchTarget(attribute);
                    if (line.Length > 0) hits.Add(line);
                }
            }
            return string.Join(", ", hits);
        }

        // What a [HarmonyPatch] names. A target type is named by its runtime name, which on an IL2CPP
        // build is the game's own type name; a method name is the attribute's string argument.
        private static string PatchTarget(CustomAttributeData attribute)
        {
            var attributeType = attribute.AttributeType.Name;
            if (!attributeType.StartsWith("HarmonyPatch", StringComparison.Ordinal)) return "";
            var args = attribute.ConstructorArguments;
            string typeName = "";
            string methodName = "";
            foreach (var arg in args)
            {
                if (arg.Value is Type t) typeName = t.Name;
                else if (arg.Value is string s && methodName.Length == 0) methodName = s;
            }
            if (typeName.Length == 0)
            {
                foreach (var named in attribute.NamedArguments)
                    if (named.MemberName == "TargetType" && named.TypedValue.Value is Type nt) typeName = nt.Name;
            }
            if (typeName.Length == 0 || Array.IndexOf(LifecycleTypes, typeName) < 0) return "";
            if (methodName.Length == 0) return typeName;
            if (Array.IndexOf(LifecycleMethods, methodName) < 0) return "";
            return $"{typeName}.{methodName}";
        }

        // ---- the throw that never finished -------------------------------------------------------

        /// <summary>
        /// A disc was released. Called from our postfix on DiscBehaviour.Throw, which is where the
        /// launch: line is written: that line proves the release happened, and the landing line is
        /// the game's completion of it.
        /// </summary>
        internal static void NoteLaunch(string note)
        {
            _launchedAt = Time.time;
            _launchNote = note ?? "";
            _stallSaid = false;
        }

        /// <summary>
        /// The game finished this throw. Called from our postfix on Throw.ThrowComplete.
        /// </summary>
        internal static void NoteComplete()
        {
            _launchedAt = float.NaN;
            _launchNote = "";
        }

        /// <summary>
        /// One tick of the watch, from the frame loop. Says the stall once per throw and then waits
        /// for the next launch: a disc that lands normally is never mentioned.
        /// </summary>
        internal static void Tick(PlayerBehaviour player)
        {
            if (float.IsNaN(_launchedAt) || _stallSaid) return;
            var waited = Time.time - _launchedAt;
            if (waited < TimeoutSeconds) return;
            _stallSaid = true;
            var state = player == null ? "no PlayerBehaviour in the scene" : player.playerState.ToString();
            TechDiscInputPlugin.Log.LogError($"throw never completed: the game's Throw.ThrowComplete has not fired " +
                         $"{waited:0} s after the disc was released at {_launchedAt:0.0} s " +
                         $"({_launchNote}), and the player is still {state}.");
            TechDiscInputPlugin.Log.LogError("  what is loaded here: " + _others + "; loader registry: " + _registryNote);
            TechDiscInputPlugin.Log.LogError("  " + (_patchers.Length > 0
                ? "patched on the game's throw lifecycle by: " + _patchers
                : "no other assembly declares a patch on DiscBehaviour, DiscFlightBehaviour, Throw or PlayerBehaviour"));
            TechDiscInputPlugin.Log.LogError("  what to do: close the game, take the other plugin out and launch again - " +
                         "tools\\loader.cmd disable -Mod coursestudio (or -Mod techdiscmod to take this one out) - " +
                         "then compare: if the disc lands with the other plugin renamed aside, that plugin's patch is " +
                         "what stops the game's own throw completion, and its repo must take that patch off the disc " +
                         "and the throw rather than catch around it.");
        }

        // ---- paths -------------------------------------------------------------------------------

        private static string PathCombine(string root, string tail)
        {
            if (string.IsNullOrEmpty(root)) return "";
            return root.EndsWith("\\") || root.EndsWith("/") ? root + tail : root + "\\" + tail;
        }

        private static string ParentFile(string path, string tail)
        {
            if (string.IsNullOrEmpty(path)) return "";
            var parent = Path.GetDirectoryName(path.TrimEnd('\\', '/'));
            return parent == null ? "" : PathCombine(parent, tail);
        }
    }
}
