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
        string heroSignature;
        void RenderGameHero(InstalledGame game){
            string signature=game==null?"empty":game.Executable+game.Name+game.UpdatedUtc+game.Proxy+game.Status;
            if(signature==heroSignature)return;heroSignature=signature;
            foreach(var button in heroActions)actions.Remove(button);heroActions.Clear();gameHero.Children.Clear();gameHero.RowDefinitions.Clear();
            gameHero.Background=Token("BgPrimary");gameHero.ClipToBounds=true;
            gameHero.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star),MinHeight=150});gameHero.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var picture=new Grid{ClipToBounds=true,Background=Token("Transparent")};gameHero.Children.Add(picture);
            string artwork=null;if(game!=null){artwork=File.Exists(GameArtworkPath(game))?GameArtworkPath(game):CachedArtwork(game.Executable);}
            bool loaded=false;if(artwork!=null)try{
                var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=1800;bitmap.UriSource=new Uri(artwork);bitmap.EndInit();bitmap.Freeze();
                var image=new Image{Source=bitmap,Stretch=Stretch.Uniform,Opacity=1,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Center};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);picture.Children.Add(image);loaded=true;
            }catch{ }
            if(!loaded)
            {
                gameHero.RowDefinitions[0].MinHeight=0;
                gameHero.RowDefinitions[0].Height=new GridLength(0);
                gameHero.RowDefinitions[1].Height=new GridLength(1,GridUnitType.Star);
            }
            var panel=Column();panel.Margin=new Thickness(30,22,30,22);var surface=new Border{Background=Token("BgSurface"),BorderBrush=Token("BorderSubtle"),BorderThickness=new Thickness(0,1,0,0),Child=panel};Grid.SetRow(surface,1);gameHero.Children.Add(surface);
            if(!loaded)surface.VerticalAlignment=VerticalAlignment.Top;
            var title=Text(game==null?"No games installed":game.Name,26);title.FontWeight=FontWeights.Medium;title.Margin=new Thickness(0,0,0,10);panel.Children.Add(title);
            if(game==null)panel.Children.Add(Text("Install OptiScaler into a game to manage its settings and updates.",14,"#CBCDD4"));
            else{
                var versions=new TextBlock{Text="OptiScaler "+game.OptiScaler+"  ·  Streamline "+game.Streamline,FontSize=13.5,Foreground=Token("TextPrimary"),TextWrapping=TextWrapping.Wrap,ToolTip=game.TechnicalInfo};System.Windows.Documents.Typography.SetNumeralAlignment(versions,FontNumeralAlignment.Tabular);panel.Children.Add(versions);
                bool updateAvailable=game.UpdateAvailable;
                var state=Text("\u25CF  "+game.Status+(updateAvailable?"  \u00B7  "+LatestKnownNightly():""),13,"#9EE8B8");state.Margin=new Thickness(0,8,0,0);if(updateAvailable){state.FontWeight=FontWeights.Medium;state.ToolTip="A newer official nightly is available. Update keeps this game's INI, loader and OptiPatcher preference.";}panel.Children.Add(state);
                var path=Text(game.Folder,11,"#A4A6AF");path.Margin=new Thickness(0,7,0,0);path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=game.Executable;panel.Children.Add(path);
            }
            var tools=new WrapPanel{Margin=new Thickness(0,18,0,0)};panel.Children.Add(tools);
            Action<string,Action,bool> add=(text,click,primary)=>{var b=MakeButton(text,click,primary?"Primary":null);b.FontSize=14;b.Margin=new Thickness(0,0,8,6);b.Padding=new Thickness(18,10,18,10);heroActions.Add(b);tools.Children.Add(b);};
            if(game==null){add("Install a game",()=>SelectPage(1),true);add("Prepare OptiScaler",()=>SelectPage(0),false);}
            else if(!File.Exists(game.Executable)){add("Locate .exe",()=>LocateMissingGame(game),true);add("Remove entry",()=>{ForgetGame(game.Executable);RefreshGames();status.Text="Removed missing game from Installed games.";},false);add("Manage game",()=>OpenGameAction(game,"update"),false);}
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