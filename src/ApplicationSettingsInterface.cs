using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        ComboBox harborThemePicker;
        Window settingsDialog;

        void OpenApplicationSettings()
        {
            if(settingsDialog!=null){settingsDialog.Activate();return;}
            var dialog=new Window{Owner=this,Title="Application settings",Width=780,Height=580,MinWidth=660,MinHeight=560,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=harborMica?System.Windows.Media.Brushes.Transparent:Token("BgPrimary"),
                Foreground=Token("TextPrimary"),FontFamily=FontFamily,FontSize=14,Resources=Resources};
            System.Windows.Media.TextOptions.SetTextFormattingMode(dialog,System.Windows.Media.TextFormattingMode.Ideal);
            System.Windows.Media.TextOptions.SetTextRenderingMode(dialog,System.Windows.Media.TextRenderingMode.Auto);
            dialog.SourceInitialized+=(s,e)=>ApplyWindowChrome(dialog);
            settingsDialog=dialog;
            var layout=new DockPanel{Background=Token("Transparent")};
            var frame=new Border{Padding=new Thickness(20),Background=Token("BgPrimary"),Child=layout};
            var title=SectionHeading("Settings","\uE713",22);title.Margin=new Thickness(0,0,0,12);
            DockPanel.SetDock(title,Dock.Top);layout.Children.Add(title);
            var result=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,6,0,0)};
            DockPanel.SetDock(result,Dock.Bottom);layout.Children.Add(result);
            var body=Column();
            var columns=new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            var preferences=Column();preferences.Margin=new Thickness(0,0,6,0);
            var integrations=Column();integrations.Margin=new Thickness(6,0,0,0);
            columns.Children.Add(preferences);Grid.SetColumn(integrations,1);columns.Children.Add(integrations);
            body.Children.Add(columns);
            layout.Children.Add(Scroll(body));dialog.Content=frame;

            var appearance=Column();
            appearance.Children.Add(SectionHeading("Appearance","\uE771"));
            var themes=new ComboBox{Margin=new Thickness(0,8,0,0),ItemsSource=new[]{"System","Dark","Light"},
                SelectedIndex=harborPreference=="dark"?1:harborPreference=="light"?2:0};
            UseCompactCombo(themes,"Application theme");
            SelectionChangedEventHandler syncFromSidebar=(s,e)=>{if(themes.SelectedIndex!=harborThemePicker.SelectedIndex)themes.SelectedIndex=harborThemePicker.SelectedIndex;};
            if(harborThemePicker!=null)harborThemePicker.SelectionChanged+=syncFromSidebar;
            themes.SelectionChanged+=(s,e)=>{if(harborThemePicker!=null&&harborThemePicker.SelectedIndex!=themes.SelectedIndex)harborThemePicker.SelectedIndex=themes.SelectedIndex;};
            var appearanceCard=Card(appearance,new Thickness(12));appearanceCard.Margin=new Thickness(0,0,0,12);appearance.Children.Add(themes);preferences.Children.Add(appearanceCard);

            var startup=Column();
            startup.Children.Add(SectionHeading("Startup & downloads","\uE896"));
            var gui=new CheckBox{Content="Open graphical interface",IsChecked=useGui.IsChecked,Margin=new Thickness(0,6,0,0)};
            var folder=new CheckBox{Content="Open folder on completion",IsChecked=openAfter.IsChecked};
            var download=new CheckBox{Content="Download again",IsChecked=force.IsChecked,ToolTip="Bypass cached downloads for the next operation."};
            gui.Click+=(s,e)=>useGui.IsChecked=gui.IsChecked;startup.Children.Add(gui);
            folder.Click+=(s,e)=>openAfter.IsChecked=folder.IsChecked;startup.Children.Add(folder);
            download.Click+=(s,e)=>force.IsChecked=download.IsChecked;startup.Children.Add(download);
            var savePreferences=new Button{Content=ActionLabel("Save preferences"),Padding=new Thickness(10,7,10,7),
                Margin=new Thickness(0,8,0,0),HorizontalAlignment=HorizontalAlignment.Left};
            savePreferences.Click+=(s,e)=>{try{SavePreferences();result.Text="Preferences saved.";}catch(Exception ex){result.Text=DescribeException(ex);}};
            var startupCard=Card(startup,new Thickness(12));startupCard.Margin=new Thickness(0,0,0,12);startup.Children.Add(savePreferences);preferences.Children.Add(startupCard);

            var artwork=Column();artwork.Children.Add(SectionHeading("SteamGridDB","\uEB9F"));
            var secret=new PasswordBox{Password=ArtworkToken()??"",Padding=new Thickness(8),Margin=new Thickness(0,8,0,0),
                ToolTip="API key · encrypted for this Windows account"};
            AutomationProperties.SetName(secret,"SteamGridDB API key");artwork.Children.Add(secret);
            var plain=new TextBox{Visibility=Visibility.Collapsed};
            AutomationProperties.SetName(plain,"Visible SteamGridDB API key");artwork.Children.Add(plain);
            var reveal=new CheckBox{Content="Show API key"};artwork.Children.Add(reveal);
            reveal.Checked+=(s,e)=>{plain.Text=secret.Password;plain.Visibility=Visibility.Visible;secret.Visibility=Visibility.Collapsed;};
            reveal.Unchecked+=(s,e)=>{secret.Password=plain.Text;plain.Clear();plain.Visibility=Visibility.Collapsed;secret.Visibility=Visibility.Visible;};
            var artworkActions=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            var save=new Button{Content=ActionLabel("Save key"),Padding=new Thickness(10,7,10,7),Margin=new Thickness(0,0,6,0)};
            save.Click+=(s,e)=>{try{SaveArtworkToken(reveal.IsChecked==true?plain.Text:secret.Password);artworkAttempts.Clear();result.Text="API key saved.";}catch(Exception ex){result.Text=DescribeException(ex);}};
            var account=new Button{Content=ActionLabel("Get key"),Style=(Style)FindResource("Quiet"),Padding=new Thickness(8,7,8,7)};
            account.Click+=(s,e)=>Shell("https://www.steamgriddb.com/profile/preferences");
            artworkActions.Children.Add(save);artworkActions.Children.Add(account);artwork.Children.Add(artworkActions);
            var artworkCard=Card(artwork,new Thickness(12));artworkCard.Margin=new Thickness(0,0,0,12);integrations.Children.Add(artworkCard);

            var advanced=Column();advanced.Children.Add(SectionHeading("Advanced","\uE713"));
            var tools=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            var openToml=IconCommand("Open settings file","\uE8A5",()=>{string toml=Path.Combine(AppRoot,"OptiScaler-Tools.toml");if(!File.Exists(toml)){Settings.FilePath=toml;Settings.Save();}Shell(toml);});
            var clear=IconCommand("Clear Streamline cache","\uE74D",async()=>{if(busy)return;dialog.Close();SelectPage(3);await Execute("clear");});
            var logsLink=IconCommand("View activity logs","\uE9D9",()=>{dialog.Close();SelectPage(3);});
            tools.Children.Add(openToml);tools.Children.Add(clear);tools.Children.Add(logsLink);advanced.Children.Add(tools);
            var advancedCard=Card(advanced,new Thickness(12));advancedCard.Margin=new Thickness(0,0,0,12);integrations.Children.Add(advancedCard);

            var storage=Column();
            storage.Children.Add(SectionHeading("Storage","\uEDA2"));
            var storageInfo=new TextBlock{FontSize=12.5,Foreground=Token("TextMuted"),Margin=new Thickness(0,6,0,10),TextWrapping=TextWrapping.Wrap};
            Typography.SetNumeralAlignment(storageInfo,FontNumeralAlignment.Tabular);
            storage.Children.Add(storageInfo);
            var storageActions=new WrapPanel();
            var optimizeButton=new Button{Content=ActionLabel("Optimize"),Style=(Style)FindResource("Primary"),Padding=new Thickness(14,7,14,7),Margin=new Thickness(0,0,8,0),
                ToolTip="Remove cache, old packages, old logs, unreferenced files and deduplicate package DLLs. Keeps the latest package, profiles, credentials and rollback backups."};
            AutomationProperties.SetName(optimizeButton,"Optimize storage");
            var clearCacheButton=new Button{Content=ActionLabel("Clear cache"),Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,0,8,0),
                ToolTip="Remove downloaded archives, artwork preview thumbnails and temporary cache files."};
            AutomationProperties.SetName(clearCacheButton,"Clear cache");
            var deleteOldButton=new Button{Content=ActionLabel("Delete old files"),Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,0,0,0),
                ToolTip="Remove superseded prepared nightlies (keeping the latest) and old activity logs."};
            AutomationProperties.SetName(deleteOldButton,"Delete old files");
            storageActions.Children.Add(optimizeButton);storageActions.Children.Add(clearCacheButton);storageActions.Children.Add(deleteOldButton);
            storage.Children.Add(storageActions);
            var storageCard=Card(storage,new Thickness(12));storageCard.Margin=new Thickness(0);
            body.Children.Add(storageCard);

            Action refreshStorage=()=>{
                string protectedIni=dirty.Count>0?editedIni:null;
                var stats=MeasureStorage(protectedIni);
                storageInfo.Text="Total: "+FormatBytes(stats.TotalBytes)+"  ·  Cache: "+FormatBytes(stats.CacheBytes)+"  ·  Old files: "+FormatBytes(stats.OldFilesBytes)+"  ·  Reclaimable: "+FormatBytes(stats.ReclaimableBytes);
            };
            refreshStorage();

            Func<string,string,string,Func<string,StorageCleanResult>,Task> runStorageAction=async(actionName,confirmTitle,confirmText,work)=>{
                if(busy)return;
                if(!TestMode && confirmText!=null && MessageBox.Show(dialog,confirmText,confirmTitle,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                string protectedIni=dirty.Count>0?editedIni:null;
                busy=true;foreach(var control in actions)control.IsEnabled=false;
                optimizeButton.IsEnabled=clearCacheButton.IsEnabled=deleteOldButton.IsEnabled=false;
                result.Text="Cleaning storage…";
                try{
                    StorageCleanResult cleaned=await Task.Run(()=>{
                        using(var gate=AcquireLock()){
                            BeginSession("storage-"+actionName);
                            try{
                                var r=work(protectedIni);
                                EndSession(true,null);
                                return r;
                            }catch(Exception ex){
                                EndSession(false,ex);
                                throw;
                            }
                        }
                    });
                    string summary=cleaned.BytesFreed>0 || cleaned.FilesRemoved>0 || cleaned.FilesDeduplicated>0
                        ? "Freed "+FormatBytes(cleaned.BytesFreed)+" ("+cleaned.FilesRemoved+" files removed"+(cleaned.FilesDeduplicated>0?", "+cleaned.FilesDeduplicated+" deduplicated":"")+")."
                        : "Storage is already clean.";
                    result.Text=summary;status.Text=summary;
                    RefreshState();
                    string latest=LatestBuild();
                    if(latest!=null)FillInstallPackages(latest);
                    if(iniTarget.SelectedIndex==0){
                        if(string.IsNullOrEmpty(editedIni)||!File.Exists(editedIni)){
                            if(latest!=null){RefreshIniSubjects(Path.Combine(latest,"OptiScaler.ini"));LoadPackageIni(false);}
                        }else RefreshIniSubjects(editedIni);
                    }
                    RefreshLogs();
                    refreshStorage();
                }catch(Exception ex){
                    result.Text=DescribeException(ex);
                }finally{
                    busy=false;foreach(var control in actions)control.IsEnabled=true;
                    optimizeButton.IsEnabled=clearCacheButton.IsEnabled=deleteOldButton.IsEnabled=true;
                }
            };

            clearCacheButton.Click+=async(s,e)=>await runStorageAction("cache",null,null,_=>ClearAppCache());
            deleteOldButton.Click+=async(s,e)=>await runStorageAction("old","Delete old files",
                "Delete older prepared nightlies (keeping the latest) and old activity logs?\n\nYour game installations, INI files, profiles and rollback backups are kept.",
                protectedIni=>RemoveOldFiles(5,protectedIni));
            optimizeButton.Click+=async(s,e)=>await runStorageAction("optimize","Optimize storage",
                "Remove all non-essential files (cache, old nightlies, old logs, unreferenced artwork/backup objects) and deduplicate identical package DLLs?\n\nThe latest package, Path Tracing builds, game profiles, credentials and active rollback backups are kept.",
                protectedIni=>OptimizeStorage(protectedIni));

            clear.IsEnabled=!busy;
            optimizeButton.IsEnabled=clearCacheButton.IsEnabled=deleteOldButton.IsEnabled=!busy;
            actions.Add(optimizeButton);actions.Add(clearCacheButton);actions.Add(deleteOldButton);
            dialog.Closed+=(s,e)=>{
                if(harborThemePicker!=null)harborThemePicker.SelectionChanged-=syncFromSidebar;
                plain.Clear();secret.Clear();settingsDialog=null;
                foreach(var action in new[]{openToml,clear,logsLink,optimizeButton,clearCacheButton,deleteOldButton})actions.Remove(action);
            };
            dialog.Show();
        }
    }
}
