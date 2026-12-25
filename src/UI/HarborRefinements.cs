using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

internal static partial class Program {
    sealed partial class MainWindow {
        sealed class ActionText:TextBlock {public string Label;public override string ToString(){return Label;}}
        object ActionLabel(string label){
            string key=label.ToLowerInvariant();
            string glyph=key.Contains("hide")?"\uE700":key.Contains("config")||key.Contains("settings")?"\uE713":key.Contains("update")?"\uE895":key.Contains("refresh")||key.Contains("reload")?"\uE72C":key.Contains("background")||key.Contains("artwork")||key.Contains("icon")?"\uEB9F":key.Contains("folder")?"\uE8B7":key.Contains("save")?"\uE74E":key.Contains("remove")?"\uE74D":key.Contains("back")?"\uE72B":key.Contains("search")?"\uE721":key.Contains("install")?"\uE896":"\uE8A7";
            if(key=="quick controls")glyph="\uE945";
            else if(key=="models & profiles")glyph="\uE950";
            else if(key=="prepare nightly")glyph="\uE896";
            else if(key=="browse")glyph="\uE8B7";
            else if(key.Contains("configuration")||key=="config")glyph="\uE713";
            else if(key.Contains("proxy"))glyph="\uE8AB";
            else if(key.Contains("patcher"))glyph="\uE90F";
            else if(key.Contains("identification")||key.Contains("name"))glyph="\uE77B";
            else if(key.Contains("api"))glyph="\uE192";
            else if(key.Contains("icon"))glyph="\uE7FC";
            else if(key.Contains("local"))glyph="\uE8B5";
            else if(key.Contains("forget"))glyph="\uE894";
            else if(key.Contains("profile"))glyph="\uE8A5";
            else if(key.Contains("installed games"))glyph="\uE7FC";
            else if(key=="add a game")glyph="\uE710";
            else if(key=="see what's new")glyph="\uE789";
            else if(key=="show older versions")glyph="\uE81C";
            else if(key.Contains("optimize"))glyph="\uE945";
            else if(key.Contains("old files"))glyph="\uE823";
            else if(key.Contains("clear cache")||key.Contains("remove missing")||key.Contains("remove entry"))glyph="\uE74D";
            else if(key.Contains("repair"))glyph="\uE90F";
            else if(key.Contains("locate"))glyph="\uE721";
            else if(key.Contains("logs")||key=="activity")glyph="\uE81C";
            // Verbs win over the noun they act on.
            if(key.StartsWith("save "))glyph="\uE74E";
            else if(key.StartsWith("revert"))glyph="\uE7A7";
            else if(key.StartsWith("retry")||key=="try again")glyph="\uE72C";
            else if(key.StartsWith("apply")||key.StartsWith("use selected"))glyph="\uE73E";
            else if(key.StartsWith("edit ini")||key=="all settings")glyph="\uE9E9";
            else if(key.StartsWith("manage"))glyph="\uE76C";
            else if(key=="steamgriddb"||key=="get key"||key=="get api key"||key=="identify online"||key.StartsWith("select game in"))glyph="\uE774";
            else if(key=="clear search")glyph="\uE711";
            else if(key=="change load method")glyph="\uE8AB";
            else if(key=="components")glyph="\uE74C";
            else if(key=="detect from steam")glyph="\uE721";
            var text=new ActionText{Label=label,VerticalAlignment=VerticalAlignment.Center};
            text.SetBinding(TextBlock.ForegroundProperty,new System.Windows.Data.Binding("Foreground"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor,typeof(Control),1)});
            text.Inlines.Add(new Run(glyph){FontFamily=SidebarIconFont,FontSize=15,BaselineAlignment=BaselineAlignment.Center});
            text.Inlines.Add(new Run("  "+label){BaselineAlignment=BaselineAlignment.Center});return text;
        }
        UIElement ManagementGroup(string title,string glyph,params Button[] buttons)
        {
            var section=new StackPanel();
            var heading=SectionHeading(title,glyph);heading.Margin=new Thickness(6,0,0,8);section.Children.Add(heading);
            foreach(var button in buttons)
            {
                button.HorizontalContentAlignment=HorizontalAlignment.Left;
                button.MinHeight=36;button.Margin=new Thickness(0,0,0,2);
                button.Padding=new Thickness(8,6,8,6);button.FontSize=14;section.Children.Add(button);
            }
            var card=Card(section,new Thickness(8));card.Margin=new Thickness(0,0,12,0);
            return card;
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct DwmMargins { public int Left, Right, Top, Bottom; }
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmExtendFrameIntoClientArea(IntPtr handle,ref DwmMargins margins);
        // Mica is the material Windows 11 paints behind long-lived windows. Windows itself tints it with the wallpaper and
        // turns it into a solid colour when the window is inactive or transparency effects are off.
        static bool ApplyWindowChrome(Window window){
            if(!SystemParameters.HighContrast)try{
                IntPtr handle=new WindowInteropHelper(window).Handle;
                if(handle==IntPtr.Zero)return false;
                int dark=harborLight?0:1;
                DwmSetWindowAttribute(handle,20,ref dark,4);
                int corner=2;
                DwmSetWindowAttribute(handle,33,ref corner,4);
                int backdrop=2;
                int hr=DwmSetWindowAttribute(handle,38,ref backdrop,4);
                if(hr!=0){
                    int legacyMica=1;
                    hr=DwmSetWindowAttribute(handle,1029,ref legacyMica,4);
                }
                if(hr==0){
                    var source=HwndSource.FromHwnd(handle);
                    if(source!=null&&source.CompositionTarget!=null)source.CompositionTarget.BackgroundColor=Colors.Transparent;
                    var margins=new DwmMargins{Left=-1,Right=-1,Top=-1,Bottom=-1};
                    if(DwmExtendFrameIntoClientArea(handle,ref margins)==0){
                        window.Background=Brushes.Transparent;
                        return true;
                    }
                }
            }catch(System.Runtime.InteropServices.ExternalException){}
            window.Background=Token("BgSidebar");
            return false;
        }
        void ManualConfig(){
            if(!File.Exists(editedIni)){status.Text="Select a configuration first.";return;}
            if(!CanDiscard())return;
            Shell(editedIni);
        }
        void RefreshConfig(){if(File.Exists(editedIni)&&CanDiscard())LoadIni(editedIni);}

        async void OpenArtworkGallery(InstalledGame game,bool icon){
            if(busy)return;
            if(string.IsNullOrWhiteSpace(ArtworkToken())){OpenArtworkSettings(game);status.Text="Configure a SteamGridDB API key, then choose artwork from the library.";return;}
            var dialog=new Window{Owner=this,Title=icon?"Choose SteamGridDB game icon":"Choose SteamGridDB background",Width=960,Height=680,MinWidth=600,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Token("BgPrimary"),Foreground=Token("TextPrimary"),FontFamily=FontFamily,FontSize=14};
            TextOptions.SetTextFormattingMode(dialog,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(dialog,TextRenderingMode.Auto);
            dialog.SourceInitialized+=(s,e)=>ApplyWindowChrome(dialog);
            var dock=new DockPanel();var frame=new Border{Padding=new Thickness(24),Background=Token("BgPrimary"),Child=dock};dialog.Content=frame;
            dialog.Resources=Resources;
            // The SteamGridDB game is chosen here, so a missing or wrong match never sends the user to another screen.
            var gameRow=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(gameRow,Dock.Top);dock.Children.Add(gameRow);
            var gameLabel=new TextBlock{Text="Game",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),FontWeight=FontWeights.Medium};DockPanel.SetDock(gameLabel,Dock.Left);gameRow.Children.Add(gameLabel);
            var matches=new ComboBox{Width=260,Tag="Select a match",Margin=new Thickness(8,0,0,0)};UseCompactCombo(matches,"SteamGridDB game");DockPanel.SetDock(matches,Dock.Right);
            var findGames=new Button{Content=ActionLabel("Search"),Style=(Style)FindResource("Quiet"),Padding=new Thickness(12,6,12,6),Margin=new Thickness(8,0,0,0)};System.Windows.Automation.AutomationProperties.SetName(findGames,"Search SteamGridDB games");DockPanel.SetDock(findGames,Dock.Right);
            gameRow.Children.Add(matches);gameRow.Children.Add(findGames);
            var query=new TextBox{Text=game.Name,Padding=new Thickness(8,5,8,5),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Search SteamGridDB by game name"};System.Windows.Automation.AutomationProperties.SetName(query,"Search game name");gameRow.Children.Add(query);
            var message=new TextBlock{Text="Loading SteamGridDB artwork…",Margin=new Thickness(0,0,0,12),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(message,Dock.Top);dock.Children.Add(message);
            var footer=new DockPanel{Margin=new Thickness(0,12,0,0),LastChildFill=false};DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
            var apply=new Button{Content=ActionLabel("Use selected artwork"),Style=(Style)FindResource("Primary"),IsEnabled=false};DockPanel.SetDock(apply,Dock.Right);footer.Children.Add(apply);
            var retry=new Button{Content=ActionLabel("Retry preview"),Style=(Style)FindResource("Quiet"),Margin=new Thickness(0,0,8,0),Visibility=Visibility.Collapsed};DockPanel.SetDock(retry,Dock.Right);footer.Children.Add(retry);
            var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(260)});grid.ColumnDefinitions.Add(new ColumnDefinition());dock.Children.Add(grid);
            var choices=new ListBox{ItemContainerStyle=(Style)FindResource("ListTile"),Foreground=Token("TextPrimary")};ScrollViewer.SetHorizontalScrollBarVisibility(choices,ScrollBarVisibility.Disabled);System.Windows.Automation.AutomationProperties.SetName(choices,"Available artwork");grid.Children.Add(choices);
            var tile=new FrameworkElementFactory(typeof(StackPanel));tile.SetValue(FrameworkElement.MarginProperty,new Thickness(8));
            var thumbnail=new FrameworkElementFactory(typeof(Image));thumbnail.SetValue(FrameworkElement.HeightProperty,72.0);thumbnail.SetValue(Image.StretchProperty,Stretch.Uniform);thumbnail.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding("PreviewImage"));tile.AppendChild(thumbnail);
            var description=new FrameworkElementFactory(typeof(TextBlock));description.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);description.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Description"));tile.AppendChild(description);choices.ItemTemplate=new DataTemplate{VisualTree=tile};
            var preview=new Image{Stretch=Stretch.Uniform};var previewCard=Card(preview,new Thickness(16));previewCard.Margin=new Thickness(12,0,0,0);Grid.SetColumn(previewCard,1);grid.Children.Add(previewCard);
            string selectedPath=null;int generation=0;ArtworkGame chosenGame=null;int listGeneration=0;
            Func<Task> loadPreview=async()=>{
                int current=++generation;apply.IsEnabled=false;selectedPath=null;var image=choices.SelectedItem as ArtworkImage;if(image==null)return;
                message.Text="Downloading preview…";preview.Source=null;retry.Visibility=Visibility.Collapsed;
                try{string file=await DownloadChosenArtwork(image,icon,true);if(current!=generation||!dialog.IsVisible)return;if(image.PreviewImage==null)image.PreviewImage=await Task.Run(()=>LoadArtworkPreview(file));if(current!=generation||!dialog.IsVisible)return;preview.Source=image.PreviewImage;Motion.Fade(preview,Motion.Normal);selectedPath=file;apply.IsEnabled=true;message.Text="Select an image, then apply it. Artwork by "+(image.author==null?"Unknown":image.author.name);}
                catch(Exception ex){if(current==generation){message.Text=DescribeException(ex);retry.Visibility=Visibility.Visible;}}
            };
            choices.SelectionChanged+=async(s,e)=>{if(e.Source==choices)await loadPreview();};
            retry.Click+=async(s,e)=>await loadPreview();
            apply.Click+=async(s,e)=>{var image=choices.SelectedItem as ArtworkImage;if(image==null||selectedPath==null)return;apply.IsEnabled=false;choices.IsEnabled=false;message.Text="Downloading original image…";try{string original=await DownloadChosenArtwork(image,icon);if(!dialog.IsVisible)return;string target=icon?Path.Combine(GameProfileDirectory(game.Executable),"icon.png"):GameArtworkPath(game);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(original,target,true);if(chosenGame!=null){var saved=ReadArtwork(game.Executable)??new ArtworkRecord();saved.gameId=chosenGame.id;saved.title=chosenGame.name;SaveArtwork(game.Executable,saved);}heroSignature=null;RefreshGames();dialog.Close();}catch(Exception ex){message.Text=DescribeException(ex);}finally{apply.IsEnabled=true;choices.IsEnabled=true;}};
            Func<string,Task> loadImages=async identity=>{
                int current=++listGeneration;generation++;retry.Visibility=Visibility.Collapsed;choices.Items.Clear();preview.Source=null;selectedPath=null;apply.IsEnabled=false;
                message.Text="Loading SteamGridDB artwork…";
                try{
                    var images=await ArtworkApi<ArtworkImage>((icon?"icons/":"heroes/")+identity+"?mimes="+(icon?"image%2Fpng":"image%2Fpng,image%2Fjpeg")+"&nsfw=false&humor=false&epilepsy=false&limit=20");
                    if(!dialog.IsVisible||current!=listGeneration)return;
                    foreach(var image in images.Where(x=>x.id>0&&!x.nsfw&&!x.humor&&!x.epilepsy&&TrustedArtworkUrl(x.url)))choices.Items.Add(image);
                    message.Text=choices.Items.Count==0?"No artwork found for this game. Search for another match above.":"Choose an image to preview.";
                    if(choices.Items.Count>0)choices.SelectedIndex=0;
                    var warm=choices.Items.Cast<ArtworkImage>().Take(10).ToArray();
                    try{TrimPreviewCache(ArtworkRoot,choices.Items.Cast<ArtworkImage>().Select(x=>"preview-"+(icon?"icon-":"hero-")+x.id+".png"));}catch(IOException){}catch(UnauthorizedAccessException){}
                    await Task.WhenAll(warm.Select(async image=>{try{if(!dialog.IsVisible)return;string file=await DownloadChosenArtwork(image,icon,true);var bitmap=await Task.Run(()=>LoadArtworkPreview(file));if(dialog.IsVisible)image.PreviewImage=bitmap;}catch{ /* Selection and retry surface individual download errors. */ }}));
                }catch(Exception ex){if(dialog.IsVisible&&current==listGeneration)message.Text=DescribeException(ex);}
            };
            bool fillingMatches=false;
            matches.SelectionChanged+=async(s,e)=>{
                if(fillingMatches)return;var item=matches.SelectedItem as ComboBoxItem;if(item==null)return;
                var match=item.Tag as ArtworkGame;chosenGame=match;
                await loadImages(match!=null?"game/"+match.id:(string)item.Tag);
            };
            Func<bool,Task> searchGames=async initial=>{
                findGames.IsEnabled=false;message.Text="Searching SteamGridDB…";
                try{
                    var found=await SearchArtworkGames(query.Text);if(!dialog.IsVisible)return;
                    fillingMatches=true;matches.Items.Clear();
                    foreach(var match in found)matches.Items.Add(new ComboBoxItem{Content=match.name,Tag=match});
                    fillingMatches=false;
                    var exact=found.Where(x=>NormalizeGameName(x.name)==NormalizeGameName(query.Text)).ToArray();
                    if(found.Length==0){choices.Items.Clear();preview.Source=null;apply.IsEnabled=false;message.Text="No games found. Try another name.";}
                    else if(initial&&exact.Length==1)matches.SelectedIndex=Array.IndexOf(found,exact[0]);
                    else if(!initial)matches.SelectedIndex=0;
                    else{choices.Items.Clear();preview.Source=null;apply.IsEnabled=false;message.Text="Select the matching game above to see its artwork.";matches.Focus();}
                }catch(Exception ex){if(dialog.IsVisible)message.Text=DescribeException(ex);}
                finally{fillingMatches=false;findGames.IsEnabled=true;}
            };
            findGames.Click+=async(s,e)=>await searchGames(false);
            query.KeyDown+=async(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;await searchGames(false);}};
            AnimateDialog(dialog,dock);dialog.Show();
            try{
                var record=ReadArtwork(game.Executable);
                if(record!=null&&record.gameId>0){
                    query.Text=string.IsNullOrWhiteSpace(record.title)?game.Name:record.title;
                    matches.Items.Add(new ComboBoxItem{Content=query.Text,Tag=new ArtworkGame{id=record.gameId,name=query.Text}});matches.SelectedIndex=0;chosenGame=null;
                }else{
                    string steam=DetectSteamId(game.Executable);
                    if(steam!=null){matches.Items.Add(new ComboBoxItem{Content=game.Name+" (Steam)",Tag="steam/"+steam});matches.SelectedIndex=0;}
                    else await searchGames(true);
                }
            }catch(Exception ex){if(dialog.IsVisible)message.Text=DescribeException(ex);}
        }
        static readonly SemaphoreSlim artworkDownloadSlots=new SemaphoreSlim(4);
        static readonly System.Collections.Generic.Dictionary<string,Task<string>> artworkTransfers=new System.Collections.Generic.Dictionary<string,Task<string>>();
        static Task<string> DownloadChosenArtwork(ArtworkImage image,bool icon,bool thumbnail=false){
            bool useThumb=thumbnail&&TrustedArtworkUrl(image.thumb);string url=useThumb?image.thumb:image.url;
            string key=(useThumb?"preview-":"")+(icon?"icon-":"hero-")+image.id;
            lock(artworkTransfers){Task<string> pending;if(artworkTransfers.TryGetValue(key,out pending))return pending;var task=DownloadArtworkLimited(image,url,key);artworkTransfers[key]=task;task.ContinueWith(done=>{lock(artworkTransfers){if(artworkTransfers.ContainsKey(key)&&artworkTransfers[key]==done)artworkTransfers.Remove(key);}},TaskScheduler.Default);return task;}
        }
        static async Task<string> DownloadArtworkLimited(ArtworkImage image,string url,string key){
            await artworkDownloadSlots.WaitAsync().ConfigureAwait(false);
            try{return await Task.Run(()=>DownloadArtworkFile(image,url,key)).ConfigureAwait(false);}finally{artworkDownloadSlots.Release();}
        }
        static System.Windows.Media.ImageSource LoadArtworkPreview(string file){var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=960;bitmap.UriSource=new Uri(file);bitmap.EndInit();bitmap.Freeze();return bitmap;}
        static async Task<string> DownloadArtworkFile(ArtworkImage image,string url,string key){
            if(!TrustedArtworkUrl(url))throw new IOException("Untrusted artwork address.");
            Directory.CreateDirectory(ArtworkRoot);string target=Path.Combine(ArtworkRoot,key+".png");if(File.Exists(target)){try{using(var stream=File.OpenRead(target)){BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);}return target;}catch{File.Delete(target);}}
            string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(25)))using(var response=await Http.GetAsync(url,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,cts.Token)){
                response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>12*1024*1024)throw new IOException("Artwork exceeds 12 MB.");
                using(var input=await response.Content.ReadAsStreamAsync())using(var output=File.Create(temp)){byte[] buffer=new byte[65536];long total=0;int count;while((count=await input.ReadAsync(buffer,0,buffer.Length,cts.Token))>0){total+=count;if(total>12*1024*1024)throw new IOException("Artwork exceeds 12 MB.");await output.WriteAsync(buffer,0,count,cts.Token);}}
            }
            using(var stream=File.OpenRead(temp)){var frame=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);if(frame.PixelWidth>10000||frame.PixelHeight>5000||frame.PixelWidth<16||frame.PixelHeight<16)throw new IOException("Invalid artwork dimensions.");}
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);return target;
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}





