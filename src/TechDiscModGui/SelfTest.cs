// The panel's own checks, runnable without the game, without the network, and without
// touching anyone's real config or token: `TechDiscModGui.exe --selftest`.
//
// They cover the parts the panel decides things with, because those are the parts a mistake
// in would silently do the wrong thing to a game install: reading a key out of the right
// section (the plugin has "Enabled" in two sections), writing a key back inside its own
// section, finding the game folder Steam records and the deploy folder the doorstop ini
// actually points at - for a repo build, for an install whose BepInEx sits inside the game
// folder, and for the install TechDiscMod-Setup.exe makes, whose files sit in a folder of the
// mod's own and which records there which game it wired - whose winhttp.dll a game folder
// holds, so a half-uninstalled folder is named as that rather than called uninstalled - and
// never letting the play token into a string the person might paste into a bug report.
//
// Same shape as tools\techdisc-reader-test.sh: "== N passed, M failed", exit code 1 on any
// failure.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using TechDiscInput;

namespace TechDiscModGui
{
    public static class SelfTest
    {
        private static int _pass;
        private static int _fail;

        public static int Run()
        {
            var scratch = Path.Combine(Path.GetTempPath(), "techdisc-gui-selftest-" + Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(scratch);
            try
            {
                IniSectionScoping();
                IniComments();
                IniSetInPlace();
                IniSetAddsInsideSection();
                IniSetAddsMissingSection();
                IniKeepsCrlfAndOrder();
                IniMissingFile();
                DeployDirFromIni();
                LoaderOwnedIni();
                LoaderRegistryReads(scratch);
                LoaderModsSplitAndWords(scratch);
                ModFolderInstall(scratch);
                ShimContentReads(scratch);
                ShimClaimRule();
                ModFilesWitness(scratch);
                SteamUri();
                SteamRecords();
                TokenRoundTrip(scratch);
                TokenExpiryClaim();
                TokenNeverDescribed();
                SettingsRoundTrip(scratch);
                StateReportIsSafe();
                FlightOptionState();
                EngineRuleState();
                EngineOptionLabels();
                EngineCycleKey();
                RepeatKeyAndDebugControls();
                DrivingRangeState();
                DrivingRangeLabels();
                OptionWordsFitThePage();
                BannerWithoutGame();
                BannerWithLeftoverLoader();
                SmallWindowWidths();
                WheelAndKeyScroll();
                LogTail(scratch);
            }
            finally
            {
                try { Directory.Delete(scratch, true); } catch (Exception) { }
            }

            Console.WriteLine($"== {_pass} passed, {_fail} failed ==");
            return _fail == 0 ? 0 : 1;
        }

        // ---- the page's widths -----------------------------------------------------------

        // A short or narrow window must hide nothing: every label wraps to what is visible and
        // the page gets taller behind the scrollbar. That is arithmetic, not pixels, so it is
        // checked here - the screenshot run is the check on the pixels.
        private static void SmallWindowWidths()
        {
            var atMin = MainForm.PageWrap.For(640);          // the form's minimum client width
            Check("the page fits the smallest window", atMin.Content <= 640);
            Check("the value column keeps its floor in the smallest window", atMin.ValueColumn >= MainForm.PageWrap.ValueColumnFloor);
            Check("a spanned note keeps its floor in the smallest window", atMin.Page >= MainForm.PageWrap.PageFloor - MainForm.PageWrap.GroupMargin);
            Check("the token box keeps its floor in the smallest window", atMin.KeyBox >= MainForm.PageWrap.KeyBoxFloor);
            Check("the token box never outgrows its own width", atMin.KeyBox <= MainForm.PageWrap.KeyBoxNatural);
            Check("nothing in the smallest window is wider than the built page", atMin.Content <= MainForm.PageWidth);

            var dragged = MainForm.PageWrap.For(200);        // a window squeezed past its minimum
            Check("the floors hold even below the minimum width", dragged.Content >= MainForm.PageWrap.PageFloor && dragged.ValueColumn >= MainForm.PageWrap.ValueColumnFloor);
            Check("the smallest window still wraps narrower than the page", dragged.ValueColumn < MainForm.ValueColWidth);

            var wide = MainForm.PageWrap.For(1000);          // the window it opens at
            Check("a wide window keeps the whole value column", wide.ValueColumn >= MainForm.ValueColWidth);
            Check("a wide window caps the page at its built width", wide.Content <= MainForm.PageWidth);
            Check("a wide window gives the token box its full width", wide.KeyBox == MainForm.PageWrap.KeyBoxNatural);

            var previous = MainForm.PageWrap.For(640);
            foreach (var w in new[] { 760, 900, 1100, 1400 })
            {
                var step = MainForm.PageWrap.For(w);
                Check($"widths grow with the window at {w}", step.Content >= previous.Content && step.ValueColumn >= previous.ValueColumn);
                previous = step;
            }
        }

        // ---- scrolling -----------------------------------------------------------------

        // The page scrolls three ways: the wheel, the keyboard, and the scrollbar Windows draws.
        // The wheel's and the keyboard's arithmetic is pure, so it is checked here; the pixels are
        // checked by driving the real window (_sandbox\scroll-measure.ps1), which is the only thing
        // that can see a scrollbar, a wheel landing on the log box, and the page following a dragged
        // thumb.
        private static void WheelAndKeyScroll()
        {
            const int notch = 120, lines = 3, view = 400, font = 16;

            // A wheel notch is negative toward the top, because AutoScrollPosition counts how far
            // the page has been scrolled down.
            Check("a wheel notch down moves the page down",
                MainForm.WheelPageDelta(-120, notch, lines, view, font) > 0);
            Check("a wheel notch up moves the page up",
                MainForm.WheelPageDelta(120, notch, lines, view, font) < 0);
            Check("a notch is the system's lines of the panel's own font",
                MainForm.WheelPageDelta(-120, notch, lines, view, font) == lines * Math.Max(12, font));
            Check("three notches are three times one",
                MainForm.WheelPageDelta(-360, notch, lines, view, font) == 3 * MainForm.WheelPageDelta(-120, notch, lines, view, font));
            Check("a negative line count means a whole screen per notch",
                MainForm.WheelPageDelta(-120, notch, -1, view, font) == view);
            Check("a zero scroll delta still means a 120-tick notch",
                MainForm.WheelPageDelta(-120, 0, lines, view, font) == MainForm.WheelPageDelta(-120, notch, lines, view, font));
            Check("a font smaller than 12 px still moves a readable line",
                MainForm.WheelPageDelta(-120, notch, 1, view, 4) == 12);

            // The clamp is what stops the page overscrolling past its last group.
            Check("a scroll past the bottom stops at the bottom", MainForm.ScrollTo(200, 400, 500) == 500);
            Check("a scroll that lands inside the page is not clamped early", MainForm.ScrollTo(90, 400, 500) == 490);
            Check("a scroll past the top stops at the top", MainForm.ScrollTo(30, -400, 500) == 0);
            Check("a scroll inside the page moves by its delta", MainForm.ScrollTo(100, 40, 500) == 140);
            Check("nothing is scrolled off a page that is already at the top", MainForm.ScrollTo(0, -10, 500) == 0);
            Check("a page with nothing to scroll stays at nought", MainForm.ScrollTo(0, 100, 0) == 0);

            // The keys, and who gets them.
            Check("arrow down is a downward scroll", MainForm.PageScrollOf(Keys.Down) == MainForm.PageScroll.Down);
            Check("arrow up is an upward scroll", MainForm.PageScrollOf(Keys.Up) == MainForm.PageScroll.Up);
            Check("page down is a screen down", MainForm.PageScrollOf(Keys.PageDown) == MainForm.PageScroll.PageDown);
            Check("home and end are the ends of the page",
                MainForm.PageScrollOf(Keys.Home) == MainForm.PageScroll.Top && MainForm.PageScrollOf(Keys.End) == MainForm.PageScroll.Bottom);
            Check("a letter is nobody's scroll key", MainForm.PageScrollOf(Keys.Z) == MainForm.PageScroll.None);
            Check("a modified arrow is still the arrow", MainForm.PageScrollOf(Keys.Control | Keys.Down) == MainForm.PageScroll.Down);
            Check("a page key moves a screen, an arrow moves lines",
                MainForm.PageScrollDistance(MainForm.PageScroll.PageDown, view, font) == view &&
                MainForm.PageScrollDistance(MainForm.PageScroll.Down, view, font) < view &&
                MainForm.PageScrollDistance(MainForm.PageScroll.Down, view, font) > 0);
            Check("up and down are the same distance", Math.Abs(MainForm.PageScrollDistance(MainForm.PageScroll.Up, view, font)) ==
                Math.Abs(MainForm.PageScrollDistance(MainForm.PageScroll.Down, view, font)));
            Check("the ends move nothing by themselves",
                MainForm.PageScrollDistance(MainForm.PageScroll.Top, view, font) == 0 &&
                MainForm.PageScrollDistance(MainForm.PageScroll.None, view, font) == 0);

            // Nothing you type into may lose its caret keys to the page, and the buttons keep
            // their arrow-key focus navigation.
            Check("the page scrolls when nothing is focused", MainForm.PageScrollApplies(MainForm.PageScroll.Down, null));
            Check("and when the form itself has the focus", MainForm.PageScrollApplies(MainForm.PageScroll.Down, new Form()));
            Check("the log box keeps its arrows", !MainForm.PageScrollApplies(MainForm.PageScroll.Down, new TextBox()));
            Check("and the log box keeps its page keys", !MainForm.PageScrollApplies(MainForm.PageScroll.PageDown, new TextBox()));
            Check("a button keeps its arrow navigation", !MainForm.PageScrollApplies(MainForm.PageScroll.Down, new Button()));
            Check("a checkbox keeps its arrow navigation", !MainForm.PageScrollApplies(MainForm.PageScroll.Up, new CheckBox()));
            Check("page keys still scroll while a button is focused",
                MainForm.PageScrollApplies(MainForm.PageScroll.PageDown, new Button()) &&
                MainForm.PageScrollApplies(MainForm.PageScroll.Bottom, new Button()));
            Check("no key scrolls when there is nothing to scroll", !MainForm.PageScrollApplies(MainForm.PageScroll.None, null));
        }

        // ---- ini / plugin config -------------------------------------------------------

        // BepInEx writes the plugin's config with Enabled in [Launch] and - in a file an older
        // plugin left behind - in [TechDisc]: a reader that ignores sections would read the
        // launch override's switch as the throw source's key, which is the mistake this scoping
        // is here to prevent.
        private static void IniSectionScoping()
        {
            var text = "[Launch]\nEnabled = false\n\n[TechDisc]\nEnabled = true\n";
            Check("section scoping: [TechDisc] Enabled", IniFile.Read(text, "TechDisc", "Enabled") == "true");
            Check("section scoping: [Launch] Enabled", IniFile.Read(text, "Launch", "Enabled") == "false");
            Check("a key in no section is not found", IniFile.Read(text, "Debug", "Enabled") == null);
        }

        private static void IniComments()
        {
            var text = "[Debug]\n\n## Draw the on-screen status.\n# Setting type: Boolean\n# Default value: true\nShowStatusHud = true\n";
            Check("a real value past the comments", IniFile.Read(text, "Debug", "ShowStatusHud") == "true");
            Check("a comment line is not a value", IniFile.Read(text, "Debug", "Setting") == null);
            Check("a default line is not a value", IniFile.Read(text, "Debug", "Default") == null);
        }

        private static void IniSetInPlace()
        {
            var text = "[TechDisc]\n# Setting type: Boolean\nEnabled = false\nBaseUrl = https://api.techdisc.com\n";
            var updated = IniFile.Set(text, "TechDisc", "Enabled", "true");
            Check("set replaces the value", IniFile.Read(updated, "TechDisc", "Enabled") == "true");
            Check("set keeps the comment", updated.Contains("# Setting type: Boolean"));
            Check("set keeps the neighbouring key", IniFile.Read(updated, "TechDisc", "BaseUrl") == "https://api.techdisc.com");
            Check("set does not duplicate the key", CountOf(updated, "Enabled =") == 1);
        }

        // The bug this exists to avoid: appending at the end of the file would file the key
        // under whatever section came last, and BepInEx would read it as that section's.
        private static void IniSetAddsInsideSection()
        {
            var text = "[TechDisc]\nEnabled = true\nBaseUrl = https://api.techdisc.com\n\n[Debug]\nShowStatusHud = true\n";
            var updated = IniFile.Set(text, "TechDisc", "AutoThrow", "false");
            Check("the new key is inside its section", IniFile.Read(updated, "TechDisc", "AutoThrow") == "false");
            Check("and not read as the next section's", IniFile.Read(updated, "Debug", "AutoThrow") == null);
            Check("the next section is still there", updated.Contains("[Debug]"));
            Check("the later key is untouched", IniFile.Read(updated, "Debug", "ShowStatusHud") == "true");
        }

        private static void IniSetAddsMissingSection()
        {
            var updated = IniFile.Set("[Debug]\nShowStatusHud = true\n", "TechDisc", "Enabled", "true");
            Check("a missing section is appended", IniFile.Read(updated, "TechDisc", "Enabled") == "true");
            Check("the old section survives", IniFile.Read(updated, "Debug", "ShowStatusHud") == "true");
        }

        private static void IniKeepsCrlfAndOrder()
        {
            var text = "[Debug]\r\nShowStatusHud = true\r\n\r\n[TechDisc]\r\nEnabled = true\r\n";
            var updated = IniFile.Set(text, "Debug", "LogPowerSamples", "false");
            Check("crlf is kept", updated.Contains("\r\n") && !updated.Replace("\r\n", "").Contains("\n"));
            Check("[Debug] still comes first", updated.IndexOf("[Debug]") < updated.IndexOf("[TechDisc]"));
        }

        private static void IniMissingFile()
        {
            Check("an absent file reads as absent", IniFile.ReadFile(Path.Combine(Path.GetTempPath(), "no-such-mod-file.cfg"), "TechDisc", "Enabled") == null);
            Check("empty text reads as absent", IniFile.Read("", "TechDisc", "Enabled") == null);
        }

        // ---- paths ---------------------------------------------------------------------

        // Two layouts the same panel has to read correctly: one whose doorstop points at a
        // deploy folder outside the game - the setup program's default and every install-mod.ps1
        // run - and one where the mod folder was chosen inside the game, so "deploy" is the
        // game folder itself.
        private static void DeployDirFromIni()
        {
            var repo = ModPaths.DoorstopMarker + "\n[General]\nenabled = true\ntarget_assembly=G:\\Game\\deploy\\BepInEx\\core\\BepInEx.Unity.IL2CPP.dll\n\n[Il2Cpp]\ncoreclr_path=G:\\Game\\deploy\\dotnet\\coreclr.dll\n";
            Check("deploy folder from target_assembly", ModPaths.DeployDirFromIni(repo) == @"G:\Game\deploy");
            var installed = ModPaths.DoorstopMarker + " (written by TechDiscMod-Setup 1.0)\n[General]\nenabled = true\ntarget_assembly=D:\\SteamLibrary\\steamapps\\common\\Disc Golf Masters\\BepInEx\\core\\BepInEx.Unity.IL2CPP.dll\n\n[Il2Cpp]\ncoreclr_path=D:\\SteamLibrary\\steamapps\\common\\Disc Golf Masters\\dotnet\\coreclr.dll\n";
            Check("a mod folder chosen inside the game: the game folder is the deploy folder",
                ModPaths.DeployDirFromIni(installed) == @"D:\SteamLibrary\steamapps\common\Disc Golf Masters");
            var other = "[General]\nenabled = true\ntarget_assembly=G:\\Other\\BepInEx\\core\\BepInEx.dll\n";
            Check("another mod framework's ini is not read as ours", ModPaths.DeployDirFromIni(other) == null);
            var blank = ModPaths.DoorstopMarker + "\n[General]\nenabled = true\ntarget_assembly=\n";
            Check("an ini that points nowhere gives no folder", ModPaths.DeployDirFromIni(blank) == null);
            Check("coreclr_path alone is a second witness",
                ModPaths.DeployDirFromIni(ModPaths.DoorstopMarker + "\n[General]\nenabled = true\n\n[Il2Cpp]\ncoreclr_path=X:\\d\\dotnet\\coreclr.dll\n") == @"X:\d");
        }

        // ---- the shared mod loader's registry -------------------------------------------

        // The loader repo owns the game folder's two files and keeps the registry of every mod that
        // loads through it. The panel reads that file to answer "what else loads here" and to offer
        // the loader's verbs for the other mod, so three things are worth a check: the JSON is read
        // into names, versions, plugin paths and keep lists; the enabled state comes from the disk
        // and not from what the registry last wrote; and a file that is not there, or is nonsense,
        // reads as nothing rather than throwing.
        private static void LoaderRegistryReads(string scratch)
        {
            var root = Path.Combine(scratch, "loader-root");
            var plugins = Path.Combine(root, "BepInEx", "plugins");
            Directory.CreateDirectory(plugins);
            File.WriteAllText(Path.Combine(plugins, "TechDiscInput.Il2Cpp.dll"), "plugin");
            File.WriteAllText(Path.Combine(plugins, "CustomCourseLoader.dll.disabled"), "switched off");
            Directory.CreateDirectory(Path.Combine(plugins, "CustomCourseLoader", "Maps"));

            var registry = Path.Combine(root, LoaderRegistry.FileName);
            File.WriteAllText(registry,
                "{\n" +
                "  \"schema\": 1,\n" +
                "  \"loaderRoot\": \"" + Esc(root) + "\",\n" +
                "  \"loaderOwner\": \"TechDiscMod\",\n" +
                "  \"pluginDir\": \"" + Esc(plugins) + "\",\n" +
                "  \"adopted\": true,\n" +
                "  \"mods\": [\n" +
                "    { \"id\": \"techdiscmod\", \"name\": \"TechDiscMod\", \"version\": \"0.1.53+abc\",\n" +
                "      \"enabled\": true, \"installer\": \"adopted\",\n" +
                "      \"pluginPath\": \"" + Esc(Path.Combine(plugins, "TechDiscInput.Il2Cpp.dll")) + "\",\n" +
                "      \"files\": [\"" + Esc(Path.Combine(plugins, "TechDiscInput.Il2Cpp.dll")) + "\"],\n" +
                "      \"keep\": [\"" + Esc(Path.Combine(root, "BepInEx", "config", "com.techdisc.input.cfg")) + "\"] }\n" +
                "    ,{ \"id\": \"coursestudio\", \"name\": \"Course Studio\", \"version\": \"1.0.0+def\",\n" +
                "      \"enabled\": true,\n" +
                "      \"files\": [\"" + Esc(Path.Combine(plugins, "CustomCourseLoader.dll")) + "\"],\n" +
                "      \"keep\": [\"" + Esc(Path.Combine(plugins, "CustomCourseLoader", "Courses")) + "\", \"" +
                Esc(Path.Combine(plugins, "CustomCourseLoader", "Maps")) + "\"] }\n" +
                "  ]\n}\n");

            Check("the registry sits beside the loader's own files",
                LoaderRegistry.PathFor(root) == registry);
            Check("no loader root is no registry path", LoaderRegistry.PathFor(null) == null);

            var mods = LoaderRegistry.Read(registry);
            Check("both mods on the loader are read", mods.Count == 2);
            Check("their ids come through", mods[0].Id == "techdiscmod" && mods[1].Id == "coursestudio");
            Check("their names and versions come through",
                mods[0].Name == "TechDiscMod" && mods[0].Version == "0.1.53+abc" &&
                mods[1].Name == "Course Studio" && mods[1].Version == "1.0.0+def");
            Check("a mod with no pluginPath is read from its own file list",
                mods[1].PluginPath == Path.Combine(plugins, "CustomCourseLoader.dll"));
            Check("what belongs to a mod is read", mods[1].Keep.Count == 2 && mods[1].Files.Count == 1);
            Check("the dll that is there loads", mods[0].DllPresent && mods[0].State == "loads");
            // The registry still says enabled for Course Studio; its dll is renamed aside, and the
            // disk is what the next launch loads. Reading the registry's word here would have said
            // a switched-off mod was playing.
            Check("a dll renamed aside is switched off even though the registry says enabled",
                mods[1].RegistrySaysEnabled && mods[1].DisabledOnDisk && mods[1].State == "switched off");
            Check("the line says the name, the version and what loads",
                mods[0].Line.Contains("TechDiscMod") && mods[0].Line.Contains("0.1.53+abc") &&
                mods[0].Line.Contains("loads") && mods[0].Line.Contains("TechDiscInput.Il2Cpp.dll"));
            Check("the removal line names what goes and what stays",
                mods[1].RemovalLine.Contains("CustomCourseLoader.dll") &&
                mods[1].RemovalLine.Contains("Maps") && mods[1].RemovalLine.StartsWith("removes "));
            Check("the loader's owner and root are read",
                LoaderRegistry.OwnerOf(registry) == "TechDiscMod" && LoaderRegistry.RootOf(registry) == root);
            Check("a registry written by an adoption says so", LoaderRegistry.SaysAdopted(registry));
            var summary = LoaderRegistry.Summary(mods, registry);
            Check("the summary names both mods and both states",
                summary.Contains("TechDiscMod loads") && summary.Contains("Course Studio switched off"));

            // a third mod, recorded and gone: the record is not a claim that it is installed
            File.WriteAllText(registry, File.ReadAllText(registry).Replace(
                "\"id\": \"coursestudio\", \"name\": \"Course Studio\"",
                "\"id\": \"gone\", \"name\": \"Gone Mod\""));
            File.Delete(Path.Combine(plugins, "CustomCourseLoader.dll.disabled"));
            var after = LoaderRegistry.Read(registry);
            Check("a mod whose dll is neither there nor renamed aside is not installed",
                after.Count == 2 && after[1].State == "not installed" && !after[1].DllPresent);

            // no file, and a file that is not JSON: nothing, and no exception
            Check("no registry file is no mods", LoaderRegistry.Read(Path.Combine(root, "absent.json")).Count == 0);
            File.WriteAllText(Path.Combine(root, "broken.json"), "{ this is not json");
            Check("a registry that cannot be read is no mods, not a throw",
                LoaderRegistry.Read(Path.Combine(root, "broken.json")).Count == 0);
            File.WriteAllText(Path.Combine(root, "no-mods.json"), "{ \"loaderRoot\": \"" + Esc(root) + "\" }");
            Check("a registry with no mods array is no mods",
                LoaderRegistry.Read(Path.Combine(root, "no-mods.json")).Count == 0);
            Check("and the summary says there is a registry with nothing in it",
                LoaderRegistry.Summary(new List<LoaderMod>(), Path.Combine(root, "no-mods.json"))
                    .Contains("no mod recorded"));
            Check("a missing registry is said as no registry, not as nothing",
                LoaderRegistry.Summary(new List<LoaderMod>(), Path.Combine(root, "absent.json"))
                    .Contains("no loader registry"));
        }

        /// JSON wants a Windows path with its backslashes doubled; that is all this does.
        private static string Esc(string path) => path.Replace("\\", "\\\\");

        // Which entry is this panel's own mod, and which are the others - the split that decides
        // where an uninstall is aimed. Read from the id, because two mods can call themselves
        // anything.
        private static void LoaderModsSplitAndWords(string scratch)
        {
            var state = new ModState
            {
                LoaderMods = new List<LoaderMod>
                {
                    new LoaderMod { Id = ModState.OwnModId, Name = "TechDiscMod", DllPresent = true },
                    new LoaderMod { Id = "coursestudio", Name = "Course Studio", DisabledOnDisk = true },
                    new LoaderMod { Id = "somethingelse", Name = "Other" },
                },
                LoaderRegistryPresent = true,
                LoaderOwner = "TechDiscMod",
                LoaderRoot = @"C:\Games\Loader",
            };
            Check("this mod's own record is found by id", state.OwnMod()?.Id == ModState.OwnModId);
            Check("the other mods are the rest of them", state.OtherMods().Count == 2 &&
                  state.OtherMods()[0].Id == "coursestudio" && state.OtherMods()[1].Id == "somethingelse");
            var words = state.LoaderModsText();
            Check("the loader line names the loader and who brought it in",
                words.Contains(@"C:\Games\Loader") && words.Contains("brought in by TechDiscMod"));
            Check("the loader line says what the next launch loads",
                words.Contains("TechDiscMod loads") && words.Contains("Course Studio switched off"));

            // A loader that nothing recorded: the folder is real, its plugin dll may even load, and
            // the panel has to say that the loader tool adopts it rather than say "nothing".
            var bare = Path.Combine(scratch, "bare-loader");
            Directory.CreateDirectory(Path.Combine(bare, "BepInEx", "plugins"));
            var none = new ModState { DeployDir = bare };
            Check("a loader with no registry is said with the verb that fixes it",
                none.LoaderModsText().Contains("no registry yet") && none.LoaderModsText().Contains("adopt"));
            Check("and a folder that holds no loader is said as that",
                new ModState { DeployDir = Path.Combine(scratch, "not-a-loader") }.LoaderModsText()
                    .Contains("no loader recorded"));
        }

        // An ini the loader repo wrote is a loader this mod can load through, and it says where
        // that loader is. A third framework's ini still answers nothing.
        private static void LoaderOwnedIni()
        {
            var loader = ModPaths.LoaderMarker + " (written by the mod loader; brought in by TechDiscMod)\n" +
                         "[General]\nenabled = true\ntarget_assembly=C:\\Games\\Loader\\BepInEx\\core\\BepInEx.Unity.IL2CPP.dll\n" +
                         "ignore_disable_switch = true\n\n[Il2Cpp]\ncoreclr_path=C:\\Games\\Loader\\dotnet\\coreclr.dll\n";
            Check("a loader-owned ini says where the loader is",
                ModPaths.DeployDirFromIni(loader) == @"C:\Games\Loader");
            Check("a loader-owned ini is told as the loader's", ModPaths.IniIsLoaderOwned(loader));
            var adopted = loader + "# note: this install wrote " + ModPaths.DoorstopMarker + "\n";
            Check("an adopted ini carries both markers", ModPaths.IniIsLoaderOwned(adopted) &&
                  adopted.Contains(ModPaths.DoorstopMarker));
            var ours = ModPaths.DoorstopMarker + "\n[General]\nenabled = true\ntarget_assembly=D:\\x\\BepInEx\\core\\BepInEx.dll\n";
            Check("an ini of ours, before the loader repo, is not read as the loader's",
                !ModPaths.IniIsLoaderOwned(ours) && ModPaths.DeployDirFromIni(ours) == @"D:\x");
            var other = "[General]\nenabled = true\ntarget_assembly=G:\\Other\\BepInEx\\core\\BepInEx.dll\n";
            Check("a third framework's ini is read as neither", !ModPaths.IniIsLoaderOwned(other) &&
                  ModPaths.DeployDirFromIni(other) == null);
        }

        // ---- the mod's own folder, and the game it wired -----------------------------------

        // TechDiscMod-Setup.exe installs its files into a folder of the mod's own -
        // C:\Games\DiscGolfMasters_TechDiscMod by default - gives the game two files that point
        // there, and writes game-folder.txt in the mod folder naming the game it wired. Both
        // answers are checked against a scratch folder shaped like a real install.
        private static void ModFolderInstall(string scratch)
        {
            Check("the record names the game folder it wrote",
                ModPaths.GameDirFromRecord("D:\\SteamLibrary\\steamapps\\common\\Disc Golf Masters\\\r\n") ==
                @"D:\SteamLibrary\steamapps\common\Disc Golf Masters");
            Check("an empty record names nothing", ModPaths.GameDirFromRecord("  \r\n") == null);
            Check("a record that is not a full path names nothing",
                ModPaths.GameDirFromRecord("Disc Golf Masters") == null);

            var game = Path.Combine(scratch, "game");
            Directory.CreateDirectory(game);
            File.WriteAllText(Path.Combine(game, ModPaths.ExeName), "");
            File.WriteAllText(Path.Combine(game, "GameAssembly.dll"), "");

            var modHome = Path.Combine(scratch, "DiscGolfMasters_TechDiscMod");
            var modFolder = Path.Combine(modHome, "TechDiscMod");
            Directory.CreateDirectory(Path.Combine(modHome, "BepInEx", "core"));
            Directory.CreateDirectory(modFolder);
            File.WriteAllText(Path.Combine(modHome, "BepInEx", "core", "BepInEx.Unity.IL2CPP.dll"), "");
            File.WriteAllText(Path.Combine(modFolder, ModPaths.GameRecordName), game + "\r\n");

            var sep = Path.DirectorySeparatorChar;
            Check("the mod folder holding the loader is the mod's own folder",
                ModPaths.ModHomeDir(modFolder + sep) == modHome);
            Check("a repo build's folder is nobody's mod folder",
                ModPaths.ModHomeDir(Path.Combine(scratch, "bin", "Release") + sep) == null);
            Check("the record beside the panel says which game this install wired",
                ModPaths.RecordedGameDir(modFolder + sep) == game);

            // a game folder deleted afterwards: the record is stale, and Steam answers better
            var stale = Path.Combine(scratch, "stale");
            Directory.CreateDirectory(stale);
            File.WriteAllText(Path.Combine(stale, ModPaths.GameRecordName),
                Path.Combine(scratch, "not-the-game") + "\r\n");
            Check("a record naming a folder that is not the game is not believed",
                ModPaths.RecordedGameDir(stale + sep) == null);
            Check("no record file is no recorded game", ModPaths.RecordedGameDir(scratch + sep) == null);
        }

        // ---- the loader in the game folder ---------------------------------------------------

        // A game folder can be left with winhttp.dll and no doorstop_config.ini - an uninstall that
        // deleted the ini and could not delete a loader the game had loaded. The panel has to name
        // that state, because calling it "uninstalled" is what made the file permanent: nothing said
        // it was still there, and nothing said how to finish the job.

        // The shim is a copy of doorstop's dll and carries no marker of ours, so it is told from
        // doorstop's own strings. The Windows winhttp library has neither string.
        private static void ShimContentReads(string scratch)
        {
            var dir = Path.Combine(scratch, "shim");
            Directory.CreateDirectory(dir);
            var loader = Path.Combine(dir, ModPaths.ShimName);
            File.WriteAllText(loader, "PE stub Doorstop.Entrypoint:Start hands the process to doorstop.dll");
            Check("a doorstop loader is told from its strings", ModPaths.ShimContent(loader) == "doorstop");
            File.WriteAllText(loader, "PE stub the Windows winhttp library, no loader in it");
            Check("a winhttp.dll that is not a loader is told as that", ModPaths.ShimContent(loader) == "not-doorstop");
            Check("no file is no content", ModPaths.ShimContent(Path.Combine(dir, "nothing.dll")) == "absent");

            // the file a process holds exclusively is the file uninstall cannot delete: it has to
            // read as unreadable, so the attempt is still made and the failure is what gets said.
            var held = new FileStream(loader, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            try { Check("a file another handle holds reads as unreadable, not as absent",
                    ModPaths.ShimContent(loader) == "unreadable"); }
            finally { held.Dispose(); }

            var repo = ModPaths.FindRepoDir();
            var payload = repo == null ? null : Path.Combine(repo, "_sandbox", "installer-payload", "mod", ModPaths.ShimName);
            if (payload != null && File.Exists(payload))
                Check("the shim this repo installs is told as a doorstop loader", ModPaths.ShimContent(payload) == "doorstop");
        }

        // The same rule tools\dgm-paths.ps1 answers with, so the panel and the command line
        // describe one game folder the same way.
        private static void ShimClaimRule()
        {
            Check("an ini of ours claims the loader beside it",
                ModPaths.ShimClaim(true, true, "doorstop", false) == "ours");
            Check("an ini that is not ours claims nothing, whatever the loader looks like",
                ModPaths.ShimClaim(true, false, "doorstop", true) == "not-ours");
            Check("a loader with this mod's files and no ini is the leftover Uninstall may take",
                ModPaths.ShimClaim(false, false, "doorstop", true) == "ours-leftover");
            Check("a loader with nothing saying it came from this mod is nobody's to delete",
                ModPaths.ShimClaim(false, false, "doorstop", false) == "unknown");
            Check("our ini beside the game's own winhttp.dll claims the ini only",
                ModPaths.ShimClaim(true, true, "not-doorstop", true) == "ours-ini-only");
            Check("our ini beside a loader nobody will let us read is still the installed pair",
                ModPaths.ShimClaim(true, true, "unreadable", false) == "ours");
            Check("a loader is ours by its strings or by being held, not by its name",
                ModPaths.LoaderIsOurs("doorstop") && ModPaths.LoaderIsOurs("unreadable"));
            Check("the Windows winhttp library is never ours to delete",
                !ModPaths.LoaderIsOurs("not-doorstop") && !ModPaths.LoaderIsOurs("absent"));
            Check("a winhttp.dll that is not a loader is not ours either",
                ModPaths.ShimClaim(false, false, "not-doorstop", true) == "not-doorstop");
            Check("a loader nobody will let us read is still claimed when this mod's files are here",
                ModPaths.ShimClaim(false, false, "unreadable", true) == "ours-leftover");
            Check("no loader is no claim", ModPaths.ShimClaim(false, false, "absent", true) == "none");
        }

        // The witnesses that say this mod was installed for this game, for when the ini that said so
        // is gone. Checked against scratch folders shaped like the two install layouts.
        private static void ModFilesWitness(string scratch)
        {
            var bare = Path.Combine(scratch, "shim-game-bare");
            Directory.CreateDirectory(bare);
            File.WriteAllText(Path.Combine(bare, ModPaths.ExeName), "");
            Check("nothing anywhere says this mod was in a bare game folder",
                !ModPaths.HasModFilesForGame(bare, Path.Combine(scratch, "no-deploy")));

            var inGame = Path.Combine(scratch, "shim-game-inplugin");
            Directory.CreateDirectory(Path.Combine(inGame, "BepInEx", "plugins"));
            File.WriteAllText(Path.Combine(inGame, "BepInEx", "plugins", ModPaths.PluginDllName), "");
            Check("the plugin in a BepInEx inside the game says this mod was there",
                ModPaths.HasModFilesForGame(inGame, null));

            var panelled = Path.Combine(scratch, "shim-game-panelled");
            Directory.CreateDirectory(Path.Combine(panelled, "TechDiscMod"));
            Check("the panel folder the setup program installed there says this mod was there",
                ModPaths.HasModFilesForGame(panelled, null));

            var deploy = Path.Combine(scratch, "shim-deploy");
            Directory.CreateDirectory(Path.Combine(deploy, "BepInEx", "plugins"));
            File.WriteAllText(Path.Combine(deploy, "BepInEx", "plugins", ModPaths.PluginDllName), "");
            Check("the deploy folder holding this mod's plugin says this mod was installed",
                ModPaths.HasModFilesForGame(bare, deploy));
            Check("a folder with no plugin of ours says nothing",
                !ModPaths.HasModFilesForGame(bare, Path.Combine(scratch, "shim-game-bare")));
        }

        // The state the report arrived with: a loader left in the game folder, its ini gone.
        private static void BannerWithLeftoverLoader()
        {
            var st = new ModState
            {
                HasGame = true,
                IsIl2Cpp = true,
                GameDir = @"X:\game",
                ShimPresent = true,
                ShimContent = "doorstop",
                ModFilesSeen = true,
                ShimClaim = "ours-leftover",
            };
            Check("a leftover loader is claimed as this mod's", st.ShimLeftBehind && st.NotFullyUninstalled);
            Check("and it is not said as installed", !st.Installed && !st.LoadsAtNextLaunch);
            Check("and the banner says NOT FULLY UNINSTALLED", st.Banner().StartsWith("NOT FULLY UNINSTALLED"));
            Check("and never the plain NOT INSTALLED line", !st.Banner().StartsWith("NOT INSTALLED"));
            Check("the banner names the file that is still there", st.Banner().Contains("winhttp.dll"));
            Check("and says what takes it out", st.Banner().Contains("Uninstall"));
            var report = st.Report();
            Check("the report says NOT FULLY UNINSTALLED too", report.Contains("NOT FULLY UNINSTALLED"));
            Check("and the panel's line and the report's line are the same words", report.Contains(st.GameFilesText()));
            Check("and the next launch line says nothing loads while the file is there",
                report.Contains("nothing loads, but the game folder still holds winhttp.dll"));
            Check("and nothing promises the game starts as shipped", !report.Contains("exactly as shipped"));

            // with the game up, the banner has to say the game is what holds the file
            var running = new ModState
            {
                HasGame = true, IsIl2Cpp = true, GameDir = @"X:\game",
                ShimPresent = true, ShimContent = "unreadable", ModFilesSeen = true,
                ShimClaim = "ours-leftover", GameRunning = true,
            };
            Check("a running game is named in the leftover banner", running.Banner().Contains("close the game"));
            Check("and in the report's game process line", running.Report().Contains("close it before install, uninstall"));

            // the other half state: the ini left, the loader gone. Nothing loads, and Uninstall
            // still has something to take.
            var iniOnly = new ModState
            {
                HasGame = true, IsIl2Cpp = true, GameDir = @"X:\game",
                IniPresent = true, IniIsOurs = true, ShimPresent = false,
                ShimContent = "absent", ShimClaim = "ours",
            };
            Check("an ini with no loader is not installed", !iniOnly.Installed && iniOnly.IniWithoutShim);
            Check("and its banner names what is left and what removes it",
                iniOnly.Banner().Contains("doorstop_config.ini") && iniOnly.Banner().Contains("Uninstall"));

            // Steam put its own winhttp.dll back over the loader (a verify, an update). The ini is
            // still ours and Uninstall takes it; the library beside it is the game's own file.
            var steamRestored = new ModState
            {
                HasGame = true, IsIl2Cpp = true, GameDir = @"X:\game",
                IniPresent = true, IniIsOurs = true, ShimPresent = true,
                ShimContent = "not-doorstop", ModFilesSeen = true, ShimClaim = "ours-ini-only",
                DoorstopEnabled = "true",
            };
            Check("a winhttp.dll that is not a loader is not read as this mod's loader",
                !steamRestored.LoaderIsOurs && !steamRestored.Installed);
            Check("so nothing loads even with an enabled line in the ini", !steamRestored.LoadsAtNextLaunch);
            Check("and our ini there is a file Uninstall has to finish taking",
                steamRestored.IniWithoutShim && steamRestored.NotFullyUninstalled);
            Check("its banner names the library as the game's own", steamRestored.Banner().Contains("the game's own"));
            Check("and says that file stays", steamRestored.Banner().Contains("stays"));
            Check("and the report's game-files line says nothing loads",
                steamRestored.GameFilesText().Contains("Nothing loads") &&
                steamRestored.Report().Contains("press Uninstall to take it out"));

            // a folder with neither file is the clean answer, and must stay the plain one
            var clean = new ModState { HasGame = true, IsIl2Cpp = true, GameDir = @"X:\game", ShimContent = "absent", ShimClaim = "none" };
            Check("a folder with neither file is simply not installed",
                !clean.NotFullyUninstalled && clean.Banner().StartsWith("NOT INSTALLED") && !clean.Banner().Contains("NOT FULLY"));

            // somebody else's ini: left alone, and never claimed as ours
            var foreign = new ModState
            {
                HasGame = true, IsIl2Cpp = true, GameDir = @"X:\game",
                IniPresent = true, IniIsOurs = false, ShimPresent = true,
                ShimContent = "doorstop", ModFilesSeen = true, ShimClaim = "not-ours",
            };
            Check("another framework's loader is not claimed as ours",
                !foreign.ShimLeftBehind && !foreign.NotFullyUninstalled && foreign.Banner().StartsWith("NOT INSTALLED"));
            Check("and its ini is said as left alone", foreign.Report().Contains("that is not ours - left alone"));
        }

        private static void SteamUri()
        {
            Check("shipped build's app id", ModPaths.SteamRunUri(@"X:\steamapps\common\Disc Golf Masters") == "steam://rungameid/" + ModPaths.ShippedSteamAppId);
            Check("no folder gives no uri", ModPaths.SteamRunUri(null) == null);
        }

        // Steam's own records, parsed without anyone's Steam: the library list and the app's
        // manifest. These are what let the installer and the panel find the game on a machine
        // nobody told them anything about.
        private static void SteamRecords()
        {
            // Steam's vdf is full of quotes and backslashes, so each line is written out as
            // it appears in the file rather than squeezed into one literal.
            var vdf = """
                "libraryfolders" {
                    "0" {
                        "path"         "C:\SteamLibrary"
                        "id"           "1"
                        "apps" {
                            "2819400"   ""
                        }
                    }
                    "1" {
                        "path"         "D:\SteamLibrary\Steam"
                    }
                }
                """;
            var libs = string.Join("|", ModPaths.SteamLibraryPathsFromVdf(vdf));
            Check("every library in the vdf", libs == @"C:\SteamLibrary|D:\SteamLibrary\Steam");
            Check("no vdf is no libraries", !ModPaths.SteamLibraryPathsFromVdf(null).Any());

            var acf = """
                "appmanifest_2819400.acf"
                {
                    "appid"          "2819400"
                    "name"           "Disc Golf Masters"
                    "installdir"     "Disc Golf Masters"
                }
                """;
            Check("the manifest's install folder",
                ModPaths.InstallDirFromManifest(acf, @"D:\Steam\steamapps\common") == @"D:\Steam\steamapps\common\Disc Golf Masters");
            var renamed = "\"installdir\"    \"Some Other Folder\"";
            Check("a renamed folder is still Steam's record of it",
                ModPaths.InstallDirFromManifest(renamed, @"E:\Lib\steamapps\common") == @"E:\Lib\steamapps\common\Some Other Folder");
            Check("a manifest with no installdir names nothing",
                ModPaths.InstallDirFromManifest("\"appid\"    \"2819400\"", @"X:\c") == null);
        }

        // ---- the play token ------------------------------------------------------------

        private static void TokenRoundTrip(string scratch)
        {
            var path = Path.Combine(scratch, "sub", "play-token.txt");
            var token = "header." + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"exp\":1893456000}")).Replace('+', '-').Replace('/', '_') + ".sig";
            TechDiscTokenStore.Write(path, token);
            var read = TechDiscTokenStore.ReadToken(path, out var source);
            Check("the token is stored and read back", read == token && source == "file");
            Check("the temp file is gone", !File.Exists(path + ".writing"));
            Check("a watcher sees a write time", TechDiscTokenStore.LastWriteUtc(path) != DateTime.MinValue);
            Check("an env key wins over the file",
                WithEnv("from-the-environment", () => TechDiscTokenStore.ReadToken(path, out var s2) == "from-the-environment" && s2 == "env"));
            Check("no key reads as none", WithEnv(null, () => TechDiscTokenStore.ReadToken(Path.Combine(scratch, "absent.txt"), out var s3) == "" && s3 == ""));
        }

