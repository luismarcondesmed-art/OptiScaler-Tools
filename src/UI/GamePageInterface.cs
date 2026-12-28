using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        static readonly string[][] GameTabs={
            new[]{"overview","Overview","update"},
            new[]{"configuration","Configuration","configure"},
            new[]{"installation","Installation","installation"},
            new[]{"more","Appearance & files","more"}
        };
        bool switchingGameTab;

        static string GameTabFor(string action)
        {
            return action=="configure"?"configuration":action=="proxy"||action=="patcher"||action=="uninstall"||action=="installation"?"installation":action=="more"?"more":"overview";
        }

        void GameCardAction(object sender,RoutedEventArgs e)
        {
            // Raised by the buttons inside the list's cards; scroll bar buttons are not Button.
            var button=e.OriginalSource as Button;var game=button==null?null:button.DataContext as InstalledGame;if(game==null)return;
            e.Handled=true;if(busy)return;
            string action=Convert.ToString(button.Tag);
            if(action=="locate"){gameList.SelectedItem=game;LocateMissingGame(game);return;}
            if(action=="update"){gameList.SelectedItem=game;RunCardUpdate();return;}
            OpenGameAction(game,action=="repair"||action=="open"?"update":action);
        }

        // An available update is applied straight from the card: it keeps the game's INI, loader and OptiPatcher preference.
        async void RunCardUpdate()
        {
            try{await ManageSelected("update");}catch(Exception ex){ShowError(ex);}
        }

        void ShowGameLibrary()
        {
            if(busy||!ConfirmLeaveGameSettings())return;
            gameAction=null;libraryHeading.Visibility=Visibility.Visible;libraryHome.Visibility=Visibility.Visible;gameViews.Children[1].Visibility=Visibility.Collapsed;SelectPage(4);UpdateContentBackdrop();TrackPage();
        }

        // Unsaved per-game settings are offered for saving before leaving the Configuration tab.
        bool ConfirmLeaveGameSettings()
        {
            if(gameDirty.Count>0&&!TestMode)
            {
                var game=gameList.SelectedItem as InstalledGame;
                int answer=AskChoice("Save configuration changes?","You changed settings for "+(game==null?"this game":game.Name)+" that are not saved yet.","Save","Don't save");
                if(answer==0)return false;
                if(answer==1){try{SaveGameSettings();}catch(Exception ex){ShowError(ex);return false;}}
            }
            gameDirty.Clear();gameSave=null;gameRevert=null;gameSettingsStatus=null;
            return true;
        }

        void OpenGameAction(InstalledGame game,string action)
        {
            if(busy)return;
            if(!ConfirmLeaveGameSettings())return;
            gameList.SelectedItem=game;
            if(action=="artwork"){OpenArtworkSettings(game);return;}
            if(action=="edit"){if(SelectApplicationIni(Path.Combine(game.Folder,"OptiScaler.ini")))SelectPage(2);return;}
            foreach(var control in gameActions)actions.Remove(control);gameActions.Clear();
            if(managedPackage.Parent is Panel)((Panel)managedPackage.Parent).Children.Remove(managedPackage);
            if(managedProxy.Parent is Panel)((Panel)managedProxy.Parent).Children.Remove(managedProxy);
            if(gameDetails.Parent is Border)((Border)gameDetails.Parent).Child=null;
            gameWorkflow.Children.Clear();gameWorkflow.Width=double.NaN;gameWorkflow.HorizontalAlignment=HorizontalAlignment.Stretch;
            bool opening=gameAction==null;SelectPage(4);gameAction=action;
            // The game's own header with Back replaces the page title.
            libraryHeading.Visibility=Visibility.Collapsed;libraryHome.Visibility=Visibility.Collapsed;gameViews.Children[1].Visibility=Visibility.Visible;TrackPage();
            string tab=GameTabFor(action);

            var heading=new DockPanel{Margin=new Thickness(0,0,0,12)};
            var back=IconCommand("Back to games","",ShowGameLibrary);gameActions.Add(back);heading.Children.Add(back);
            var titles=Column();titles.VerticalAlignment=VerticalAlignment.Center;
            bool withArt=GameArtworkFile(game)!=null;
            titles.Children.Add(StrongText(game.Name,withArt?30:24));
            titles.Children.Add(StatusLine(game,"",withArt));
            heading.Children.Add(titles);
            if(withArt){
                // No framed banner: the page header leaves room for the window backdrop's art, and the name sits where it fades.
                heading.Margin=new Thickness(4,150,0,22);back.VerticalAlignment=VerticalAlignment.Center;foreach(var label in titles.Children.OfType<TextBlock>())ShadowOverArt(label);
                AutomationProperties.SetName(heading,game.Name+" header");
            }
            gameHeading=withArt?heading:null;gameWorkflow.Children.Add(heading);

            var strip=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,16)};
            AutomationProperties.SetName(strip,"Game sections");
            RadioButton current=null;
            foreach(var entry in GameTabs)
            {
                var radio=new RadioButton{Content=entry[1],GroupName="GameTabs",Style=(Style)FindResource("EditorTab"),IsChecked=entry[0]==tab};
                AutomationProperties.SetName(radio,entry[1]);
                if(entry[0]==tab)current=radio;
                string target=entry[2];
                radio.Checked+=(s,e)=>{
                    if(switchingGameTab)return;
                    if(!ConfirmLeaveGameSettings()){switchingGameTab=true;try{if(current!=null)current.IsChecked=true;}finally{switchingGameTab=false;}return;}
                    var selected=gameList.SelectedItem as InstalledGame??game;
                    Dispatcher.BeginInvoke(new Action(()=>OpenGameAction(selected,target)));
                };
                gameActions.Add(radio);strip.Children.Add(radio);
            }
            gameWorkflow.Children.Add(strip);UpdateContentBackdrop();

            if(tab=="overview")BuildGameOverview(game);
            else if(tab=="configuration")gameWorkflow.Children.Add(GameSettingsCard(game));
            else if(tab=="installation")BuildGameInstallation(game,action);
            else BuildGameMore(game);
            RefreshGameSelection();
            // Place the header now; waiting for the queued pass would show it jumping when tabs change.
            UpdateLayout();PlaceOverArtwork();
            if(opening){Motion.Fade(heading,Motion.Normal);Motion.Fade(strip,Motion.Normal);}
            Motion.EnterAll(gameWorkflow.Children.OfType<UIElement>().Skip(2).SelectMany(x=>x is HarborColumns?((Panel)x).Children.OfType<UIElement>():new[]{x}));
        }

        async Task RunGameOperation(InstalledGame game,string action,bool bypass)
        {
            try
            {
                string view=gameAction;
                await ManageSelected(action,bypass);
                var refreshed=gameList.Items.OfType<InstalledGame>().FirstOrDefault(x=>x.Executable.Equals(game.Executable,StringComparison.OrdinalIgnoreCase));
                if(refreshed!=null)OpenGameAction(refreshed,view??"update");else ShowGameLibrary();
            }
            catch(Exception ex){ShowError(ex);}
        }

        Border GameSection(string title,string glyph,string description,out StackPanel body)
        {
            body=Column();
            var heading=SectionHeading(title,glyph);heading.Margin=new Thickness(0,0,0,4);body.Children.Add(heading);
            if(description!=null){var text=MutedText(description);text.Margin=new Thickness(0,0,0,12);body.Children.Add(text);}
            var card=Card(body,new Thickness(16));card.Margin=new Thickness(0,0,0,12);
            return card;
        }

        static string UpdateDescription(InstalledGame game)
        {
            string target=GameUpdateTarget(game),text=target==null?"Install the selected package. This game's INI, loader and OptiPatcher preference are kept.":"A newer version is available: "+target+". Updating keeps this game's INI, loader and OptiPatcher preference.";
            if(IsLarpMoreBetter(game.Executable))text+=" The larp-more-better profile is applied again on every version.";
            else if(IsDarner(game.Executable))text+=" The Darner profile is applied again on every version.";
            else if(UsesPathTracingPackage(ReadGameManifest(game.Folder)))text+=" This game uses a Path Tracing package. Official nightlies can be newer, but they do not include FSR Ray Regeneration.";
            return text;
        }

        void BuildGameOverview(InstalledGame game)
        {
            string issue=GameIssueKind(game);
            if(issue!=null)gameWorkflow.Children.Add(GameIssueBanner(game,issue));
            var columns=Columns(440,2,GameSetupSummary(game));gameWorkflow.Children.Add(columns);
            if(issue=="missing-exe")return;
            StackPanel body;
            var section=GameSection("Update OptiScaler","",UpdateDescription(game),out body);
            body.Children.Add(PackageField(managedPackage));
            FillUpdatePackages(game);
            gameActions.Add(managedPackage);Watch(managedPackage);
            body.Children.Add(MutedText("Close the game before continuing.",13));
            var run=WorkflowButton("Update this game",async()=>await RunGameOperation(game,"update",false),issue==null?"Primary":null);
            run.HorizontalAlignment=HorizontalAlignment.Left;run.Margin=new Thickness(0,12,0,0);
            run.ToolTip="Install the selected package and keep this game's INI, loader and OptiPatcher preference.";
            body.Children.Add(run);
            section.Margin=new Thickness(0);columns.Children.Add(section);
        }

        // A detected problem with its fix, so recovery does not depend on knowing which checkbox to tick.
        FrameworkElement GameIssueBanner(InstalledGame game,string issue)
        {
            string title,detail;
            var tools=new WrapPanel{Margin=new Thickness(0,12,0,0)};
            Func<string,Func<Task>,string,Button> action=(label,run,style)=>{var button=WorkflowButton(label,async()=>await run(),style);return button;};
            switch(issue)
            {
                case "missing-exe":
                    title="Game executable not found";
                    detail="The game may have moved or been uninstalled. Locate its new .exe to keep this game's settings and artwork, or remove the entry.";
                    tools.Children.Add(WorkflowButton("Locate .exe",()=>LocateMissingGame(game),"Primary"));
                    tools.Children.Add(WorkflowButton("Remove entry",()=>ForgetWithConfirmation(game),"Quiet"));
                    break;
                case "missing-manifest":
                    title="Installation record is missing";
                    detail="OptiScaler Tools can't confirm which files it installed here. Repair reinstalls the selected package and restores this game's saved settings.";
                    tools.Children.Add(action("Repair",()=>RunGameOperation(game,"update",true),"Primary"));
                    break;
                case "missing-ini":
                    title="OptiScaler.ini is missing";
                    detail="Repair restores this game's configuration from its saved profile, or from the package defaults when no profile exists.";
                    tools.Children.Add(action("Repair",()=>RunGameOperation(game,"update",true),"Primary"));
                    break;
                case "loader-changed":
                    title="The loader was changed outside OptiScaler Tools";
                    detail="Repair copies a fresh "+ProxyLabel(game.Proxy)+" from the prepared package. Files from other mods are not touched.";
                    tools.Children.Add(action("Repair loader",()=>RunGameOperation(game,"proxy",true),"Primary"));
                    break;
                case "uninstall-modified":
                    title="Some files were modified and kept";
                    detail="Removal skipped managed files that changed after installation. Force removal backs them up first.";
                    tools.Children.Add(action("Force remove",()=>RunGameOperation(game,"uninstall",true),"Destructive"));
                    break;
                default:
                    title="The last operation failed"+(string.IsNullOrWhiteSpace(game.ErrorCode)?"":" ("+game.ErrorCode+")");
                    detail="Close the game and try again. Activity shows what happened.";
                    tools.Children.Add(action("Try again",()=>RunGameOperation(game,"update",false),"Primary"));
                    tools.Children.Add(WorkflowButton("Activity",()=>SelectPage(3),"Quiet"));
                    break;
            }
            var body=Column();
            var heading=SectionHeading(title,"");heading.Margin=new Thickness(0,0,0,4);body.Children.Add(heading);
            body.Children.Add(MutedText(detail));
            body.Children.Add(tools);
            var card=Card(body,new Thickness(16));card.Margin=new Thickness(0,0,0,12);
            card.SetResourceReference(Border.BorderBrushProperty,"Warning");
            AutomationProperties.SetName(card,"Suggested fix: "+title);
            return card;
        }

        void BuildGameInstallation(InstalledGame game,string action)
        {
            var manifest=ReadGameManifest(game.Folder);
            var note=MutedText("Close the game before changing its installation. Each change backs up the files it replaces.");note.Margin=new Thickness(0,0,0,12);gameWorkflow.Children.Add(note);

            StackPanel body;
            var load=GameSection("Load method","","Currently "+ProxyLabel(manifest==null?game.Proxy:manifest.proxy)+". Only files that still match the previous managed installation are removed when it changes.",out body);
            managedProxy.MinWidth=280;managedProxy.HorizontalAlignment=HorizontalAlignment.Left;managedProxy.Margin=new Thickness(0,0,0,8);
            UseCompactCombo(managedProxy,"Load method");
            body.Children.Add(managedProxy);gameActions.Add(managedProxy);Watch(managedProxy);
            var repairLoader=new CheckBox{Content="Repair loader from package if modified or missing",Margin=new Thickness(0,0,0,8),ToolTip="Bypass E_PROXY_CHANGED by sourcing the loader from the prepared package."};
            AutomationProperties.SetName(repairLoader,"Repair loader bypass");body.Children.Add(repairLoader);gameActions.Add(repairLoader);Watch(repairLoader);
            body.Children.Add(WorkflowButton("Apply load method",async()=>{string from=ProxyLabel(manifest==null?game.Proxy:manifest.proxy),to=ProxyLabel(Selected(managedProxy));if(!ConfirmAction("Change load method?",game.Name+" will load OptiScaler through "+to+" instead of "+from+". Files that still match the managed installation are replaced and the originals are backed up. Close the game first.","Change load method"))return;await RunGameOperation(game,"proxy",repairLoader.IsChecked==true);}));
            

            var patcher=GameSection("OptiPatcher","","Status: "+(manifest==null||string.IsNullOrWhiteSpace(manifest.patcher)?"Not recorded":manifest.patcher)+". Checks the official supported-games list for this executable and installs or updates the plugin when supported.",out body);
            body.Children.Add(WorkflowButton("Check and update",async()=>await RunGameOperation(game,"patcher",false)));
            

            var reinstall=GameSection("Reinstall OptiScaler","","Copies the package files again and restores missing ones. This game's INI values, loader and OptiPatcher preference are kept.",out body);
            body.Children.Add(WorkflowButton("Reinstall",async()=>{if(!ConfirmAction("Reinstall OptiScaler?","The package files are copied into "+game.Name+" again and missing ones are restored. The INI values, loader and OptiPatcher preference are kept, and replaced files are backed up. Close the game first.","Reinstall"))return;await RunGameOperation(game,"update",true);}));
            

            var remove=GameSection("Remove OptiScaler","","Restores pre-install originals when available. Modified DLLs and unrelated mods are kept, and the INI is backed up.",out body);
            var force=new CheckBox{Content="Force remove modified managed files (backed up first)",Margin=new Thickness(0,0,0,8),ToolTip="Bypass W_UNINSTALL_MODIFIED by backing up and removing modified managed files."};
            AutomationProperties.SetName(force,"Force remove modified files bypass");body.Children.Add(force);gameActions.Add(force);Watch(force);
            body.Children.Add(WorkflowButton("Remove OptiScaler",async()=>await RunGameOperation(game,"uninstall",force.IsChecked==true),"Destructive"));
            foreach(var card in new[]{load,patcher,reinstall,remove})
                foreach(var button in ((StackPanel)card.Child).Children.OfType<Button>()){button.HorizontalAlignment=HorizontalAlignment.Left;button.Margin=new Thickness(0);}
            gameWorkflow.Children.Add(Columns(420,4,load,patcher,reinstall,remove));
        }

        void ForgetGameEntry(InstalledGame game,bool confirmed)
        {
            if(!confirmed)return;
            ForgetGame(game.Executable);RefreshGames();ShowGameLibrary();status.Text="Removed "+game.Name+" from your games. Its files were not changed.";
        }

        void ForgetWithConfirmation(InstalledGame game)
        {
            ForgetGameEntry(game,ConfirmAction("Forget "+game.Name+"?","The game is removed from your games. Files in its folder, its saved profile and artwork are not changed, and importing it again restores the entry.","Forget game"));
        }

        void BuildGameMore(InstalledGame game)
        {
            var groups=new UniformGrid{Columns=2,HorizontalAlignment=HorizontalAlignment.Left,MinWidth=760};
            groups.Children.Add(ManagementGroup("Appearance","",
                WorkflowButton("Background",()=>OpenArtworkGallery(game,false),"Quiet"),
                WorkflowButton("Game icon",()=>OpenArtworkGallery(game,true),"Quiet"),
                WorkflowButton("Import background",()=>ChooseGameArtwork(game),"Quiet"),
                WorkflowButton("Game name",()=>OpenGameIdentity(game),"Quiet"),
                WorkflowButton("SteamGridDB",()=>OpenArtworkSettings(game),"Quiet")));
            groups.Children.Add(ManagementGroup("Files","",
                WorkflowButton("Open folder",()=>Shell(game.Folder),"Quiet"),
                WorkflowButton("Locate .exe",()=>LocateMissingGame(game),"Quiet"),
                WorkflowButton("Open saved profile",()=>{Directory.CreateDirectory(GameProfileDirectory(game.Executable));Shell(GameProfileDirectory(game.Executable));},"Quiet"),
                WorkflowButton("Edit INI in full editor",()=>OpenGameAction(game,"edit"),"Quiet"),
                WorkflowButton("Forget game (keep files)",()=>ForgetWithConfirmation(game),"Quiet")));
            gameWorkflow.Children.Add(groups);
        }
    }
}
