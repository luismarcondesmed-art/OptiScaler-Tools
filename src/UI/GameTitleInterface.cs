using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
internal static partial class Program {
    sealed partial class MainWindow {
        readonly System.Collections.Generic.HashSet<string> titleAttempts=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly System.Threading.SemaphoreSlim titleLookupGate=new System.Threading.SemaphoreSlim(2,2);
        async void AutoGameTitle(InstalledGame game){
            if(TestMode||!IsLoaded||busy||string.IsNullOrWhiteSpace(ArtworkToken())||!titleAttempts.Add(game.Executable))return;
            var local=LocalGameTitle(game);if(local.manual||local.source=="Steam installation"||local.source=="SteamGridDB")return;
            await titleLookupGate.WaitAsync();try{await Task.Run(()=>ResolveGameTitleOnline(game));if(!Dispatcher.HasShutdownStarted&&!busy)RefreshGames();}catch(Exception e){if(!Dispatcher.HasShutdownStarted)Append("Game identification: "+DescribeException(e));}finally{titleLookupGate.Release();}
        }
        void OpenGameIdentity(InstalledGame game){
            if(busy)return;OpenGameAction(game,"more");foreach(var control in gameActions)actions.Remove(control);gameActions.Clear();if(gameDetails.Parent is Border)((Border)gameDetails.Parent).Child=null;gameWorkflow.Children.Clear();gameAction="identity";gameWorkflow.Width=FormWidth;gameWorkflow.HorizontalAlignment=HorizontalAlignment.Left;UpdateContentBackdrop();
            var back=WorkflowButton("Back to games",ShowGameLibrary,"Quiet");back.HorizontalAlignment=HorizontalAlignment.Left;gameWorkflow.Children.Add(back);
            gameWorkflow.Children.Add(Text("Game name and identification",25));gameWorkflow.Children.Add(Text("Steam installation data and SteamGridDB identify the title. An explicit name always takes priority.",13,"#B4B4B4"));
            var name=new TextBox{Text=game.Name,Margin=new Thickness(0,18,0,12)};System.Windows.Automation.AutomationProperties.SetName(name,"Game title");gameWorkflow.Children.Add(name);
            var note=Text("Current source: "+(game.NameSource??"Local name estimate"),12,"#B4B4B4");gameWorkflow.Children.Add(note);
            var tools=new WrapPanel{Margin=new Thickness(0,16,0,0)};gameWorkflow.Children.Add(tools);
            tools.Children.Add(WorkflowButton("Save name",()=>{SaveGameTitle(game.Executable,name.Text,"Custom name",true);RefreshGames();ShowGameLibrary();},"Primary"));
            tools.Children.Add(WorkflowButton("Use automatic name",()=>{ResetGameTitle(game.Executable);titleAttempts.Remove(game.Executable);RefreshGames();ShowGameLibrary();},"Quiet"));
            Button identify=null;identify=WorkflowButton("Identify online",async()=>{identify.IsEnabled=false;try{await Task.Run(()=>ResolveGameTitleOnline(game));RefreshGames();var current=ReadLibrary().games.FirstOrDefault(x=>x.Executable.Equals(game.Executable,StringComparison.OrdinalIgnoreCase));if(current!=null){name.Text=current.Name;note.Text="Identified: "+name.Text;}}catch(Exception e){note.Text=DescribeException(e);}finally{identify.IsEnabled=true;}},"Quiet");tools.Children.Add(identify);
            gameWorkflow.Children.Add(WorkflowButton("Select game in SteamGridDB",()=>OpenArtworkSettings(game),"Quiet"));
        }
    }
}
