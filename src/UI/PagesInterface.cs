using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

// The five pages of the main window and the pieces they share: action bar, facts, empty states and option cards.
internal static partial class Program
{
    sealed partial class MainWindow
    {
        // Content widths where a page gains another column (window width in DIPs).
        const double WideContent=1500,UltrawideContent=2200;
        const double TallContent=800;
        const double FormWidth=720;
        readonly List<TextBlock> pageSubtitles=new List<TextBlock>();
        string gameFilter="all",gameSort="name";
        Action<int> arrangeComponents,arrangeEditor;int layoutLevel=-1;

        // 0 = regular, 1 = wide (16:9 full screen), 2 = ultrawide. Pages only rearrange when the level changes.
        void ArrangeForSize()
        {
            if(host.ActualWidth<=0)return;
            foreach(var subtitle in pageSubtitles)subtitle.Visibility=host.ActualHeight>=TallContent?Visibility.Visible:Visibility.Collapsed;
            // The pages that rearrange always have the full width; the library beside its list must not switch them back and forth.
            int level=canvas.ActualWidth>=UltrawideContent?2:canvas.ActualWidth>=WideContent?1:0;
            if(layoutLevel==level)return;
            layoutLevel=level;arrangeComponents(level);arrangeEditor(level);
        }

        // Fixed bar under a page: the primary action first, its state right beside it.
        Border ActionBar(params UIElement[] items)
        {
            var row=new DockPanel();
            foreach(var item in items){DockPanel.SetDock(item,Dock.Left);row.Children.Add(item);}
            var bar=Card(row,new Thickness(12));bar.Margin=new Thickness(0,12,0,0);
            return bar;
        }

