using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
internal static partial class Program {
    sealed partial class MainWindow {
        readonly HashSet<string> artworkAttempts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> artworkLoading=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        TextBlock artworkCaption;
        async void AutoGameArtwork(InstalledGame game){
            if(TestMode||!IsLoaded||busy||File.Exists(GameArtworkPath(game))||CachedArtwork(game.Executable)!=null||string.IsNullOrWhiteSpace(ArtworkToken())||!artworkAttempts.Add(game.Executable))return;
            await LoadGameArtwork(game,false);
        }
        async Task<bool> LoadGameArtwork(InstalledGame game,bool force){
            if(!artworkLoading.Add(game.Executable))return false;
            if(artworkCaption!=null&&gameList.SelectedItem==game)artworkCaption.Text="SteamGridDB: loading background...";
            try{
                await Task.Run(()=>FetchArtwork(game,force));
                if(Dispatcher.HasShutdownStarted)return false;
                if((gameList.SelectedItem as InstalledGame)!=null&&((InstalledGame)gameList.SelectedItem).Executable==game.Executable){heroSignature=null;RefreshGames();}return true;
            }catch(Exception error){
                if(!Dispatcher.HasShutdownStarted){string message="SteamGridDB: "+DescribeException(error);if(artworkCaption!=null&&(gameList.SelectedItem as InstalledGame)!=null&&((InstalledGame)gameList.SelectedItem).Executable==game.Executable)artworkCaption.Text=message;Append(message);}return false;
            }finally{artworkLoading.Remove(game.Executable);}
        }
        void OpenArtworkSettings(InstalledGame game){
            if(busy)return;OpenGameAction(game,"more");foreach(var control in gameActions)actions.Remove(control);gameActions.Clear();if(gameDetails.Parent is Border)((Border)gameDetails.Parent).Child=null;gameWorkflow.Children.Clear();gameAction="artwork";gameWorkflow.Width=FormWidth;gameWorkflow.HorizontalAlignment=HorizontalAlignment.Left;UpdateContentBackdrop();
            var back=WorkflowButton("Back to games",ShowGameLibrary,"Quiet");back.HorizontalAlignment=HorizontalAlignment.Left;gameWorkflow.Children.Add(back);
            var title=Text("SteamGridDB artwork",25);title.Margin=new Thickness(0,14,0,12);gameWorkflow.Children.Add(title);gameWorkflow.Children.Add(Text(game.Name,18));
            var help=Text("The background is downloaded once and reused offline. Steam installations are matched by App ID; for other games, search and select the correct title.",13,"#B4B4B4");help.Margin=new Thickness(0,14,0,20);gameWorkflow.Children.Add(help);
            gameWorkflow.Children.Add(Text("API key (stored with Windows user protection)",12));
            var key=new PasswordBox{Width=360,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,12),Padding=new Thickness(10),Background=Token("BgSurface"),Foreground=Token("TextPrimary")};System.Windows.Automation.AutomationProperties.SetName(key,"SteamGridDB API key");gameWorkflow.Children.Add(key);
            var reveal=new CheckBox{Content="Show current API key",Margin=new Thickness(0,4,0,8),Foreground=Token("TextPrimary")};
            var visibleKey=new TextBox{IsReadOnly=true,Visibility=Visibility.Collapsed,Margin=new Thickness(0,0,0,12),Background=Token("BgSurface"),Foreground=Token("TextPrimary")};System.Windows.Automation.AutomationProperties.SetName(visibleKey,"Visible SteamGridDB API key");
            reveal.Checked+=(s,e)=>{visibleKey.Text=ArtworkToken()??"No API key configured";visibleKey.Visibility=Visibility.Visible;};
            reveal.Unchecked+=(s,e)=>{visibleKey.Clear();visibleKey.Visibility=Visibility.Collapsed;};
            gameWorkflow.Children.Add(reveal);gameWorkflow.Children.Add(visibleKey);
            var hint=Text(string.IsNullOrWhiteSpace(ArtworkToken())?"No API key configured":"API key configured. Leave blank to keep it.",11,"#919191");gameWorkflow.Children.Add(hint);
            var keyTools=Row();keyTools.Margin=new Thickness(0,12,0,20);keyTools.Children.Add(WorkflowButton("Save key",()=>{SaveArtworkToken(key.Password);key.Clear();hint.Text="API key saved.";if(reveal.IsChecked==true)visibleKey.Text=ArtworkToken();artworkAttempts.Clear();},"Quiet"));keyTools.Children.Add(WorkflowButton("Get API key",()=>Shell("https://www.steamgriddb.com/profile/preferences"),"Quiet"));gameWorkflow.Children.Add(keyTools);
            gameWorkflow.Children.Add(Text("Search game",12));var query=new TextBox{Text=game.Name,Margin=new Thickness(0,8,0,10)};System.Windows.Automation.AutomationProperties.SetName(query,"Search game");gameWorkflow.Children.Add(query);
            var matches=new ComboBox{Margin=new Thickness(0,0,0,12),MinWidth=250};UseCompactCombo(matches,"SteamGridDB game matches");gameWorkflow.Children.Add(matches);
            var result=Text("",12,"#B4B4B4");gameWorkflow.Children.Add(result);
            var tools=new WrapPanel();tools.Margin=new Thickness(0,16,0,0);gameWorkflow.Children.Add(tools);
            Button find=null,download=null,automatic=null;
            find=WorkflowButton("Search",async()=>{find.IsEnabled=false;result.Text="Searching SteamGridDB...";string term=query.Text;try{var games=await Task.Run(()=>SearchArtworkGames(term));matches.Items.Clear();foreach(var match in games)matches.Items.Add(new ComboBoxItem{Content=match.name,Tag=match});if(games.Length>0)matches.SelectedIndex=0;result.Text=games.Length==0?"No games found. Try a shorter title.":games.Length+" matches. Select the correct game.";}catch(Exception e){result.Text=DescribeException(e);}finally{find.IsEnabled=true;}},"Quiet");tools.Children.Add(find); query.KeyDown+=(sender,args)=>{if(args.Key==System.Windows.Input.Key.Enter&&find.IsEnabled){args.Handled=true;find.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}}; query.ToolTip="Type a game title and press Enter"; query.Focus();
            download=WorkflowButton("Use selected game",async()=>{var item=matches.SelectedItem as ComboBoxItem;var selected=item==null?null:item.Tag as ArtworkGame;if(selected==null){result.Text="Search for a game and select a result first.";return;}download.IsEnabled=false;try{var previous=ReadArtwork(game.Executable);SaveArtwork(game.Executable,new ArtworkRecord{gameId=selected.id,title=selected.name,imageId=previous==null?0:previous.imageId,author=previous==null?null:previous.author});RefreshGames();bool downloaded=await LoadGameArtwork(game,true);result.Text=!downloaded?"Background unavailable. See the library status.":"Background saved. Return to the library to view it.";}catch(Exception e){result.Text=DescribeException(e);}finally{download.IsEnabled=true;}},"Primary");tools.Children.Add(download);
            automatic=WorkflowButton("Detect from Steam",async()=>{automatic.IsEnabled=false;try{bool downloaded=await LoadGameArtwork(game,true);result.Text=!downloaded?"No background found. Search and select a game above.":"Background cached.";}finally{automatic.IsEnabled=true;}},"Quiet");tools.Children.Add(automatic);
        }
    }
}
