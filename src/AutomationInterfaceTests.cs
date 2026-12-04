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
        }
    }
}