        // Icon, one sentence and an optional action, for lists that have nothing to show.
        StackPanel EmptyState(string glyph,TextBlock message,params UIElement[] tools)
        {
            var panel=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24)};
            var icon=new TextBlock{Text=glyph,FontFamily=IconFont,FontSize=32,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,12)};
            icon.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");panel.Children.Add(icon);
            message.FontSize=14;message.TextAlignment=TextAlignment.Center;message.HorizontalAlignment=HorizontalAlignment.Center;message.MaxWidth=420;
            message.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");panel.Children.Add(message);
            if(tools.Length>0)
            {
                var row=Row();row.HorizontalAlignment=HorizontalAlignment.Center;row.Margin=new Thickness(0,16,0,0);
                foreach(var tool in tools)row.Children.Add(tool);panel.Children.Add(row);
            }
            return panel;
        }

        // Label above value, in columns.
        FrameworkElement Facts(double minColumn,IEnumerable<KeyValuePair<string,string>> facts)
        {
            var grid=new HarborColumns{MinColumn=minColumn,MaxColumns=4,Gap=16};
            foreach(var fact in facts)
            {
                var cell=Column();cell.Children.Add(MutedText(fact.Key,13));
                var value=StrongText(fact.Value);value.ToolTip=fact.Value;value.TextWrapping=TextWrapping.NoWrap;value.TextTrimming=TextTrimming.CharacterEllipsis;
                Typography.SetNumeralAlignment(value,FontNumeralAlignment.Tabular);
                AutomationProperties.SetName(value,fact.Key+": "+fact.Value);cell.Children.Add(value);grid.Children.Add(cell);
            }
            return grid;
        }

        static string StatusToken(InstalledGame game)
        {
            return GameIssueKind(game)!=null?"Warning":game.UpdateAvailable?"Info":"Success";
        }

        // The state's colour lives in the dot; the words stay readable text, so colour never carries meaning alone.
        FrameworkElement StatusLine(InstalledGame game,string suffix="",bool overArt=false)
        {
            var line=new DockPanel();
            var dot=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Margin=new Thickness(1,2,8,0),VerticalAlignment=VerticalAlignment.Center};
            dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,StatusToken(game));line.Children.Add(dot);
            var words=new TextBlock{Text=game.Status+suffix,FontSize=14,TextWrapping=TextWrapping.Wrap};
            words.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");AutomationProperties.SetName(words,"Game status: "+game.Status);
            if(overArt)ShadowOverArt(words);line.Children.Add(words);
            return line;
        }

        // Selectable cards over an existing combo, which stays the single source of the value.
        HarborColumns OptionCards(ComboBox model,string name,double minColumn,Dictionary<string,string> descriptions)
        {
            var panel=new HarborColumns{MinColumn=minColumn,MaxColumns=4,Gap=8};AutomationProperties.SetName(panel,name);
            foreach(var option in model.Items.OfType<Choice>())
            {
                var text=Column();text.Children.Add(StrongText(option.Label));
                string description;if(descriptions.TryGetValue(option.Value,out description)){var note=MutedText(description,13);note.Margin=new Thickness(0,2,0,0);text.Children.Add(note);}
                var card=new RadioButton{Content=text,Style=(Style)FindResource("OptionCard"),GroupName=name,Tag=option.Value,IsChecked=Selected(model)==option.Value};
                AutomationProperties.SetName(card,option.Label);AutomationProperties.SetHelpText(card,description??"");
                string value=option.Value;card.Checked+=(s,e)=>{if(Selected(model)!=value)SetChoice(model,value);};
                panel.Children.Add(card);Watch(card);
            }
            model.SelectionChanged+=(s,e)=>{foreach(RadioButton card in panel.Children)card.IsChecked=(string)card.Tag==Selected(model);};
            return panel;
        }

        // One managed component: name, installed version and its own commands.
        StackPanel ComponentBlock(string title,TextBlock version,params UIElement[] commands)
        {
            var block=Column();block.Children.Add(MutedText(title,13));
            version.Margin=new Thickness(0,2,0,8);version.FontWeight=FontWeights.Medium;version.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
            Typography.SetNumeralAlignment(version,FontNumeralAlignment.Tabular);block.Children.Add(version);
            var row=new WrapPanel();foreach(var command in commands)row.Children.Add(command);block.Children.Add(row);
            return block;
        }

        void BuildUpdatePage(){
            var page=Page("Components","OptiScaler nightly, Streamline and DLSS Enabler. Install and Update prepare them automatically; use this page to refresh or replace them yourself.");
            packageVersion.FontSize=18;
            update=MakeButton("Prepare nightly",async()=>await Execute("prepare"),"Primary");update.Margin=new Thickness(0,0,8,0);
            updateEnabler=MakeButton("Update DLSS Enabler",async()=>await BrowseAndUpdateDlssEnabler());updateEnabler.Margin=new Thickness(0,0,8,0);
            updateEnabler.ToolTip="Select a downloaded DLSS Enabler version.dll (or dlss-enabler-headless.dll) to replace source/dlssenabler/version.dll and refresh the prepared package. Updating games does this by itself when your Downloads folder has a newer version.";
            var updateStreamline=MakeButton("Update Streamline",async()=>await Execute("streamline"));updateStreamline.Margin=new Thickness(0);
            openLatest=IconCommand("Open package folder","\uE8B7",OpenReady);
            openEnablerFolder=IconCommand("Open DLSS Enabler folder","\uE838",OpenDlssEnablerFolder);
            openEnablerFolder.ToolTip="Open source/dlssenabler folder for manual replacement";
            var components=new HarborColumns{MinColumn=240,MaxColumns=3,Gap=24};
            components.Children.Add(ComponentBlock("OptiScaler nightly",packageVersion,update,openLatest));
            components.Children.Add(ComponentBlock("NVIDIA Streamline",streamVersion,updateStreamline));
            components.Children.Add(ComponentBlock("Frame generation",enablerVersion,updateEnabler,openEnablerFolder));
            var prepared=Column();var preparedTitle=SectionHeading("Local package","\uE7B8");preparedTitle.Margin=new Thickness(0,0,0,12);
            prepared.Children.Add(preparedTitle);prepared.Children.Add(components);
            var packageCard=Card(prepared,new Thickness(16));packageCard.VerticalAlignment=VerticalAlignment.Top;

            var activityBody=new DockPanel();
            var activityTitle=SectionHeading("Activity","\uE81C");activityTitle.MinHeight=36;activityTitle.Margin=new Thickness(0,0,0,4);
            DockPanel.SetDock(activityTitle,Dock.Top);activityBody.Children.Add(activityTitle);
            activity.Style=(Style)FindResource("FlatText");activity.IsReadOnly=true;activity.VerticalContentAlignment=VerticalAlignment.Top;activity.TextWrapping=TextWrapping.Wrap;activity.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            AutomationProperties.SetName(activity,"Activity");activity.Tag="Operations you run appear here.";
            activity.FontFamily=new FontFamily("Cascadia Mono, Consolas");activity.FontSize=13;
            activityBody.Children.Add(activity);
            var activityCard=Card(activityBody,new Thickness(16,12,12,12));

            var layout=new Grid();layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});layout.RowDefinitions.Add(new RowDefinition());
            foreach(var card in new[]{packageCard,activityCard})layout.Children.Add(card);
            arrangeComponents=level=>{bool wide=level>0;
                // Narrow: package on top, activity below. Wide: two columns that use the full height.
                layout.ColumnDefinitions.Clear();
                if(wide)layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(380)});
                layout.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetRowSpan(packageCard,wide?2:1);
                Grid.SetRow(activityCard,wide?0:1);Grid.SetRowSpan(activityCard,wide?2:1);Grid.SetColumn(activityCard,wide?1:0);
                packageCard.Margin=wide?new Thickness(0,0,12,0):new Thickness(0,0,0,12);activityCard.Margin=new Thickness(0);
            };
            arrangeComponents(0);AddBody(page,layout);
        }

        HarborColumns proxyOptions,installOptions;Button installOptionsToggle;readonly StackPanel installChecks=new StackPanel();
        void BuildInstallPage(){
            var page=Page("Add a game","Choose the game and install. The recommended options are already set.");
            var game=Column();game.Children.Add(SectionHeading("Game","\uE7FC"));
            var gameHint=MutedText("Select the game's .exe file. For Unreal Engine games it is usually the one inside Binaries\\Win64.");gameHint.Margin=new Thickness(0,4,0,0);game.Children.Add(gameHint);
            var gameRow=new Grid{Margin=new Thickness(0,12,0,0)};
            gameRow.ColumnDefinitions.Add(new ColumnDefinition());gameRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            gamePath.IsReadOnly=true;gamePath.Text=Settings.Get("game.executable");gamePath.Tag="Choose the game executable";
            gamePath.ToolTip=string.IsNullOrWhiteSpace(gamePath.Text)?"Choose the Windows x64 game executable.":gamePath.Text;gamePath.TextChanged+=(s,e)=>gamePath.ToolTip=gamePath.Text;gamePath.Margin=new Thickness(0,0,8,0);
            AutomationProperties.SetName(gamePath,"Game executable");gameRow.Children.Add(gamePath);
            var browse=MakeButton("Browse",SelectGame);Grid.SetColumn(browse,1);browse.Margin=new Thickness(0);gameRow.Children.Add(browse);game.Children.Add(gameRow);

            var package=PackageField(packages);package.Margin=new Thickness(0);
            packages.Tag="Latest official nightly";Watch(packages);
            packages.ToolTip="Latest official nightly checks GitHub and prepares the newest package during Install. Choose a prepared package to install a specific version.";
            packages.SelectionChanged+=(s,e)=>RefreshInstallAction();
            patcher.Content="Add OptiPatcher";patcher.ToolTip="Adds OptiPatcher when the game is supported.";
            patcher.IsChecked=Settings.Get("game.optipatcher")=="auto";patcher.Margin=new Thickness(0,12,0,0);((Panel)package).Children.Add(patcher);Watch(patcher);

            var loader=Column();loader.Children.Add(SectionHeading("Load method","\uE8AB"));
            proxies.Items.Add(new Choice("auto","Automatic"));
            proxies.Items.Add(new Choice("dxgi","dxgi.dll"));proxies.Items.Add(new Choice("asi","OptiScaler.asi + ASI loader"));proxies.Items.Add(new Choice("winmm","winmm.dll"));
            SetChoice(proxies,Settings.Get("game.proxy"));
            proxyOptions=OptionCards(proxies,"Load method",180,new Dictionary<string,string>{
                {"auto","Picks a loader this game does not already use."},{"dxgi","The usual choice for DirectX 11 and 12 games."},
                {"asi","For games that already use an ASI loader or other mods."},{"winmm","An alternative when dxgi.dll is taken."}});
            proxyOptions.Margin=new Thickness(0,12,0,0);loader.Children.Add(proxyOptions);proxies.SelectionChanged+=(s,e)=>RefreshInstallAction();

            var review=Column();review.Children.Add(SectionHeading("Before you install","\uE73E"));
            installChecks.Margin=new Thickness(0,12,0,0);review.Children.Add(installChecks);
            var note=MutedText("Files that are replaced are backed up first. Installation stops without changes if the game is running.");note.Margin=new Thickness(0,8,0,0);review.Children.Add(note);

            installOptions=Columns(400,2,Card(package,new Thickness(16)),Card(loader,new Thickness(16)));
            installOptionsToggle=MakeButton("Advanced options",()=>ShowInstallOptions(installOptions.Visibility!=Visibility.Visible),"Quiet");
            installOptionsToggle.HorizontalAlignment=HorizontalAlignment.Left;installOptionsToggle.Margin=new Thickness(0,8,0,8);installOptionsToggle.Padding=new Thickness(12,8,16,8);
            var columns=Column();columns.Children.Add(Columns(400,2,Card(game,new Thickness(16)),Card(review,new Thickness(16))));columns.Children.Add(installOptionsToggle);columns.Children.Add(installOptions);
            install=MakeButton("Install",async()=>await Execute("game"),"Primary");install.Margin=new Thickness(0,0,8,0);
            var bar=ActionBar(install,
                LabelledCommand("Game folder","Open game folder","\uE8B7",()=>{if(File.Exists(gamePath.Text))Shell(System.IO.Path.GetDirectoryName(gamePath.Text));else status.Text="Choose a valid game executable first.";}),
                LabelledCommand("Open INI","Open game configuration","\uE8A5",OpenGameIni),new Border());
            foreach(var tool in ((Panel)bar.Child).Children.OfType<Button>().Skip(1)){tool.Margin=new Thickness(0,0,4,0);tool.VerticalAlignment=VerticalAlignment.Center;}
            AddBody(page,new BarBelow(Scroll(columns),bar));
            ShowInstallOptions(Selected(proxies)!="auto");
        }
        // Package, OptiPatcher and load method have good defaults, so they stay folded unless one was changed before.
        void ShowInstallOptions(bool open)
        {
            installOptions.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            var label=Row();var chevron=new TextBlock{Text=open?"\uE70E":"\uE70D",FontFamily=IconFont,FontSize=12,Margin=new Thickness(0,1,8,0),VerticalAlignment=VerticalAlignment.Center};
            label.Children.Add(chevron);label.Children.Add(new TextBlock{Text="Advanced options",FontSize=14,VerticalAlignment=VerticalAlignment.Center});installOptionsToggle.Content=label;
            installOptionsToggle.ToolTip="Package version, OptiPatcher and load method";
            AutomationProperties.SetName(installOptionsToggle,"Advanced options");AutomationProperties.SetItemStatus(installOptionsToggle,open?"Expanded":"Collapsed");
            if(open&&IsLoaded)Motion.Enter(installOptions,6);
        }

        // What Install will do with the current choices, so a disabled button always has a visible reason.
        void RefreshInstallAction(){
            if(install==null)return;
            bool hasGame=File.Exists(gamePath.Text),hasPackage=SelectedPackage()!=null;
            install.IsEnabled=!busy&&hasPackage&&hasGame;
            installChecks.Children.Clear();
            Action<bool,string> line=(done,text)=>{
                var row=new DockPanel{Margin=new Thickness(0,0,0,6)};
                var glyph=new TextBlock{Text=done?"\uE73E":"\uEA3A",FontFamily=IconFont,FontSize=14,Width=24,Margin=new Thickness(0,2,0,0)};
                glyph.SetResourceReference(TextBlock.ForegroundProperty,done?"Success":"TextMuted");row.Children.Add(glyph);
                var label=new TextBlock{Text=text,FontSize=14};label.SetResourceReference(TextBlock.ForegroundProperty,done?"TextPrimary":"TextMuted");
                AutomationProperties.SetName(label,(done?"Ready: ":"Pending: ")+text);row.Children.Add(label);installChecks.Children.Add(row);
            };
            line(hasGame,hasGame?System.IO.Path.GetFileName(gamePath.Text)+" selected":"Choose the game executable");
            line(hasPackage,!hasPackage?"Choose a package":SelectedPackage()==AutomaticPackage?"The newest nightly is prepared during Install when needed":System.IO.Path.GetFileName(SelectedPackage())+" is ready");
            var loader=proxies.SelectedItem as Choice;line(loader!=null,"Load method: "+(loader==null?"not selected":loader.Label));
        }

        void BuildLibraryPage(){
            var page=Page("Games","Select a game to update or configure it.");
            // The top bar already names the page, so the selected game and its artwork start at the top.
            page.Children[0].Visibility=Visibility.Collapsed;
            var home=new Grid();libraryHome=home;

            // The list sits beside the content, on the window material like the top bar.
            var pane=new DockPanel{Margin=new Thickness(12,4,12,12),Visibility=Visibility.Collapsed};gamePane=pane;
            AutomationProperties.SetName(pane,"Game list");Grid.SetRow(pane,1);canvas.Children.Insert(1,pane);
            gamePaneDivider=new GridSplitter{Width=8,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Stretch,Background=Token("Transparent"),ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.CurrentAndNext,Focusable=false,ToolTip="Drag to resize the game list",Visibility=Visibility.Collapsed};
            Grid.SetRow(gamePaneDivider,1);canvas.Children.Add(gamePaneDivider);

            gameSearch.Style=(Style)FindResource("SearchBox");gameSearch.Tag="Search games";gameSearch.ToolTip="Search games by name, path or version  (/ or Ctrl+F)";
            AutomationProperties.SetName(gameSearch,"Search games");gameSearch.TextChanged+=(s,e)=>RefreshGames();Watch(gameSearch);
            DockPanel.SetDock(gameSearch,Dock.Top);pane.Children.Add(gameSearch);

            var summary=new DockPanel{Margin=new Thickness(12,8,0,8)};DockPanel.SetDock(summary,Dock.Top);pane.Children.Add(summary);
            var icons=Row();DockPanel.SetDock(icons,Dock.Right);summary.Children.Add(icons);
            var view=MenuCommand("Filter and sort","\uE71C",FillViewMenu);icons.Children.Add(view);
            // Occasional commands live in one labelled menu instead of a row of icons.
            var more=MenuCommand("More library actions","\uE712",null);icons.Children.Add(more);
            Func<string,string,Action,MenuItem> entry=(label,glyph,run)=>MenuEntry(more,label,glyph,run);
            entry("Scan for games again","\uE72C",()=>{using(var gate=AcquireLock(2000))DiscoverGames();RefreshGames();});
            entry("Import installed game\u2026","\uE8B5",ImportInstalled).ToolTip="Register a game where OptiScaler Tools already installed OptiScaler.";
            removeMissing=entry("Remove missing games","\uE74D",()=>{int n=RemoveMissingGames();RefreshGames();status.Text=n==0?"No missing games found.":"Removed "+n+" missing game entr"+(n==1?"y.":"ies.");});
            removeMissing.ToolTip="Remove registered games whose executable is no longer on disk.";
            gameCount.FontSize=13;gameCount.TextTrimming=TextTrimming.CharacterEllipsis;gameCount.VerticalAlignment=VerticalAlignment.Center;gameCount.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");summary.Children.Add(gameCount);

            var commands=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,8,0,0)};DockPanel.SetDock(commands,Dock.Bottom);pane.Children.Add(commands);
            updateAll=MakeButton("Update all",async()=>await Execute("all"));updateAll.ToolTip="Update every game with the newest nightly and DLSS Enabler";
            var addGame=MakeButton("Add a game",()=>SelectPage(1));addGame.ToolTip="Install OptiScaler into another game  (Alt+3)";AutomationProperties.SetName(addGame,"Add a game");
            updateAll.Margin=new Thickness(0,0,4,0);addGame.Margin=new Thickness(4,0,0,0);
            foreach(var button in new[]{updateAll,addGame}){button.FontSize=14;button.Padding=new Thickness(4,8,4,8);commands.Children.Add(button);}

            gameList.HorizontalContentAlignment=HorizontalAlignment.Stretch;gameList.SelectionMode=SelectionMode.Single;ScrollViewer.SetHorizontalScrollBarVisibility(gameList,ScrollBarVisibility.Disabled);Watch(gameList);
            AutomationProperties.SetName(gameList,"Installed games");
            gameList.ItemContainerStyle=(Style)FindResource("ListRow");gameList.ItemTemplate=(DataTemplate)FindResource("GameRow");
            gameList.AddHandler(Button.ClickEvent,new RoutedEventHandler(GameCardAction));
            gameList.SelectionChanged+=(s,e)=>RefreshGameSelection();gameList.MouseDoubleClick+=(s,e)=>{if(!busy&&gameList.SelectedItem!=null)OpenGameAction(SelectedGame(),"update");};pane.Children.Add(gameList);

            var rowMenu=new ContextMenu{Style=(Style)FindResource(typeof(ContextMenu))};gameList.ContextMenu=rowMenu;
            gameList.ContextMenuOpening+=(s,e)=>{
                // CursorLeft is negative when the menu key opened it; a click has to be on a row.
                var row=e.OriginalSource as DependencyObject;while(row!=null&&!(row is ListBoxItem)&&row is Visual)row=VisualTreeHelper.GetParent(row);
                var game=gameList.SelectedItem as InstalledGame;if(busy||game==null||(e.CursorLeft>=0&&!(row is ListBoxItem))){e.Handled=true;return;}
                FillGameMenu(rowMenu,game,true);
            };

            // The hero clips its content, so it reaches into the page margin itself to keep room for the scroll bar.
            gameHero.Margin=new Thickness(0,0,-12,0);home.Children.Add(gameHero);
            gameViews.Children.Add(home);gameWorkflow.Margin=new Thickness(0,0,0,8);var workflowScroll=Scroll(gameWorkflow);workflowScroll.Visibility=Visibility.Collapsed;gameViews.Children.Add(workflowScroll);AddBody(page,gameViews);
            foreach(var choice in new[]{new Choice("dxgi","dxgi.dll"),new Choice("asi",".asi + version.dll"),new Choice("winmm","winmm.dll")})managedProxy.Items.Add(choice);
        }

        // A labelled "More" button that opens a menu below itself.
        Button MoreMenu(string name)
        {
            var menu=new ContextMenu{Style=(Style)FindResource(typeof(ContextMenu))};Button more=null;
            more=LabelledCommand("More",name,"\uE712",()=>{menu.PlacementTarget=more;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;});
            more.Margin=new Thickness(0);more.ContextMenu=menu;return more;
        }

        // An icon button that opens a menu below itself; the menu can be filled each time it opens.
        Button MenuCommand(string name,string glyph,Action<ContextMenu> fill)
        {
            var menu=new ContextMenu{Style=(Style)FindResource(typeof(ContextMenu))};Button button=null;
            button=IconCommand(name,glyph,()=>{if(fill!=null)fill(menu);menu.PlacementTarget=button;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;});
            button.Margin=new Thickness(0);button.ContextMenu=menu;return button;
        }

        MenuItem MenuEntry(ContextMenu menu,string label,string glyph,Action run)
        {
            var item=new MenuItem{Header=label,Tag=glyph,Style=(Style)FindResource(typeof(MenuItem))};AutomationProperties.SetName(item,label);
            item.Click+=(s,e)=>{if(busy)return;try{run();}catch(Exception ex){ShowError(ex);}};menu.Items.Add(item);return item;
        }

        void FillViewMenu(ContextMenu menu)
        {
            menu.Items.Clear();
            Action<string,bool,Action> option=(label,current,choose)=>{
                var item=MenuEntry(menu,label,current?"\uE73E":"",()=>{choose();RefreshGames();});if(current)AutomationProperties.SetItemStatus(item,"Selected");};
            option("All games",gameFilter=="all",()=>gameFilter="all");
            option("Updates available",gameFilter=="updates",()=>gameFilter="updates");
            option("Needs attention",gameFilter=="attention",()=>gameFilter="attention");
            menu.Items.Add(new Separator());
            option("Sort by name",gameSort=="name",()=>gameSort="name");
            option("Sort by last update",gameSort=="updated",()=>gameSort="updated");
        }

        // Everything one game offers, for its row's context menu and for Manage.
        void FillGameMenu(ContextMenu menu,InstalledGame game,bool withActions)
        {
            menu.Items.Clear();
            bool present=File.Exists(game.Executable);string next=game.PrimaryAction;
            if(withActions)
            {
                if(next=="update")MenuEntry(menu,"Update","\uE895",()=>{gameList.SelectedItem=game;RunCardUpdate();});
                else if(next=="repair")MenuEntry(menu,"Review and repair","\uE90F",()=>OpenGameAction(game,"update"));
                else if(next=="locate")MenuEntry(menu,"Locate .exe","\uE721",()=>LocateMissingGame(game));
                if(present)MenuEntry(menu,"Configure","\uE713",()=>OpenGameAction(game,"configure"));
                menu.Items.Add(new Separator());
            }
            MenuEntry(menu,"Open game page","\uE8A7",()=>OpenGameAction(game,"update"));
            if(present)
            {
                MenuEntry(menu,"Installation","\uE7B8",()=>OpenGameAction(game,"installation"));
                MenuEntry(menu,"Appearance & files","\uEB9F",()=>OpenGameAction(game,"more"));
                menu.Items.Add(new Separator());
                MenuEntry(menu,"Edit INI file","\uE9E9",()=>OpenGameAction(game,"edit"));
                MenuEntry(menu,"Open folder","\uE8B7",()=>Shell(game.Folder));
                if(next=="update"&&NightlyStamp(GameUpdateTarget(game)??"")!=null)MenuEntry(menu,"See what's new","\uE789",()=>SelectPage(ChangelogPage));
            }
            menu.Items.Add(new Separator());
            MenuEntry(menu,"Remove from list\u2026","\uE894",()=>ForgetWithConfirmation(game)).ToolTip="Forget this game. Its files are not changed.";
        }

        MenuItem MenuEntry(Button more,string label,string glyph,Action run)
        {
            var item=new MenuItem{Header=label,Tag=glyph,Style=(Style)FindResource(typeof(MenuItem))};AutomationProperties.SetName(item,label);
            item.Click+=(s,e)=>{try{run();}catch(Exception ex){ShowError(ex);}};more.ContextMenu.Items.Add(item);Watch(item);return item;
        }

        void BuildLogsPage(){
            var page=Page("Activity","What the app did, step by step. Useful when something goes wrong.");
            useGui.IsChecked=Settings.Bool("app.gui");
            openAfter.IsChecked=Settings.Bool("app.open_output");
            var body=new Grid();body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});body.RowDefinitions.Add(new RowDefinition());
            var filters=new Grid{Margin=new Thickness(0,0,0,12)};
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(4,GridUnitType.Star)});
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(5,GridUnitType.Star),MaxWidth=560});
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(170)});
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            search.Style=(Style)FindResource("SearchBox");search.Tag="Search logs";search.ToolTip="Search messages or error codes  (/ or Ctrl+F)";search.Margin=new Thickness(0,0,12,0);
            AutomationProperties.SetName(search,"Search logs");filters.Children.Add(search);
            UseCompactCombo(logFiles,"Log session");logFiles.Tag="No saved sessions";logFiles.Margin=new Thickness(0,0,4,0);
            Grid.SetColumn(logFiles,1);filters.Children.Add(logFiles);
            loadLogSession=LabelledCommand("Load","Load log session","\uE8A5",LoadLog);loadLogSession.Margin=new Thickness(0,0,8,0);
            logFiles.SelectionChanged+=(s,e)=>loadLogSession.IsEnabled=!busy&&logFiles.SelectedItem!=null;
            Grid.SetColumn(loadLogSession,2);filters.Children.Add(loadLogSession);
            UseCompactCombo(levels,"Log severity");
            levels.Items.Add("All events");levels.Items.Add("Warnings + errors");levels.Items.Add("Errors only");
            levels.SelectedIndex=0;levels.Margin=new Thickness(0,0,8,0);Grid.SetColumn(levels,3);filters.Children.Add(levels);
            var links=logsMore=MoreMenu("More activity actions");
            MenuEntry(links,"Open logs folder","\uE8B7",()=>{Directory.CreateDirectory(LogsRoot);Shell(LogsRoot);});
            MenuEntry(links,"Open last result","\uF0E3",()=>{string p=System.IO.Path.Combine(LogsRoot,"latest-run.json");if(File.Exists(p))Shell(p);else status.Text="No completed session summary is available yet.";});
            // Summary of the local usage journal (output/.logs/usage) for planning optimisations.
            var usageReport=MenuEntry(links,"Open usage report","\uE9D2",()=>{try{string report=WriteUsageReport(30);SetStatus("Usage report saved: "+System.IO.Path.GetFileName(report),"success");if(!TestMode)Shell(report);}catch(Exception ex){SetStatus(DescribeException(ex),"error");}});
            usageReport.ToolTip=UsageEnabled||TestMode?"Open usage report (last 30 days)":"Usage diagnostics are off (app.usage_log = false in OptiScaler-Tools.toml)";
            Grid.SetColumn(links,4);filters.Children.Add(links);body.Children.Add(filters);
            levels.SelectionChanged+=(s,e)=>RenderLogs();search.TextChanged+=(s,e)=>RenderLogs();
            logs.IsReadOnly=true;logs.CanUserAddRows=false;logs.CanUserDeleteRows=false;logs.AutoGenerateColumns=false;logs.SelectionMode=DataGridSelectionMode.Single;logs.ItemsSource=visibleRows;
            AutomationProperties.SetName(logs,"Activity log events");
            logs.Columns.Add(new DataGridTextColumn{Header="Time",Binding=new Binding("Time"),Width=96});
            logs.Columns.Add(new DataGridTemplateColumn{Header="Level",SortMemberPath="Level",Width=92,CellTemplate=LogLevelTemplate()});
            // Text that does not fit ends in an ellipsis and is shown whole on hover.
            Func<string,Style> trimmed=field=>{var text=new Style(typeof(TextBlock));text.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));text.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(field)));return text;};
            logs.Columns.Add(new DataGridTextColumn{Header="Code",Binding=new Binding("Code"),Width=232,ElementStyle=trimmed("Code")});
            logs.Columns.Add(new DataGridTextColumn{Header="Event",Binding=new Binding("Message"),Width=new DataGridLength(1,DataGridLengthUnitType.Star),ElementStyle=trimmed("Message")});
            var logArea=new Grid();logArea.Children.Add(logs);
            emptyLog.Text="No events yet. Run an operation or load a session.";
            loadLastLog=MakeButton("Load latest session",()=>{if(logFiles.Items.Count>0){logFiles.SelectedIndex=0;LoadLog();}});loadLastLog.Margin=new Thickness(0);
            emptyLogs=EmptyState("\uE81C",emptyLog,loadLastLog);logArea.Children.Add(emptyLogs);
            var card=Card(logArea,new Thickness(6));card.Margin=new Thickness(0);Grid.SetRow(card,1);body.Children.Add(card);AddBody(page,body);
        }
        StackPanel emptyLogs;Button loadLastLog,logsMore;

        // Severity as shape + word + semantic colour.
        static DataTemplate LogLevelTemplate()
        {
            var row=new FrameworkElementFactory(typeof(StackPanel));row.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
            var glyph=new FrameworkElementFactory(typeof(TextBlock));glyph.Name="Glyph";glyph.SetValue(TextBlock.TextProperty,"\uE946");glyph.SetValue(TextBlock.FontFamilyProperty,IconFont);
            glyph.SetValue(TextBlock.FontSizeProperty,13.0);glyph.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,6,0));glyph.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);glyph.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");row.AppendChild(glyph);
            var word=new FrameworkElementFactory(typeof(TextBlock));word.Name="Word";word.SetBinding(TextBlock.TextProperty,new Binding("Level"));word.SetValue(TextBlock.FontSizeProperty,13.0);word.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");row.AppendChild(word);
            var template=new DataTemplate(typeof(UiLogRow)){VisualTree=row};
            foreach(var level in new[]{new[]{"WARN","\uE7BA","Warning"},new[]{"ERROR","\uE783","Error"}})
            {
                var trigger=new DataTrigger{Binding=new Binding("Level"),Value=level[0]};
                trigger.Setters.Add(new Setter(TextBlock.TextProperty,level[1],"Glyph"));
                foreach(string part in new[]{"Glyph","Word"})trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty,new DynamicResourceExtension(level[2]),part));
                trigger.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.Medium,"Word"));template.Triggers.Add(trigger);
            }
            return template;
        }
    }
}
