using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        internal async Task TestAutomation()
        {
            string folder=Path.Combine(Root,"games","Automatic fixture");
            Directory.CreateDirectory(folder);
            string executable=Path.Combine(folder,"AutoGame.exe");
            File.WriteAllBytes(executable,PeFixture());
            var events=new System.Collections.Generic.List<string>();
            Action<string> previousListener=LogReceived;
            LogReceived=line=>{events.Add(line);if(previousListener!=null)previousListener(line);};
            try
            {
                SelectPage(1);
                gamePath.Text=executable;
                FillInstallPackages(null);
                SetChoice(proxies,"dxgi");
                patcher.IsChecked=false;
                UpdateLayout();
                Check(SelectedPackage()==AutomaticPackage&&install.IsEnabled&&packages.SelectedItem.ToString().Contains("prepared automatically"),
                      "Install selects the automatically prepared latest nightly by default");
                await Execute("game");
                var installed=ReadGameManifest(folder);
                Check(installed!=null&&installed.optiscaler=="test-nightly"&&File.Exists(Path.Combine(folder,"dxgi.dll")),
                      "Install prepares the latest nightly itself and installs it in one step");

                string offline=Path.Combine(Root,"games","Offline fixture");
                Directory.CreateDirectory(offline);
                string offlineExe=Path.Combine(offline,"OfflineGame.exe");
                File.WriteAllBytes(offlineExe,PeFixture());
                var savedHttp=Http;
                Http=new HttpClient(new UnavailablePatcher());
                try
                {
                    gamePath.Text=offlineExe;
                    FillInstallPackages(null);
                    SetChoice(proxies,"dxgi");
                    patcher.IsChecked=false;
                    await Execute("game");
                }
                finally{Http.Dispose();Http=savedHttp;}
                Check(ReadGameManifest(offline)!=null&&ReadGameManifest(offline).optiscaler=="test-nightly"&&events.Any(x=>x.Contains("[W_PACKAGE_FALLBACK]")),
                      "Without network access Install falls back to the prepared package and logs W_PACKAGE_FALLBACK");

                string newer="nightly-20991231-000000";
                CacheReleaseNotes(new Release{tag_name=newer,body="Fixture",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/"+newer});
                gameSearch.Clear();
                ShowGameLibrary();
                RefreshGames();
                UpdateLayout();PumpDispatcher();
                var flagged=gameList.Items.OfType<InstalledGame>().Where(x=>x.UpdateAvailable).ToList();
                Check(flagged.Any(x=>x.Executable==executable)&&gameCount.Text.Contains("update")&&gameCount.Text.Contains("available"),
                      "Games installed from an older nightly show Update available and the library counts them");
                gameList.SelectedItem=flagged.First(x=>x.Executable==executable);
                UpdateLayout();PumpDispatcher();
                Check(VisualChildren<TextBlock>(this).Any(x=>x.IsVisible&&x.Text!=null&&x.Text.Contains("Update available")&&x.Text.Contains(newer)),
                      "The selected game's header names the newer nightly that is available");
                foreach(string theme in new[]{"dark","light"})
                {
                    string saved=harborPreference;
                    harborPreference=theme;ApplyHarborTheme();UpdateLayout();PumpDispatcher();
                    Capture(Path.Combine(CaptureDir,"interface-update-available-"+theme+".png"));
                    harborPreference=saved;ApplyHarborTheme();
                }
                CacheReleaseNotes(new Release{tag_name="test-nightly",body="Fixture",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/test-nightly"});
                RefreshGames();
                Check(!gameList.Items.OfType<InstalledGame>().Any(x=>x.Executable==executable&&x.UpdateAvailable),
                      "The badge clears once the installed nightly matches the latest release");

                OpenApplicationSettings();PumpDispatcher();
                var dialog=Application.Current.Windows.OfType<Window>().First(x=>x.Title=="Application settings");
                try
                {
                    dialog.UpdateLayout();PumpDispatcher();
                    var check=VisualChildren<CheckBox>(dialog).FirstOrDefault(x=>Convert.ToString(x.Content)=="Check for updates on launch");
                    Check(check!=null&&check.IsChecked==Settings.Bool("app.check_updates"),"Settings exposes the update check on launch");
                    var buttons=VisualChildren<Button>(dialog).ToList();
                    Check(!buttons.Any(x=>Convert.ToString(x.Content)=="Save preferences"||Convert.ToString(x.Content)=="Save key"),
                          "Settings save automatically without separate Save buttons");
                    var advanced=new[]{"Open settings file","Clear Streamline cache","View activity logs"}
                        .Select(name=>buttons.FirstOrDefault(x=>AutomationProperties.GetName(x)==name)).ToList();
                    Check(advanced.All(x=>x!=null&&x.IsVisible&&VisualChildren<TextBlock>(x).Any(t=>t.Text.Length>1&&t.ActualWidth>0)),
                          "Advanced settings actions show visible text labels");
                    foreach(string theme in new[]{"dark","light"})
                    {
                        string saved=harborPreference;
                        harborPreference=theme;ApplyHarborTheme();dialog.UpdateLayout();PumpDispatcher();
                        CaptureVisual((FrameworkElement)dialog.Content,Path.Combine(CaptureDir,"interface-settings-"+theme+".png"));
                        harborPreference=saved;ApplyHarborTheme();
                    }
                }
                finally{dialog.Close();}
            }
            finally{LogReceived=previousListener;}
            await TestGameSettingsPanel(executable);
        }

        async Task TestGameSettingsPanel(string executable)
        {
            string folder=Path.GetDirectoryName(executable),ini=Path.Combine(folder,"OptiScaler.ini");
            var seeded=new IniDocument(ini);seeded.Set("FrameGen","Enabled","false");seeded.Set("Upscalers","Dx12Upscaler","xess");seeded.Set("Custom","Keep","yes");seeded.Save(false);
            gameSearch.Clear();RefreshGames();
            var game=gameList.Items.OfType<InstalledGame>().Single(x=>x.Executable==executable);
            OpenGameAction(game,"update");UpdateLayout();PumpDispatcher();
            var texts=VisualChildren<TextBlock>(gameWorkflow).Select(x=>x.Text).ToList();
            Check(texts.Contains("Current setup")&&texts.Contains("Load method")&&texts.Contains("dxgi.dll")&&texts.Contains("test-nightly")&&texts.Contains("OptiScaler settings")&&!texts.Any(x=>x!=null&&System.Text.RegularExpressions.Regex.IsMatch(x,@"\d{4}-\d{2}-\d{2}T")),
                  "The Update screen shows the game's current setup and its OptiScaler settings");
            Check(gameEditors.Count==ProfileFields.Length&&Selected(gameEditors["ini.fg_enabled"])=="false"&&Selected(gameEditors["ini.dx12_upscaler"])=="xess"&&gameSpoof!=null&&gameEditors.Values.All(x=>x.IsVisible&&AutomationProperties.GetName(x).Length>0),
                  "Per-game settings are read from the game's own OptiScaler.ini with named controls");
            Check(!gameSave.IsEnabled&&!gameRevert.IsEnabled,"Save and Revert stay disabled until a setting changes");

            SetChoice(gameEditors["ini.fg_enabled"],"true");
            Check(gameSave.IsEnabled&&gameSettingsStatus.Text.Contains("unsaved"),"Changing a setting enables Save and reports the unsaved change");
            SetChoice(gameEditors["ini.fg_input"],"nvngxfg");SetChoice(gameEditors["ini.fg_output"],"xefg");
            Check(!gameSave.IsEnabled&&gameSettingsStatus.Text.Contains("requires FSR FG"),"Invalid frame-generation combinations block saving with an explanation");
            SetChoice(gameEditors["ini.fg_output"],"fsrfg");
            gameRevert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Selected(gameEditors["ini.fg_enabled"])=="false"&&!gameSave.IsEnabled&&new IniDocument(ini).Get("FrameGen","Enabled")=="false","Revert restores the values from the file without writing it");

            SetChoice(gameEditors["ini.fg_enabled"],"true");SetChoice(gameEditors["ini.dlss_preset"],"11");
            gameSave.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var saved=new IniDocument(ini);
            Check(saved.Get("FrameGen","Enabled")=="true"&&saved.Get("DLSS","RenderPresetForAll")=="11"&&saved.Get("DLSS","RenderPresetOverride")=="true"&&saved.Get("Custom","Keep")=="yes"
                  &&File.Exists(ini+".bak")&&new IniDocument(ini+".bak").Get("FrameGen","Enabled")=="false"&&!gameSave.IsEnabled&&gameSettingsStatus.Text.StartsWith("Saved"),
                  "Saving writes only the changed keys, keeps custom sections and backs up the previous file");

            foreach(string theme in new[]{"dark","light"})
            {
                string previous=harborPreference;double width=Width,height=Height;
                harborPreference=theme;ApplyHarborTheme();
                foreach(var size in new[]{new Size(1440,900),new Size(1024,768)})
                {
                    Width=size.Width;Height=size.Height;UpdateLayout();PumpDispatcher();
                    Check(gameEditors.Values.All(x=>x.ActualWidth>=170),"Per-game settings remain readable in "+theme+" at "+size.Width);
                    Capture(Path.Combine(CaptureDir,"interface-game-settings-"+theme+"-"+size.Width+".png"));
                }
                Width=width;Height=height;harborPreference=previous;ApplyHarborTheme();
            }

            SetChoice(gameEditors["ini.dx12_upscaler"],"dlss");
            var run=VisualChildren<Button>(gameWorkflow).First(x=>Convert.ToString(x.ToolTip).StartsWith("Install the selected package"));
            run.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<500&&(busy||new IniDocument(ini).Get("Upscalers","Dx12Upscaler")!="dlss");attempt++)await Task.Delay(20);
            for(int attempt=0;attempt<500&&busy;attempt++)await Task.Delay(20);
            Check(new IniDocument(ini).Get("Upscalers","Dx12Upscaler")=="dlss"&&new IniDocument(ini).Get("FrameGen","Enabled")=="true"&&ReadGameManifest(folder)!=null,
                  "Update this game saves pending configuration first and the update keeps it");
            ShowGameLibrary();
        }
    }
}
