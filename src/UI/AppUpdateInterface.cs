using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

// App self-update in the window: a card in Settings that is always there, a sidebar action that appears
// only when GitHub has a newer release, and the confirmed download → verify → replace → restart flow.
internal static partial class Program {
    sealed partial class MainWindow {
        Button sidebarAppUpdate;TextBlock sidebarAppUpdateLabel;AppUpdateInfo availableAppUpdate;
        DateTime? appUpdateChecked;Action refreshAppUpdateCard;

        Button BuildAppUpdateButton(){
            var button=MakeButton("Update app",()=>{var pending=InstallAppUpdate();},"SidebarAction");
            button.Content=SidebarItemContent("\uE896","Update app",out sidebarAppUpdateLabel);

            // The only accent-tinted item of the pane, because it appears only when there is something to do.
            button.SetResourceReference(Control.BackgroundProperty,"AccentSoft");button.SetResourceReference(Control.ForegroundProperty,"Accent");
            button.Margin=new Thickness(0,0,0,4);button.Visibility=Visibility.Collapsed;
            AutomationProperties.SetName(button,"Update OptiScaler Tools");
            sidebarAppUpdate=button;return button;
        }

        // Returns a sentence for the caller to show. Automatic checks stay silent on failure; manual ones report it.
        async Task<string> CheckForAppUpdate(bool manual){
            try{
                var info=await CheckAppUpdate();
                availableAppUpdate=info.Newer?info:null;appUpdateChecked=DateTime.Now;ShowAppUpdate();
                return info.Newer?"OptiScaler Tools "+info.Version+" is available. Use Update app in the sidebar.":"OptiScaler Tools "+Normalize(CurrentAppVersion)+" is up to date.";
            }catch(Exception e){
                if(manual)throw;
                try{WriteEvent("INFO","APP_UPDATE_CHECK_SKIPPED","Could not check for a new OptiScaler Tools version: "+DescribeException(e),null);}catch{}
                return null;
            }
        }

        void ShowAppUpdate(){
            if(refreshAppUpdateCard!=null)refreshAppUpdateCard();
            if(sidebarAppUpdate==null)return;
            var info=availableAppUpdate;
            sidebarAppUpdate.Visibility=info==null?Visibility.Collapsed:Visibility.Visible;
            if(info==null)return;
            sidebarAppUpdateLabel.Text="Update to "+info.Version;
            sidebarAppUpdate.ToolTip="OptiScaler Tools "+info.Version+" is available (current "+Normalize(CurrentAppVersion)+"). Download, verify and restart.";
        }

        // Settings card: which version is running, whether a newer one exists, and one button for the next step.
        FrameworkElement BuildAppUpdateCard(Action closeDialog,out Action release){
            var row=new DockPanel();
            var tools=Row();tools.VerticalAlignment=VerticalAlignment.Center;tools.Margin=new Thickness(16,0,0,0);DockPanel.SetDock(tools,Dock.Right);row.Children.Add(tools);
            var notes=LabelledCommand("Release notes","Open the release notes on GitHub","\uE774",()=>Shell(availableAppUpdate!=null&&!string.IsNullOrEmpty(availableAppUpdate.Url)?availableAppUpdate.Url:"https://github.com/"+AppRepository+"/releases"));
            notes.Margin=new Thickness(0,0,8,0);tools.Children.Add(notes);
            var step=new Button{Padding=new Thickness(14,8,14,8)};tools.Children.Add(step);
            var icon=new TextBlock{FontFamily=SidebarIconFont,FontSize=22,Margin=new Thickness(2,0,16,0),VerticalAlignment=VerticalAlignment.Center};row.Children.Add(icon);
            var text=Column();text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);
            text.Children.Add(StrongText("OptiScaler Tools "+Normalize(CurrentAppVersion),16));
            var state=MutedText("",13);AutomationProperties.SetName(state,"App update status");AutomationProperties.SetLiveSetting(state,AutomationLiveSetting.Polite);text.Children.Add(state);
            bool checking=false;string problem=null;
            Action refresh=()=>{
                var info=availableAppUpdate;
                string label=info!=null?"Update to "+info.Version:"Check for updates";
                step.Content=ActionLabel(label);step.Style=(Style)FindResource(info!=null?(object)"Primary":typeof(Button));AutomationProperties.SetName(step,label);step.IsEnabled=!checking&&!busy;
                state.Text=checking?"Checking GitHub\u2026":problem??(info!=null?"Version "+info.Version+" is available. Your games and settings are kept.":appUpdateChecked!=null?"You have the latest version. Checked at "+appUpdateChecked.Value.ToString("HH:mm")+".":"Not checked for updates yet.");
                icon.Text=info!=null?"\uE896":appUpdateChecked!=null&&problem==null?"\uE73E":"\uE895";
                icon.SetResourceReference(TextBlock.ForegroundProperty,info==null&&appUpdateChecked!=null&&problem==null?"Success":"Accent");
            };
            step.Click+=async(s,e)=>{
                if(checking||busy)return;
                if(availableAppUpdate!=null){closeDialog();await InstallAppUpdate();return;}
                checking=true;problem=null;refresh();
                try{await CheckForAppUpdate(true);}catch(Exception ex){problem=DescribeException(ex);}finally{checking=false;refresh();}
            };
            refresh();refreshAppUpdateCard=refresh;
            release=()=>{refreshAppUpdateCard=null;actions.Remove(notes);};
            var card=Card(row,new Thickness(16,12,12,12));card.Margin=new Thickness(0,0,0,12);AutomationProperties.SetName(card,"App updates");return card;
        }

