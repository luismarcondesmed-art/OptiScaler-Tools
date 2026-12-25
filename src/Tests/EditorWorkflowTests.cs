using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        static bool VisibleValue(TextBox box){
            box.UpdateLayout();if(box.ActualWidth<1||box.ActualHeight<1)return false;
            int width=(int)Math.Ceiling(box.ActualWidth),height=(int)Math.Ceiling(box.ActualHeight);var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);var visual=new DrawingVisual();using(var drawing=visual.RenderOpen())drawing.DrawRectangle(new VisualBrush(box),null,new Rect(0,0,width,height));bitmap.Render(visual);var pixels=new byte[width*height*4];bitmap.CopyPixels(pixels,width*4,0);
            int bgIndex=(Math.Min(4,height-1)*width+Math.Min(4,width-1))*4;
            int bgB=pixels[bgIndex],bgG=pixels[bgIndex+1],bgR=pixels[bgIndex+2],ink=0;
            for(int y=3;y<height-3;y++)for(int x=8;x<width-8;x++){int i=(y*width+x)*4;if(Math.Abs(pixels[i]-bgB)+Math.Abs(pixels[i+1]-bgG)+Math.Abs(pixels[i+2]-bgR)>150)ink++;}return ink>10;
        }
        internal async Task TestEditorWorkflow(){
            SelectPage(2);iniTarget.SelectedIndex=0;LoadPackageIni(false);fullView.IsChecked=true;iniSearch.Text="FGInput";UpdateLayout();PumpDispatcher();
            var value=rawEditors[IniId("FrameGen","FGInput")];
            string savedTheme=harborPreference;
            foreach(string theme in new[]{"dark","light"}){harborPreference=theme;ApplyHarborTheme();UpdateLayout();PumpDispatcher();Check(VisibleValue(value),"All settings paints visible value glyphs inside a 38-pixel text field ("+theme+")");}
            harborPreference=savedTheme;ApplyHarborTheme();UpdateLayout();PumpDispatcher();
            value.Text="fsrfg";UpdateLayout();Check(VisibleValue(value),"Edited full-editor values remain visible while typing");SaveEditor();
            string packageIni=editedIni;var package=new IniDocument(packageIni);package.Set("Custom","Keep","package-specific");package.Save(false);LoadIni(packageIni);string before=File.ReadAllText(packageIni);
            Check(resetIni.IsEnabled&&FindIniDefaults(packageIni)!=null,"The selected package resolves its own original release defaults");StageFactoryDefaults();Check(File.ReadAllText(packageIni)==before&&Selected(editors["ini.fg_input"])=="auto"&&rawValues[IniId("FrameGen","FGOutput")]=="auto","Reset stages original values for every documented key without writing the selected file");SaveEditor();Check(new IniDocument(packageIni).Get("FrameGen","FGInput")=="auto"&&new IniDocument(packageIni).Get("Custom","Keep")=="package-specific"&&File.Exists(packageIni+".bak"),"Saving a package reset keeps custom keys and backs up the previous configuration");
            string first=ReadLibrary().games.Single().Executable;string secondFolder=Path.Combine(Root,"games","Other application");Directory.CreateDirectory(secondFolder);string second=Path.Combine(secondFolder,"OtherGame.exe");File.WriteAllBytes(second,PeFixture());await InstallGame(second,LatestBuild(),"dxgi","off");string firstIni=Path.Combine(Path.GetDirectoryName(first),"OptiScaler.ini"),secondIni=Path.Combine(secondFolder,"OptiScaler.ini");var other=new IniDocument(secondIni);other.Set("FrameGen","Enabled","true");other.Save(false);
            iniTarget.SelectedIndex=1;SetSubject(firstIni);Check(iniSubject.Items.Count==2&&editedIni==firstIni&&Selected(editors["ini.fg_enabled"])=="false","Installed application mode lists registered games independently of the Install page");SetSubject(secondIni);Check(editedIni==secondIni&&Selected(editors["ini.fg_enabled"])=="true","Selecting another application loads that application's actual INI values");
            string firstBefore=File.ReadAllText(firstIni),packageBefore=File.ReadAllText(packageIni);StageFactoryDefaults();SaveEditor();Check(new IniDocument(secondIni).Get("FrameGen","FGInput")=="auto"&&File.ReadAllText(firstIni)==firstBefore&&File.ReadAllText(packageIni)==packageBefore,"Application reset changes only the selected application's INI");
            Capture(Path.Combine(CaptureDir,"interface-application-editor.png"));iniTarget.SelectedIndex=0;Check(editedIni==packageIni,"Switching back to package mode reloads the package instead of retaining a game's INI");
            string manual=Path.Combine(Root,"manual");Directory.CreateDirectory(manual);string custom=Path.Combine(manual,"OptiScaler.ini");File.WriteAllText(custom,"[Custom]\nValue=keep\n");SelectApplicationIni(custom);Check(!resetIni.IsEnabled&&resetHint.Text.Contains("unavailable"),"Reset is unavailable when the matching original defaults cannot be identified");
            ClearIniSelection();Check(!saveIni.IsEnabled&&!resetIni.IsEnabled&&editors.Values.All(x=>!x.IsEnabled),"An empty target disables editing and reset until a configuration is selected");
            TestRayRegenerationEditor(packageIni);
        }

        void TestRayRegenerationEditor(string stockIni)
        {
            string folder = Path.Combine(Root, "cp2077_rrfork", "output", "nightly-fixture-cp2077-rr");
            Directory.CreateDirectory(folder);
            string ini = Path.Combine(folder, "OptiScaler.ini");
            File.WriteAllText(ini, "[FSR-RR]\nEnabled=true\nDiagnostics=false\n[Spoofing]\nStreamlineSpoofing=auto\n");
            File.WriteAllText(Path.Combine(folder, "instalacao.json"), "{}");
            File.WriteAllBytes(Path.Combine(folder, "OptiScaler.dll"), PeFixture());

            iniTarget.SelectedIndex = 0;
            RefreshIniSubjects(stockIni);
            LoadSelectedSubject();
            Check(rayRegenerationEnabled.Visibility == Visibility.Collapsed &&
                  rayRegenerationDiagnostics.Visibility == Visibility.Collapsed,
                  "Stock configurations show RR context without exposing unsupported switches");

            SetSubject(ini);
            quickView.IsChecked = true;
            Check(editedIni == ini && rayRegenerationEnabled.IsChecked == true &&
                  rayRegenerationDiagnostics.IsChecked == false && openRayRegenerationLog.Visibility == Visibility.Collapsed,
                  "The editor discovers the isolated fork and reflects the selected package's RR configuration");
            string before = File.ReadAllText(ini);
            rayRegenerationDiagnostics.IsChecked = true;
            Check(saveIni.IsEnabled && File.ReadAllText(ini) == before &&
                  rawEditors[IniId("FSR-RR", "Diagnostics")].Text == "true",
                  "RR diagnostics stages the setting without writing and synchronizes All settings");
            SetChoice(spoof, "full");
            Check(rayRegenerationEnabled.IsChecked == true && rayRegenerationDiagnostics.IsChecked == true,
                  "The spoofing preset leaves the two RR switches independent");
            SaveEditor();
            var saved = new IniDocument(ini);
            Check(saved.Get("FSR-RR", "Diagnostics") == "true" && File.ReadAllText(ini + ".bak") == before,
                  "Saving RR diagnostics uses the existing INI backup");
            fullView.IsChecked = true;
            rawEditors[IniId("FSR-RR", "Enabled")].Text = "false";
            Check(rayRegenerationEnabled.IsChecked == false, "All settings updates the quick RR switch");
            SaveEditor();
            quickView.IsChecked = true;

            Check(rayRegenerationDiagnostics.Focusable && rayRegenerationDiagnostics.IsTabStop &&
                  System.Windows.Automation.AutomationProperties.GetName(rayRegenerationDiagnostics) == "Record detailed RR diagnostics",
                  "The RR diagnostics control is a named keyboard tab stop");
            string previous = harborPreference;
            double width = Width, height = Height;
            var card = (FrameworkElement)((FrameworkElement)rayRegenerationEnabled.Parent).Parent;
            foreach (string theme in new[] { "dark", "light" })
            {
                harborPreference = theme;
                ApplyHarborTheme();
                foreach (var size in new[] { new Size(1920,1080), new Size(1440,900), new Size(1024,768) })
                {
                    Width = size.Width;
                    Height = size.Height;
                    UpdateLayout();
                    card.BringIntoView();
                    PumpDispatcher();
                    Capture(Path.Combine(CaptureDir,"interface-rr-"+theme+"-"+size.Width+".png"));
                }
            }
            Width = width;
            Height = height;
            harborPreference = previous;
            ApplyHarborTheme();

            SelectApplicationIni(ini);
            Check(!openRayRegenerationLog.IsEnabled, "An installed INI without an RR log shows the unavailable log action");
            string log = Path.Combine(folder, RayRegenerationLogPath);
            Directory.CreateDirectory(Path.GetDirectoryName(log));
            File.WriteAllText(log, "fixture");
            RefreshRayRegenerationControls(true);
            Check(openRayRegenerationLog.IsEnabled, "The installed INI can open its own RR diagnostic log");
        }

        internal async Task TestPathTracingPackages()
        {
            string folder=Path.Combine(Root,"games","Cyberpunk fixture");
            Directory.CreateDirectory(folder);
            string executable=Path.Combine(folder,"Cyberpunk2077.exe");
            File.WriteAllBytes(executable,PeFixture());
            string originalGame=gamePath.Text;
            string official=LatestBuild();
            string tag="nightly-20261105-171241-cp2077-shadows";
            string package=Path.Combine(Root,"cp2077_rrfork","output",tag);
            Directory.CreateDirectory(package);
            string dll=Path.Combine(package,"OptiScaler.dll");
            File.WriteAllBytes(dll,PeFixture());
            File.WriteAllText(Path.Combine(package,"OptiScaler.ini"),"[FSR-RR]\nEnabled=true\n");
            File.WriteAllText(Path.Combine(package,"instalacao.json"),Json.Serialize(new {
                optiscaler=tag,streamline="fixture-local",versionSha256=Hash(dll),
                linkedUtc="2026-11-05T20:12:41+00:00",pathTracingExecutables=new[]{"Cyberpunk2077.exe"}
            }));
            string customRoot=Path.Combine(BuildsRoot,"path-tracing","other-title");
            Directory.CreateDirectory(customRoot);
            File.Copy(dll,Path.Combine(customRoot,"OptiScaler.dll"));
            File.Copy(Path.Combine(package,"OptiScaler.ini"),Path.Combine(customRoot,"OptiScaler.ini"));
            File.WriteAllText(Path.Combine(customRoot,"instalacao.json"),Json.Serialize(new {
                optiscaler="other-title",pathTracingExecutables=new[]{"OtherGame.exe"}
            }));
            Check(PathTracingPackages("OtherGame.exe").Single().Folder==customRoot &&
                  !PathTracingPackages("Unlisted.exe").Any() && LatestBuild()==official,
                  "Path Tracing support is extensible by executable and remains separate from the official nightly");
            bool blocked=false;
            try {await InstallGame(ReadLibrary().games.First().Executable,package,"dxgi","off");}
            catch(AppError e) {blocked=e.Code=="E_PACKAGE_GAME";}
            Check(blocked,"The installer rejects a Path Tracing package for an unsupported executable");

            gamePath.Text=executable;
            FillInstallPackages(package);
            SelectPage(1);ShowInstallOptions(true);
            SetChoice(proxies,"dxgi");
            patcher.IsChecked=false;
            Check(install.IsEnabled && SelectedPackage()==package && packages.SelectedItem.ToString().Contains("Path Tracing"),
                  "Install exposes a dated Path Tracing package for Cyberpunk");
            await Execute("game");
            var installed=ReadGameManifest(folder);
            Check(installed!=null && installed.pathTracing && installed.optiscaler==tag && installed.streamline=="fixture-local" &&
                  Hash(Path.Combine(folder,"dxgi.dll"))==Hash(dll) && !File.Exists(Path.Combine(folder,"OptiScaler","dlss-enabler-headless.dll")),
                  "The installation worker records the selected package and uses its own files");

            var ini=new IniDocument(Path.Combine(folder,"OptiScaler.ini"));
            ini.Set("Custom","Keep","yes");
            ini.Save(false);
            gameSearch.Clear();RefreshGames();
            var game=gameList.Items.OfType<InstalledGame>().Single(x=>x.Executable==executable);
            OpenGameAction(game,"update");
            Check(Selected(managedPackage)==package && managedPackage.Focusable && managedPackage.IsTabStop &&
                  System.Windows.Automation.AutomationProperties.GetName(managedPackage)=="OptiScaler package",
                  "Per-game Update selects the installed package and exposes a named keyboard tab stop");
            installed.pathTracing=false;
            Check(GameUpdatePackage(installed,null)==package,
                  "A dated Cyberpunk installation registered by the previous Tools build retains its package");

            string previous=harborPreference;
            double width=Width,height=Height;
            foreach(string theme in new[]{"dark","light"})
            {
                harborPreference=theme;ApplyHarborTheme();
                foreach(var size in new[]{new Size(1920,1080),new Size(1440,900),new Size(1024,768)})
                {
                    Width=size.Width;Height=size.Height;
                    foreach(int page in new[]{1,4})
                    {
                        SelectPage(page);
                        if(page==4)OpenGameAction(game,"update");
                        UpdateLayout();PumpDispatcher();
                        var selector=page==1?packages:managedPackage;
                        Check(selector.IsVisible&&selector.ActualWidth>260,"Package selection is visible in "+theme+" at "+size.Width);
                        Capture(Path.Combine(CaptureDir,"interface-path-tracing-"+page+"-"+theme+"-"+size.Width+".png"));
                    }
                }
            }
            Width=width;Height=height;harborPreference=previous;ApplyHarborTheme();

            await ManageSelected("update");
            await UpdateAllGames(false,false);
            Check(ReadGameManifest(folder).optiscaler==tag && new IniDocument(Path.Combine(folder,"OptiScaler.ini")).Get("Custom","Keep")=="yes",
                  "Per-game and batch updates retain the chosen Path Tracing build and the game's INI");
            RefreshGames();
            OpenGameAction(gameList.Items.OfType<InstalledGame>().Single(x=>x.Executable==executable),"update");
            Check(managedPackage.Items.OfType<Choice>().Any(x=>x.Value==official&&x.ToString().Contains("test-nightly"))&&VisualChildren<TextBlock>(gameWorkflow).Any(x=>x.Text.Contains("do not include FSR Ray Regeneration")),
                  "Update lists prepared official nightlies and explains what a Path Tracing game would lose");
            managedPackage.SelectedIndex=0;
            await ManageSelected("update");
            Check(!ReadGameManifest(folder).pathTracing && ReadGameManifest(folder).optiscaler=="test-nightly",
                  "Explicitly selecting the latest official nightly switches the game back to that channel");
            gamePath.Text=originalGame;
        }
    }
}
