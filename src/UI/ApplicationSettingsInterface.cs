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
            var dialog=new Window{Owner=this,Title="Application settings",Width=880,Height=620,MinWidth=720,MinHeight=560,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=harborMica?System.Windows.Media.Brushes.Transparent:Token("BgPrimary"),
                Foreground=Token("TextPrimary"),FontFamily=FontFamily,FontSize=14,Resources=Resources};
            System.Windows.Media.TextOptions.SetTextFormattingMode(dialog,System.Windows.Media.TextFormattingMode.Ideal);
            System.Windows.Media.TextOptions.SetTextRenderingMode(dialog,System.Windows.Media.TextRenderingMode.Auto);
            dialog.SourceInitialized+=(s,e)=>ApplyWindowChrome(dialog);
            settingsDialog=dialog;
            var layout=new DockPanel{Background=Token("Transparent")};
            var frame=new Border{Padding=new Thickness(24),Background=Token("BgPrimary"),Child=layout};
            var title=SectionHeading("Settings","\uE713",22);
            var result=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,6,0,0)};
            // App version and a manual GitHub check share the title row, so the dialog does not grow.
            var titleRow=new DockPanel{Margin=new Thickness(0,0,0,12),LastChildFill=true};
            // A text link keeps the title row at the heading's height (the dialog must fit without scrolling).
            var checkApp=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Check for updates")){ToolTip="Check GitHub for a newer OptiScaler Tools release"};
            checkApp.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"TextPrimary");
            AutomationProperties.SetName(checkApp,"Check for OptiScaler Tools updates");
            bool checkingApp=false;
            checkApp.Click+=async(s,e)=>{if(checkingApp)return;checkingApp=true;result.Text="Checking GitHub…";try{result.Text=await CheckForAppUpdate(true);}catch(Exception ex){result.Text=DescribeException(ex);}finally{checkingApp=false;}};
            var appVersion=new TextBlock{FontSize=12.5,VerticalAlignment=VerticalAlignment.Center};
            appVersion.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");
            appVersion.Inlines.Add(new System.Windows.Documents.Run("Version "+Normalize(CurrentAppVersion)+"  ·  "));appVersion.Inlines.Add(checkApp);
            DockPanel.SetDock(appVersion,Dock.Right);
            titleRow.Children.Add(appVersion);titleRow.Children.Add(title);
            DockPanel.SetDock(titleRow,Dock.Top);layout.Children.Add(titleRow);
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
            var appearanceCard=Card(appearance,new Thickness(16));appearanceCard.Margin=new Thickness(0,0,0,12);appearance.Children.Add(themes);preferences.Children.Add(appearanceCard);

            var startup=Column();
            startup.Children.Add(SectionHeading("Startup & downloads","\uE896"));
            // Preferences are saved as soon as they change; there is no separate Save button.
            Action<Action> autosave=change=>{try{change();result.Text="Saved.";}catch(Exception ex){result.Text=DescribeException(ex);}};
            var gui=new CheckBox{Content="Open graphical interface",IsChecked=useGui.IsChecked,Margin=new Thickness(0,8,0,6)};
            var folder=new CheckBox{Content="Open folder on completion",IsChecked=openAfter.IsChecked};
            var checkUpdates=new CheckBox{Content="Check for updates on launch",IsChecked=Settings.Bool("app.check_updates"),
                ToolTip="Checks GitHub for a newer nightly when the window opens and marks games that can be updated."};
            var download=new CheckBox{Content="Download again (next operation)",IsChecked=force.IsChecked,ToolTip="Bypass cached downloads for the next operation. Not saved."};
            gui.Click+=(s,e)=>autosave(()=>{useGui.IsChecked=gui.IsChecked;SavePreferences();});startup.Children.Add(gui);
            folder.Click+=(s,e)=>autosave(()=>{openAfter.IsChecked=folder.IsChecked;SavePreferences();});startup.Children.Add(folder);
            checkUpdates.Click+=(s,e)=>autosave(()=>SaveSettings(new System.Collections.Generic.Dictionary<string,string>{{"app.check_updates",checkUpdates.IsChecked==true?"true":"false"}}));startup.Children.Add(checkUpdates);
            download.Click+=(s,e)=>force.IsChecked=download.IsChecked;startup.Children.Add(download);
            // Package preparation is plumbing: it happens automatically, so it lives here instead of the sidebar.
            string preparedPackage=LatestBuild(),knownNightly=LatestKnownNightly();
            string preparedName=preparedPackage==null?null:Path.GetFileName(preparedPackage);
            var componentRow=new DockPanel{Margin=new Thickness(0,8,0,0)};
            var openComponents=LabelledCommand("Components","Open components","\uE896",()=>{dialog.Close();SelectPage(0);});
            openComponents.Margin=new Thickness(8,0,0,0);openComponents.ToolTip="Prepare, refresh or replace OptiScaler, Streamline and DLSS Enabler manually";
            DockPanel.SetDock(openComponents,Dock.Right);componentRow.Children.Add(openComponents);
            var componentInfo=new TextBlock{FontSize=12.5,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,
                Text="Prepared: "+(preparedName??"none yet")+(preparedName!=null&&knownNightly!=null&&IsNewerNightly(knownNightly,preparedName)?" · newer: "+knownNightly:"")+". Updated automatically when you install or update."};
            componentInfo.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");
            AutomationProperties.SetName(componentInfo,"Component status");componentRow.Children.Add(componentInfo);
            startup.Children.Add(componentRow);
            var startupCard=Card(startup,new Thickness(16));startupCard.Margin=new Thickness(0,0,0,12);preferences.Children.Add(startupCard);

            var artwork=Column();artwork.Children.Add(SectionHeading("SteamGridDB","\uEB9F"));
            var secret=new PasswordBox{Password=ArtworkToken()??"",Padding=new Thickness(8),Margin=new Thickness(0,8,0,0),
                ToolTip="API key · encrypted for this Windows account"};
            AutomationProperties.SetName(secret,"SteamGridDB API key");artwork.Children.Add(secret);
            var plain=new TextBox{Visibility=Visibility.Collapsed};
            AutomationProperties.SetName(plain,"Visible SteamGridDB API key");artwork.Children.Add(plain);
            var reveal=new CheckBox{Content="Show API key"};artwork.Children.Add(reveal);
            reveal.Checked+=(s,e)=>{plain.Text=secret.Password;plain.Visibility=Visibility.Visible;secret.Visibility=Visibility.Collapsed;};
            reveal.Unchecked+=(s,e)=>{secret.Password=plain.Text;plain.Clear();plain.Visibility=Visibility.Collapsed;secret.Visibility=Visibility.Visible;};
            // The key is saved when the field loses focus or the dialog closes. An empty field keeps the stored key.
            string savedKey=ArtworkToken()??"";
            Action persistKey=()=>{
                string value=(reveal.IsChecked==true?plain.Text:secret.Password).Trim();
                if(value.Length==0||value==savedKey)return;
                try{SaveArtworkToken(value);savedKey=value;artworkAttempts.Clear();result.Text="API key saved.";}
                catch(Exception ex){result.Text=DescribeException(ex);}
            };
            secret.LostFocus+=(s,e)=>persistKey();plain.LostFocus+=(s,e)=>persistKey();
            var artworkActions=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            var account=new Button{Content=ActionLabel("Get key"),Style=(Style)FindResource("Quiet"),Padding=new Thickness(8,7,8,7)};
            account.Click+=(s,e)=>Shell("https://www.steamgriddb.com/profile/preferences");
            artworkActions.Children.Add(account);artwork.Children.Add(artworkActions);
            var artworkCard=Card(artwork,new Thickness(16));artworkCard.Margin=new Thickness(0,0,0,12);integrations.Children.Add(artworkCard);

            var advanced=Column();advanced.Children.Add(SectionHeading("Advanced","\uE713"));
            var tools=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            var openToml=LabelledCommand("Settings file","Open settings file","\uE8A5",()=>{string toml=Path.Combine(AppRoot,"OptiScaler-Tools.toml");if(!File.Exists(toml)){Settings.FilePath=toml;Settings.Save();}Shell(toml);});
            var clear=LabelledCommand("Clear Streamline","Clear Streamline cache","\uE74D",async()=>{if(busy)return;
                // Unlike the storage actions above, this removed downloaded files without asking.
                if(!ConfirmAction("Clear Streamline cache?","The downloaded Streamline SDK files are deleted. Prepared packages and game installations are kept, and the next Prepare or Update downloads Streamline again.","Clear Streamline",true))return;
                dialog.Close();SelectPage(3);await Execute("clear");});
            var logsLink=LabelledCommand("Activity logs","View activity logs","\uE9D9",()=>{dialog.Close();SelectPage(3);});
            tools.Children.Add(openToml);tools.Children.Add(clear);tools.Children.Add(logsLink);advanced.Children.Add(tools);
            var advancedCard=Card(advanced,new Thickness(16));advancedCard.Margin=new Thickness(0,0,0,12);integrations.Children.Add(advancedCard);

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
            var storageCard=Card(storage,new Thickness(16));storageCard.Margin=new Thickness(0);
            body.Children.Add(storageCard);

            // Measuring walks every package and backup (about 1 s on a real profile), so it runs off the UI thread.
            // Only the newest measurement is shown, and nothing is written once the dialog has closed.
            int storageMeasure=0;bool settingsOpen=true;
            // The result is handed back through the dialog's Dispatcher: the dialog can be opened where no WPF
            // synchronization context exists (tests, startup), and an await would then resume on a pool thread.
            Action refreshStorage=()=>{
                int ticket=++storageMeasure;
                string protectedIni=dirty.Count>0?editedIni:null;
                storageInfo.Text="Measuring storage…";
                Task.Run(()=>{
                    string text;
                    try{
                        var stats=MeasureStorageTracked(protectedIni,"settings");
                        text="Total: "+FormatBytes(stats.TotalBytes)+"  ·  Cache: "+FormatBytes(stats.CacheBytes)+"  ·  Old files: "+FormatBytes(stats.OldFilesBytes)+(stats.PathTracingPackages>0?"  ·  Unused Path Tracing: "+FormatBytes(stats.PathTracingBytes):"")+"  ·  Reclaimable: "+FormatBytes(stats.ReclaimableBytes);
                    }catch(Exception ex){text="Storage could not be measured: "+DescribeException(ex);}
                    if(storageInfo.Dispatcher.HasShutdownStarted)return;
                    storageInfo.Dispatcher.BeginInvoke(new Action(()=>{if(settingsOpen&&ticket==storageMeasure)storageInfo.Text=text;}));
                });
            };
            refreshStorage();

            Func<string,string,string,Func<string,StorageCleanResult>,Task> runStorageAction=async(actionName,confirmTitle,confirmText,work)=>{
                if(busy)return;
                if(!TestMode && confirmText!=null && !ConfirmAction(confirmTitle+"?",confirmText,confirmTitle,actionName=="old"))return;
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
                    if(latest!=null)FillInstallPackages(SelectedPackage());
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
                "Remove all non-essential files (cache, old nightlies, old logs, unreferenced artwork/backup objects, Path Tracing packages no game uses) and deduplicate identical package DLLs?\n\nThe latest package, the newest Path Tracing package and any installed in a game, game profiles, credentials and active rollback backups are kept.",
                protectedIni=>OptimizeStorage(protectedIni));

            clear.IsEnabled=!busy;
            optimizeButton.IsEnabled=clearCacheButton.IsEnabled=deleteOldButton.IsEnabled=!busy;
            actions.Add(optimizeButton);actions.Add(clearCacheButton);actions.Add(deleteOldButton);
            dialog.Closing+=(s,e)=>persistKey();
            dialog.Closed+=(s,e)=>{
                settingsOpen=false;
                if(harborThemePicker!=null)harborThemePicker.SelectionChanged-=syncFromSidebar;
                plain.Clear();secret.Clear();settingsDialog=null;
                foreach(var action in new[]{openToml,clear,logsLink,optimizeButton,clearCacheButton,deleteOldButton})actions.Remove(action);
            };
            AnimateDialog(dialog,layout);dialog.Show();
        }
    }
}
