using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;

// "OptiScaler changelog": what updating would bring to the user's games, then every nightly in plain words.
internal static partial class Program
{
    sealed partial class MainWindow
    {
        const int ChangelogPage=5,ChangelogStep=12;
        readonly StackPanel changelogSummary=new StackPanel(),changelogList=new StackPanel();
        readonly TextBox changelogSearch=new TextBox();
        readonly List<Control> changelogActions=new List<Control>();
        string changelogKind="";int changelogShown=ChangelogStep;

        static readonly string[][] ChangeKinds={
            // kind, filter label, row label, glyph, colour token
            new[]{"new","New","New","\uE710","Accent"},
            new[]{"fix","Fixes","Fixed","\uE90F","Success"},
            new[]{"improved","Improvements","Improved","\uE945","Warning"},
            new[]{"internal",null,"Internal","\uE943","TextMuted"}
        };

        void BuildChangelogPage()
        {
            var page=Page("OptiScaler changelog","What changed in each OptiScaler nightly, newest first.");
            var body=new DockPanel();
            var summary=Card(changelogSummary,new Thickness(16));DockPanel.SetDock(summary,Dock.Top);body.Children.Add(summary);

            var filters=new Grid{Margin=new Thickness(0,0,0,12)};
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});filters.ColumnDefinitions.Add(new ColumnDefinition());
            var kinds=Row();AutomationProperties.SetName(kinds,"Change type");
            foreach(var kind in new[]{new[]{"","All"}}.Concat(ChangeKinds.Where(x=>x[1]!=null)))
            {
                string value=kind[0];var tab=new RadioButton{Content=kind[1],GroupName="ChangelogKind",Style=(Style)FindResource("EditorTab"),IsChecked=value==""};
                AutomationProperties.SetName(tab,kind[1]);
                tab.Checked+=(s,e)=>{changelogKind=value;changelogShown=ChangelogStep;RenderChangelog();};kinds.Children.Add(tab);
            }
            filters.Children.Add(kinds);
            changelogSearch.Style=(Style)FindResource("SearchBox");changelogSearch.Tag="Search changes";changelogSearch.Width=320;changelogSearch.HorizontalAlignment=HorizontalAlignment.Right;
            changelogSearch.ToolTip="Search every listed nightly  (/ or Ctrl+F)";AutomationProperties.SetName(changelogSearch,"Search changelog");
            changelogSearch.TextChanged+=(s,e)=>{changelogShown=ChangelogStep;RenderChangelog();};
            Grid.SetColumn(changelogSearch,1);filters.Children.Add(changelogSearch);
            DockPanel.SetDock(filters,Dock.Top);body.Children.Add(filters);

