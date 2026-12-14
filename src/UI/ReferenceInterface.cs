using System;
using System.IO;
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

        // Full-bleed game art (Harbor 7.1): cover-fit, unfaded on the right, dissolving into BgPrimary on the text side and
        // at the base. The scrims are the opaque Scrim token (Harbor --scrim-from) with an alpha mask, so they follow theme changes without re-rendering.
        Grid ArtworkBackdrop(string file,int decodeWidth,double horizontalFade,double verticalFadeStart){
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=decodeWidth;bitmap.UriSource=new Uri(file);bitmap.EndInit();bitmap.Freeze();
            var backdrop=new Grid{ClipToBounds=true,IsHitTestVisible=false};
            var image=new Image{Source=bitmap,Stretch=Stretch.UniformToFill,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);System.Windows.Automation.AutomationProperties.SetName(image,"Game artwork");backdrop.Children.Add(image);
            var side=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            side.GradientStops.Add(new GradientStop(Color.FromArgb(235,0,0,0),0));side.GradientStops.Add(new GradientStop(Color.FromArgb(175,0,0,0),horizontalFade*0.6));side.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),horizontalFade));
            var sideScrim=new Border{OpacityMask=side,Background=Token("Scrim")};backdrop.Children.Add(sideScrim);
            var bottom=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            bottom.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),verticalFadeStart));bottom.GradientStops.Add(new GradientStop(Color.FromArgb(255,0,0,0),1));
            var bottomScrim=new Border{OpacityMask=bottom,Background=Token("Scrim")};backdrop.Children.Add(bottomScrim);
            return backdrop;
        }

        string heroSignature;
        void RenderGameHero(InstalledGame game){
            string signature=game==null?"empty":game.Executable+game.Name+game.UpdatedUtc+game.Proxy+game.Status;
            if(signature==heroSignature)return;heroSignature=signature;
            foreach(var button in heroActions)actions.Remove(button);heroActions.Clear();gameHero.Children.Clear();gameHero.RowDefinitions.Clear();
            gameHero.Background=Token("BgPrimary");gameHero.ClipToBounds=true;
            string artwork=GameArtworkFile(game);
            Grid backdrop=null;if(artwork!=null)try{backdrop=ArtworkBackdrop(artwork,1920,0.62,0.42);}catch{ }
            var panel=Column();
            if(backdrop!=null){
                // The art is the page: it fills the pane and the summary sits on its faded lower-left corner.
                gameHero.Children.Add(backdrop);
                panel.Margin=new Thickness(36,24,36,32);panel.MaxWidth=560;panel.HorizontalAlignment=HorizontalAlignment.Left;panel.VerticalAlignment=VerticalAlignment.Bottom;
                gameHero.Children.Add(panel);
            }else{
                var surface=new Border{Background=Token("BgSurface"),BorderBrush=Token("BorderSubtle"),BorderThickness=new Thickness(0,1,0,0),Child=panel,VerticalAlignment=VerticalAlignment.Top};
                panel.Margin=new Thickness(30,22,30,22);gameHero.Children.Add(surface);
            }
            var title=Text(game==null?"No games installed":game.Name,backdrop!=null?32:26);title.TextWrapping=TextWrapping.Wrap;title.FontWeight=FontWeights.Medium;title.Margin=new Thickness(0,0,0,10);panel.Children.Add(title);
            if(game==null)panel.Children.Add(Text("Install OptiScaler into a game to manage its settings and updates.",14,"#CBCDD4"));
            else{
                var versions=new TextBlock{Text="OptiScaler "+game.OptiScaler+"  ·  Streamline "+game.Streamline,FontSize=13.5,Foreground=Token("TextPrimary"),TextWrapping=TextWrapping.Wrap,ToolTip=game.TechnicalInfo};System.Windows.Documents.Typography.SetNumeralAlignment(versions,FontNumeralAlignment.Tabular);panel.Children.Add(versions);
                bool updateAvailable=game.UpdateAvailable;
                var state=Text("\u25CF  "+game.Status+(updateAvailable?"  \u00B7  "+LatestKnownNightly():""),13,"#9EE8B8");state.Margin=new Thickness(0,8,0,0);if(updateAvailable){state.FontWeight=FontWeights.Medium;state.ToolTip="A newer official nightly is available. Update keeps this game's INI, loader and OptiPatcher preference.";}panel.Children.Add(state);
                var path=Text(game.Folder,11,"#A4A6AF");path.Margin=new Thickness(0,7,0,0);path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=game.Executable;panel.Children.Add(path);
            }
            var tools=new WrapPanel{Margin=new Thickness(0,18,0,0)};panel.Children.Add(tools);
            Action<string,Action,bool> add=(text,click,primary)=>{var b=MakeButton(text,click,primary?"Primary":null);b.FontSize=14;b.Margin=new Thickness(0,0,8,6);b.Padding=new Thickness(18,10,18,10);heroActions.Add(b);tools.Children.Add(b);};
            if(game==null){add("Install a game",()=>SelectPage(1),true);add("Components",()=>SelectPage(0),false);}
            else if(!File.Exists(game.Executable)){add("Locate .exe",()=>LocateMissingGame(game),true);add("Remove entry",()=>ForgetWithConfirmation(game),false);add("Manage game",()=>OpenGameAction(game,"update"),false);}
            else{
                // Same contextual next step as the card: Repair, Update or Configure.
                string next=game.PrimaryAction;
                add(next=="repair"?"Review and repair":game.PrimaryLabel,()=>{if(next=="update"){gameList.SelectedItem=game;RunCardUpdate();}else OpenGameAction(game,next=="configure"?"configure":"update");},true);
                if(next!="configure")add("Configuration",()=>OpenGameAction(game,"configure"),false);
                add("Manage game",()=>OpenGameAction(game,"update"),false);
            }
            var record=game==null?null:ReadArtwork(game.Executable);var caption=Text(record!=null&&record.imageId>0?"Artwork: SteamGridDB"+(string.IsNullOrEmpty(record.author)?"":" / "+record.author):"",11,"#9B9DA7");artworkCaption=caption;caption.Margin=new Thickness(0,5,0,0);if(game!=null)panel.Children.Add(caption);
        }
    }
}