        static string FirstLines(string text,int count){
            if(string.IsNullOrWhiteSpace(text))return null;
            var lines=text.Replace("\r","").Split('\n').Select(x=>x.TrimEnd()).Where(x=>x.Length>0).Take(count+1).ToList();
            return string.Join("\n",lines.Take(count))+(lines.Count>count?"\n…":"");
        }

        async Task InstallAppUpdate(){
            var info=availableAppUpdate;
            if(info==null||busy)return;
            if(!CanDiscard()||!ConfirmLeaveGameSettings())return;
            string notes=FirstLines(info.Notes,8);
            if(!ConfirmAction("Update OptiScaler Tools to "+info.Version+"?",
                "OptiScaler-Tools.exe is downloaded from GitHub release "+info.Tag+", checked against its SHA-256 and version, and the app restarts. Settings, games, packages and backups are kept. The current version stays as OptiScaler-Tools.exe.old until the next start."+(notes==null?"":"\n\n"+notes),
                "Update and restart"))return;
            busy=true;foreach(var control in actions)control.IsEnabled=false;ShowProgress(true);
            string installed=null;Exception failure=null;
            try{
                SetStatus("Downloading OptiScaler Tools "+info.Version+"…",null);
                BeginSession("app-update");
                // Tests never touch the running executable.
                string target=TestMode?System.IO.Path.Combine(Root,"app-update-target","OptiScaler-Tools.exe"):CurrentExecutable;
                installed=await Task.Run(()=>ApplyAppUpdate(info,target));
                EndSession(true,null);
            }catch(Exception e){failure=e;try{EndSession(false,e);}catch{}}
            finally{busy=false;ShowProgress(false);foreach(var control in actions)control.IsEnabled=true;}
            if(failure!=null){
                SetStatus(ErrorCode(failure)+" · "+DescribeException(failure),"error");
                ShowNotice("The update was not installed",DescribeException(failure)+"\n\nThe current version was kept.","error","Code: "+ErrorCode(failure)+"\nLogs: "+LogsRoot,true);
                return;
            }
            if(TestMode){SetStatus("Updated to "+info.Version+".","success");return;}
            Process.Start(new ProcessStartInfo(installed){WorkingDirectory=System.IO.Path.GetDirectoryName(installed),UseShellExecute=true});
            Close();
        }

