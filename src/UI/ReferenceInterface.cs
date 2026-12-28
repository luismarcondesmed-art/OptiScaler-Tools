using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static partial class Program {
    sealed partial class MainWindow {
        string GameArtworkPath(InstalledGame game){
            return Path.Combine(GameProfileDirectory(game.Executable),"background.cover");
        }
        void ChooseGameArtwork(InstalledGame game){
            var dialog=new Microsoft.Win32.OpenFileDialog{Title="Choose game artwork",Filter="Game artwork (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",CheckFileExists=true};
            if(dialog.ShowDialog(this)!=true)return;string target=GameArtworkPath(game);Directory.CreateDirectory(Path.GetDirectoryName(target));if(!Path.GetFullPath(dialog.FileName).Equals(target,StringComparison.OrdinalIgnoreCase))File.Copy(dialog.FileName,target,true);heroSignature=null;RenderGameHero(game);ShowGameLibrary();
        }
        string GameArtworkFile(InstalledGame game){
            if(game==null)return null;
            return File.Exists(GameArtworkPath(game))?GameArtworkPath(game):CachedArtwork(game.Executable);
        }

        // One band of game art behind the top of the content area (library and game page), like a Steam library hero.
        // SteamGridDB heroes are wide (about 3:1), so the art is fitted to the width at its own aspect ratio: it is never
        // cropped into a tall area or enlarged past its resolution, and keeps its full colours. Only its lower edge
        // dissolves (the image itself turns transparent), so it melts into the window material in every theme.
        readonly Grid contentBackdrop=new Grid{IsHitTestVisible=false,ClipToBounds=true,Visibility=Visibility.Collapsed};
        string backdropSignature,backdropFile;double backdropAspect;
        StackPanel heroSummary;FrameworkElement gameHeading;
        static LinearGradientBrush FadeMask(bool horizontal,params double[] stops){
            var mask=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=horizontal?new Point(1,0):new Point(0,1)};
            for(int i=0;i+1<stops.Length;i+=2)mask.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(stops[i+1]*255),0,0,0),stops[i]));
            mask.Freeze();return mask;
        }
        static BitmapImage LoadBackdropBitmap(string file,int decodeWidth){
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            if(decodeWidth>0)bitmap.DecodePixelWidth=decodeWidth;bitmap.UriSource=new Uri(file);bitmap.EndInit();bitmap.Freeze();return bitmap;
        }
        // Height of the art band as currently laid out (0 when there is no art).
        double BackdropHeight(){return contentBackdrop.Visibility==Visibility.Visible&&backdropAspect>0?contentBackdrop.ActualWidth/backdropAspect:0;}
        void UpdateContentBackdrop(){
            // Form screens (artwork key, game name) keep a plain surface: their labels would sit on top of the art.
            var game=pageIndex==4&&gameAction!="artwork"&&gameAction!="identity"?gameList.SelectedItem as InstalledGame:null;
            string file=GameArtworkFile(game);bool library=libraryHome==null||libraryHome.Visibility==Visibility.Visible;
            string signature=file==null?null:file+"|"+File.GetLastWriteTimeUtc(file).Ticks+"|"+(library?"library":"page");
            if(signature!=backdropSignature){
                backdropSignature=signature;contentBackdrop.Children.Clear();backdropAspect=0;
                if(signature==null)contentBackdrop.Visibility=Visibility.Collapsed;
                else try{
                    // Native resolution keeps the art sharp; only very large files are decoded down to 3840 px.
                    var decode=System.Diagnostics.Stopwatch.StartNew();
                    var bitmap=LoadBackdropBitmap(file,0);if(bitmap.PixelWidth>3840)bitmap=LoadBackdropBitmap(file,3840);
                    Usage("perf","artwork-decode",decode.Elapsed.TotalMilliseconds,new{items=bitmap.PixelWidth});
                    backdropAspect=bitmap.PixelWidth/(double)Math.Max(1,bitmap.PixelHeight);
                    var image=new Image{Source=bitmap,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Top,
                        OpacityMask=FadeMask(false,0,1,library?0.6:0.55,1,1,0)};
                    RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);System.Windows.Automation.AutomationProperties.SetName(image,"Game artwork");
                    // In the library only the strip under the game list is softened; the rest keeps the art's own colours.
                    var art=new Grid{VerticalAlignment=VerticalAlignment.Top,OpacityMask=library?FadeMask(true,0,0.55,0.3,1,1,1):null};
                    art.Children.Add(image);contentBackdrop.Children.Add(art);contentBackdrop.Visibility=Visibility.Visible;
                    if(IsLoaded&&backdropFile!=file)Motion.Fade(contentBackdrop,Motion.Hero);backdropFile=file;
                }catch{contentBackdrop.Visibility=Visibility.Collapsed;backdropSignature=null;backdropAspect=0;}
            }
            Dispatcher.BeginInvoke(new Action(PlaceOverArtwork),System.Windows.Threading.DispatcherPriority.Loaded);
        }
        // Puts the game's name where the art fades, so the title and the art read as one composition at any window size.
        void PlaceOverArtwork(){
            double band=BackdropHeight();
            if(heroSummary!=null&&heroSummary.IsVisible){
                double offset=gameHero.TranslatePoint(new Point(),contentBackdrop).Y;
                heroSummary.Margin=new Thickness(24,band>0?Math.Max(16,band*0.8-offset-58):22,24,20);
            }
            if(gameHeading!=null&&gameHeading.IsVisible&&gameHeading.Parent is Panel){
                double offset=((UIElement)gameHeading.Parent).TranslatePoint(new Point(),contentBackdrop).Y;
                var margin=gameHeading.Margin;gameHeading.Margin=new Thickness(margin.Left,band>0?Math.Max(24,band*0.86-offset-58):0,margin.Right,band>0?22:12);
            }
        }
        void ShadowOverArt(TextBlock text){
            // The glow takes the opaque popup colour (dark in dark mode, white in light mode) and follows theme changes.
            var glow=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=0,BlurRadius=16,Opacity=0.75};
            System.Windows.Data.BindingOperations.SetBinding(glow,System.Windows.Media.Effects.DropShadowEffect.ColorProperty,new System.Windows.Data.Binding("Color"){Source=Token("BgPopup")});
            text.Effect=glow;
        }
        string heroSignature,heroGame;
        void RenderGameHero(InstalledGame game){
            bool filtered=game==null&&!string.IsNullOrWhiteSpace(gameSearch.Text);
            string ini=game==null?null:Path.Combine(game.Folder,"OptiScaler.ini");
            string signature=game==null?(filtered?"filtered":"empty"):game.Executable+game.Name+game.UpdatedUtc+game.Proxy+game.Status+File.GetLastWriteTimeUtc(ini).Ticks;
            if(signature==heroSignature)return;heroSignature=signature;
            bool switched=heroGame!=(game==null?signature:game.Executable);heroGame=game==null?signature:game.Executable;
            foreach(var button in heroActions)actions.Remove(button);heroActions.Clear();gameHero.Children.Clear();
            gameHero.ClipToBounds=true;gameHero.Background=Token("Transparent");
            bool withArt=GameArtworkFile(game)!=null;
            var panel=Column();heroSummary=withArt?panel:null;
            var stack=Column();var scroll=Scroll(stack);scroll.Margin=new Thickness(0);gameHero.Children.Add(scroll);
            if(withArt){
                // The art lives in the window backdrop; the summary floats on its faded lower-left without a panel of its own.
                panel.Margin=new Thickness(24,22,24,20);panel.MaxWidth=620;panel.HorizontalAlignment=HorizontalAlignment.Left;stack.Children.Add(panel);
            }else{
                var surface=Card(panel,new Thickness(24,20,24,20));surface.Margin=new Thickness(12,0,0,12);stack.Children.Add(surface);
            }
            var title=Text(filtered?"No matching games":game==null?"No games installed":game.Name,withArt?34:26);title.TextWrapping=TextWrapping.Wrap;if(withArt)ShadowOverArt(title);title.FontWeight=FontWeights.Medium;title.Margin=new Thickness(0,0,0,12);panel.Children.Add(title);
            if(game==null)panel.Children.Add(MutedText(filtered?"No installed game matches \u201C"+gameSearch.Text.Trim()+"\u201D.":"Install OptiScaler into a game to manage its settings and updates.",14));
            else{
                var versions=new TextBlock{Text="OptiScaler "+game.OptiScaler+"  ·  Streamline "+game.Streamline,FontSize=14,Foreground=Token("TextPrimary"),TextWrapping=TextWrapping.Wrap,ToolTip=game.TechnicalInfo};System.Windows.Documents.Typography.SetNumeralAlignment(versions,FontNumeralAlignment.Tabular);
                // The Installation card below already lists the versions; it is only missing when the game itself is.
                if(!File.Exists(game.Executable))panel.Children.Add(versions);
                bool updateAvailable=game.UpdateAvailable;
                var state=StatusLine(game,updateAvailable?"  \u00B7  "+GameUpdateTarget(game):"");state.Margin=new Thickness(0,8,0,0);if(updateAvailable){System.Windows.Documents.TextElement.SetFontWeight(state,FontWeights.Medium);state.ToolTip="A newer OptiScaler version is available. Update keeps this game's INI, loader and OptiPatcher preference.";}panel.Children.Add(state);
                var path=MutedText(game.Folder,13);path.Margin=new Thickness(0,8,0,0);path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=game.Executable;panel.Children.Add(path);
            }
            var tools=new WrapPanel{Margin=new Thickness(0,16,0,0)};panel.Children.Add(tools);
            Action<string,Action,bool> add=(text,click,primary)=>{var b=MakeButton(text,click,primary?"Primary":null);b.FontSize=14;b.Margin=new Thickness(0,0,8,6);b.Padding=new Thickness(16,10,16,10);heroActions.Add(b);tools.Children.Add(b);};
            if(filtered)add("Clear search",()=>{gameSearch.Clear();gameSearch.Focus();},true);
            else if(game==null){add("Add a game",()=>SelectPage(1),true);add("Components",()=>SelectPage(0),false);}
            else if(!File.Exists(game.Executable)){add("Locate .exe",()=>LocateMissingGame(game),true);add("Remove entry",()=>ForgetWithConfirmation(game),false);add("Manage game",()=>OpenGameAction(game,"update"),false);}
            else{
                // Same contextual next step as the card: Repair, Update or Configure.
                string next=game.PrimaryAction;
                add(next=="repair"?"Review and repair":game.PrimaryLabel,()=>{if(next=="update"){gameList.SelectedItem=game;RunCardUpdate();}else OpenGameAction(game,next=="configure"?"configure":"update");},true);
                if(next!="configure")add("Configure",()=>OpenGameAction(game,"configure"),false);
                add("Manage game",()=>OpenGameAction(game,"update"),false);
                if(next=="update"&&NightlyStamp(GameUpdateTarget(game)??"")!=null)add("See what's new",()=>SelectPage(ChangelogPage),false);
            }
            var record=game==null?null:ReadArtwork(game.Executable);var caption=Text(record!=null&&record.imageId>0?"Artwork: SteamGridDB"+(string.IsNullOrEmpty(record.author)?"":" / "+record.author):"",11,"#9B9DA7");artworkCaption=caption;caption.Margin=new Thickness(0,4,0,0);if(game!=null)panel.Children.Add(caption);
            if(game!=null&&File.Exists(game.Executable)){
                // What is installed and how it is configured, so the common questions need no extra page.
                var cards=new HarborColumns{MinColumn=360,MaxColumn=640,MaxColumns=2,Margin=new Thickness(withArt?24:12,0,0,8)};
                Action<string,string,IEnumerable<KeyValuePair<string,string>>> card=(name,glyph,facts)=>{
                    var body=Column();var heading=SectionHeading(name,glyph);heading.Margin=new Thickness(0,0,0,12);body.Children.Add(heading);body.Children.Add(Facts(140,facts));
                    var shell=Card(body,new Thickness(16));shell.Margin=new Thickness(0);cards.Children.Add(shell);};
                card("Installation","\uE7B8",GameFacts(game,ReadGameManifest(game.Folder)).Skip(1));
                var configuration=GameConfigurationFacts(game);if(configuration!=null)card("Configuration","\uE713",configuration);
                stack.Children.Add(cards);
            }
            if(switched&&IsLoaded&&pageIndex==4)Motion.EnterAll(stack.Children.OfType<UIElement>());
            UpdateContentBackdrop();
        }
    }
}