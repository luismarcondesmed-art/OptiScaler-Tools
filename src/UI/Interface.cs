using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using WPath=System.Windows.Shapes.Path;
using FilePath=System.IO.Path;

internal static partial class Program
{
    sealed class UiLogRow {public string Time {get;set;}public string Level {get;set;}public string Code {get;set;}public string Message {get;set;}}
    sealed partial class MainWindow : Window
    {
        readonly Grid canvas=new Grid(),host=new Grid();
        readonly List<FrameworkElement> pages=new List<FrameworkElement>();
        readonly List<RadioButton> navigation=new List<RadioButton>();
        readonly List<Control> actions=new List<Control>();
        readonly TextBlock status=new TextBlock(),packageVersion=new TextBlock(),streamVersion=new TextBlock(),enablerVersion=new TextBlock(),changes=new TextBlock(),emptyLog=new TextBlock();
        readonly TextBox gamePath=new TextBox(),activity=new TextBox(),search=new TextBox();
        readonly ComboBox packages=new ComboBox(),proxies=new ComboBox(),spoof=new ComboBox(),iniTarget=new ComboBox(),logFiles=new ComboBox(),levels=new ComboBox();
        readonly CheckBox force=new CheckBox(),openAfter=new CheckBox(),useGui=new CheckBox(),patcher=new CheckBox();
        readonly DataGrid logs=new DataGrid();readonly ProgressBar progress=new ProgressBar();
        bool notesLoading;Button refreshNotes,loadLogSession;readonly TextBlock notesStatus=new TextBlock();
        readonly TextBox gameSearch=new TextBox(); readonly ComboBox managedProxy=new ComboBox(),managedPackage=new ComboBox(); readonly List<Control> gameActions=new List<Control>();
        readonly Grid gameHero=new Grid();readonly List<Control> heroActions=new List<Control>();
        readonly ListBox gameList=new ListBox();readonly Grid gameViews=new Grid();readonly StackPanel gameWorkflow=new StackPanel();UIElement libraryHome;string gameAction;readonly TextBlock gameCount=new TextBlock(),gameDetails=new TextBlock();Button updateAll;MenuItem removeMissing;Border contentLayer;
        readonly Dictionary<string,ComboBox> editors=new Dictionary<string,ComboBox>();
        readonly Dictionary<string,string> rawValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,TextBox> rawEditors=new Dictionary<string,TextBox>(StringComparer.OrdinalIgnoreCase);
        readonly TextBox iniSearch=new TextBox();readonly ComboBox iniSection=new ComboBox();readonly TextBlock iniCount=new TextBlock();
        readonly HarborColumns allRows=new HarborColumns{MinColumn=520,MaxColumn=900,MaxColumns=4};readonly HarborColumns quickSettings=new HarborColumns{MinColumn=380,MaxColumns=4};readonly DockPanel allSettings=new DockPanel();
        List<IniDocument.Entry> iniEntries=new List<IniDocument.Entry>();
        readonly HashSet<string> dirty=new HashSet<string>();readonly List<UiLogRow> logRows=new List<UiLogRow>();
        readonly ObservableCollection<UiLogRow> visibleRows=new ObservableCollection<UiLogRow>();
        Button update,openLatest,updateEnabler,openEnablerFolder,install,saveIni;bool busy,loadingIni,refreshing;string editedIni;int pageIndex,currentIniTarget;
        internal MainWindow() {
            Title="OptiScaler Tools";Width=1440;Height=900;MinWidth=1024;MinHeight=700;
            using(var appIcon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Program).Assembly.Location))if(appIcon!=null)Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Token("BgPrimary");
            FontFamily=AppUiFont;FontSize=14;Foreground=Token("TextPrimary");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Auto);
            using(var theme=typeof(Program).Assembly.GetManifestResourceStream("Theme.xaml"))Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(theme));
            InitializeMotion();
            canvas.ColumnDefinitions.Add(new ColumnDefinition());canvas.RowDefinitions.Add(new RowDefinition{Height=new GridLength(80)});canvas.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});Content=canvas;
            BuildTopBar();
            var right=new Grid();right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});right.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            // The content is one opaque layer with a rounded corner on top of the window material, as in Windows 11 apps.
            // Being opaque, it can also ask for ClearType, which WPF turns off for windows with a transparent background.
            var layers=new Grid();layers.Children.Add(contentBackdrop);layers.Children.Add(right);
            contentBackdrop.SizeChanged+=(s,e)=>{contentBackdrop.Clip=new RectangleGeometry(new Rect(0,0,contentBackdrop.ActualWidth+40,contentBackdrop.ActualHeight+40),contentLayer.CornerRadius.TopLeft,contentLayer.CornerRadius.TopLeft);PlaceOverArtwork();};
            contentLayer=new Border{Child=layers,CornerRadius=new CornerRadius(10,0,0,0),BorderThickness=new Thickness(1,1,0,0)};
            contentLayer.SetResourceReference(Border.BackgroundProperty,"BgPrimary");contentLayer.SetResourceReference(Border.BorderBrushProperty,"BorderSubtle");RenderOptions.SetClearTypeHint(contentLayer,ClearTypeHint.Enabled);
            Grid.SetRow(contentLayer,1);Grid.SetColumn(contentLayer,1);canvas.Children.Add(contentLayer);
            right.Children.Add(host);host.SizeChanged+=(s,e)=>ArrangeForSize();
            var footer=new Grid{Margin=new Thickness(24,0,24,16)};footer.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});footer.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            progress.IsIndeterminate=true;progress.Visibility=Visibility.Hidden;progress.Margin=new Thickness(0,0,0,8);System.Windows.Automation.AutomationProperties.SetName(progress,"Operation in progress");footer.Children.Add(progress);
            status.Text="";status.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");status.FontSize=14;status.TextTrimming=TextTrimming.CharacterEllipsis;
            statusGlyph.FontFamily=IconFont;statusGlyph.FontSize=14;statusGlyph.Margin=new Thickness(0,1,8,0);statusGlyph.VerticalAlignment=VerticalAlignment.Center;statusGlyph.Visibility=Visibility.Collapsed;
            var statusLine=new DockPanel();statusLine.Children.Add(statusGlyph);statusLine.Children.Add(status);Grid.SetRow(statusLine,1);footer.Children.Add(statusLine);
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock)).AddValueChanged(status,(s,e)=>{if(!settingStatus)ApplyStatusKind(null);});Grid.SetRow(footer,1);right.Children.Add(footer);
            BuildUpdatePage();BuildInstallPage();BuildEditorPage();BuildLogsPage();BuildLibraryPage();BuildChangelogPage();SelectPage(4);
            ConfigureKeyboard();LogReceived=Receive;
            SourceInitialized+=(s,e)=>InitializeHarborTheme();
            StartUsageMonitor();
            Loaded+=async(s,e)=>{try{
                // The constructor already showed the saved library; scanning for new games runs off the UI thread so the
                // window renders first, then the lists refresh with what the scan found.
                using(UsageTimer("startup","library-scan"))await Task.Run(()=>{using(var gate=AcquireLock()){Organize();DiscoverGames();RepairAdaptedGames();}});
                if(Dispatcher.HasShutdownStarted)return;using(UsageTimer("startup","refresh-state"))RefreshState();using(UsageTimer("startup","ini-load"))LoadPackageIni(false);Append("Ready.");if(!TestMode&&Settings.Bool("app.check_updates")){await LoadLatestNotes();await CheckForAppUpdate(false);}else if(!TestMode)notesStatus.Text="Automatic update check is off. Use Check now.";}catch(Exception ex){ShowError(ex);}};
            Closing+=(s,e)=>{if(busy){e.Cancel=true;status.Text="Please wait for the current operation to finish.";}else if(!CanDiscard()||!ConfirmLeaveGameSettings())e.Cancel=true;};
            Closed+=(s,e)=>{LogReceived=null;StopUsageMonitor();};
            RefreshState();
        }
        static SolidColorBrush Brush(string color){return HarborBrush(color);}
        TextBlock Text(string value,double size=14,string color=null){double resolved=size<=12?12:size<=13?13:size<=14?14:size;return new TextBlock{Text=value,FontSize=resolved,Foreground=Brush(color??"#ECECEC"),TextWrapping=TextWrapping.Wrap};}
        StackPanel Column(){return new StackPanel{Orientation=Orientation.Vertical};}
        StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
        Border Card(UIElement child,Thickness? padding=null){return new Border{Background=Token("BgSurface"),BorderBrush=Token("BorderSubtle"),BorderThickness=new Thickness(1),CornerRadius=(CornerRadius)FindResource("RadiusLg"),Padding=padding??new Thickness(16),Margin=new Thickness(0,0,0,12),Child=child};}
        Button MakeButton(string label,Action click,string style=null){var b=new Button{Content=ActionLabel(label),ToolTip=label,Margin=new Thickness(0,0,8,0)};if(style!=null)b.Style=(Style)FindResource(style);b.Click+=(s,e)=>{try{click();}catch(Exception ex){ShowError(ex);}};actions.Add(b);return b;}
        void Watch(Control control){actions.Add(control);}
        Grid Page(string title,string subtitle){
            var page=new Grid{Margin=new Thickness(24,16,24,12),Visibility=Visibility.Collapsed};
            page.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            page.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            var heading=SectionHeading(title,PageGlyphs[pages.Count],24);
            var titles=Column();titles.Margin=new Thickness(0,0,0,16);titles.Children.Add(heading);
            var caption=MutedText(subtitle,14);caption.Margin=new Thickness(32,2,0,0);titles.Children.Add(caption);pageSubtitles.Add(caption);
            heading.ToolTip=subtitle;
            page.Children.Add(titles);pages.Add(page);host.Children.Add(page);return page;
        }
        void AddBody(Grid page,UIElement body){Grid.SetRow(body,1);page.Children.Add(body);}
        ScrollViewer Scroll(UIElement body){return new ScrollViewer{Content=body,Style=(Style)FindResource("PageScroll"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,-12,0),Padding=new Thickness(0,0,12,0)};}
        void SelectPage(int index){if(index>=pages.Count)return;bool changed=index!=pageIndex;pageIndex=index;for(int i=0;i<pages.Count;i++)pages[i].Visibility=i==index?Visibility.Visible:Visibility.Collapsed;if(navigation[index].IsChecked!=true)navigation[index].IsChecked=true;if(index==3)RenderLogs();if(index==ChangelogPage)RenderChangelog();if(index==4&&gameAction!=null)ShowGameLibrary();UpdateContentBackdrop();TrackPage();
            // The library only fades: its artwork is placed from on-screen positions, which a moving page would shift.
            if(changed&&IsLoaded){if(index==4)Motion.Fade(pages[4],Motion.Normal);else Motion.Enter(pages[index]);}
        }
        Button WorkflowButton(string label,Action click,string style=null){var button=MakeButton(label,click,style);button.Margin=new Thickness(0,0,8,12);gameActions.Add(button);return button;}
        void RefreshGameSelection(){
            var game=gameList.SelectedItem as InstalledGame;foreach(var control in gameActions)control.IsEnabled=!busy&&game!=null;
            RenderGameHero(game);if(game!=null){AutoGameTitle(game);AutoGameArtwork(game);}UpdateGameSettingsState();if(game==null){gameDetails.Text="Select a game to manage its installation. Double-click a game to open Manage game.";return;}
            var manifest=ReadGameManifest(game.Folder);SetChoice(managedProxy,game.Proxy);
            gameDetails.Text=game.Name+"  |  "+game.Status+"\n"+game.Executable+"\nOptiPatcher: "+(manifest==null?"Unknown":manifest.patcher??"Not recorded")+"  |  Last result: "+(game.ErrorCode??"OK")+"\nUpdated: "+(game.UpdatedUtc??"Not recorded");
        }
        void LocateMissingGame(InstalledGame game){
            if(busy||game==null)return;
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Game executable (*.exe)|*.exe",CheckFileExists=true,Title="Locate moved game executable for "+game.Name};
            if(dialog.ShowDialog(this)!=true)return;
            RelocateGame(game.Executable,dialog.FileName);
            heroSignature=null;RefreshGames();
            var relocated=gameList.Items.OfType<InstalledGame>().FirstOrDefault(x=>SameExecutable(x.Executable,dialog.FileName));
            if(relocated!=null)gameList.SelectedItem=relocated;
            status.Text="Updated game location. Use Repair / Reinstall if OptiScaler needs to be reinstalled.";
        }
        async Task ManageSelected(string action,bool? forceBypass=null){
            if(busy)return;var game=SelectedGame();string proxy=Selected(managedProxy);
            bool bypass=forceBypass??false;
            var packageChoice=managedPackage.SelectedItem as Choice;string requestedPackage=gameAction=="update"&&packageChoice!=null?packageChoice.Value:null;
            if(!CanDiscard())return;
            bool folderExists=Directory.Exists(game.Folder);
            string uninstallPrompt=folderExists
                ?(bypass?"Force-remove managed OptiScaler files from "+game.Name+"?\n\nModified managed files will be backed up in the uninstall backup folder before removal."
                        :"Remove managed OptiScaler files from "+game.Name+"?\n\nClose the game first. Pre-install originals are restored when available. Modified DLLs and unrelated mods are kept. The edited INI is backed up.")
                :"This game's folder is no longer on disk:\n"+game.Folder+"\n\nRemove "+game.Name+" from your games?";
            if(action=="uninstall"&&!ConfirmAction(folderExists?(bypass?"Force remove OptiScaler?":"Remove OptiScaler?"):"Remove missing game?",uninstallPrompt,folderExists?(bypass?"Force remove":"Remove OptiScaler"):"Remove entry",true))return;
            busy=true;foreach(var control in actions)control.IsEnabled=false;RefreshGameSelection();ShowProgress(true);NoOpen=true;NoPause=true;Force=false;
            bool retryWithBypass=false;
            try{BeginSession("game-"+action);await Task.Run(async()=>{
                if(action=="update")await UpdateOneGame(game.Executable,requestedPackage:requestedPackage,forceReinstall:bypass);
                else if(action=="patcher")using(var gate=AcquireLock())await RefreshGamePatcher(game.Executable);
                else using(var gate=AcquireLock()){if(action=="proxy")ChangeGameProxy(game.Executable,proxy,bypass);else UninstallGame(game.Executable,bypass);}
            });EndSession(true,null);SetStatus(SessionWarning?"Completed with warnings. See Activity.":action=="uninstall"?(folderExists?"OptiScaler removed. Backup retained.":"Removed missing game from Installed games."):"Game installation updated.",SessionWarning?"warning":"success");
                if(action=="uninstall"&&editedIni!=null&&editedIni.Equals(FilePath.Combine(game.Folder,"OptiScaler.ini"),StringComparison.OrdinalIgnoreCase)){ClearIniSelection();}
                if(action=="uninstall"&&!TestMode&&!bypass&&ReadLibrary().games.Any(x=>SameExecutable(x.Executable,game.Executable)&&x.ErrorCode=="W_UNINSTALL_MODIFIED")){
                    if(ConfirmAction("Force-remove modified files?","Some managed files in "+game.Name+" were changed outside OptiScaler Tools, so they were kept (W_UNINSTALL_MODIFIED).\n\nForce-remove them now? A backup copy of each file is saved first.","Force remove",true))retryWithBypass=true;
                }
            }catch(Exception ex){
                RecordGameResult(game.Executable,"Failed",ErrorCode(ex));EndSession(false,ex);
                string code=ErrorCode(ex);
                if(!TestMode&&!bypass&&action=="update"&&(code=="E_GAME_IDENTITY"||code=="E_INI_PATH"||code=="E_PROXY_CONFLICT")){
                    if(ConfirmAction("Repair "+game.Name+"?",DescribeException(ex)+"\n\nRepair and reinstall it with the selected package and the saved profile settings? ("+code+")","Repair and reinstall"))retryWithBypass=true;
                    else ShowError(ex);
                }else if(!TestMode&&!bypass&&action=="proxy"&&code=="E_PROXY_CHANGED"){
                    if(ConfirmAction("Repair the loader?",DescribeException(ex)+"\n\nCopy a fresh loader from the prepared package and change the load method? (E_PROXY_CHANGED)","Repair loader"))retryWithBypass=true;
                    else ShowError(ex);
                }else ShowError(ex);
            }
            finally{busy=false;foreach(var control in actions)control.IsEnabled=true;ShowProgress(false);RefreshState();if(editedIni!=null&&File.Exists(editedIni))LoadIni(editedIni);}
            if(retryWithBypass)await ManageSelected(action,true);
        }        InstalledGame SelectedGame(){var game=gameList.SelectedItem as InstalledGame;if(game==null)throw new AppError("E_GAME_SELECTION",54,"Select a registered game first.");return game;}
        void ImportInstalled(){var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Game executable (*.exe)|*.exe",CheckFileExists=true,Title="Import a game previously installed with OptiScaler Tools"};if(dialog.ShowDialog(this)!=true)return;ImportGame(dialog.FileName);RefreshGames();status.Text="Installed game imported.";}
        void RefreshGames(){
            if(updateAll==null)return;string selected=(gameList.SelectedItem as InstalledGame)==null?null:((InstalledGame)gameList.SelectedItem).Executable;
            var refreshWatch=Stopwatch.StartNew();
            try{
                var allGames=ReadLibrary().games;
                var found=allGames.Where(x=>(string.IsNullOrWhiteSpace(gameSearch.Text)||(x.Name+" "+x.Executable+" "+x.OptiScaler).IndexOf(gameSearch.Text,StringComparison.OrdinalIgnoreCase)>=0)
                    &&(gameFilter=="updates"?x.UpdateAvailable:gameFilter!="attention"||x.NeedsAttention));
                // UpdatedUtc is a round-trip UTC date, so text order is date order.
                var games=(gameSort=="updated"?found.OrderByDescending(x=>x.UpdatedUtc??"",StringComparer.Ordinal).ThenBy(x=>x.Name,StringComparer.OrdinalIgnoreCase):found.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)).ToList();
                gameList.ItemsSource=games;int updates=allGames.Count(x=>x.UpdateAvailable);
                gameCount.Text=(games.Count==allGames.Count?"":games.Count+" of ")+allGames.Count+(allGames.Count==1?" game":" games")+(updates==0?"":"  ·  "+updates+(updates==1?" update available":" updates available"));
                gameList.SelectedItem=games.FirstOrDefault(x=>x.Executable==selected)??games.FirstOrDefault();RefreshGameSelection();
                string all=updates==0?"Update all":"Update all ("+updates+")";updateAll.Content=ActionLabel(all);System.Windows.Automation.AutomationProperties.SetName(updateAll,all);
                updateAll.IsEnabled=!busy&&allGames.Count>0;if(removeMissing!=null)removeMissing.IsEnabled=!busy&&allGames.Any(x=>!File.Exists(x.Executable));
                foreach(var game in games)AutoGameTitle(game);Usage("perf","refresh-games",refreshWatch.Elapsed.TotalMilliseconds,new{items=games.Count});
            }
            catch(Exception e){gameCount.Text=ErrorCode(e)+": "+DescribeException(e);updateAll.IsEnabled=false;if(removeMissing!=null)removeMissing.IsEnabled=false;}
        }
        ComboBox Field(ProfileField field){
            var combo=new ComboBox{Margin=new Thickness(0,4,0,0),ToolTip="["+field.Section+"] "+field.Key};UseCompactCombo(combo,field.Label);foreach(var opt in field.Options)combo.Items.Add(opt);SetChoice(combo,Settings.Get(field.ConfigKey));editors.Add(field.ConfigKey,combo);Watch(combo);
            combo.SelectionChanged+=(s,e)=>{if(!loadingIni){dirty.Add(field.ConfigKey);SyncRawFromQuick();UpdateDirty();}};return combo;
        }
        UIElement FieldsCard(string title,string glyph,ProfileField[] fields,int columns){
            var box=Column();box.Children.Add(SectionHeading(title,glyph));
            var grid=new Grid{Margin=new Thickness(0,8,0,0)};for(int c=0;c<columns;c++)grid.ColumnDefinitions.Add(new ColumnDefinition());
            for(int i=0;i<fields.Length;i++){
                int r=i/columns;if(grid.RowDefinitions.Count<=r)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                var cell=Column();cell.VerticalAlignment=VerticalAlignment.Bottom;cell.Margin=new Thickness(i%columns==0?0:4,0,i%columns==columns-1?0:4,12);cell.Children.Add(new TextBlock{Text=fields[i].Label,FontSize=13,FontWeight=FontWeights.Medium});cell.Children.Add(Field(fields[i]));Grid.SetColumn(cell,i%columns);Grid.SetRow(cell,r);grid.Children.Add(cell);
            }box.Children.Add(grid);return Card(box,new Thickness(16,12,16,4));
        }
        static string IniId(string section,string key){return section+"\0"+key;}
        string IniHelp(IniDocument.Entry entry){return "["+entry.Section+"] "+entry.Key+"\n\n"+(string.IsNullOrWhiteSpace(entry.Description)?"No description is provided in this INI file.":entry.Description);}
        // First sentence of the INI comment, shown under the key; the tooltip keeps the whole comment.
        static string IniSummary(string description){
            if(string.IsNullOrWhiteSpace(description))return null;
            string line=description.Replace("\r","").Split('\n').Select(x=>x.Trim(' ',';','-','=','#')).FirstOrDefault(x=>x.Length>3);if(line==null)return null;
            int stop=line.IndexOf(". ");return stop>20?line.Substring(0,stop+1):line;
        }
        void BuildAllSettings(){
            allSettings.Visibility=Visibility.Collapsed;
            var filters=new Grid{Margin=new Thickness(0,0,0,6)};
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(170)});filters.ColumnDefinitions.Add(new ColumnDefinition());
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            UseCompactCombo(iniSection,"INI section");
            iniSection.Items.Add("All sections");iniSection.SelectedIndex=0;iniSection.Margin=new Thickness(0,0,6,0);filters.Children.Add(iniSection);Watch(iniSection);
            iniSearch.Style=(Style)FindResource("SearchBox");iniSearch.Tag="Search settings";iniSearch.ToolTip="Search keys, values and comments  (Ctrl+F)";iniSearch.Margin=new Thickness(0);
            System.Windows.Automation.AutomationProperties.SetName(iniSearch,"Search settings");
            Grid.SetColumn(iniSearch,1);filters.Children.Add(iniSearch);Watch(iniSearch);
            iniCount.FontSize=13;iniCount.VerticalAlignment=VerticalAlignment.Center;iniCount.Margin=new Thickness(8,0,0,0);
            Grid.SetColumn(iniCount,2);filters.Children.Add(iniCount);
            DockPanel.SetDock(filters,Dock.Top);allSettings.Children.Add(filters);allSettings.Children.Add(Scroll(allRows));
            iniSearch.TextChanged+=(s,e)=>{if(!loadingIni)RenderIniRows();};iniSection.SelectionChanged+=(s,e)=>{if(!loadingIni)RenderIniRows();};
        }
        void RenderIniRows(){
            foreach(var control in rawEditors.Values)actions.Remove(control);rawEditors.Clear();allRows.Children.Clear();
            string query=iniSearch.Text.Trim(),section=iniSection.SelectedIndex>0?iniSection.SelectedItem as string:null;int count=0;string lastSection=null;StackPanel group=null;
            foreach(var entry in iniEntries.GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).Select(x=>x.First())){
                if(section!=null&&!entry.Section.Equals(section,StringComparison.OrdinalIgnoreCase))continue;
                if(query.Length>0&&(entry.Section+" "+entry.Key+" "+rawValues[entry.Id]+" "+entry.Description).IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                if(lastSection!=entry.Section){var heading=SectionHeading(entry.Section.Length==0?"General":entry.Section,"\uE8A5");heading.Margin=new Thickness(0,0,0,8);group=Column();group.Children.Add(heading);var card=Card(group,new Thickness(16,12,16,12));card.Margin=new Thickness(0);allRows.Children.Add(card);lastSection=entry.Section;}
                var row=new Grid{Margin=new Thickness(0,0,0,4)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                string tip=IniHelp(entry);var label=Column();label.Margin=new Thickness(2,2,16,4);label.VerticalAlignment=VerticalAlignment.Center;label.ToolTip=tip;label.Children.Add(StrongText(entry.Key,14));string summary=IniSummary(entry.Description);if(summary!=null){var hint=MutedText(summary,13);hint.MaxHeight=34;hint.TextTrimming=TextTrimming.CharacterEllipsis;label.Children.Add(hint);}row.Children.Add(label);
                var box=new TextBox{Text=rawValues[entry.Id],ToolTip=tip,IsEnabled=!busy,Height=38,Margin=new Thickness(0)};System.Windows.Automation.AutomationProperties.SetName(box,"["+entry.Section+"] "+entry.Key);Grid.SetColumn(box,1);row.Children.Add(box);rawEditors[entry.Id]=box;Watch(box);
                box.TextChanged+=(s,e)=>{if(loadingIni)return;rawValues[entry.Id]=box.Text;dirty.Add("raw:"+entry.Id);loadingIni=true;try{
                    var known=ProfileFields.FirstOrDefault(x=>IniId(x.Section,x.Key).Equals(entry.Id,StringComparison.OrdinalIgnoreCase));if(known!=null){SetChoice(editors[known.ConfigKey],box.Text);dirty.Add(known.ConfigKey);}
                    if(entry.Section.Equals("Spoofing",StringComparison.OrdinalIgnoreCase)||entry.Section.Equals("fakenvapi",StringComparison.OrdinalIgnoreCase)){SetChoice(spoof,"custom");dirty.Remove("spoofing");}
                }finally{loadingIni=false;}UpdateSpoofHint();UpdateDirty();};
                group.Children.Add(row);count++;
            }
            iniCount.Text=count+" of "+iniEntries.Select(x=>x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()+" settings";
            if(count==0)allRows.Children.Add(Text(iniEntries.Count==0?"Choose an INI file to view its settings.":"No settings match this search.",13));
        }
        void SyncRawFromQuick(){
            if(loadingIni)return;
            loadingIni=true;try{
                foreach(var field in ProfileFields)if(dirty.Contains(field.ConfigKey)){string id=IniId(field.Section,field.Key);rawValues[id]=Selected(editors[field.ConfigKey]);TextBox box;if(rawEditors.TryGetValue(id,out box))box.Text=rawValues[id];}
                if(dirty.Contains("ini.dlss_preset")){
                    string id=IniId("DLSS","RenderPresetOverride");if(rawValues.ContainsKey(id)){rawValues[id]=Selected(editors["ini.dlss_preset"])=="auto"?"auto":"true";dirty.Add("raw:"+id);TextBox box;if(rawEditors.TryGetValue(id,out box))box.Text=rawValues[id];}
                }
                if(dirty.Contains("spoofing")&&Selected(spoof)!="custom"){
                    string mode=Selected(spoof);foreach(var entry in iniEntries.Where(x=>x.Section.Equals("Spoofing",StringComparison.OrdinalIgnoreCase)||x.Section.Equals("fakenvapi",StringComparison.OrdinalIgnoreCase)&&x.Key.Equals("UseFakenvapi",StringComparison.OrdinalIgnoreCase))){
                        if(entry.Section.Equals("Spoofing",StringComparison.OrdinalIgnoreCase)&&!new[]{"StreamlineSpoofing","Dxgi","Vulkan","VulkanExtensionSpoofing","Registry","User32","SpoofHAGS"}.Contains(entry.Key,StringComparer.OrdinalIgnoreCase))continue;
                        string value=entry.Section.Equals("fakenvapi",StringComparison.OrdinalIgnoreCase)?mode=="full"?"true":mode=="off"?"false":"auto":mode=="auto"?"auto":mode=="full"?"true":mode=="streamline"&&entry.Key=="StreamlineSpoofing"?"true":mode=="streamline"&&entry.Key=="SpoofHAGS"?"auto":"false";
                        rawValues[entry.Id]=value;dirty.Add("raw:"+entry.Id);TextBox box;if(rawEditors.TryGetValue(entry.Id,out box))box.Text=value;
                    }
                }
            }finally{loadingIni=false;}
        }
        static string Selected(ComboBox c){return c.SelectedItem is Choice?((Choice)c.SelectedItem).Value:"auto";}
        static void SetChoice(ComboBox c,string value){for(int i=0;i<c.Items.Count;i++)if(c.Items[i] is Choice&&((Choice)c.Items[i]).Value.Equals(value,StringComparison.OrdinalIgnoreCase)){c.SelectedIndex=i;return;}c.Items.Add(new Choice(value,"Current: "+value));c.SelectedIndex=c.Items.Count-1;}
        string SelectedPackage(){var choice=packages.SelectedItem as Choice;return choice==null?null:choice.Value;}

        FrameworkElement PackageField(ComboBox selector)
        {
            var field=Column();
            field.Margin=new Thickness(0,0,0,12);
            field.Children.Add(SectionHeading("Package","\uE7B8"));
            selector.Margin=new Thickness(0,6,0,0);
            UseCompactCombo(selector,"OptiScaler package");
            field.Children.Add(selector);
            return field;
        }

        void AddPathTracingChoices(ComboBox selector,string executable)
        {
            foreach(var package in PathTracingPackages(executable))
            {
                DateTimeOffset linked;
                string label=package.optiscaler;
                if(DateTimeOffset.TryParse(package.linkedUtc,out linked))
                {
                    label=System.Text.RegularExpressions.Regex.Replace(label,@"^nightly-\d{8}-\d{6}-","");
                    label+="  |  "+linked.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                }
                selector.Items.Add(new Choice(package.Folder,"Path Tracing  ·  "+label));
            }
        }

        void FillInstallPackages(string preferred)
        {
            string latest=LatestBuild();
            packages.Items.Clear();
            // Default: check for the newest nightly and prepare it during Install when needed.
            var automatic=new Choice(AutomaticPackage,"Latest official nightly  ·  prepared automatically");
            packages.Items.Add(automatic);
            if(Directory.Exists(BuildsRoot))
                foreach(string dir in Directory.GetDirectories(BuildsRoot).Where(x=>File.Exists(FilePath.Combine(x,"instalacao.json"))&&IsInstallablePackage(x)).OrderByDescending(Directory.GetLastWriteTimeUtc))
                    packages.Items.Add(new Choice(dir,"Official  ·  "+FilePath.GetFileName(dir)));
            AddPathTracingChoices(packages,gamePath.Text);
            string target=preferred;
            if(target==null && File.Exists(gamePath.Text))
            {
                var installed=InstalledPathTracingPackage(ReadGameManifest(FilePath.GetDirectoryName(gamePath.Text)));
                if(installed!=null)target=installed.Folder;
            }
            packages.SelectedItem=packages.Items.OfType<Choice>().FirstOrDefault(x=>x.Value==target)??automatic;
            RefreshInstallAction();
        }
        const string AutomaticPackage="";

        void FillUpdatePackages(InstalledGame game)
        {
            managedPackage.Items.Clear();
            managedPackage.Items.Add(new Choice("","Latest official nightly"));
            AddPathTracingChoices(managedPackage,game.Executable);
            foreach(var package in OfficialPackages())managedPackage.Items.Add(new Choice(package.Folder,"Official  ·  "+package.optiscaler));
            var manifest=ReadGameManifest(game.Folder);
            if(!UsesPathTracingPackage(manifest)){managedPackage.SelectedIndex=0;return;}
            var installed=NewerPathTracingPackage(manifest)??InstalledPathTracingPackage(manifest);
            if(installed!=null)managedPackage.SelectedItem=managedPackage.Items.OfType<Choice>().FirstOrDefault(x=>x.Value==installed.Folder);
            else
            {
                var unavailable=new Choice(null,"Installed Path Tracing package unavailable");
                managedPackage.Items.Insert(0,unavailable);
                managedPackage.SelectedItem=unavailable;
            }
        }

        void SelectGame(){var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Game executable (*.exe)|*.exe",CheckFileExists=true,Title="Choose the actual game executable"};if(dialog.ShowDialog(this)!=true)return;if(!IsAmd64(dialog.FileName)){ShowError(new AppError("E_GAME_EXE",50,"Choose a Windows x64 executable."));return;}var values=new Dictionary<string,string>{{"game.executable",dialog.FileName}};SaveSettings(values);gamePath.Text=dialog.FileName;FillInstallPackages(null);RefreshState();}
        void OpenGameIni(){if(!File.Exists(gamePath.Text))throw new AppError("E_GAME_EXE",50,"Choose a game first.");string path=FilePath.Combine(FilePath.GetDirectoryName(gamePath.Text),"OptiScaler.ini");if(!File.Exists(path))throw new AppError("E_INI_PATH",40,"This game does not have an OptiScaler.ini yet. Install a package first.");Shell(path);}
        bool CanDiscard(){return dirty.Count==0||ConfirmAction("Discard unsaved changes?","The INI editor has "+dirty.Count+" unsaved change"+(dirty.Count==1?"":"s")+". They are lost if you continue.","Discard changes",true);}
        bool SelectIni(){var dialog=new Microsoft.Win32.OpenFileDialog{Filter="OptiScaler INI (*.ini)|*.ini",CheckFileExists=true,Title="Choose an OptiScaler INI"};return dialog.ShowDialog(this)==true&&LoadIni(dialog.FileName);}
        bool LoadPackageIni(bool confirm=true){if(iniTarget.SelectedIndex!=0||confirm&&!CanDiscard())return false;RefreshIniSubjects();var selected=iniSubject.SelectedItem as Choice;return selected!=null&&LoadIni(selected.Value);}
        bool LoadGameIni(){if(!File.Exists(gamePath.Text)){status.Text="Choose a game on the Install page first.";return false;}return LoadIni(FilePath.Combine(FilePath.GetDirectoryName(gamePath.Text),"OptiScaler.ini"));}
        bool LoadIni(string path){
            if(!File.Exists(path)){status.Text="INI not found: "+path;return false;}
            loadingIni=true;
            try{
                var doc=new IniDocument(path);iniEntries=doc.Entries();rawValues.Clear();foreach(var entry in iniEntries)if(!rawValues.ContainsKey(entry.Id))rawValues[entry.Id]=entry.Value;
                foreach(var field in ProfileFields){SetChoice(editors[field.ConfigKey],doc.Get(field.Section,field.Key));var entry=iniEntries.FirstOrDefault(x=>x.Id.Equals(IniId(field.Section,field.Key),StringComparison.OrdinalIgnoreCase));editors[field.ConfigKey].ToolTip=entry==null?"["+field.Section+"] "+field.Key:IniHelp(entry);}
                iniSection.Items.Clear();iniSection.Items.Add("All sections");foreach(string section in iniEntries.Select(x=>x.Section).Distinct(StringComparer.OrdinalIgnoreCase))iniSection.Items.Add(section);iniSection.SelectedIndex=0;iniSearch.Text="";
                spoof.ToolTip="A preset for the spoofing switches. Open All settings to read each switch's original INI comments and edit it individually.";
                string mode=DetectSpoofing(doc);
                SetChoice(spoof,mode);editedIni=FilePath.GetFullPath(path);dirty.Clear();UpdateSpoofHint();UpdateDirty();
                iniSubject.ToolTip=editedIni;string defaults=FindIniDefaults(editedIni);resetHint.Text=defaults==null?"Original defaults unavailable for this version. Prepare the matching nightly to enable reset.":"Reset restores this version's original defaults. Changes apply only when saved.";resetIni.ToolTip=resetHint.Text;
            }finally{loadingIni=false;}
            RenderIniRows();
            return true;
        }
        void UpdateDirty(){
            bool valid=!editors.ContainsKey("ini.fg_output")||Selected(editors["ini.fg_input"])!="nvngxfg"||new[]{"auto","nofg","fsrfg"}.Contains(Selected(editors["ini.fg_output"]));
            int count=dirty.Count(x=>!x.StartsWith("raw:")||!ProfileFields.Any(f=>IniId(f.Section,f.Key).Equals(x.Substring(4),StringComparison.OrdinalIgnoreCase)));
            changes.Text=!valid?"NvngxFG input requires FSR FG output.":dirty.Count==0?"No unsaved changes":count+" setting"+(count==1?"":"s")+" changed · not saved yet";changes.SetResourceReference(TextBlock.ForegroundProperty,valid?"TextMuted":"Warning");
            if(saveIni!=null)saveIni.IsEnabled=!busy&&dirty.Count>0&&File.Exists(editedIni)&&valid;
            bool active=!busy&&File.Exists(editedIni);foreach(var editor in editors.Values)editor.IsEnabled=active;spoof.IsEnabled=active;if(resetIni!=null){resetIni.IsEnabled=active&&FindIniDefaults(editedIni)!=null;resetIni.ToolTip=resetIni.IsEnabled?"Stage the original release defaults for this file. Save changes to apply.":"Select a file with a matching original default template. Prepare its nightly if the template is missing.";}
            RefreshRayRegenerationControls(active);
        }
        void UpdateSpoofHint(){string value=Selected(spoof);spoof.ToolTip=value=="auto"?"Let OptiScaler choose the appropriate behavior.":value=="streamline"?"DXGI off. Streamline on. Other identity hooks are disabled.":value=="full"?"Enable DXGI, Vulkan, Registry, User32, HAGS, and Fakenvapi spoofing.":value=="off"?"Disable the spoofing switches controlled by this preset.":"Keep the custom switches already present in this file.";}
        void StageProfile(AppSettings profile,string source){
            loadingIni=true;try{foreach(var field in ProfileFields){SetChoice(editors[field.ConfigKey],profile.Get(field.ConfigKey));dirty.Add(field.ConfigKey);}SetChoice(spoof,profile.Get("ini.spoofing"));dirty.Add("spoofing");}finally{loadingIni=false;}
            SyncRawFromQuick();UpdateSpoofHint();UpdateDirty();status.Text=source+" loaded into the editor. Save changes to apply.";
        }
        void StageDefaults(){StageProfile(new AppSettings(),"Recommended profile");}
        void StageSavedProfile(){StageProfile(Settings,"Saved profile");}
        void SaveEditor(){
            if(!File.Exists(editedIni))throw new AppError("E_INI_PATH",40,"Choose an existing INI file.");
            if(dirty.Count==0)return;var doc=new IniDocument(editedIni);foreach(var field in ProfileFields)if(dirty.Contains(field.ConfigKey))doc.Set(field.Section,field.Key,Selected(editors[field.ConfigKey]));
            if(dirty.Contains("ini.dlss_preset"))doc.Set("DLSS","RenderPresetOverride",Selected(editors["ini.dlss_preset"])=="auto"?"auto":"true");if(dirty.Contains("spoofing")&&Selected(spoof)!="custom")ApplySpoofing(doc,Selected(spoof));
            foreach(var entry in iniEntries)if(dirty.Contains("raw:"+entry.Id))doc.Set(entry.Section,entry.Key,rawValues[entry.Id],entry.Description);
            if(doc.Get("FrameGen","FGInput")=="nvngxfg"&&!new[]{"auto","nofg","fsrfg"}.Contains(doc.Get("FrameGen","FGOutput")))throw new AppError("E_INI_COMBINATION",40,"NvngxFG input requires FSR FG output. Use a different input for XeFG or DLSSG output.");
            doc.Save(true);SnapshotEditedGame(editedIni);WriteEvent("INFO","INI_SAVED","INI saved. The previous file is available as .bak.",new{path=editedIni,changed=dirty.ToArray()});
            string query=iniSearch.Text,section=iniSection.SelectedItem as string;LoadIni(editedIni);loadingIni=true;try{iniSearch.Text=query;if(section!=null&&iniSection.Items.Contains(section))iniSection.SelectedItem=section;}finally{loadingIni=false;}RenderIniRows();UpdateDirty();
        }
        void SaveProfile(){if(Selected(spoof)=="custom")throw new AppError("E_PROFILE_SPOOFING",40,"Choose a spoofing preset before saving a default profile. Custom INI switches can still be saved to the file.");var values=ProfileFields.ToDictionary(x=>x.ConfigKey,x=>Selected(editors[x.ConfigKey]));values["ini.spoofing"]=Selected(spoof);SaveSettings(values);status.Text="Default profile saved to the TOML file.";}
        void SavePreferences(){SaveSettings(new Dictionary<string,string>{{"app.gui",useGui.IsChecked==true?"true":"false"},{"app.open_output",openAfter.IsChecked==true?"true":"false"},{"game.proxy",Selected(proxies)},{"game.optipatcher",patcher.IsChecked==true?"auto":"off"}});status.Text="Setup saved.";}
        void SaveSettings(Dictionary<string,string> values){var candidate=new AppSettings{FilePath=FilePath.Combine(AppRoot,"OptiScaler-Tools.toml")};foreach(var kv in Settings.Values)candidate.Values[kv.Key]=kv.Value;foreach(var kv in values)candidate.Values[kv.Key]=kv.Value;candidate.Save();Settings=candidate;}
        internal async Task LoadLatestNotes(){
            if(notesLoading)return;notesLoading=true;refreshNotes.IsEnabled=false;notesStatus.Text="Checking the latest nightly on GitHub...";
            try{var release=await Task.Run(()=>RefreshReleaseNotes());if(Dispatcher.HasShutdownStarted)return;notesStatus.Text="Checked on GitHub at "+DateTime.Now.ToString("HH:mm")+".";if(!busy)RefreshGames();if(pageIndex==ChangelogPage)RenderChangelog();}
            catch(Exception ex){if(Dispatcher.HasShutdownStarted)return;notesStatus.Text=(CachedReleaseNotes()==null?"GitHub is unavailable":"Offline, showing the saved changelog")+": "+DescribeException(ex);Append("Changelog: "+DescribeException(ex));}
            finally{notesLoading=false;if(!Dispatcher.HasShutdownStarted)refreshNotes.IsEnabled=!busy;}
        }
        void RefreshState(){
            string latest=LatestBuild();if(!notesLoading&&string.IsNullOrWhiteSpace(notesStatus.Text))notesStatus.Text=CachedReleaseNotes()==null?"Not checked yet":"Saved changelog, not checked online yet";if(pageIndex==ChangelogPage)RenderChangelog();packageVersion.Text=latest==null?"No package prepared":FilePath.GetFileName(latest);streamVersion.Text=ReadStreamlineTag();enablerVersion.Text=ReadDlssEnablerInfo().Summary;openLatest.IsEnabled=!busy&&latest!=null;if(openEnablerFolder!=null)openEnablerFolder.IsEnabled=!busy;
            FillInstallPackages(SelectedPackage());
            RefreshLogs();RefreshGames();RefreshIniSubjects();UpdateDirty();
        }
        void RefreshLogs(){string previous=logFiles.SelectedItem as string;logFiles.Items.Clear();if(Directory.Exists(LogsRoot))foreach(string file in Directory.GetFiles(LogsRoot,"*.jsonl").Where(x=>FilePath.GetFileName(x)!="tests.jsonl").OrderByDescending(File.GetLastWriteTimeUtc))logFiles.Items.Add(FilePath.GetFileName(file));if(previous!=null&&logFiles.Items.Contains(previous))logFiles.SelectedItem=previous;else if(logFiles.Items.Count>0)logFiles.SelectedIndex=0;logFiles.IsEnabled=!busy&&logFiles.Items.Count>0;loadLogSession.IsEnabled=!busy&&logFiles.SelectedItem!=null;logFiles.ToolTip=logFiles.Items.Count==0?"No saved sessions yet":"Choose a previous operation";}
        void LoadLog(){if(logFiles.SelectedItem==null)return;logRows.Clear();foreach(string line in File.ReadLines(FilePath.Combine(LogsRoot,(string)logFiles.SelectedItem))){try{var item=Json.Deserialize<Dictionary<string,object>>(line);logRows.Add(new UiLogRow{Time=Convert.ToString(item["timestamp"]),Level=Convert.ToString(item["level"]),Code=Convert.ToString(item["code"]),Message=Convert.ToString(item["message"])});}catch{}}RenderLogs();}
        void RenderLogs(){visibleRows.Clear();foreach(var row in logRows){if(levels.SelectedIndex==1&&row.Level=="INFO"||levels.SelectedIndex==2&&row.Level!="ERROR")continue;if(!string.IsNullOrWhiteSpace(search.Text)&&!(row.Time+row.Level+row.Code+row.Message).ToLowerInvariant().Contains(search.Text.ToLowerInvariant()))continue;visibleRows.Add(row);}emptyLog.Text=logRows.Count==0?"No events yet. Run an operation or load a session.":"No events match this filter.";emptyLogs.Visibility=visibleRows.Count==0?Visibility.Visible:Visibility.Collapsed;loadLastLog.Visibility=logRows.Count==0&&logFiles.Items.Count>0?Visibility.Visible:Visibility.Collapsed;}
        void Receive(string line){if(Dispatcher.HasShutdownStarted)return;Dispatcher.BeginInvoke(new Action(()=>{Append(line);var match=System.Text.RegularExpressions.Regex.Match(line,@"^\[([^\]]+)\] \[([^\]]+)\] (.*)$");if(match.Success){logRows.Add(new UiLogRow{Time=DateTime.Now.ToString("HH:mm:ss"),Level=match.Groups[1].Value,Code=match.Groups[2].Value,Message=match.Groups[3].Value});if(pageIndex==3)RenderLogs();}if(busy)status.Text=ShortStatus(line);}));}
        string ShortStatus(string line){if(line.Contains("Downloading"))return "Downloading files…";if(line.Contains("Extracting"))return "Preparing the package…";if(line.Contains("Checking GitHub"))return "Checking the latest release…";if(line.Contains("GAME_START"))return "Installing the selected package…";if(line.Contains("[WARN]"))return "Continuing with a warning. See Activity logs for details.";return "Working…";}
        // The live activity view keeps the most recent text only; full history stays in output/.logs.
        void Append(string line){if(activity.Text.Length>200000){int cut=activity.Text.IndexOf('\n',activity.Text.Length-150000);activity.Text=activity.Text.Substring(cut<0?activity.Text.Length-150000:cut+1);}
            if(logRows.Count>5000)logRows.RemoveRange(0,logRows.Count-4000);
            activity.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+line+Environment.NewLine);activity.ScrollToEnd();}
        void ShowError(Exception e){if(!busy)try{BeginSession("interface-error");EndSession(false,e);RefreshLogs();}catch{}SetStatus(ErrorCode(e)+" · "+DescribeException(e),"error");Append(status.Text);ShowNotice("Something went wrong",DescribeException(e),"error","Code: "+ErrorCode(e)+"\nLogs: "+LogsRoot,true);}
        bool reportingUnexpected;
        // Last-resort path for exceptions no handler caught: log them, tell the user, keep the app open.
        internal void ReportUnexpected(Exception error){
            LogUnexpected("E_UI_UNHANDLED",error);
            if(reportingUnexpected||Dispatcher.HasShutdownStarted)return;
            reportingUnexpected=true;
            try{SetStatus(ErrorCode(error)+" · "+DescribeException(error),"error");Append(status.Text);ShowNotice("Something went wrong",DescribeException(error)+"\n\nThe app is still running. You can retry the last action.","error","Code: "+ErrorCode(error)+"\nLogs: "+LogsRoot,true);}
            catch{}
            finally{reportingUnexpected=false;}
        }
        readonly TextBlock statusGlyph=new TextBlock();bool settingStatus;string statusKind;
        // Status text stays primary for readability; the leading glyph shows the outcome in shape and semantic colour.
        void SetStatus(string text,string kind){settingStatus=true;try{status.Text=text;}finally{settingStatus=false;}ApplyStatusKind(kind);if(kind!=null)Motion.Enter(status,4);}
        void ApplyStatusKind(string kind){
            statusKind=kind;status.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
            if(kind==null){statusGlyph.Visibility=Visibility.Collapsed;status.ClearValue(System.Windows.Automation.AutomationProperties.NameProperty);return;}
            statusGlyph.Text=kind=="success"?"":kind=="warning"?"":"";
            statusGlyph.SetResourceReference(TextBlock.ForegroundProperty,kind=="success"?"Success":kind=="warning"?"Warning":"Error");
            statusGlyph.Visibility=Visibility.Visible;System.Windows.Automation.AutomationProperties.SetName(status,(kind=="success"?"Success: ":kind=="warning"?"Warning: ":"Error: ")+status.Text);
        }
        void Shell(string path){if(!TestMode)Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        void OpenReady(){string latest=LatestBuild();if(latest!=null)Shell(latest);}
        void OpenDlssEnablerFolder(){Directory.CreateDirectory(DlssEnablerFolder);Shell(DlssEnablerFolder);}
        async Task BrowseAndUpdateDlssEnabler(){
            if(busy)return;
            var dialog=new Microsoft.Win32.OpenFileDialog{
                Title="Select DLSS Enabler DLL (version.dll)",
                Filter="DLSS Enabler DLL (version.dll; dlss-enabler-headless.dll; *.dll)|version.dll;dlss-enabler-headless.dll;*.dll|All files (*.*)|*.*",
                CheckFileExists=true
            };
            if(dialog.ShowDialog(this)!=true)return;
            await UpdateDlssEnablerFromPath(dialog.FileName);
        }
        internal async Task<DlssEnablerUpdateResult> UpdateDlssEnablerFromPath(string path){
            if(busy)return null;
            busy=true;foreach(var control in actions)control.IsEnabled=false;ShowProgress(true);
            status.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");status.Text="Updating DLSS Enabler…";
            DlssEnablerUpdateResult updated=null;
            try{
                logRows.Clear();RenderLogs();BeginSession("dlss-enabler");
                updated=await Task.Run(()=>{using(var gate=AcquireLock()){Organize();return UpdateDlssEnabler(path);}});
                EndSession(true,null);
                status.Text=updated.SyncedLatestPackage
                    ? "DLSS Enabler updated and synced to "+updated.LatestPackageName+"."
                    : "DLSS Enabler updated. It will be included when preparing or updating OptiScaler.";
                SetStatus(status.Text,"success");
            }catch(Exception e){
                try{EndSession(false,e);}catch{}
                if(TestMode)throw;
                ShowError(e);
            }finally{
                busy=false;ShowProgress(false);foreach(var control in actions)control.IsEnabled=true;
                RefreshState();if(SessionId!=null&&logFiles.Items.Contains(SessionId+".jsonl"))logFiles.SelectedItem=SessionId+".jsonl";
            }
            return updated;
        }
        async Task Execute(string action){
            if(busy)return;string game=gamePath.Text,package=SelectedPackage(),proxy=Selected(proxies),patch=patcher.IsChecked==true?"auto":"off";bool shouldOpen=openAfter.IsChecked==true;
            if((action=="game"||action=="all")&&dirty.Count>0){if(!CanDiscard())return;LoadIni(editedIni);}busy=true;foreach(var control in actions)control.IsEnabled=false;ShowProgress(true);status.Text="Starting…";Force=force.IsChecked==true;NoOpen=true;NoPause=true;
            bool repairBatchMissing=false;
            try{
                logRows.Clear();RenderLogs();BeginSession(action);
                if(action=="ini")SaveEditor();else await Task.Run(()=>{if(action=="all"){UpdateAllGames(true,true,false,false).GetAwaiter().GetResult();}else if(action=="all-repair"){UpdateAllGames(false,true,true,true).GetAwaiter().GetResult();}else if(action=="game"){EnsureGameClosed(game);if(package==AutomaticPackage)package=PrepareLatestForInstall();var metadata=ReadPreparedPackage(package);bool preserve=metadata!=null&&metadata.IsPathTracing&&File.Exists(FilePath.Combine(FilePath.GetDirectoryName(game),"OptiScaler.ini"));RunSetupProcess(game,package,proxy,patch,preserve);var installed=ReadGameManifest(FilePath.GetDirectoryName(game));if(installed!=null){SessionOpti=installed.optiscaler;SessionStream=installed.streamline;}}else using(var gate=AcquireLock()){Organize();if(action=="prepare")Install().GetAwaiter().GetResult();else if(action=="notes")RefreshReleaseNotes().GetAwaiter().GetResult();else if(action=="streamline")Streamline().GetAwaiter().GetResult();else ClearStreamline();}});
                EndSession(true,null);status.Text=SessionWarning?"Completed with warnings. See Activity.":action=="ini"?"Changes saved. A backup of the previous INI was created.":"Done. Everything is ready.";SetStatus(status.Text,SessionWarning?"warning":"success");
                if(action=="prepare"&&dirty.Count==0){RefreshState();string latest=LatestBuild();if(latest!=null)FillInstallPackages(SelectedPackage());if(iniTarget.SelectedIndex==0&&latest!=null){RefreshIniSubjects(FilePath.Combine(latest,"OptiScaler.ini"));LoadPackageIni(false);}}if(shouldOpen&&action=="prepare")OpenReady();else if(shouldOpen&&action=="game")Shell(FilePath.GetDirectoryName(game));
            }catch(Exception e){
                try{EndSession(false,e);}catch{}
                if(!TestMode&&action=="all"&&ErrorCode(e)=="E_BATCH_PARTIAL"){
                    var missingList=ReadLibrary().games.Where(x=>!File.Exists(x.Executable)||ReadGameManifest(x.Folder)==null).ToList();
                    var failedList=ReadLibrary().games.Where(x=>x.LastResult=="Failed").ToList();
                    if(failedList.Count==0&&missingList.Count>0){
                        string names=string.Join(", ",missingList.Take(4).Select(x=>x.Name));
                        if(ConfirmAction("Handle missing games?",DescribeException(e)+"\n\nMissing entries: "+names+"\n\nRemove entries for uninstalled games and repair any game whose executable is still present?","Clean up and repair")){
                            RemoveMissingGames();
                            if(ReadLibrary().games.Any(x=>File.Exists(x.Executable)&&ReadGameManifest(x.Folder)==null))repairBatchMissing=true;
                            else SetStatus("Updated games and cleaned up missing entries.","success");
                        }else SetStatus(DescribeException(e),"warning");
                    }else ShowError(e);
                }else ShowError(e);
            }finally{busy=false;ShowProgress(false);foreach(var control in actions)control.IsEnabled=true;RefreshState();if(SessionId!=null&&logFiles.Items.Contains(SessionId+".jsonl"))logFiles.SelectedItem=SessionId+".jsonl";}
            if(repairBatchMissing)await Execute("all-repair");
        }
        [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
        internal async Task TestUpdate(){
            openAfter.IsChecked=false;await LoadLatestNotes();SelectPage(ChangelogPage);UpdateLayout();Check(LatestBuild()==null&&ChangelogShows("Fixture change")&&notesStatus.Text.StartsWith("Checked on GitHub at"),"Release notes load online before any package is prepared");await Execute("prepare");
            string binary=FilePath.Combine(LatestBuild(),"OptiScaler.dll"),before=Hash(binary);
            File.WriteAllText(FilePath.Combine(LatestBuild(),"OptiScaler-Tools.changelog.md"),"Stale notes");
            await LoadLatestNotes();UpdateLayout();Check(ChangelogShows("Fixture change")&&Hash(binary)==before,"Check now fetches the newest online release without rebuilding the package");
        }
        internal async Task TestDlssEnablerUi(){
            string downloadedEnabler=FilePath.Combine(Root,"downloaded-version.dll");File.WriteAllBytes(downloadedEnabler,PeDllFixture(9));
            var enablerUpdate=await UpdateDlssEnablerFromPath(downloadedEnabler);
            Check(enablerUpdate!=null&&enablerUpdate.SyncedLatestPackage&&Hash(FilePath.Combine(LatestBuild(),"OptiScaler","dlss-enabler-headless.dll"))==Hash(downloadedEnabler)&&enablerVersion.Text.Contains("DLSS Enabler"),"Updating DLSS Enabler through the WPF interface replaces version.dll, syncs the latest package and refreshes UI status");
        }
        internal async Task TestGameLibrary(){
            string folder=FilePath.Combine(Root,"games","Library fixture");Directory.CreateDirectory(folder);string executable=FilePath.Combine(folder,"LibraryGame.exe");File.WriteAllBytes(executable,PeFixture());
            await InstallGame(executable,LatestBuild(),"dxgi","off");RefreshGames();SelectPage(4);Check(gameList.Items.Count==1&&updateAll.IsEnabled,"The installed-games page lists successful installations and enables Update all");
            string path=FilePath.Combine(folder,"OptiScaler.ini");var ini=new IniDocument(path);ini.Set("FrameGen","Enabled","false");ini.Save(false);
            await Execute("all");Check(!busy&&updateAll.IsEnabled&&gameList.Items.Count==1&&((InstalledGame)gameList.Items[0]).LastResult=="Updated"&&new IniDocument(path).Get("FrameGen","Enabled")=="false","Update all works through the interface, refreshes per-game results and keeps game settings");
            gameList.SelectedIndex=0;Check(gameDetails.Text.Contains(executable)&&gameDetails.Text.Contains("OK"),"Selecting a managed game shows its executable, update timestamp and result code");
            SelectPage(ChangelogPage);UpdateLayout();Check(ChangelogShows("Fixture change"),"The changelog shows previously downloaded changes offline");SelectPage(4);
            gameSearch.Text="not-a-game";Check(gameList.Items.Count==0&&gameActions.All(x=>!x.IsEnabled),"Filtering an empty game list disables per-game actions");gameSearch.Text="Library";
            Check(gameList.Items.Count==1&&gameActions.All(x=>x.IsEnabled)&&gameDetails.Text.Contains("OptiPatcher"),"Filtering restores selection and exposes installation and patcher status");
            SetChoice(managedProxy,"winmm");await ManageSelected("proxy");Check(ReadGameManifest(folder).proxy=="winmm"&&File.ReadAllText(path).Contains("Enabled=false"),"Per-game proxy changes work through the interface without replacing the INI");
            await ManageSelected("update");Check(ReadGameManifest(folder).proxy=="winmm"&&new IniDocument(path).Get("FrameGen","Enabled")=="false","Per-game update works through the interface and preserves its loader and INI");
            Capture(FilePath.Combine(CaptureDir,"interface-installed-games.png"));
            Check(gamePane.IsVisible&&!gamePane.IsDescendantOf(contentLayer)&&gameHero.Children.Count>0&&heroActions.Count==(SelectedGame().PrimaryAction=="configure"?2:3)&&Convert.ToString(((Button)heroActions[0]).Content)==SelectedGame().PrimaryLabel,"The game list sits outside the content and the selected game offers its next step and Manage");
            var sampleGame=SelectedGame();Directory.CreateDirectory(GameProfileDirectory(sampleGame.Executable));
            using(var sample=new System.Drawing.Bitmap(1200,400)){using(var graphics=System.Drawing.Graphics.FromImage(sample)){using(var sky=new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Rectangle(0,0,1200,400),System.Drawing.Color.FromArgb(28,58,110),System.Drawing.Color.FromArgb(214,112,60),20f))graphics.FillRectangle(sky,0,0,1200,400);graphics.FillEllipse(new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255,236,200)),760,70,140,140);graphics.FillRectangle(new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(22,26,40)),0,300,1200,100);graphics.FillPolygon(new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(40,44,64)),new[]{new System.Drawing.Point(300,300),new System.Drawing.Point(520,150),new System.Drawing.Point(740,300)});}sample.Save(GameArtworkPath(sampleGame),System.Drawing.Imaging.ImageFormat.Png);}heroSignature=null;RenderGameHero(sampleGame);UpdateLayout();
            PumpDispatcher();UpdateLayout();
            var backdropImage=VisualChildren<Image>(contentBackdrop).SingleOrDefault();var backdropArt=contentBackdrop.Children.OfType<Grid>().SingleOrDefault();
            var backdropBitmap=backdropImage==null?null:backdropImage.Source as BitmapSource;
            Check(contentBackdrop.IsVisible&&backdropImage!=null&&backdropBitmap!=null&&backdropImage.Stretch==Stretch.Uniform&&backdropImage.Opacity==1&&backdropImage.Effect==null
                  &&backdropBitmap.PixelWidth==1200&&Math.Abs(contentBackdrop.ActualWidth-host.ActualWidth)<2&&Math.Abs(backdropImage.ActualWidth-contentBackdrop.ActualWidth)<2
                  &&Math.Abs(backdropImage.ActualHeight*1200/400.0-backdropImage.ActualWidth)<3&&backdropImage.ActualHeight<contentBackdrop.ActualHeight*0.6,
                  "Library artwork spans the content width at its own aspect ratio and native resolution, without cropping, zooming or blur");
            var bottomFade=backdropImage.OpacityMask as LinearGradientBrush;
            Check(bottomFade!=null&&bottomFade.GradientStops.First().Color.A==255&&bottomFade.GradientStops.Last().Color.A==0&&bottomFade.GradientStops.Count(x=>x.Color.A==255)>=2
                  &&backdropArt.OpacityMask==null
                  &&!VisualChildren<Image>(gameHero).Any()&&!VisualChildren<Border>(gameHero).Any(x=>x.OpacityMask!=null||x.Background is LinearGradientBrush),
                  "Only the art's lower edge dissolves into the window; the rest keeps its own colours");
            var heroText=VisualChildren<TextBlock>(gameHero).FirstOrDefault(x=>x.Text==sampleGame.Name);double heroTextY=heroText==null?-1:heroText.TranslatePoint(new Point(),contentBackdrop).Y;
            Check(FontFamily.Source.IndexOf("Google Sans",StringComparison.OrdinalIgnoreCase)>=0&&heroText!=null&&heroText.FontSize>=34&&heroText.Effect is System.Windows.Media.Effects.DropShadowEffect&&((System.Windows.Media.Effects.DropShadowEffect)heroText.Effect).Color==Token("BgPopup").Color
                  &&heroText.TranslatePoint(new Point(),gameHero).X<gameHero.ActualWidth*0.45&&heroTextY>BackdropHeight()*0.55&&heroTextY<BackdropHeight(),
                  "The game's name sits where the art fades, with a soft shadow for contrast");
            Capture(FilePath.Combine(CaptureDir,"interface-library-hero.png"));
            {string savedTheme=harborPreference;harborPreference="light";ApplyHarborTheme();UpdateLayout();PumpDispatcher();Capture(FilePath.Combine(CaptureDir,"interface-library-hero-light.png"));var lightGlow=VisualChildren<TextBlock>(gameHero).First(x=>x.Text==sampleGame.Name).Effect as System.Windows.Media.Effects.DropShadowEffect;Check(lightGlow!=null&&lightGlow.Color==Token("BgPopup").Color&&lightGlow.Color.R>200,"The title glow follows the theme (light glow in light mode)");harborPreference=savedTheme;ApplyHarborTheme();UpdateLayout();}
            OpenGameAction(sampleGame,"update");UpdateLayout();PumpDispatcher();UpdateLayout();
            var pageHeading=gameWorkflow.Children.OfType<DockPanel>().FirstOrDefault();var pageImage=VisualChildren<Image>(contentBackdrop).SingleOrDefault();
            var pageName=pageHeading==null?null:VisualChildren<TextBlock>(pageHeading).FirstOrDefault(x=>x.Text==sampleGame.Name);double pageNameY=pageName==null?-1:pageName.TranslatePoint(new Point(),contentBackdrop).Y;
            Check(contentBackdrop.IsVisible&&pageImage!=null&&pageImage.Stretch==Stretch.Uniform&&Math.Abs(pageImage.ActualWidth-contentBackdrop.ActualWidth)<2
                  &&pageHeading!=null&&gameWorkflow.Children.IndexOf(pageHeading)==0&&pageName!=null&&pageName.FontSize>=30&&pageNameY>BackdropHeight()*0.55&&pageNameY<BackdropHeight()
                  &&VisualChildren<Button>(pageHeading).Any(x=>Convert.ToString(x.ToolTip)=="Back to games")&&!VisualChildren<Image>(gameWorkflow).Any(x=>x.Stretch==Stretch.UniformToFill),
                  "The game page continues the same full-width art as a header, with the name and Back where it fades");
            Capture(FilePath.Combine(CaptureDir,"interface-game-banner.png"));
            SelectPage(3);UpdateLayout();Check(!contentBackdrop.IsVisible,"Operational pages (logs, configuration, components) keep a plain surface without game art");
            ShowGameLibrary();UpdateLayout();
            var selectedGame=SelectedGame();UpdateLayout();
            var cardButtons=VisualChildren<Button>(gameList).Where(x=>x.Tag is string).ToList();
            Func<string,bool> hasButton=label=>VisualChildren<Button>(gameWorkflow).Any(b=>Convert.ToString(b.ToolTip)==label||Convert.ToString(b.Content)==label||VisualChildren<TextBlock>(b).Any(t=>t.Text!=null&&t.Text.Contains(label)));
            Func<string> checkedTab=()=>VisualChildren<RadioButton>(gameWorkflow).Where(x=>x.IsChecked==true).Select(x=>Convert.ToString(x.Content)).FirstOrDefault();
            Check(selectedGame.PrimaryAction=="configure"&&cardButtons.All(x=>!x.IsVisible),"A game that needs nothing shows no action in its row");
            Func<ItemsControl,string[]> entries=menu=>menu.Items.OfType<MenuItem>().Select(x=>Convert.ToString(x.Header)).ToArray();
            var rowMenu=new ContextMenu();FillGameMenu(rowMenu,selectedGame,true);var manage=heroActions.OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Manage game");
            manage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(entries(rowMenu).SequenceEqual(new[]{"Configure","Open game page","Installation","Appearance & files","Edit INI file","Open folder","Remove from list…"})&&entries(manage.ContextMenu).SequenceEqual(entries(rowMenu).Skip(1)),"The row's menu and Manage list the same labelled commands");
            foreach(string theme in new[]{"dark","light"}){string savedTheme=harborPreference;harborPreference=theme;ApplyHarborTheme();manage.ContextMenu.UpdateLayout();PumpDispatcher();CaptureVisual(manage.ContextMenu,FilePath.Combine(CaptureDir,"interface-manage-menu-"+theme+".png"));harborPreference=savedTheme;ApplyHarborTheme();}
            manage.ContextMenu.IsOpen=false;
            Action<string> choose=label=>rowMenu.Items.OfType<MenuItem>().First(x=>Convert.ToString(x.Header)==label).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            choose("Open game page");UpdateLayout();
            Check(gameViews.Children[1].Visibility==Visibility.Visible&&libraryHome.Visibility==Visibility.Collapsed&&!gamePane.IsVisible&&managedPackage.IsVisible&&checkedTab()=="Overview"&&VisualChildren<RadioButton>(gameWorkflow).Select(x=>Convert.ToString(x.Content)).SequenceEqual(new[]{"Overview","Configuration","Installation","Appearance & files"}),"Open game page shows the Overview tab at full width without changing files");
            choose("Configure");UpdateLayout();
            Check(checkedTab()=="Configuration"&&gameEditors.Count>0&&gameEditors.Values.All(x=>x.IsVisible),"The row's Configure opens the game's Configuration tab");
            OpenGameAction(selectedGame,"proxy");UpdateLayout();
            var installationChecks=VisualChildren<CheckBox>(gameWorkflow).Select(x=>System.Windows.Automation.AutomationProperties.GetName(x)).ToList();
            Check(checkedTab()=="Installation"&&managedProxy.IsVisible&&installationChecks.Contains("Repair loader bypass")&&installationChecks.Contains("Force remove modified files bypass")&&new[]{"Apply load method","Check and update","Reinstall","Remove OptiScaler"}.All(hasButton),"The Installation tab gathers load method, OptiPatcher, reinstall and removal with their bypass options");Capture(FilePath.Combine(CaptureDir,"interface-game-installation.png"));
            OpenGameAction(selectedGame,"more");UpdateLayout();Check(checkedTab()=="Appearance & files"&&gameWorkflow.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single().Children.Count==2,"More groups appearance and file actions into two aligned sections");Capture(FilePath.Combine(CaptureDir,"interface-management-organized.png"));
            VisualChildren<RadioButton>(gameWorkflow).First(x=>Convert.ToString(x.Content)=="Overview").IsChecked=true;PumpDispatcher();UpdateLayout();
            Check(checkedTab()=="Overview"&&managedPackage.IsVisible&&hasButton("Update this game"),"Game tabs can be switched repeatedly and return to the update action");
            double originalWidth=Width,originalHeight=Height;Width=MinWidth;Height=MinHeight;UpdateLayout();
            Check(gameWorkflow.ActualWidth>0&&VisualChildren<Button>(gameWorkflow).Where(x=>x.IsVisible).All(x=>x.ActualWidth>0&&x.ActualWidth<=gameWorkflow.ActualWidth),"Game action controls remain usable at the minimum window size");Width=originalWidth;Height=originalHeight;UpdateLayout();
            Capture(FilePath.Combine(CaptureDir,"interface-game-action.png"));
            OpenGameIdentity(selectedGame);UpdateLayout();gameWorkflow.Children.OfType<TextBox>().Single().Text="My Library Game";VisualChildren<Button>(gameWorkflow).First(x=>Convert.ToString(x.Content)=="Save name").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(ReadLibrary().games.Single().Name=="My Library Game"&&File.Exists(path),"The game identity screen saves a custom library title without changing the game's INI or executable");
            ResetGameTitle(selectedGame.Executable);RefreshGames();
            OpenArtworkSettings(selectedGame);UpdateLayout();Check(gameWorkflow.Children.OfType<PasswordBox>().Any()&&gameWorkflow.Children.OfType<TextBox>().Any()&&gameWorkflow.Children.OfType<ComboBox>().Any(),"SteamGridDB settings expose a protected key field, game search and an explicit match selector");
            OpenGameIdentity(selectedGame);UpdateLayout();
            OpenArtworkSettings(selectedGame);UpdateLayout();Check(gameViews.Children[1].Visibility==Visibility.Visible,"Artwork settings can be reopened without losing or reparenting game controls");
            var savedHttp=Http;var savedToken=Environment.GetEnvironmentVariable("STEAMGRIDDB_API_KEY");
            try{
                Environment.SetEnvironmentVariable("STEAMGRIDDB_API_KEY","ui-test-token");var reveal=gameWorkflow.Children.OfType<CheckBox>().Single();reveal.IsChecked=true;Check(gameWorkflow.Children.OfType<TextBox>().Any(x=>x.IsReadOnly&&x.Text=="ui-test-token"),"API key is revealed only on explicit request");reveal.IsChecked=false;Check(gameWorkflow.Children.OfType<TextBox>().Where(x=>x.IsReadOnly).All(x=>x.Text.Length==0&&x.Visibility==Visibility.Collapsed),"Hiding API key clears the revealed field");var artworkFixture=new ArtworkFixture();Http=new System.Net.Http.HttpClient(artworkFixture);
                var findButton=VisualChildren<Button>(gameWorkflow).First(x=>Convert.ToString(x.Content)=="Search");findButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for(int attempt=0;attempt<100&&!findButton.IsEnabled;attempt++)await Task.Delay(10);
                UpdateLayout();var results=gameWorkflow.Children.OfType<ComboBox>().Single();
                Check(results.Items.Count==1&&Convert.ToString(((ComboBoxItem)results.SelectedItem).Content)=="TestGame"&&VisualChildren<TextBlock>(results).Any(x=>x.Text=="TestGame"),"SteamGridDB search renders the selected game title in the actual themed control");
                SaveArtwork(selectedGame.Executable,new ArtworkRecord{gameId=5,title="TestGame"});OpenArtworkGallery(selectedGame,true);
                var gallery=Application.Current.Windows.OfType<Window>().First(x=>x.Title=="Choose SteamGridDB game icon");
                for(int attempt=0;attempt<100&&!VisualChildren<Button>(gallery).Any(x=>Convert.ToString(x.Content)=="Use selected artwork"&&x.IsEnabled);attempt++)await Task.Delay(20);
                Check(VisualChildren<Image>(gallery).Any(x=>x.Source!=null),"SteamGridDB icon gallery downloads and displays the selected preview");
                var applyArtwork=VisualChildren<Button>(gallery).First(x=>Convert.ToString(x.Content)=="Use selected artwork");Check(applyArtwork.IsEnabled,"Artwork can be applied after preview download");applyArtwork.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int attempt=0;attempt<100&&gallery.IsVisible;attempt++)await Task.Delay(20);
                Check(File.Exists(Path.Combine(GameProfileDirectory(selectedGame.Executable),"icon.png")),"Selected icon is saved in the game's profile");
                OpenArtworkGallery(selectedGame,false);var backgrounds=Application.Current.Windows.OfType<Window>().First(x=>x.Title=="Choose SteamGridDB background");
                for(int attempt=0;attempt<100&&!VisualChildren<Button>(backgrounds).Any(x=>Convert.ToString(x.Content)=="Use selected artwork"&&x.IsEnabled);attempt++)await Task.Delay(20);
                Check(VisualChildren<Image>(backgrounds).Any(x=>x.Source!=null),"Background gallery shows downloaded artwork before applying");VisualChildren<Button>(backgrounds).First(x=>Convert.ToString(x.Content)=="Use selected artwork").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int attempt=0;attempt<100&&backgrounds.IsVisible;attempt++)await Task.Delay(20);Check(File.Exists(GameArtworkPath(selectedGame)),"Chosen background is saved in the game profile");
                var unmatched=ReadArtwork(selectedGame.Executable)??new ArtworkRecord();unmatched.gameId=0;unmatched.title=null;SaveArtwork(selectedGame.Executable,unmatched);artworkFixture.WrongMatch=true;
                OpenArtworkGallery(selectedGame,false);var picker=Application.Current.Windows.OfType<Window>().First(x=>x.Title=="Choose SteamGridDB background"&&x.IsVisible);
                var pickerMatches=VisualChildren<ComboBox>(picker).First(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="SteamGridDB game");
                for(int attempt=0;attempt<100&&pickerMatches.Items.Count==0;attempt++)await Task.Delay(20);picker.UpdateLayout();
                Check(pickerMatches.Items.Count==1&&pickerMatches.SelectedItem==null&&VisualChildren<TextBox>(picker).Any(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Search game name"&&x.Text==selectedGame.Name)
                      &&VisualChildren<TextBlock>(picker).Any(x=>x.Text.StartsWith("Select the matching game"))&&!VisualChildren<Button>(picker).First(x=>Convert.ToString(x.Content)=="Use selected artwork").IsEnabled,
                      "Without an exact SteamGridDB match the background picker shows the game selector itself instead of sending the user elsewhere");
                foreach(string theme in new[]{"dark","light"}){string savedTheme=harborPreference;harborPreference=theme;ApplyHarborTheme();picker.UpdateLayout();PumpDispatcher();CaptureVisual((FrameworkElement)picker.Content,FilePath.Combine(CaptureDir,"interface-artwork-picker-"+theme+".png"));harborPreference=savedTheme;ApplyHarborTheme();}
                pickerMatches.SelectedIndex=0;
                for(int attempt=0;attempt<100&&!VisualChildren<Button>(picker).Any(x=>Convert.ToString(x.Content)=="Use selected artwork"&&x.IsEnabled);attempt++)await Task.Delay(20);
                Check(VisualChildren<Image>(picker).Any(x=>x.Source!=null),"Selecting a game in the picker loads its artwork in place");
                VisualChildren<Button>(picker).First(x=>Convert.ToString(x.Content)=="Use selected artwork").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int attempt=0;attempt<100&&picker.IsVisible;attempt++)await Task.Delay(20);
                var matched=ReadArtwork(selectedGame.Executable);
                Check(!picker.IsVisible&&matched!=null&&matched.gameId==5&&matched.title=="Other Game","Applying artwork from the picker also saves the chosen SteamGridDB game");
                artworkFixture.WrongMatch=false;
                OpenApplicationSettings();var settingsWindow=Application.Current.Windows.OfType<Window>().First(x=>x.Title=="Application settings");
                Check(VisualChildren<PasswordBox>(settingsWindow).Any()&&VisualChildren<ComboBox>(settingsWindow).Any()&&VisualChildren<Button>(settingsWindow).Any(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Optimize storage"),"Application settings includes SteamGridDB credentials, appearance and storage controls");
                string testCacheFile=FilePath.Combine(DownloadsRoot,"optiscaler","ui-cache-test.7z");Directory.CreateDirectory(FilePath.GetDirectoryName(testCacheFile));File.WriteAllBytes(testCacheFile,new byte[4096]);
                var clearBtn=VisualChildren<Button>(settingsWindow).First(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Clear cache");
                clearBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for(int attempt=0;attempt<100&&(busy||File.Exists(testCacheFile));attempt++)await Task.Delay(20);
                Check(!File.Exists(testCacheFile),"Clear cache button in Settings removes cached archives asynchronously");
                settingsWindow.Close();await TestArtworkPrefetch();
                Capture(FilePath.Combine(CaptureDir,"interface-artwork-search.png"));
            }finally{Http.Dispose();Http=savedHttp;Environment.SetEnvironmentVariable("STEAMGRIDDB_API_KEY",savedToken);}
            OpenGameAction(selectedGame,"edit");Check(pageIndex==2&&editedIni==path,"The card editor action opens the selected game's actual INI");ShowGameLibrary();Check(libraryHome.Visibility==Visibility.Visible,"Back to games restores the card library");
        }
        static IEnumerable<T> VisualChildren<T>(DependencyObject root) where T:DependencyObject {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T)yield return (T)child;foreach(var nested in VisualChildren<T>(child))yield return nested;}
        }
        internal bool ReadyAfterTest{get{return !busy&&update.IsEnabled&&openLatest.IsEnabled&&status.Text.StartsWith("Done.");}}
        internal void Capture(string file){UpdateLayout();CaptureVisual((FrameworkElement)Content,file);}
        static void CaptureVisual(FrameworkElement root,string file){root.UpdateLayout();int width=Math.Max(1,(int)Math.Ceiling(root.ActualWidth)),height=Math.Max(1,(int)Math.Ceiling(root.ActualHeight));var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);var composite=new DrawingVisual();using(var dc=composite.RenderOpen()){/* Mica is composed by Windows and never reaches a WPF bitmap; captures use a neutral stand-in. */var backdrop=new SolidColorBrush(SolidColor("BgSidebar",harborLight));dc.DrawRectangle(backdrop,null,new Rect(0,0,width,height));}image.Render(composite);image.Render(root);if(!ExplicitDest&&TestMode)return;string full=FilePath.GetFullPath(file);Directory.CreateDirectory(FilePath.GetDirectoryName(full));var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var stream=File.Create(full))encoder.Save(stream);}
        internal void CapturePages(string folder){for(int i=0;i<pages.Count;i++){SelectPage(i);UpdateLayout();PumpDispatcher();Capture(FilePath.Combine(folder,i==0?"interface-preview.png":"interface-aba-"+(i+1)+".png"));}SelectPage(2);fullView.IsChecked=true;RenderIniRows();UpdateLayout();PumpDispatcher();Capture(FilePath.Combine(folder,"interface-all-settings.png"));quickView.IsChecked=true;SelectPage(0);}
        internal void TestIniEditor(){
            LoadPackageIni(false);string file=editedIni;SetChoice(editors["ini.fg_enabled"],"true");SetChoice(editors["ini.dx12_upscaler"],"ffx");SaveEditor();var doc=new IniDocument(file);Check(doc.Get("FrameGen","Enabled")=="true"&&doc.Get("Upscalers","Dx12Upscaler")=="ffx"&&doc.Get("DLSS","Enabled")=="auto"&&File.Exists(file+".bak"),"The graphical editor saves the correct sections and keeps a backup");
            SetChoice(editors["ini.fg_output"],"xefg");Check(!saveIni.IsEnabled&&changes.Text.Contains("requires FSR FG"),"Invalid frame-generation combinations are explained before saving");
            string before=File.ReadAllText(file);StageDefaults();Check(File.ReadAllText(file)==before&&Selected(editors["ini.fg_input"])=="nvngxfg"&&Selected(editors["ini.fg_output"])=="fsrfg"&&dirty.Count>=ProfileFields.Length+1,"Predefined values are staged without changing the INI");SaveEditor();doc=new IniDocument(file);Check(doc.Get("FrameGen","FGNvngxReplacement")=="Combo"&&doc.Get("FrameGen","Enabled")=="auto"&&dirty.Count==0,"Saving predefined values restores the built-in profile");
            File.AppendAllText(file,"\n[Custom]\n; Set any custom value\n; This comment is the hover description\nExample=original ; keep inline\n[DLSS]\nRenderPresetOverride=auto\n");LoadIni(file);
            string id=IniId("Custom","Example");Check(rawEditors.ContainsKey(id)&&((string)rawEditors[id].ToolTip).Contains("hover description")&&((string)rawEditors[id].ToolTip).Contains("keep inline"),"All settings exposes custom keys with original multi-line and inline hover help");
            rawEditors[id].Text="custom=value#1";iniSearch.Text="hover description";Check(rawEditors.Count==1&&rawEditors[id].Text=="custom=value#1","INI search includes descriptions and retains unsaved values across filtering");SaveEditor();Check(new IniDocument(file).Get("Custom","Example")=="custom=value#1"&&File.ReadAllText(file).Contains(" ; keep inline")&&iniSearch.Text=="hover description","Full editor saves custom values, keeps inline comments and retains the filter");
            iniSearch.Text="";rawEditors[IniId("FrameGen","Enabled")].Text="false";Check(Selected(editors["ini.fg_enabled"])=="false","Raw INI changes synchronize with quick controls");SetChoice(editors["ini.fg_enabled"],"true");Check(rawEditors[IniId("FrameGen","Enabled")].Text=="true","Quick controls synchronize with the full editor");
            SetChoice(editors["ini.dlss_preset"],"10");rawEditors[IniId("DLSS","RenderPresetOverride")].Text="false";SaveEditor();Check(new IniDocument(file).Get("DLSS","RenderPresetOverride")=="false"&&dirty.Count==0,"Explicit full-editor values take precedence over preset side effects");
        }
    }
    static void PumpDispatcher(){var frame=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);}
}