            body.Children.Add(Scroll(changelogList));
            refreshNotes=LabelledCommand("Check now","Check for new nightlies","\uE72C",async()=>await LoadLatestNotes());refreshNotes.Margin=new Thickness(0);
            notesStatus.FontSize=13;notesStatus.VerticalAlignment=VerticalAlignment.Center;notesStatus.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");
            // Summary, filters and list share one comfortable reading width, aligned to the left.
            var reading=new Grid();reading.ColumnDefinitions.Add(new ColumnDefinition{MaxWidth=1200});reading.Children.Add(body);AddBody(page,reading);
        }

        void RenderChangelog()
        {
            foreach(var control in changelogActions)actions.Remove(control);changelogActions.Clear();
            var releases=ReadChangelog();List<InstalledGame> games;
            try{games=ReadLibrary().games.ToList();}catch(AppError){games=new List<InstalledGame>();}
            RenderChangelogSummary(releases,games);
            changelogList.Children.Clear();

            string query=changelogSearch.Text.Trim();bool filtered=changelogKind!=""||query.Length>0;int shown=0,matching=0;
            foreach(var release in releases)
            {
                var all=ParseNightlyChanges(release.body);
                var changes=all.Where(x=>changelogKind==""||x.Kind==changelogKind)
                    .Where(x=>query.Length==0||(x.Title+" "+x.Details+" "+x.Author+" "+release.tag).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderBy(x=>Array.FindIndex(ChangeKinds,y=>y[0]==x.Kind)).ToList();
                if(filtered&&changes.Count==0)continue;
                matching++;if(shown>=changelogShown)continue;shown++;
                changelogList.Children.Add(ChangelogEntry(release,changes,releases[0]==release,games.Where(x=>x.OptiScaler==release.tag).ToList()));
            }
            if(matching>shown)
            {
                var more=MakeButton("Show older versions",()=>{changelogShown+=ChangelogStep;RenderChangelog();});more.HorizontalAlignment=HorizontalAlignment.Left;more.Margin=new Thickness(0,4,0,12);
                changelogActions.Add(more);changelogList.Children.Add(more);
            }
            // Without any download the summary above already explains the empty page.
            if(matching==0&&releases.Count>0){var none=MutedText("No change matches this filter.",14);none.Margin=new Thickness(4,12,0,0);changelogList.Children.Add(none);}
        }

        void RenderChangelogSummary(List<NightlyRelease> releases,List<InstalledGame> games)
        {
            changelogSummary.Children.Clear();
            if(notesStatus.Parent is Panel)((Panel)notesStatus.Parent).Children.Remove(notesStatus);
            if(refreshNotes.Parent is Panel)((Panel)refreshNotes.Parent).Children.Remove(refreshNotes);
            var outdated=games.Where(x=>x.UpdateAvailable).ToList();
            string title,detail;
            if(releases.Count==0){title="Changelog not downloaded yet";detail="Check now to read the latest OptiScaler changes.";}
            else if(outdated.Count>0)
            {
                title=outdated.Count==1?outdated[0].Name+" can be updated":outdated.Count+" of your games can be updated";
                // The oldest installed nightly decides how much is new; other packages have no comparable date.
                var newer=outdated.Select(x=>ReleasesAfter(x.OptiScaler,releases)).Where(x=>x!=null).OrderByDescending(x=>x.Count).FirstOrDefault();
                detail=newer==null||newer.Count==0?"Updating keeps each game's settings.":
                    Plural(newer.Count,"newer version")+" with "+Plural(newer.Sum(x=>ParseNightlyChanges(x.body).Count),"change")+" since "+(outdated.Count==1?"the installed one":"the oldest installed one")+". Updating keeps each game's settings.";
            }
            else if(games.Count>0){title="Your games are up to date";detail="Latest version: "+NightlyTitle(releases[0])+".";}
            else{title="Latest version: "+NightlyTitle(releases[0]);detail="Add a game to start using it.";}

            var row=new DockPanel();
            var tools=Row();tools.VerticalAlignment=VerticalAlignment.Center;tools.Margin=new Thickness(16,0,0,0);DockPanel.SetDock(tools,Dock.Right);row.Children.Add(tools);
            tools.Children.Add(refreshNotes);
            if(outdated.Count>0)
            {
                var run=MakeButton(outdated.Count==1?"Update game":"Update all games",async()=>await Execute("all"),"Primary");run.Margin=new Thickness(8,0,0,0);run.IsEnabled=!busy;
                changelogActions.Add(run);tools.Children.Add(run);
            }
            var icon=new TextBlock{Text=outdated.Count>0?"\uE896":releases.Count==0?"\uE789":"\uE73E",FontFamily=SidebarIconFont,FontSize=22,Margin=new Thickness(4,0,16,0),VerticalAlignment=VerticalAlignment.Center};
            icon.SetResourceReference(TextBlock.ForegroundProperty,outdated.Count>0||releases.Count==0?"Accent":"Success");row.Children.Add(icon);
            var text=Column();text.VerticalAlignment=VerticalAlignment.Center;text.Children.Add(StrongText(title,18));var explanation=MutedText(detail,14);explanation.Margin=new Thickness(0,2,0,2);text.Children.Add(explanation);text.Children.Add(notesStatus);row.Children.Add(text);
            changelogSummary.Children.Add(row);
        }

        FrameworkElement ChangelogEntry(NightlyRelease release,List<NightlyChange> changes,bool latest,List<InstalledGame> games)
        {
            var body=Column();var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
            if(!string.IsNullOrEmpty(release.url)&&release.url.StartsWith("https://github.com/",StringComparison.OrdinalIgnoreCase))
            {
                string url=release.url;var link=LabelledCommand("GitHub","Open "+release.tag+" on GitHub","\uE774",()=>Shell(url));link.Margin=new Thickness(8,-4,-13,-4);link.VerticalAlignment=VerticalAlignment.Top;
                changelogActions.Add(link);DockPanel.SetDock(link,Dock.Right);header.Children.Add(link);
            }
            var names=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
            var date=StrongText(NightlyTitle(release),16);date.Margin=new Thickness(0,0,12,0);date.VerticalAlignment=VerticalAlignment.Center;AutomationProperties.SetHeadingLevel(date,AutomationHeadingLevel.Level2);names.Children.Add(date);
            if(latest)names.Children.Add(Pill("Latest","Accent","AccentSoft"));
            if(games.Count>0){var used=Pill("Installed in "+(games.Count==1?games[0].Name:games.Count+" games"),"TextPrimary","BgElevated");used.ToolTip=string.Join("\n",games.Select(x=>x.Name));names.Children.Add(used);}
            var tag=MutedText(release.tag,13);tag.VerticalAlignment=VerticalAlignment.Center;names.Children.Add(tag);
            header.Children.Add(names);body.Children.Add(header);
            if(changes.Count==0)body.Children.Add(MutedText("No changes were listed for this version.",14));
            foreach(var change in changes)body.Children.Add(ChangeRow(change));
            var card=Card(body,new Thickness(16,16,16,8));AutomationProperties.SetName(card,"Changes in "+release.tag);return card;
        }

        FrameworkElement ChangeRow(NightlyChange change)
        {
            var kind=ChangeKinds.First(x=>x[0]==change.Kind);
            var row=new Grid{Margin=new Thickness(0,0,0,8)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(108)});row.ColumnDefinitions.Add(new ColumnDefinition());
            var label=Row();label.VerticalAlignment=VerticalAlignment.Top;
            var glyph=new TextBlock{Text=kind[3],FontFamily=SidebarIconFont,FontSize=13,Width=22,Margin=new Thickness(0,3,0,0)};glyph.SetResourceReference(TextBlock.ForegroundProperty,kind[4]);label.Children.Add(glyph);
            var word=MutedText(kind[2],13);word.FontWeight=FontWeights.Medium;word.Margin=new Thickness(0,1,0,0);label.Children.Add(word);row.Children.Add(label);
            var text=Column();Grid.SetColumn(text,1);row.Children.Add(text);
            var title=new TextBlock{FontSize=14,TextWrapping=TextWrapping.Wrap,Text=change.Title};title.SetResourceReference(TextBlock.ForegroundProperty,change.Kind=="internal"?"TextMuted":"TextPrimary");
            if(change.Author!=null)title.ToolTip="By "+change.Author;
            text.Children.Add(title);
            if(change.Details!=null)
            {
                var details=MutedText(change.Details,13);details.Margin=new Thickness(0,2,0,4);details.Visibility=Visibility.Collapsed;
                var toggle=new Hyperlink(new Run("Show details")){TextDecorations=null};toggle.SetResourceReference(TextElement.ForegroundProperty,"Accent");
                AutomationProperties.SetName(toggle,"Show details: "+change.Title);
                toggle.Click+=(s,e)=>{bool open=details.Visibility!=Visibility.Visible;details.Visibility=open?Visibility.Visible:Visibility.Collapsed;((Run)toggle.Inlines.FirstInline).Text=open?"Hide details":"Show details";AutomationProperties.SetName(toggle,(open?"Hide details: ":"Show details: ")+change.Title);if(open)Motion.Fade(details);};
                text.Children.Add(new TextBlock(toggle){FontSize=13,Margin=new Thickness(0,1,0,0)});text.Children.Add(details);
            }
            return row;
        }

        Border Pill(string text,string foreground,string background)
        {
            var label=new TextBlock{Text=text,FontSize=13,FontWeight=FontWeights.Medium,TextWrapping=TextWrapping.NoWrap};label.SetResourceReference(TextBlock.ForegroundProperty,foreground);
            var pill=new Border{Child=label,Padding=new Thickness(8,2,8,2),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};pill.SetResourceReference(Border.BackgroundProperty,background);return pill;
        }

        bool ChangelogShows(string text){return VisualChildren<TextBlock>(changelogList).Any(x=>x.Text!=null&&x.Text.Contains(text));}

        internal void TestChangelogPage()
        {
            string saved=File.Exists(ChangelogPath)?File.ReadAllText(ChangelogPath):null;string theme=harborPreference;double width=Width,height=Height;
            try
            {
                if(saved!=null)File.Delete(ChangelogPath);
                SelectPage(ChangelogPage);UpdateLayout();
                Check(VisualChildren<TextBlock>(changelogSummary).Any(x=>x.Text=="Changelog not downloaded yet")&&refreshNotes.IsVisible&&VisualChildren<ScrollViewer>(pages[ChangelogPage]).All(x=>x.ScrollableHeight<1),"An empty changelog explains itself and offers to check now");
                string installed=ReadLibrary().games.Select(x=>x.OptiScaler).First(x=>!string.IsNullOrEmpty(x));
                Func<string,int,string,Release> release=(tag,day,body)=>new Release{tag_name=tag,published_at="2026-12-"+day+"T04:00:00Z",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/"+tag,body=body};
                CacheChangelog(new[]{
                    release("nightly-20261225",25,"### Changes Since the Last Nightly\n\n- [586c83c8](https://github.com/optiscaler/OptiScaler/commit/586c83c8) FG Overlap: expand support of generic capture (FakeMichau)\n- [444b5ee1](https://github.com/optiscaler/OptiScaler/commit/444b5ee1) Add GT-16-Rich as the fourth sharpening model (cdozdil)"),
                    release("nightly-20261224",24,"### Changes Since the Last Nightly\n\n- [be683657](https://github.com/optiscaler/OptiScaler/commit/be683657) Fix stack overflow during upscaler init (#1379) (Shiko_Tre)\n\n  > Runs the initialization on a larger stack.  \n  >  \n  > Closes #1379\n- [0b9bfde2](https://github.com/optiscaler/OptiScaler/commit/0b9bfde2) Clang fix (TheRazerMD)"),
                    release(installed,10,"- [0710a4cc](https://github.com/optiscaler/OptiScaler/commit/0710a4cc) Fixed a crash on exit in Dead Space (Michael Robles)")});
                RenderChangelog();UpdateLayout();
                Check(ChangelogShows("December 25, 2026")&&ChangelogShows("Add GT-16-Rich as the fourth sharpening model")&&ChangelogShows("Fix stack overflow during upscaler init")&&!ChangelogShows("586c83c8")&&!ChangelogShows("FakeMichau")&&!ChangelogShows("Closes #"),
                      "The changelog shows dated versions and plain sentences without hashes, authors or issue numbers");
                Check(ChangelogShows("Latest")&&ChangelogShows("Installed in "),"The changelog marks the latest version and the ones the games use");
                var toggle=VisualChildren<TextBlock>(changelogList).SelectMany(x=>x.Inlines.OfType<Hyperlink>()).First(x=>AutomationProperties.GetName(x).StartsWith("Show details: Fix stack"));
                toggle.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));UpdateLayout();
                Check(VisualChildren<TextBlock>(changelogList).Any(x=>x.IsVisible&&x.Text=="Runs the initialization on a larger stack."),"Details stay one click away");
                VisualChildren<RadioButton>(pages[ChangelogPage]).First(x=>Equals(x.Content,"Fixes")).IsChecked=true;UpdateLayout();
                Check(ChangelogShows("Fix stack overflow")&&!ChangelogShows("GT-16-Rich")&&!ChangelogShows("Clang fix"),"The Fixes filter keeps only fixes");
                VisualChildren<RadioButton>(pages[ChangelogPage]).First(x=>Equals(x.Content,"All")).IsChecked=true;
                Check(FocusPageSearch()&&changelogSearch.IsKeyboardFocused,"Ctrl+F reaches the changelog search");
                changelogSearch.Text="dead space";UpdateLayout();Check(ChangelogShows("Dead Space")&&!ChangelogShows("December 25, 2026"),"The changelog can be searched by game");
                changelogSearch.Text="no such change";UpdateLayout();Check(ChangelogShows("No change matches this filter."),"A search without results says so");
                changelogSearch.Text="";
                foreach(string mode in new[]{"dark","light"})
                {
                    harborPreference=mode;ApplyHarborTheme();
                    foreach(var size in new[]{new Size(1440,900),new Size(1024,700)})
                    {
                        Width=size.Width;Height=size.Height;UpdateLayout();PumpDispatcher();
                        Check(FitsClient(refreshNotes)&&FitsClient(changelogSearch)&&changelogList.ActualWidth>500,"The changelog fits a "+size.Width+" px window in "+mode);
                        Func<FrameworkElement,double> right=x=>x.TranslatePoint(new Point(x.ActualWidth,0),host).X;double edge=right((FrameworkElement)changelogSummary.Parent);
                        Check(changelogList.Children.OfType<FrameworkElement>().All(x=>Math.Abs(right(x)-edge)<1)&&Math.Abs(right(changelogSearch)-edge)<1,"Changelog summary, search and cards share one right edge at "+size.Width+" in "+mode);
                        Capture(Path.Combine(CaptureDir,"changelog-"+mode+"-"+size.Width+".png"));
                    }
                }
            }
            finally
            {
                Width=width;Height=height;harborPreference=theme;ApplyHarborTheme();
                if(saved!=null)File.WriteAllText(ChangelogPath,saved);else if(File.Exists(ChangelogPath))File.Delete(ChangelogPath);
                SelectPage(4);UpdateLayout();
            }
        }
    }
}