        private static void TokenExpiryClaim()
        {
            var jwt = "a." + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"exp\":1893456000,\"sub\":\"x\"}")).Replace('+', '-').Replace('/', '_') + ".b";
            Check("the exp claim is read", TechDiscTokenStore.TryReadExpiryMs(jwt, out var ms) && ms == 1893456000L * 1000L);
            Check("a non-JWT has no expiry", !TechDiscTokenStore.TryReadExpiryMs("not-a-jwt", out _));
            Check("an empty key has no expiry", !TechDiscTokenStore.TryReadExpiryMs("", out _));
        }

        // The rule the whole token design rests on: what is printable is a length and a
        // fingerprint, never the secret.
        private static void TokenNeverDescribed()
        {
            var token = "hunter2-this-is-a-secret-token-value";
            var d = TechDiscTokenStore.Describe(token);
            Check("describe names the length", d.Contains(token.Length + " chars"));
            Check("describe does not repeat the token", !d.Contains(token));
            Check("describe is stable for one token", d == TechDiscTokenStore.Describe(token));
            Check("describe of nothing says nothing", TechDiscTokenStore.Describe("") == "no token");
        }

        private static void SettingsRoundTrip(string scratch)
        {
            var path = Path.Combine(scratch, "gui-panel.cfg");
            Check("no settings file yet reads as no choice", PanelSettings.GameDir(path) == null);
            Check("the choice is saved", PanelSettings.SaveGameDir(@"G:\Games\steam_joe\steamapps\common\Disc Golf Masters", path));
            Check("and read back", PanelSettings.GameDir(path) == @"G:\Games\steam_joe\steamapps\common\Disc Golf Masters");
            Check("a second save replaces it", PanelSettings.SaveGameDir(@"D:\other", path) && PanelSettings.GameDir(path) == @"D:\other");
        }

        private static void StateReportIsSafe()
        {
            var st = ModState.Read(null);
            var report = st.Report();
            Check("the report is a report", report.Contains("game") && report.Contains("throw source") && report.Contains("api key"));
            var token = TechDiscTokenStore.ReadToken(st.TokenPath, out _);
            Check("the report never carries the token", token.Length == 0 || !report.Contains(token));
            Check("the banner is never empty", !string.IsNullOrEmpty(st.Banner()));
        }

        /// <summary>
        /// The flight selection as the panel reads it. One key holds it, TechDisc.FlightEngine, and
        /// its four values are the panel's four radio options - so a config that names nothing falls
        /// back on the app's default, the Tech Disc flight with the game's wind on it, while a config
        /// that holds one of the three switches the selection replaced flies the engine that switch
        /// names and says so. The wind box is checked here too, because it overrides every one of the
        /// four about the wind: a panel that said "with the wind" while that box was on would be the
        /// panel lying about a flight, which is the same mistake the rest of these checks guard
        /// against.
        /// </summary>
        private static void FlightOptionState()
        {
            var described = "[TechDisc]\n# Which flight engine a disc thrown with your Tech Disc is flown on.\n# Default value: \nBaseUrl = https://api.techdisc.com\n";
            var written = "[TechDisc]\n# Setting type: String\n# Default value: \nFlightEngine = BaseGameEngine\n";
            Check("the selection key reads the value it was written as",
                  IniFile.Read(written, "TechDisc", "FlightEngine") == "BaseGameEngine");
            Check("and nothing when only the description mentions it",
                  IniFile.Read(described, "TechDisc", "FlightEngine") == null);
            Check("written, it stays in its section",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "FlightEngine", "TechDiscWithWind"),
                               "TechDisc", "FlightEngine") == "TechDiscWithWind");
            Check("and the section's other key survives the write",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "FlightEngine", "TechDiscWithWind"),
                               "TechDisc", "BaseUrl") == "https://api.techdisc.com");

            // The four options in the order the panel lists them, one of them being what a config
            // that names nothing flies. The list is FlightRule's, so the panel's radio and the
            // plugin cannot offer four different things under one key.
            Check("four options, as the panel lists them", FlightRule.Options.Length == 4);
            Check("the Tech Disc flight with the game's wind on it is the default",
                  FlightRule.DefaultOption == FlightEngineOption.TechDiscWithWind &&
                  FlightRule.Options.Contains(FlightRule.DefaultOption));
            Check("and the option that moves nothing is in the list",
                  FlightRule.Options.Contains(FlightEngineOption.BaseGameEngine));

            var none = new ModState();
            Check("a config that names no engine flies the app's default",
                  none.FlightOption == FlightEngineOption.TechDiscWithWind && none.FlightOptionSource == null);
            Check("the report says the game's own wind terms go on the path it flies",
                  none.Report().Contains("a Tech Disc simulated flight path") &&
                  none.Report().Contains("the game's own wind terms put on it"));
            Check("and names the key and its value",
                  none.Report().Contains("TechDisc.FlightEngine = TechDiscWithWind"));

            Check("the base game engine option says installed",
                  new ModState { FlightEngine = "BaseGameEngine" }.Report().Contains("exactly as installed"));
            Check("the tuned option says the fitting is on the game's engine",
                  new ModState { FlightEngine = "TunedBaseGameEngine" }.Report().Contains("the fitted tuning on it"));
            Check("the Tech disc option with no wind says the request carries no wind field",
                  new ModState { FlightEngine = "TechDiscNoWind" }.Report().Contains("no wind field"));
            Check("and the one with wind says the game's own wind terms go on the path",
                  new ModState { FlightEngine = "TechDiscWithWind" }.Report().Contains("the game's own wind terms put on it"));
            Check("a value that names no option is no choice, so the default answers",
                  new ModState { FlightEngine = "SomethingElse" }.FlightOption == FlightRule.DefaultOption);
            // The engine this build no longer offers. It is not read into the option nearest its
            // name: it is no choice, like any other value the panel has no radio for, and the
            // report then says the engine the default settles on rather than one the file named.
            Check("and the speed-scalar option this build dropped is no choice either",
                  new ModState { FlightEngine = "SimpleTunedBaseGame" }.FlightOption
                      == FlightRule.DefaultOption);

            // The three switches the selection replaced. While the key names nothing they are a
            // legacy config naming an engine - a harness cfg or a file an older build left was
            // written to fly something, and reading it as the app's new default would change a
            // flight nobody asked to have changed - and the report says which switch answered.
            var legacyPath = new ModState { SimulatedFlight = true };
            Check("a config holding only the old path switch flies a simulated path",
                  legacyPath.FlightOption == FlightEngineOption.TechDiscNoWind);
            Check("and says the switch is what chose the engine",
                  legacyPath.FlightOptionSource != null &&
                  legacyPath.FlightOptionSource.Contains("TechDisc.SimulatedFlight") &&
                  legacyPath.Report().Contains("taken from"));
            Check("its wind switch is the option with wind",
                  new ModState { SimulatedFlight = true, SimulatedFlightWind = true }.FlightOption
                      == FlightEngineOption.TechDiscWithWind);
            Check("and the old tuning switch is the tuned base game engine",
                  new ModState { TunedFlight = true }.FlightOption == FlightEngineOption.TunedBaseGameEngine);
            Check("a tuning switch alone says the hole's own wind is in the flight, because it flies no path",
                  new ModState { TunedFlight = true }.Report().Contains("WIND ON"));
            Check("the selection key outranks a switch that is still on",
                  new ModState { FlightEngine = "BaseGameEngine", SimulatedFlight = true }.FlightOption
                      == FlightEngineOption.BaseGameEngine);
            Check("and a switch on beside a named choice is not said as the choice's source",
                  new ModState { FlightEngine = "BaseGameEngine", SimulatedFlight = true }.FlightOptionSource == null);

            // The box that forces the wind off, which overrides the selection about the wind and
            // about nothing else. Off is the default, like every other flight key: a config that
            // never mentions it must leave the hole's own air in the flight.
            var windOff = "[TechDisc]\n# Setting type: Boolean\n# Default value: false\nForceDisableWind = true\n";
            Check("the wind box reads an on", IniFile.Read(windOff, "TechDisc", "ForceDisableWind") == "true");
            Check("and a config that only describes it reads as off",
                  IniFile.Read(described, "TechDisc", "ForceDisableWind") == null);
            Check("written on it stays in its section",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "ForceDisableWind", "true"),
                               "TechDisc", "ForceDisableWind") == "true");
            Check("and the selection key survives that write",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "ForceDisableWind", "true"),
                               "TechDisc", "FlightEngine") == null);
            Check("a named wind is read back as it was written",
                  IniFile.Read(IniFile.Set(described, "Debug", "WindOverride", "-5/0/0"), "Debug", "WindOverride") == "-5/0/0");

            var askedWind = new ModState { FlightEngine = "TechDiscWithWind" };
            var forcedWind = new ModState { FlightEngine = "TechDiscWithWind", ForceDisableWind = true };
            Check("the box takes the wind away from the option that asked for one",
                  askedWind.Report().Contains("wind terms put on it") &&
                  forcedWind.Report().Contains("WIND OFF, FORCIBLY") &&
                  forcedWind.Report().Contains("TechDisc.ForceDisableWind"));
            Check("and it changes no engine while doing so",
                  forcedWind.FlightOption == FlightEngineOption.TechDiscWithWind);
            Check("the box says the same for an option that flies the game's engine",
                  new ModState { FlightEngine = "BaseGameEngine", ForceDisableWind = true }.Report().Contains("WIND OFF, FORCIBLY"));
            Check("and for the option a config that names nothing flies",
                  new ModState { ForceDisableWind = true }.Report().Contains("WIND OFF, FORCIBLY"));
            Check("and for a path that asked for no wind, the box is the plainer sentence",
                  new ModState { FlightEngine = "TechDiscNoWind", ForceDisableWind = true }.Report().Contains("WIND OFF, FORCIBLY"));
            Check("a harness wind is said armed while the wind runs",
                  new ModState { FlightEngine = "TechDiscWithWind", WindOverride = "-5/0/0" }.Report()
                      .Contains("Debug.WindOverride = -5/0/0"));
            Check("and as answered calm once the box is on",
                  new ModState { FlightEngine = "TechDiscWithWind", WindOverride = "-5/0/0", ForceDisableWind = true }
                      .Report().Contains("answered calm"));
            Check("a state with no wind box says nothing about it",
                  !askedWind.ForceDisableWind && !askedWind.Report().Contains("ForceDisableWind"));
        }

        /// <summary>
        /// The four labels the panel puts beside its four radios, in the order the radios are
        /// listed. The panel's radio and the plugin read the same list - FlightRule.Options - so
        /// what these check is the words on the control: an option's label must name the value its
        /// click writes into TechDisc.FlightEngine, because a label that promises one engine where
        /// the click writes another is a panel that lies about the flight it is about to change.
        /// </summary>
        private static void EngineOptionLabels()
        {
            var labels = new string[FlightRule.Options.Length];
            for (var i = 0; i < FlightRule.Options.Length; i++)
                labels[i] = MainForm.EngineOptionLabel(FlightRule.Options[i]);

            Check("four labels, one per option, none of them empty",
                  labels.Length == 4 && labels.All(l => l.Length > 0));
            for (var i = 0; i < labels.Length; i++)
                Check("option " + i + "'s label names the key and the value that click writes",
                      labels[i].Contains(FlightRule.OptionKey) &&
                      labels[i].Contains(FlightRule.Key(FlightRule.Options[i])));
            Check("the first says the game's engine as installed", labels[0].Contains("as installed"));
            Check("the second says TechDisc's fitted numbers on the game's engine", labels[1].Contains("fitted"));
            Check("the third says a TechDisc path flown in still air", labels[2].Contains("TechDisc path") && labels[2].Contains("no wind"));
            Check("the fourth says that path with the wind added", labels[3].Contains("with wind"));
            Check("and the four say four different things", labels.Distinct().Count() == 4);
            // The radio checked before a config is read is the app's default, so its label is the
            // one a person sees on the box's first paint and must not promise a flight the plugin
            // would not fly.
            Check("and the label on the option a config that names nothing flies is the one with wind",
                  MainForm.EngineOptionLabel(FlightRule.DefaultOption).Contains("with wind"));
        }

        /// <summary>
        /// The key that changes the selected engine in game: Controls.EngineKey. What these checks
        /// hold to are the three things a press promises. It walks the panel's four options in the
        /// panel's own order and comes round again, so four presses leave the selection where it was
        /// rather than somewhere else. It names one key rather than a sentence, and a name this
        /// build already uses is refused, because a key that also swings the disc or steps the lie
        /// would do both on every press. And it reads back out of the config as the plugin reads it,
        /// including empty, which is a person asking for no key rather than a blank that silently
        /// means P.
        /// </summary>
        private static void EngineCycleKey()
        {
            // One press per option, in the order the panel lists them, and round again.
            var seen = new List<FlightEngineOption>();
            var at = FlightRule.DefaultOption;
            for (var i = 0; i < FlightRule.Options.Length; i++)
            {
                at = FlightRule.Next(at);
                seen.Add(at);
            }
            Check("one press takes the selection to the next option the panel lists",
                  seen[0] == FlightRule.Options[0] && seen[1] == FlightRule.Options[1] &&
                  seen[2] == FlightRule.Options[2] && seen[3] == FlightRule.Options[3]);
            Check("and the last option wraps back to the first rather than running off the list",
                  FlightRule.Next(FlightRule.Options[3]) == FlightRule.Options[0]);
            Check("and a press from the app's default walks the whole list back to it",
                  seen[3] == FlightRule.DefaultOption);
            var round = FlightRule.DefaultOption;
            for (var i = 0; i < FlightRule.Options.Length; i++) round = FlightRule.Next(round);
            Check("four presses are back where the press started", round == FlightRule.DefaultOption);
            for (var i = 0; i < FlightRule.Options.Length; i++)
                Check("the press from option " + i + " says which of the four it landed on",
                      FlightRule.PositionText(FlightRule.Options[i]) == (i + 1) + " of " +
                      FlightRule.Options.Length);
            Check("and the option a press reaches is still the option the panel writes",
                  FlightRule.Key(FlightRule.Next(FlightRule.Options[3])) ==
                  FlightRule.Key(FlightRule.Options[0]));

            // A key name as the config holds it: the input system spells the arrow keys
            // "LeftArrow", a hand-edited cfg spells them any way a person types them.
            Check("a key name is read past how it was spelled",
                  FlightRule.NormalizeKey("Left-Arrow") == "leftarrow" &&
                  FlightRule.NormalizeKey("left arrow") == "leftarrow" &&
                  FlightRule.NormalizeKey("P") == "p" &&
                  FlightRule.NormalizeKey(" PageUp ") == "pageup");

            // The keys this build already uses. A cycle key on one of them would put two actions
            // on one press, so the name is refused and the refusal says what that key does.
            foreach (var taken in new[] { "F9", "F10", "F12", "Z", "X", "Backspace", "UpArrow",
                                          "DownArrow", "LeftArrow", "RightArrow" })
                Check("the cycle key refuses " + taken + ", which this build already uses",
                      FlightRule.IsReservedKey(taken) && FlightRule.ReservedKeyUse(taken) != null);
            Check("and refuses them however they were spelled",
                  FlightRule.IsReservedKey("left-arrow") && FlightRule.IsReservedKey("  f9 "));
            foreach (var free in new[] { "P", "G", "F7", "Tab", "PageUp", "Home", "End", "Comma", "Period" })
                Check("and accepts " + free + ", which the mod uses for nothing", !FlightRule.IsReservedKey(free));
            Check("a name that belongs to nothing is not refused, and says nothing",
                  !FlightRule.IsReservedKey("Whatever") && FlightRule.ReservedKeyUse("Whatever") == null);
            Check("and an empty name is not a taken key",
                  !FlightRule.IsReservedKey("") && !FlightRule.IsReservedKey(null));
            // A name that is only digits. An enum reads "1" as the key whose value is 1, which is
            // not the digit key anyone meant to write, so a number is refused rather than guessed
            // at - the digit keys are named Digit1 to Digit0 and the numpad's Numpad0 to Numpad9.
            Check("a number is refused as a key name rather than read as some key's value",
                  FlightRule.IsNumericKeyName("1") && FlightRule.IsNumericKeyName("12") &&
                  !FlightRule.IsNumericKeyName("Digit1") && !FlightRule.IsNumericKeyName("Numpad1") &&
                  !FlightRule.IsNumericKeyName("P") && !FlightRule.IsNumericKeyName(""));
            Check("the default key is a name the mod uses for nothing",
                  !FlightRule.IsReservedKey(FlightRule.DefaultEngineKey) &&
                  FlightRule.NormalizeKey(FlightRule.DefaultEngineKey) == "p");

            // The key the panel offers, in the panel's own words: the label names the entry it
            // writes, because every control on this page says so and a box that renamed the
            // selection without saying which key it wrote is a mystery on the page.
            var keyLabel = MainForm.EngineKeyLabel();
            Check("the panel's engine-key box names the entry it writes",
                  keyLabel.Contains("Controls.EngineKey"));
            Check("and says what an empty box means", keyLabel.Contains("no key"));
            Check("and does not claim a key the config did not name", !keyLabel.Contains("FlightEngine"));

            // The key through the config file, the way the plugin's own entry reads it: BepInEx
            // writes a description line above every value, so a cfg that only describes the key is
            // no value, and an empty value is a person asking for no cycle key at all.
            var described = "[Controls]\n# One key that changes which physics engine the tech disc flies on.\n# Default value: P\nEngineKey = \n";
            Check("a config that describes the key and holds nothing asks for no key",
                  IniFile.Read(described, "Controls", "EngineKey") == "");
            Check("a config that never mentions it is the plugin's default",
                  IniFile.Read("[TechDisc]\nBaseUrl = https://api.techdisc.com\n", "Controls", "EngineKey") == null);
            Check("a named key reads back as it was written",
                  IniFile.Read(IniFile.Set(described, "Controls", "EngineKey", "F7"), "Controls", "EngineKey") == "F7");
            Check("and the flight selection survives that write",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "FlightEngine", "TunedBaseGameEngine"),
                               "TechDisc", "FlightEngine") == "TunedBaseGameEngine");
            var plain = new ModState();
            Check("a state with no config file shows the plugin's default key",
                  plain.EngineKey == FlightRule.DefaultEngineKey);
        }

        /// <summary>
        /// The key that throws the last throw again, and the switch on it. `Controls.ReplayKey` is
        /// read as `Controls.EngineKey` is, and `Debug.EnableDebugControls` as the plugin's own entry
        /// reads it - on unless the file says off. What a press carries, and that it flies the engine
        /// selected now, are held in the panel test, which reads the plugin's `ThrowReplay` and
        /// `FlightRule` directly; what is held here is what this panel can get wrong on its own: the
        /// names in the boxes, the words under them, and what a config that says nothing answers.
        /// </summary>
        private static void RepeatKeyAndDebugControls()
        {
            Check("the repeat key defaults to G, the key beside P that neither this build nor the game binds",
                  FlightRule.DefaultReplayKey == "G" && FlightRule.NormalizeKey("G") == "g" &&
                  !FlightRule.IsReservedKey(FlightRule.DefaultReplayKey) &&
                  FlightRule.GameKeyUse(FlightRule.DefaultReplayKey) == null);
            Check("the two key entries are the two Controls keys, and the switch is in the Debug section",
                  FlightRule.ReplayKeyKey == "Controls.ReplayKey" &&
                  FlightRule.EngineKeyKey == "Controls.EngineKey" &&
                  FlightRule.DebugControlsKey.StartsWith("Debug."));

            // Through the config file the way the plugin's own entry reads it. BepInEx writes a
            // description line above every value, so a cfg that only describes these entries answers
            // its defaults rather than reading its own comment as a value.
            const string described = "[Controls]\n# One key that repeats the last throw.\n# Default value: G\nReplayKey = \n" +
                                     "[Debug]\n# The keys that measure the game rather than play it.\n# Default value: true\nEnableDebugControls = \n";
            Check("a config that describes the repeat key and holds nothing asks for no key",
                  IniFile.Read(described, "Controls", "ReplayKey") == "");
            Check("a config that never mentions either entry is the plugin's default for both",
                  IniFile.Read("[TechDisc]\nBaseUrl = https://api.techdisc.com\n", "Controls", "ReplayKey") == null &&
                  IniFile.Read("[TechDisc]\nBaseUrl = https://api.techdisc.com\n", "Debug", "EnableDebugControls") == null);
            Check("the repeat key reads back as it was written and the switch reads both ways",
                  ModState.ReplayKeyOf(IniFile.Set(described, "Controls", "ReplayKey", "K")) == "K" &&
                  ModState.DebugControlsOf(IniFile.Set(described, "Debug", "EnableDebugControls", "false")) == false &&
                  ModState.DebugControlsOf(IniFile.Set(described, "Debug", "EnableDebugControls", "true")));
            Check("an empty repeat key is no key, not the default key",
                  ModState.ReplayKeyOf(described) == "");
            Check("a switch described but not written is on, because on is how a session has always run",
                  ModState.DebugControlsOf(described) && ModState.DebugControlsOf(null));
            Check("and a repeat key in a file that never mentions it is the default key",
                  ModState.ReplayKeyOf("[TechDisc]\nBaseUrl = https://api.techdisc.com\n") == FlightRule.DefaultReplayKey);
            var plain = new ModState();
            Check("a panel with no config file shows the default key and the switch on",
                  plain.ReplayKey == FlightRule.DefaultReplayKey && plain.DebugControls);

            // The panel's own words. Each control names the entry it writes; the repeat line has to
            // say the engine is the one selected now, because that is the promise the key makes, and
            // the switch's line has to say which keys it turns off and which it leaves standing.
            var label = MainForm.ReplayKeyLabel();
            Check("the repeat key box names the entry it writes and what an empty box means",
                  label.Contains(FlightRule.ReplayKeyKey) && label.Contains("no key") &&
                  !label.Contains("FlightEngine"));
            Check("and its line names the switch on the key",
                  MainForm.ReplayKeyHelp().Contains(FlightRule.DebugControlsKey));
            Check("the repeat line says the throw is thrown again as the numbers it left with",
                  MainForm.ReplayKeyHelp().Contains("last throw again") &&
                  MainForm.ReplayKeyHelp().Contains("speed, spin, hyzer, nose"));
            Check("and that a throw of the game's own controls repeats too, not only a Tech Disc throw",
                  MainForm.ReplayKeyHelp().Contains("game's own controls") &&
                  MainForm.ReplayKeyHelp().Contains("Tech Disc"));
            Check("and that the engine is the one the selection holds at the press, which is what the key is for",
                  MainForm.ReplayKeyHelp().Contains("engine the selection above holds at that moment") &&
                  MainForm.ReplayKeyHelp().Contains("other engine"));
            Check("and why a key the game binds is refused for it",
                  MainForm.ReplayKeyHelp().Contains("swings a disc"));
            Check("the debug box names the entry it writes",
                  MainForm.DebugControlsLabel().Contains(FlightRule.DebugControlsKey));
            Check("its line says which keys it switches off",
                  MainForm.DebugControlsHelp().Contains("F9") && MainForm.DebugControlsHelp().Contains("F10") &&
                  MainForm.DebugControlsHelp().Contains("F12") && MainForm.DebugControlsHelp().Contains("repeat key"));
            Check("and which keys it leaves alone, so the switch is not read as turning the mod off",
                  MainForm.DebugControlsHelp().Contains("engine key stays live") &&
                  MainForm.DebugControlsHelp().Contains("arrow keys") &&
                  MainForm.DebugControlsHelp().Contains("side step"));
            Check("and that a measurement run's own setup keeps doing what its file asks with the switch off",
                  MainForm.DebugControlsHelp().Contains("Debug.ThrowScriptFile") &&
                  MainForm.DebugControlsHelp().Contains("Debug.RecordFlight"));
        }

        /// <summary>
        /// The rule about which engine flies which disc, read off the config file: a disc thrown
        /// with the in-game controls and a putt are handed to the game's own engine, and only the
        /// override box or an armed measurement run puts a Tech Disc engine on them. The panel's
        /// words come from the plugin's own FlightRule, so a panel that says one engine and a log
        /// that says another is not what these checks are guarding - they are that claim, run on
        /// text rather than on a game.
        /// </summary>
        private static void EngineRuleState()
        {
            var describedOnly = "[TechDisc]\n# Always use the selected flight engine, however the disc was thrown.\n# Default value: false\nBaseUrl = https://api.techdisc.com\n";
            var on = "[TechDisc]\n# Setting type: Boolean\n# Default value: false\nAlwaysUseSelectedEngine = true\n";
            Check("the override box reads an on", IniFile.Read(on, "TechDisc", "AlwaysUseSelectedEngine") == "true");
            Check("and a config that only describes it reads as off",
                  IniFile.Read(describedOnly, "TechDisc", "AlwaysUseSelectedEngine") == null);
            Check("written on it stays in its section",
                  IniFile.Read(IniFile.Set(describedOnly, "TechDisc", "AlwaysUseSelectedEngine", "true"),
                               "TechDisc", "AlwaysUseSelectedEngine") == "true");
            Check("and the flight key survives that write",
                  IniFile.Read(IniFile.Set(describedOnly, "TechDisc", "AlwaysUseSelectedEngine", "true"),
                               "TechDisc", "SimulatedFlight") == null);

            var path = new ModState { FlightEngine = "TechDiscNoWind" };
            Check("a Tech Disc throw flies the engine the radio selects",
                  path.FlightRuleText().Contains("your Tech Disc throw - a Tech Disc simulated flight path"));
            Check("a swing of the game's own controls is said as the game's own, unmodified",
                  path.FlightRuleText().Contains("a throw made with the in-game controls - the game's own physics engine, unmodified"));
            Check("and so is a putt",
                  path.FlightRuleText().Contains("a putt - the game's own physics engine, unmodified"));
            Check("and a contact is said as the end of whatever was flying it",
                  path.FlightRuleText().Contains("touches anything") &&
                  path.FlightRuleText().Contains("unmodified, flies the rest of the flight"));
            Check("the report line carries those words", path.Report().Contains("which engine flies which disc"));
            Check("the tuned engine is said the same way",
                  new ModState { FlightEngine = "TunedBaseGameEngine" }.FlightRuleText()
                      .Contains("your Tech Disc throw - the game's own physics engine with the fitted tuning on it"));
            // The option a config that names nothing flies, which is the engine a person gets
            // without asking for one: a simulated path, which a game-controls swing and a putt never
            // fly and which a contact hands back like every other engine.
            var dflt = new ModState();
            Check("the option a config that names nothing flies is said as the path it flies",
                  dflt.FlightRuleText().Contains("your Tech Disc throw - a Tech Disc simulated flight path"));
            Check("and it is not said to touch a putt or a swing of the game's own",
                  dflt.FlightRuleText().Contains("a putt - the game's own physics engine, unmodified") &&
                  dflt.FlightRuleText().Contains("a throw made with the in-game controls - the game's own physics engine, unmodified"));
            Check("and a contact hands it back with nothing excepted",
                  dflt.FlightRuleText().Contains("touches anything") &&
                  !dflt.FlightRuleText().Contains("has nothing to hand back"));
            // The state a config that never mentions the box produces: the field stays false, so a
            // swing of the game's own keeps the game's engine and nothing names the box.
            Check("and a state with no override says nothing about the box",
                  !path.AlwaysUseSelectedEngine && !path.FlightRuleText().Contains("AlwaysUseSelectedEngine"));

            // The putting box, which is the narrower ask: a Tech Disc thrown while the game is
            // putting, not every disc. Off is the file's own off and the game's putting mode; on
            // asks for the throw the person made, and says so in the same rule text - while a putt
            // swung with the game's own controls is still the game's own throw, because that swing
            // is not a Tech Disc throw and no switch makes it one.
            var puttingOff = new ModState { FlightEngine = "TechDiscNoWind" };
            Check("the putting box reads an on written to its own key",
                  IniFile.Read(IniFile.Set(describedOnly, "TechDisc", "PuttingUsesSelectedEngine", "true"),
                               "TechDisc", "PuttingUsesSelectedEngine") == "true");
            Check("and a config that never mentions it is off, which is the game's putting mode",
                  IniFile.Read(describedOnly, "TechDisc", "PuttingUsesSelectedEngine") == null &&
                  !puttingOff.PuttingUsesSelectedEngine &&
                  !puttingOff.FlightRuleText().Contains("PuttingUsesSelectedEngine") &&
                  puttingOff.FlightRuleText().Contains("a Tech Disc throw made while the game is putting - " +
                                                       "the game's own physics engine, unmodified"));
            var puttingOn = new ModState { FlightEngine = "TechDiscNoWind", PuttingUsesSelectedEngine = true };
            Check("on, the rule says a Tech Disc throw made in putting mode flies the selected engine",
                  puttingOn.FlightRuleText().Contains("a Tech Disc throw made while the game is putting - " +
                                                      "a Tech Disc simulated flight path") &&
                  puttingOn.FlightRuleText().Contains("TechDisc.PuttingUsesSelectedEngine is on"));
            Check("while a swing of the game's own controls is still the game's own throw",
                  puttingOn.FlightRuleText().Contains("a throw made with the in-game controls - the game's own " +
                                                      "physics engine, unmodified") &&
                  puttingOn.FlightRuleText().Contains("a putt - the game's own physics engine, unmodified"));
            Check("and the report's putting line names the key either way",
                  puttingOn.Report().Contains("TechDisc.PuttingUsesSelectedEngine = true") &&
                  puttingOff.Report().Contains("TechDisc.PuttingUsesSelectedEngine = false"));
            Check("and the option that moves nothing is said as the game's own, putting mode included",
                  new ModState { FlightEngine = "BaseGameEngine", PuttingUsesSelectedEngine = true }
                      .FlightRuleText().Contains("a Tech Disc throw made while the game is putting - " +
                                                 "the game's own physics engine, unmodified"));

            var forced = new ModState { FlightEngine = "TechDiscNoWind", AlwaysUseSelectedEngine = true };
            // The box says every disc, and a simulated path is the one engine that cannot be put on a
            // swing of the game's own controls: a flight is computed from a throw's own numbers, and a
            // swing reports none until the disc has left. The panel used to claim the path here, which
            // is the sentence that made "the box does nothing" a reasonable thing to say.
            Check("the override box puts the selected engine on a Tech Disc throw and not on a swing of the " +
                  "game's own, because a path needs a throw to compute it from",
                  forced.FlightRuleText().Contains("your Tech Disc throw - a Tech Disc simulated flight path") &&
                  forced.FlightRuleText().Contains("a throw made with the in-game controls - the game's own " +
                                                   "physics engine, unmodified"));
            Check("and says the box is why, and names the key that does move such a throw onto the path",
                  forced.FlightRuleText().Contains("TechDisc.AlwaysUseSelectedEngine is on") &&
                  forced.FlightRuleText().Contains("Controls.ReplayKey") &&
                  forced.FlightRuleText().Contains("carries a throw the servers can be asked about"));
            Check("and the box on a game-engine option still reaches a swing of the person's own",
                  new ModState { FlightEngine = "TunedBaseGameEngine", AlwaysUseSelectedEngine = true }
                      .FlightRuleText().Contains("a throw made with the in-game controls - the game's own " +
                                                 "physics engine with the fitted tuning on it"));
            // The wind box in the same rule text: it is said as overriding the selection, and
            // it is said without changing which engine the three throws fly.
            var windBox = new ModState { FlightEngine = "TechDiscWithWind", ForceDisableWind = true };
            Check("the wind box says it overrides the selection in the rule too",
                  windBox.FlightRuleText().Contains("TechDisc.ForceDisableWind is on") &&
                  windBox.FlightRuleText().Contains("overrides TechDisc.FlightEngine about the wind alone"));
            Check("and leaves the engine of every throw as the selection named it",
                  windBox.FlightRuleText().Contains("your Tech Disc throw - a Tech Disc simulated flight path"));

            var measuring = new ModState { FlightEngine = "TechDiscNoWind", TestFlightEngine = true };
            Check("a session that says it is testing an engine flies it on every throw of it that carries " +
                  "numbers, and says which do not",
                  measuring.FlightDebugModeName() == "Debug.TestFlightEngine" &&
                  measuring.FlightRuleText().Contains("your Tech Disc throw - a Tech Disc simulated flight path") &&
                  measuring.FlightRuleText().Contains("a throw made with the in-game controls - the game's own " +
                                                      "physics engine, unmodified") &&
                  measuring.FlightRuleText().Contains("measuring flights (Debug.TestFlightEngine)") &&
                  measuring.FlightRuleText().Contains("a script row does, a swing " +
                                                      "of the game's own controls does not"));
            var harness = new ModState { FlightEngine = "TechDiscNoWind", WindOverride = "-5/0/0" };
            Check("a harness key says the same thing without that key",
                  harness.FlightDebugModeName() == "Debug.WindOverride" &&
                  harness.FlightRuleText().Contains("measuring flights (Debug.WindOverride)"));
            Check("and an ordinary session names no measurement run",
                  path.FlightDebugModeName() == "" && !path.FlightRuleText().Contains("measuring flights"));

            // The tuned option's other half. With no tuned-flight.cfg where the plugin reads one, the
            // option lays nothing on the game's engine and flies exactly what the option that moves
            // nothing flies; the panel said "tuned" either way, which is one way two selections can
            // read as one flight. The places are TunedFlight's own search: beside the plugin's dll,
            // the game's data folder, and the repository's analysis\tuned-physics.
            var tuneScratch = Path.Combine(Path.GetTempPath(),
                                           "techdisc-tuning-selftest-" + Guid.NewGuid().ToString("n"));
            var tunePlugins = Path.Combine(tuneScratch, "BepInEx", "plugins");
            Directory.CreateDirectory(tunePlugins);
            var tunedNoFile = new ModState { FlightEngine = "TunedBaseGameEngine", DeployDir = tuneScratch };
            Check("a tuned option with no tuned-flight.cfg where the plugin looks says the option lays nothing",
                  tunedNoFile.TuningFileMissing &&
                  tunedNoFile.Report().Contains("No tuned-flight.cfg is where the plugin looks for one") &&
                  tunedNoFile.Report().Contains("flies exactly what BaseGameEngine flies"));
            Check("and a state that has no folders knows nothing about the file and claims nothing",
                  new ModState { FlightEngine = "TunedBaseGameEngine" }.TuningFileUnknown &&
                  !new ModState { FlightEngine = "TunedBaseGameEngine" }.Report()
                      .Contains("No tuned-flight.cfg is where the plugin looks for one"));
            File.WriteAllText(Path.Combine(tunePlugins, "tuned-flight.cfg"), "liftScale=1.0\n");
            var tunedFile = new ModState { FlightEngine = "TunedBaseGameEngine", DeployDir = tuneScratch };
            Check("the same option with the file beside the plugin's dll is simply the tuned option",
                  tunedFile.TuningFileFound && !tunedFile.TuningFileMissing &&
                  !tunedFile.Report().Contains("No tuned-flight.cfg is where the plugin looks for one"));
            // The repository's analysis folder is where the tuner writes it, and a config can name a
            // file outright.
            var repo = Path.Combine(tuneScratch, "repo");
            Directory.CreateDirectory(Path.Combine(repo, "analysis", "tuned-physics"));
            File.WriteAllText(Path.Combine(repo, "analysis", "tuned-physics", "tuned-flight.cfg"), "liftScale=1.0\n");
            Check("and the folder the tuner writes into is one of the places the file is looked for",
                  new ModState { FlightEngine = "TunedBaseGameEngine", RepoDir = repo }.TuningFileFound);
            var named = Path.Combine(tuneScratch, "my-tune.cfg");
            File.WriteAllText(named, "liftScale=1.0\n");
            Check("and TechDisc.TunedFlightFile names a file outright, which the panel reads",
                  ModState.TuningFileIn(named, tunePlugins, "", "") &&
                  ModState.TuningFileIn("no-such-tune.cfg", tunePlugins, "", "") == false);
            try { Directory.Delete(tuneScratch, true); } catch (Exception) { }
        }

        /// <summary>
        /// The driving range as the panel reads it: two switches in two sections of the file, a base
        /// layout name and a layout name in the play section. The card is offered by default - the flat
        /// field and its still air are what a flight here is measured against - and the harness key that
        /// flattens the loaded hole is off by default. The report's course line is
        /// DrivingRange.PanelSentence - the plugin's own words, the same it logs at startup - so what
        /// these check is that a config with nothing in it offers the card and flattens no hole, that
        /// each switch says the thing only it does, and that the winds the layouts carry are said in
        /// the words the course itself uses for them.
        /// </summary>
        private static void DrivingRangeState()
        {
            var described = "[TechDisc]\n# Setting type: Boolean\n# Default value: false\nDrivingRangeCourse = false\n";
            Check("the card switch reads its own key", IniFile.Read(described, "TechDisc", "DrivingRangeCourse") == "false");
            Check("writing it on reads back on, and the description line above it is left alone",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "DrivingRangeCourse", "true"),
                               "TechDisc", "DrivingRangeCourse") == "true" &&
                  IniFile.Read(described, "TechDisc", "DrivingRangeCourse") == "false");
            // The two switches are in different sections, which is the point of reading them by
            // section: a harness key read from the play section would read a play switch instead.
            var harness = "[Debug]\n# Setting type: Boolean\n# Default value: false\nDrivingRangeOnHole = true\n";
            Check("the harness switch reads from Debug, not from TechDisc",
                  IniFile.Read(harness, "Debug", "DrivingRangeOnHole") == "true" &&
                  IniFile.Read(harness, "TechDisc", "DrivingRangeOnHole") == null);
            Check("a base layout name is text, and an empty one is empty rather than a word",
                  IniFile.Read("[TechDisc]\nDrivingRangeBaseLayout = Canon\n", "TechDisc", "DrivingRangeBaseLayout") == "Canon" &&
                  IniFile.Read("[TechDisc]\nDrivingRangeBaseLayout = \n", "TechDisc", "DrivingRangeBaseLayout") == "");
            // The layout key is text in the same section as the card's switch, and it is a different
            // key from the base layout: one names the scene the field borrows, the other the air over
            // it, and a reader of the file must be able to tell them apart.
            Check("a range layout is text, and an empty one is empty rather than a word",
                  IniFile.Read("[TechDisc]\nDrivingRangeLayout = moderate\n", "TechDisc", "DrivingRangeLayout") == "moderate" &&
                  IniFile.Read("[TechDisc]\nDrivingRangeLayout = \n", "TechDisc", "DrivingRangeLayout") == "" &&
                  IniFile.Read("[TechDisc]\nDrivingRangeLayout = moderate\n", "TechDisc", "DrivingRangeBaseLayout") == null);
            Check("writing a layout reads back the same word, and the card switch under it is left alone",
                  IniFile.Read(IniFile.Set(described, "TechDisc", "DrivingRangeLayout", "strong"),
                               "TechDisc", "DrivingRangeLayout") == "strong" &&
                  IniFile.Read(described, "TechDisc", "DrivingRangeLayout") == null);

            // On is what a config that never mentions the course says, and it says the card is
            // offered: playing it is a choice, and the only hole it makes flat is the one that card
            // plays.
            var none = new ModState();
            Check("a state with nothing in it offers the card and flattens no hole",
                  none.DrivingRangeCourse && !none.DrivingRangeOnHole && none.DrivingRangeBaseLayout == "" &&
                  none.Report().Contains("card is added") &&
                  none.Report().Contains("Debug.DrivingRangeOnHole is off"));
            Check("and it names the plugin's own preference for the scene it borrows",
                  none.Report().Contains("Canon_Park"));
            Check("the card switch says a card is added, and says it is a course and not a switch",
                  new ModState { DrivingRangeCourse = true }.Report().Contains("card is added") &&
                  new ModState { DrivingRangeCourse = true }.Report().Contains(DrivingRange.ConditionName));
            Check("the harness switch says the loaded hole is made into the field",
                  new ModState { DrivingRangeOnHole = true }.Report().Contains("Debug.DrivingRangeOnHole is on") &&
                  new ModState { DrivingRangeOnHole = true }.Report().Contains("whatever course it belongs to"));
            Check("and the harness switch is off unless the file says it, because it flattens a hole of another course",
                  IniFile.Read(described, "Debug", "DrivingRangeOnHole") == null && !none.DrivingRangeOnHole);
            Check("a base layout in the file is named as the scene the range borrows",
                  new ModState { DrivingRangeCourse = true, DrivingRangeBaseLayout = "canon" }
                      .Report().Contains("TechDisc.DrivingRangeBaseLayout: canon"));
            Check("the calm is reported as the course's weather, at 0 m/s",
                  new ModState { DrivingRangeCourse = true }.Report().Contains("Calm 0.0 m/s"));
            // The course is offered in several layouts, so the report says they exist and what each
            // one's air is: a panel that said "no wind" while the game offered a strong breeze would
            // say the course is one thing when it is four.
            Check("and it says the card is offered in layouts and names the wind each carries",
                  none.Report().Contains(DrivingRange.LayoutOptions.Length + " layouts") &&
                  none.Report().Contains(DrivingRange.WindText(1)) &&
                  none.Report().Contains(DrivingRange.WindText(2)) &&
                  none.Report().Contains(DrivingRange.WindText(3)));
            Check("with no layout named it says the calm field is what a hole without one flies in",
                  none.DrivingRangeLayout == "" &&
                  none.Report().Contains("No layout is named by TechDisc.DrivingRangeLayout") &&
                  none.Report().Contains("Calm 0.0 m/s"));
            Check("a layout named in the file is reported by the name the card shows and its wind",
                  new ModState { DrivingRangeCourse = true, DrivingRangeLayout = "strong" }
                      .Report().Contains(DrivingRange.LayoutAt(3).DisplayName) &&
                  new ModState { DrivingRangeCourse = true, DrivingRangeLayout = "strong" }
                      .Report().Contains(DrivingRange.WindText(3)) &&
                  new ModState { DrivingRangeCourse = true, DrivingRangeLayout = "strong" }
                      .Report().Contains("a hole made into a field without a layout named"));
            Check("and a word that names none of them is said as naming none, with the calm field named",
                  new ModState { DrivingRangeCourse = true, DrivingRangeLayout = "hurricane" }
                      .Report().Contains("none of the " + DrivingRange.LayoutOptions.Length + " layouts") &&
                  new ModState { DrivingRangeCourse = true, DrivingRangeLayout = "hurricane" }
                      .Report().Contains("flown in Calm 0.0 m/s"));
            Check("a layout key alone, with the card off, still says no card is added",
                  new ModState { DrivingRangeCourse = false, DrivingRangeLayout = "light" }
                      .Report().Contains("No Driving Range card"));
        }

        /// <summary>The range's two checkboxes and its layout box, each naming the key its click
        /// writes - the same rule the engine labels are held to, so a box cannot say one key and
        /// write another. What
        /// the box is on is one line; what it does is the line under it, which is where the course's
        /// own numbers are said.</summary>
        private static void DrivingRangeLabels()
        {
            var card = MainForm.RangeCourseLabel();
            var cardHelp = MainForm.RangeCourseHelp();
            var onHole = MainForm.RangeOnHoleLabel();
            var onHoleHelp = MainForm.RangeOnHoleHelp();
            Check("the card box names TechDisc.DrivingRangeCourse and says it is offered",
                  card.Contains("TechDisc.DrivingRangeCourse") && card.Contains("Driving Range") &&
                  card.Contains("Offer"));
            Check("and the line under it says what the course is: the flat field, the cleared field, the distance out and the calm",
                  cardHelp.Contains("flat field") && cardHelp.Contains("no wind") && cardHelp.Contains("3000 m") &&
                  cardHelp.Contains("3281 ft") && cardHelp.Contains("cleared"));
            Check("and it says playing the card is the choice and off is the menu as shipped",
                  cardHelp.Contains("your choice") && cardHelp.Contains("ships"));
            Check("the harness box names Debug.DrivingRangeOnHole, in the section it is written to",
                  onHole.Contains("Debug.DrivingRangeOnHole") && !onHole.Contains("TechDisc.DrivingRangeOnHole"));
            Check("and the line under it says it is the loaded hole that becomes the field",
                  onHoleHelp.Contains("hole you loaded") && onHoleHelp.Contains("whatever course"));
            Check("and the two boxes say two different things",
                  card != onHole && !card.Contains("loaded hole") && !onHole.Contains("Driving Range course"));
            Check("the card's line says the field is offered in layouts and names the wind each carries",
                  cardHelp.Contains("layouts") && cardHelp.Contains(DrivingRange.WindText(1)) &&
                  cardHelp.Contains(DrivingRange.WindText(3)) && cardHelp.Contains("no wind at all"));
            var layout = MainForm.RangeLayoutLabel();
            var layoutHelp = MainForm.RangeLayoutHelp();
            var layouts = MainForm.RangeLayoutsNote();
            Check("the layout box names TechDisc.DrivingRangeLayout, and not the base layout's key",
                  layout.Contains("TechDisc.DrivingRangeLayout") && !layout.Contains("DrivingRangeBaseLayout") &&
                  !layout.Contains("DrivingRangeOnHole"));
            Check("and the line under it says which holes it reaches and which it cannot overwrite",
                  layoutHelp.Contains("Debug.DrivingRangeOnHole") &&
                  layoutHelp.Contains("does not overwrite") && layoutHelp.Contains("Driving Range card") &&
                  layoutHelp.Contains(DrivingRange.WindText(DrivingRange.DefaultLayoutIndex)));
            Check("and the line under the group says what the game offers when the card is played",
                  layouts.Contains(DrivingRange.LayoutOptions.Length + " layouts") &&
                  layouts.Contains(DrivingRange.WindText(2)) && layouts.Contains("Debug.WindOverride"));
            Check("the layout box's label and the two checkboxes' say three different things",
                  layout != card && layout != onHole && !layout.Contains("loaded hole") &&
                  !card.Contains("DrivingRangeLayout):"));
        }

        /// <summary>
        /// Every option's own text, measured in the panel's font against the narrowest page the
        /// window can be laid out at. A checkbox and a radio are AutoSize and do not wrap, so text
        /// wider than the page is cut off at the window's edge - which is the mistake these hold to,
        /// and the reason the labels are short. The line under each option is a Label, which wraps,
        /// so it is held to being one line's worth of words rather than to a width.
        /// </summary>
        private static void OptionWordsFitThePage()
        {
            // The smallest page the panel lays out, less the group's own padding: the narrowest a
            // control can ever be drawn in, whichever way the window is dragged.
            var widest = MainForm.PageWrap.PageFloor - MainForm.PageWrap.GroupMargin - 24;
            using (var font = new Font("Segoe UI", 9f))
            {
                var texts = new List<string>
                {
                    MainForm.HudLabel(), MainForm.EngineSelectionLabel(), MainForm.WindOffLabel(),
                    MainForm.AlwaysEngineLabel(), MainForm.PuttingLabel(), MainForm.EngineKeyLabel(),
                    MainForm.ReplayKeyLabel(), MainForm.DebugControlsLabel(),
                    MainForm.WindOverrideLabel(), MainForm.RangeCourseLabel(), MainForm.RangeOnHoleLabel(),
                    MainForm.RangeLayoutLabel(),
                };
                texts.AddRange(FlightRule.Options.Select(o => MainForm.EngineOptionLabel(o)));
                foreach (var text in texts)
                    Check("a control's text fits the narrowest page: " + text,
                          TextRenderer.MeasureText(text, font, new Size(int.MaxValue, 0),
                                                   TextFormatFlags.NoPrefix).Width <= widest);
            }

            var helps = new[]
            {
                MainForm.HudHelp(), MainForm.EngineSelectionHelp(), MainForm.WindOffHelp(),
                MainForm.AlwaysEngineHelp(), MainForm.PuttingHelp(), MainForm.EngineKeyHelp(),
                MainForm.ReplayKeyHelp(), MainForm.DebugControlsHelp(),
                MainForm.WindOverrideHelp(), MainForm.RangeCourseHelp(), MainForm.RangeOnHoleHelp(),
            };
            foreach (var help in helps)
                Check("an option's own line is a line, not an essay: " + help.Substring(0, Math.Min(30, help.Length)),
                      help.Length <= 700 && !help.Contains("\n"));
            Check("every option has a line under it", helps.All(h => h.Length > 0));
            // Each control names the entry its click writes, so a box cannot say one key and write
            // another - the same rule the engine labels are held to, now read across the whole group.
            Check("the on-screen line box names Debug.ShowStatusHud", MainForm.HudLabel().Contains("Debug.ShowStatusHud"));
            Check("the wind box names TechDisc.ForceDisableWind", MainForm.WindOffLabel().Contains(FlightRule.ForceWindOffKey));
            Check("the every-throw box names TechDisc.AlwaysUseSelectedEngine",
                  MainForm.AlwaysEngineLabel().Contains("TechDisc.AlwaysUseSelectedEngine"));
            Check("the putting box names TechDisc.PuttingUsesSelectedEngine", MainForm.PuttingLabel().Contains(FlightRule.PuttingKey));
            Check("the engine key box names Controls.EngineKey and not the selection", MainForm.EngineKeyLabel().Contains(FlightRule.EngineKeyKey));
            Check("the wind override box names Debug.WindOverride", MainForm.WindOverrideLabel().Contains("Debug.WindOverride"));
            Check("the two driving range boxes name the two different keys they write",
                  MainForm.RangeCourseLabel().Contains("TechDisc.DrivingRangeCourse") &&
                  MainForm.RangeOnHoleLabel().Contains("Debug.DrivingRangeOnHole"));
            Check("the radios' name says which key the four values belong to",
                  MainForm.EngineSelectionLabel().Contains(FlightRule.OptionKey));
            // The wind box is the option a person reaches for wrongly, so its line has to say what
            // it is for and when it bites, rather than only what it holds.
            Check("the wind override line says it is a measurement run's wind and when it bites",
                  MainForm.WindOverrideHelp().Contains("measurement run") &&
                  MainForm.WindOverrideHelp().Contains("harness key") &&
                  MainForm.WindOverrideHelp().Contains("along/across/up"));
            Check("and says the hole's own wind is what play leaves it as",
                  MainForm.WindOverrideHelp().Contains("the hole's own wind"));
            Check("the engine line says the choice flies a Tech Disc throw, and your swings the game's",
                  MainForm.EngineSelectionHelp().Contains("Tech Disc throw") &&
                  MainForm.EngineSelectionHelp().Contains("game's own engine") &&
                  MainForm.EngineSelectionHelp().Contains("swings"));
            Check("and says the key below moves that choice in game",
                  MainForm.EngineSelectionHelp().Contains("engine key box") &&
                  MainForm.EngineSelectionHelp().Contains("without leaving the hole"));
            Check("the driving range line says the card is offered by default and off is the menu as shipped",
                  MainForm.RangeCourseHelp().Contains("On by default") &&
                  MainForm.RangeCourseHelp().Contains("as the game ships them"));
            Check("the override line says it reaches even the in-game controls throws",
                  MainForm.AlwaysEngineHelp().Contains("even for in-game controls throws"));
            Check("the putting line says what off is, what on asks for, and that your own putt is the game's",
                  MainForm.PuttingHelp().Contains("game's putting mode") &&
                  MainForm.PuttingHelp().Contains("the throw it was reported") &&
                  MainForm.PuttingHelp().Contains("game's own controls"));
            Check("the engine key line says one press moves the selection and writes it",
                  MainForm.EngineKeyHelp().Contains("next of the four") && MainForm.EngineKeyHelp().Contains("writes it"));
            Check("and the removed settings are said where they are no longer offered",
                  MainForm.RemovedSettingsNote().Contains("TechDisc.AutoThrow") &&
                  MainForm.RemovedSettingsNote().Contains("TechDisc.InvertNose"));
        }

        private static void BannerWithoutGame()
        {
            var st = new ModState { HasGame = false };
            Check("no game is said plainly", st.Banner().StartsWith("No Disc Golf Masters install found"));
            var notInstalled = new ModState { HasGame = true, IsIl2Cpp = true };
            Check("nothing installed is said plainly", notInstalled.Banner().StartsWith("NOT INSTALLED"));
            Check("and it says what to press", notInstalled.Banner().Contains("Install"));
            var installed = new ModState { HasGame = true, IsIl2Cpp = true, Installed = true, DoorstopEnabled = "true" };
            Check("installed says it loads and what throws", installed.Banner().Contains("INSTALLED") &&
                installed.Banner().Contains("TECH DISC") && installed.Banner().Contains("loads") && installed.LoadsAtNextLaunch);
            Check("installed is not said as a switch being on", !installed.Banner().Contains("MOD IS ON") && !installed.Banner().Contains("Turn"));
            // the one state that is not an install's doing: an ini an older build left at false
            var stale = new ModState { HasGame = true, IsIl2Cpp = true, Installed = true, DoorstopEnabled = "false" };
            Check("a stale ini that does not load is said as installable", stale.Banner().StartsWith("INSTALLED") &&
                stale.Banner().Contains("enabled = false") && stale.Banner().Contains("Install") && !stale.LoadsAtNextLaunch);
            var noLine = new ModState { HasGame = true, IsIl2Cpp = true, Installed = true };
            Check("an ini with no enabled line does not load", !noLine.LoadsAtNextLaunch);
            var mono = new ModState { HasGame = true, IsIl2Cpp = false, GameDir = @"X:\game" };
            Check("a build this mod cannot load is refused", mono.Banner().StartsWith("NOT THE SHIPPED BUILD") && !mono.SupportedInstall);
            Check("and said as the build it is", mono.BackendText().Contains("not an IL2CPP install") && mono.BackendText().Contains("2819400"));
            var shipped = new ModState { HasGame = true, IsIl2Cpp = true };
            Check("the shipped build is named as such", shipped.BackendText().Contains("IL2CPP") && shipped.BackendText().Contains("BepInEx 6") && shipped.SupportedInstall);
        }

        private static void LogTail(string scratch)
        {
            var path = Path.Combine(scratch, "LogOutput.log");
            var sb = new StringBuilder();
            for (var i = 1; i <= 300; i++) sb.Append("line ").Append(i).Append('\n');
            File.WriteAllText(path, sb.ToString());
            var tail = ModTasks.ReadLogTail(path, 50);
            Check("the tail is the last lines", tail.Contains("line 300") && tail.Contains("line 251") && !tail.Contains("line 250\n"));
            Check("the tail names the file", tail.Contains(path));
            Check("a missing log is reported, not thrown", ModTasks.ReadLogTail(Path.Combine(scratch, "none.log"), 10).Contains("no log file yet"));
        }

        // ---- helpers -------------------------------------------------------------------

        private static bool WithEnv(string value, Func<bool> body)
        {
            var saved = Environment.GetEnvironmentVariable(TechDiscTokenStore.EnvVar);
            Environment.SetEnvironmentVariable(TechDiscTokenStore.EnvVar, value);
            try { return body(); }
            finally { Environment.SetEnvironmentVariable(TechDiscTokenStore.EnvVar, saved); }
        }

        private static int CountOf(string text, string needle)
        {
            var n = 0;
            for (var i = text.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = text.IndexOf(needle, i + 1, StringComparison.Ordinal)) n++;
            return n;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) { _pass++; Console.WriteLine("  ok   " + name); }
            else { _fail++; Console.WriteLine("  FAIL " + name); }
        }
    }
}