        internal async Task TestAppUpdateUi(FixtureHandler fixture){
            byte[] self=FixtureAppBinary(System.IO.Path.Combine(Root,"app-update-fixture"),Normalize(CurrentAppVersion));string current="v"+Normalize(CurrentAppVersion);
            Func<string,Release> release=tag=>new Release{tag_name=tag,html_url="https://fixture/release",body="### Changes\n- Fixture change",
                assets=new[]{new Asset{id=7,name=AppAssetName,size=self.Length,digest="sha256:"+Sha256(self),browser_download_url="https://fixture/app-exe"}}};
            fixture.AppExe=self;fixture.AppRelease=null;
            Check(await CheckForAppUpdate(false)==null&&sidebarAppUpdate.Visibility==Visibility.Collapsed,"A failed automatic app update check stays silent and hides the sidebar action");
            fixture.AppRelease=release(current);
            Check((await CheckForAppUpdate(true)).Contains("up to date")&&sidebarAppUpdate.Visibility==Visibility.Collapsed,"A manual check reports that the app is up to date");
            fixture.AppRelease=release("v99.0.0");
            Check((await CheckForAppUpdate(false)).Contains("99.0.0")&&sidebarAppUpdate.Visibility==Visibility.Visible&&sidebarAppUpdateLabel.Text=="Update to 99.0.0"&&AutomationProperties.GetName(sidebarAppUpdate)=="Update OptiScaler Tools",
                "A newer release shows a named Update action in the sidebar");
            confirmAnswer=t=>false;confirmations.Clear();
            await InstallAppUpdate();
            Check(confirmations.Any(x=>x.Contains("99.0.0"))&&!System.IO.Directory.Exists(System.IO.Path.Combine(Root,"app-update-target")),"Updating the app asks first and does nothing when declined");
            confirmAnswer=t=>true;notices.Clear();
            await InstallAppUpdate();
            Check(notices.Contains("The update was not installed")&&!busy&&sidebarAppUpdate.IsEnabled,"A mismatched release executable is refused with a notice and the window stays usable");
            availableAppUpdate=ReadAppRelease(release(current));
            await InstallAppUpdate();
            string target=System.IO.Path.Combine(Root,"app-update-target","OptiScaler-Tools.exe");
            Check(System.IO.File.Exists(target)&&new System.IO.FileInfo(target).Length==self.Length&&status.Text.StartsWith("Updated to"),"A verified release executable is installed from the sidebar action");
            confirmAnswer=null;availableAppUpdate=null;appUpdateChecked=null;ShowAppUpdate();

            // The same flow, always reachable from Settings.
            OpenApplicationSettings();PumpDispatcher();
            try{
                Func<Button> next=()=>VisualChildren<Button>(settingsDialog).First(x=>AutomationProperties.GetName(x)=="Check for updates"||AutomationProperties.GetName(x).StartsWith("Update to "));
                Func<string> shown=()=>VisualChildren<TextBlock>(settingsDialog).First(x=>AutomationProperties.GetName(x)=="App update status").Text;
                Check(AutomationProperties.GetName(next())=="Check for updates"&&shown().StartsWith("Not checked")&&VisualChildren<TextBlock>(settingsDialog).Any(x=>x.Text=="OptiScaler Tools "+Normalize(CurrentAppVersion)),"Settings shows the app version and an update check");
                fixture.AppRelease=release(current);next().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for(int attempt=0;attempt<300&&shown().StartsWith("Checking");attempt++)await Task.Delay(10);
                Check(shown().StartsWith("You have the latest version"),"Settings confirms when the app is up to date");
                fixture.AppRelease=release("v99.0.0");next().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for(int attempt=0;attempt<300&&shown().StartsWith("Checking");attempt++)await Task.Delay(10);
                Check(AutomationProperties.GetName(next())=="Update to 99.0.0"&&shown().Contains("99.0.0 is available")&&next().Style==(Style)FindResource("Primary"),"Settings offers the new version as its primary action");
                string theme=harborPreference;foreach(string mode in new[]{"dark","light"}){harborPreference=mode;ApplyHarborTheme();settingsDialog.UpdateLayout();PumpDispatcher();CaptureVisual((FrameworkElement)settingsDialog.Content,System.IO.Path.Combine(CaptureDir,"app-update-"+mode+".png"));Capture(System.IO.Path.Combine(CaptureDir,"app-update-sidebar-"+mode+".png"));}harborPreference=theme;ApplyHarborTheme();
            }finally{if(settingsDialog!=null)settingsDialog.Close();availableAppUpdate=null;appUpdateChecked=null;ShowAppUpdate();}
        }

        // Operations such as Update all disable the game list; the system template used to paint it solid white.
        internal void TestBusyGameList(){
            gameList.IsEnabled=false;gameList.UpdateLayout();
            var frame=gameList.Template.FindName("Bd",gameList) as Border;var brush=frame==null?null:frame.Background as System.Windows.Media.SolidColorBrush;
            Check(frame!=null&&brush!=null&&brush.Color.A<128&&frame.Opacity<1,"The game list dims instead of turning white while an operation runs");
            gameList.IsEnabled=true;
        }
    }
}
