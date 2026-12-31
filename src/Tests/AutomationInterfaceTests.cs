using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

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
                Check(VisualChildren<Button>(gameList).Count(x=>x.IsVisible&&Convert.ToString(x.Tag)=="update")==flagged.Count&&AutomationProperties.GetName(updateAll)=="Update all ("+gameList.Items.OfType<InstalledGame>().Count(x=>x.UpdateAvailable)+")",
                      "Only rows with an update show the arrow, and Update all says how many there are");
                int everyGame=gameList.Items.Count;gameFilter="attention";RefreshGames();UpdateLayout();
                Check(gameList.Items.OfType<InstalledGame>().All(x=>x.NeedsAttention)&&gameCount.Text.Contains(" of "+everyGame+" "),"The list can show only the games that need attention and says how many are hidden");
                if(gameList.Items.Count==0)
                {
                    Check(VisualChildren<TextBlock>(gameHero).Any(x=>x.Text=="No game needs attention.")&&Convert.ToString(((Button)heroActions[0]).Content)=="Show all games","An empty filter explains itself and offers every game again");
                    heroActions[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                gameFilter="all";gameSort="updated";RefreshGames();
                var dates=gameList.Items.OfType<InstalledGame>().Select(x=>x.UpdatedUtc??"").ToList();
                Check(gameList.Items.Count==everyGame&&dates.SequenceEqual(dates.OrderByDescending(x=>x,StringComparer.Ordinal)),"The list can put the most recently updated game first");
                var viewMenu=new ContextMenu();FillViewMenu(viewMenu);
                Check(viewMenu.Items.OfType<MenuItem>().Where(x=>AutomationProperties.GetItemStatus(x)=="Selected").Select(x=>Convert.ToString(x.Header)).SequenceEqual(new[]{"All games","Sort by last update"}),"The filter menu marks the current choices");
                gameSort="name";RefreshGames();UpdateLayout();PumpDispatcher();
                gameList.SelectedItem=gameList.Items.OfType<InstalledGame>().First(x=>x.Executable==executable);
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
                    confirmAnswer=title=>false;confirmations.Clear();
                    try{advanced[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpDispatcher();}finally{confirmAnswer=null;}
                    Check(confirmations.SequenceEqual(new[]{"Clear Streamline cache?"})&&dialog.IsVisible&&!busy,
                          "Clearing the Streamline cache asks first, and Cancel keeps Settings open without clearing");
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
            Check(texts.Contains("Current setup")&&texts.Contains("Load method")&&texts.Contains("dxgi.dll")&&texts.Contains("test-nightly")&&!texts.Contains("OptiScaler settings")&&!texts.Any(x=>x!=null&&System.Text.RegularExpressions.Regex.IsMatch(x,@"\d{4}-\d{2}-\d{2}T")),
                  "The Overview tab shows the game's current setup with readable dates");
            OpenGameAction(game,"configure");UpdateLayout();PumpDispatcher();
            Check(VisualChildren<TextBlock>(gameWorkflow).Any(x=>x.Text=="OptiScaler settings"),"The Configuration tab shows the game's OptiScaler settings");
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
            VisualChildren<RadioButton>(gameWorkflow).First(x=>Convert.ToString(x.Content)=="Overview").IsChecked=true;PumpDispatcher();UpdateLayout();
            Check(gameDirty.Count==0&&gameSave==null&&new IniDocument(ini).Get("Upscalers","Dx12Upscaler")=="xess"&&managedPackage.IsVisible,
                  "Leaving the Configuration tab without saving does not write the INI (automated runs discard; interactive runs ask)");
            OpenGameAction(game,"configure");SetChoice(gameEditors["ini.dx12_upscaler"],"dlss");gameSave.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            OpenGameAction(game,"update");UpdateLayout();
            var run=VisualChildren<Button>(gameWorkflow).First(x=>Convert.ToString(x.ToolTip).StartsWith("Install the selected package"));
            run.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<20&&!busy;attempt++)await Task.Delay(20);
            for(int attempt=0;attempt<500&&busy;attempt++)await Task.Delay(20);
            Check(new IniDocument(ini).Get("Upscalers","Dx12Upscaler")=="dlss"&&new IniDocument(ini).Get("FrameGen","Enabled")=="true"&&ReadGameManifest(folder)!=null,
                  "Settings saved in the Configuration tab are kept by Update this game");
            await TestRepairSuggestions(game);
            await TestComponentsAndConfirmations(game);
            ShowGameLibrary();
        }

        async Task TestRepairSuggestions(InstalledGame original)
        {
            string executable=original.Executable,folder=original.Folder,ini=Path.Combine(folder,"OptiScaler.ini");
            Func<InstalledGame> current=()=>{RefreshGames();return gameList.Items.OfType<InstalledGame>().Single(x=>x.Executable==executable);};
            Func<string,Button> button=label=>VisualChildren<Button>(gameWorkflow).FirstOrDefault(x=>Convert.ToString(x.ToolTip)==label||Convert.ToString(x.Content)==label);
            Func<string,bool> banner=title=>VisualChildren<Border>(gameWorkflow).Any(x=>AutomationProperties.GetName(x)=="Suggested fix: "+title);

            File.Move(ini,ini+".moved");
            var game=current();
            Check(game.Status=="Configuration missing"&&game.PrimaryAction=="repair"&&game.PrimaryLabel=="Repair"&&game.NeedsAttention,"A missing INI marks the game for repair on its card");
            ShowGameLibrary();gameList.SelectedItem=game;RefreshGameSelection();UpdateLayout();
            Check(heroActions.Count>0&&Convert.ToString(((Button)heroActions[0]).Content)=="Review and repair"&&heroActions[0].Style==(Style)FindResource("Primary"),"The selected game header offers the same contextual repair as its card");
            OpenGameAction(game,"update");UpdateLayout();
            Check(banner("OptiScaler.ini is missing")&&button("Repair")!=null&&!VisualChildren<Button>(gameWorkflow).Any(x=>x.Style==(Style)FindResource("Primary")&&Convert.ToString(x.ToolTip).StartsWith("Install the selected package")),
                  "The Overview suggests the repair and keeps it as the only primary action");
            foreach(string theme in new[]{"dark","light"})
            {
                string saved=harborPreference;harborPreference=theme;ApplyHarborTheme();UpdateLayout();PumpDispatcher();
                Capture(Path.Combine(CaptureDir,"interface-game-repair-"+theme+".png"));
                harborPreference=saved;ApplyHarborTheme();
            }
            button("Repair").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<20&&!busy;attempt++)await Task.Delay(20);
            for(int attempt=0;attempt<500&&busy;attempt++)await Task.Delay(20);
            game=current();
            Check(File.Exists(ini)&&GameIssueKind(game)==null&&game.PrimaryAction!="repair"&&!banner("OptiScaler.ini is missing"),"Repair restores the INI and the suggestion disappears");
            if(File.Exists(ini+".moved"))File.Delete(ini+".moved");

            RecordGameResult(executable,"Failed","E_PROXY_CHANGED");game=current();OpenGameAction(game,"update");UpdateLayout();
            Check(GameIssueKind(game)=="loader-changed"&&banner("The loader was changed outside OptiScaler Tools")&&button("Repair loader")!=null,"A modified loader suggests Repair loader");
            RecordGameResult(executable,"Failed","E_GAME_RUNNING");game=current();OpenGameAction(game,"update");UpdateLayout();
            Check(GameIssueKind(game)=="failed"&&banner("The last operation failed (E_GAME_RUNNING)")&&button("Try again")!=null&&button("Activity")!=null,"A failed operation suggests trying again and the activity log");
            RecordGameResult(executable,"Updated",null);

            string newer="nightly-20991231-000000";
            CacheReleaseNotes(new Release{tag_name=newer,body="Fixture",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/"+newer});
            ShowGameLibrary();game=current();gameList.SelectedItem=game;UpdateLayout();PumpDispatcher();
            var cardUpdate=VisualChildren<Button>(gameList).FirstOrDefault(x=>x.DataContext==gameList.SelectedItem&&Convert.ToString(x.Tag)=="update");
            Check(game.PrimaryAction=="update"&&cardUpdate!=null,"A game with a newer nightly shows Update as its card action");
            string updatedBefore=game.UpdatedUtc;
            cardUpdate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<20&&!busy;attempt++)await Task.Delay(20);
            for(int attempt=0;attempt<500&&busy;attempt++)await Task.Delay(20);
            Check(libraryHome.Visibility==Visibility.Visible&&current().UpdatedUtc!=updatedBefore&&status.Text=="Game installation updated.","The card's Update runs the update in one click and stays in the library");
            CacheReleaseNotes(new Release{tag_name="test-nightly",body="Fixture",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/test-nightly"});
            RefreshGames();
        }

        async Task TestComponentsAndConfirmations(InstalledGame original)
        {
            string executable=original.Executable,folder=original.Folder;
            Func<string,Button> button=label=>VisualChildren<Button>(gameWorkflow).FirstOrDefault(x=>Convert.ToString(x.ToolTip)==label||Convert.ToString(x.Content)==label);
            Func<Task> settle=async()=>{for(int attempt=0;attempt<20&&!busy;attempt++)await Task.Delay(10);for(int attempt=0;attempt<500&&busy;attempt++)await Task.Delay(20);};

            SelectPage(0);UpdateLayout();
            Check(pageIndex==0&&pages[0].IsVisible&&VisualChildren<TextBlock>(pages[0]).Any(x=>x.Text=="Components")&&!navigation[0].IsVisible,"Components opens as a page without a place in the top bar");
            navigation[4].IsChecked=true;UpdateLayout();
            Check(pageIndex==4&&navigation[0].IsChecked!=true,"Top bar pages still switch pages after visiting Components");

            OpenApplicationSettings();PumpDispatcher();
            var settings=Application.Current.Windows.OfType<Window>().First(x=>x.Title=="Application settings");
            settings.UpdateLayout();
            var info=VisualChildren<TextBlock>(settings).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Component status");
            var open=VisualChildren<Button>(settings).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Open components");
            Check(info!=null&&info.Text.Contains("Prepared: test-nightly")&&info.Text.Contains("automatically")&&open!=null,"Settings shows the prepared nightly and links to Components");
            foreach(string theme in new[]{"dark","light"})
            {
                string saved=harborPreference;harborPreference=theme;ApplyHarborTheme();settings.UpdateLayout();PumpDispatcher();
                CaptureVisual((FrameworkElement)settings.Content,Path.Combine(CaptureDir,"interface-settings-components-"+theme+".png"));
                harborPreference=saved;ApplyHarborTheme();
            }
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpDispatcher();
            Check(!settings.IsVisible&&pageIndex==0,"Open components closes Settings and shows the Components page");

            var game=gameList.Items.OfType<InstalledGame>().Single(x=>x.Executable==executable);
            string proxyBefore=ReadGameManifest(folder).proxy;
            confirmAnswer=title=>false;confirmations.Clear();
            try
            {
                OpenGameAction(game,"installation");UpdateLayout();
                SetChoice(managedProxy,proxyBefore=="winmm"?"dxgi":"winmm");
                button("Apply load method").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
                button("Reinstall").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
                button("Remove OptiScaler").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
                OpenGameAction(game,"more");UpdateLayout();
                button("Forget game (keep files)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
                Check(confirmations.SequenceEqual(new[]{"Change load method?","Reinstall OptiScaler?","Remove OptiScaler?","Forget "+game.Name+"?"})
                      &&ReadGameManifest(folder)!=null&&ReadGameManifest(folder).proxy==proxyBefore&&ReadLibrary().games.Any(x=>x.Executable==executable),
                      "Changing the load method, reinstalling, removing and forgetting ask first, and Cancel changes nothing");
            }
            finally{confirmAnswer=null;}

            bool? answer=null;
            var dialog=BuildConfirmDialog("Remove OptiScaler?","Managed files are removed and originals restored.","Remove OptiScaler",true,result=>answer=result);
            dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-20000;dialog.Top=-20000;dialog.Show();dialog.UpdateLayout();PumpDispatcher();
            var dialogButtons=VisualChildren<Button>(dialog).ToList();
            var confirm=dialogButtons.First(x=>AutomationProperties.GetName(x)=="Remove OptiScaler");var cancel=dialogButtons.First(x=>AutomationProperties.GetName(x)=="Cancel");
            Check(dialogButtons.Count==2&&cancel.IsCancel&&!confirm.IsDefault&&confirm.Style==(Style)FindResource("Destructive"),
                  "Destructive confirmations offer Cancel and a labelled action, and Enter does not confirm them");
            foreach(string theme in new[]{"dark","light"})
            {
                string saved=harborPreference;harborPreference=theme;ApplyHarborTheme();dialog.UpdateLayout();PumpDispatcher();
                CaptureVisual((FrameworkElement)dialog.Content,Path.Combine(CaptureDir,"interface-confirmation-"+theme+".png"));
                harborPreference=saved;ApplyHarborTheme();
            }
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpDispatcher();
            Check(answer==false&&!dialog.IsVisible,"Cancel closes the confirmation without confirming");
            answer=null;
            dialog=BuildConfirmDialog("Change load method?","Body","Change load method",false,result=>answer=result);
            dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-20000;dialog.Top=-20000;dialog.Show();PumpDispatcher();
            confirm=VisualChildren<Button>(dialog).First(x=>AutomationProperties.GetName(x)=="Change load method");
            Check(confirm.IsDefault,"Non-destructive confirmations accept Enter");
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpDispatcher();
            Check(answer==true&&!dialog.IsVisible,"Confirming closes the dialog and proceeds");

            // Three-way questions and notices use the same themed dialog instead of the system message box.
            choiceAnswer=title=>2;confirmations.Clear();
            try{Check(AskChoice("Save configuration changes?","Body","Save","Don't save")==2&&confirmations.SequenceEqual(new[]{"Save configuration changes?"}),"Three-way questions record the request and return the chosen action");}
            finally{choiceAnswer=null;}
            int choice=-1;
            dialog=BuildDialog("Save configuration changes?","You changed settings for this game that are not saved yet.","question",new[]{
                new DialogButton{Label="Cancel",Result=0,IsCancel=true},new DialogButton{Label="Don't save",Result=2},new DialogButton{Label="Save",Result=1,Style="Primary",IsDefault=true,Focused=true}},result=>choice=result);
            dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-20000;dialog.Top=-20000;dialog.Show();dialog.UpdateLayout();PumpDispatcher();
            dialogButtons=VisualChildren<Button>(dialog).ToList();
            Check(dialogButtons.Count==3&&dialogButtons.Last().IsDefault&&dialogButtons.First().IsCancel&&VisualChildren<TextBlock>(dialog).Any(x=>AutomationProperties.GetName(x)=="Question"),
                  "Unsaved-change questions offer Cancel, Don't save and a default Save with a named icon");
            foreach(string theme in new[]{"dark","light"})
            {
                string saved=harborPreference;harborPreference=theme;ApplyHarborTheme();dialog.UpdateLayout();PumpDispatcher();
                CaptureVisual((FrameworkElement)dialog.Content,Path.Combine(CaptureDir,"interface-choice-"+theme+".png"));
                harborPreference=saved;ApplyHarborTheme();
            }
            dialog.Close();PumpDispatcher();
            Check(choice==0,"Closing a question without answering cancels it");

            notices.Clear();
            ReportUnexpected(new InvalidOperationException("Fixture failure"));
            Check(notices.Contains("Something went wrong")&&statusGlyph.Visibility==Visibility.Visible&&statusKind=="error"&&IsVisible,
                  "An unexpected UI exception is reported and logged while the window stays open");
            SetStatus("Done. Everything is ready.","success");
            var successGlyph=statusGlyph.Foreground as SolidColorBrush;
            Check(statusGlyph.Visibility==Visibility.Visible&&successGlyph!=null&&successGlyph.Color==Token("Success").Color&&((SolidColorBrush)status.Foreground).Color==Token("TextPrimary").Color
                  &&AutomationProperties.GetName(status)=="Success: Done. Everything is ready.",
                  "Status outcomes add a semantic glyph and accessible prefix while the text stays primary");
            status.Text="Working…";
            Check(statusGlyph.Visibility==Visibility.Collapsed&&statusKind==null,"Plain status updates clear the previous outcome glyph");
            foreach(string theme in new[]{"dark","light"})
            {
                string saved=harborPreference;harborPreference=theme;ApplyHarborTheme();
                foreach(string token in new[]{"Success","Warning","Error","Info"})
                    Check(ContrastRatio(HarborSolidColor(token),HarborSolidColor("BgPrimary"))>=4.5,token+" status colour keeps 4.5:1 contrast on the "+theme+" background");
                harborPreference=saved;ApplyHarborTheme();
            }
            notices.Clear();
            RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),0,Key.F1){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            Check(notices.Contains("Keyboard shortcuts"),"F1 opens the themed keyboard shortcuts notice");
            ShowGameLibrary();
        }

        // Palette colour for contrast checks.
        static Color HarborSolidColor(string token){return (Color)ColorConverter.ConvertFromString(harborSolidPalette[token][harborLight?1:0]);}
    }
}
