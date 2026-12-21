using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Window side of the local usage journal (see Core/Usage.cs): startup readiness, page time, controls and
// shortcuts used, UI-thread stalls with the action that preceded them, and periodic memory samples.
internal static partial class Program {
    sealed partial class MainWindow {
        static readonly string[] UsagePageNames={"Components","Install a game","Configuration","Activity logs","Installed games"};
        static bool usageClickHandlerRegistered;
        static readonly Stopwatch usageActionClock=new Stopwatch();
        DispatcherTimer usageTimer;Stopwatch usageTicks;double usageLastTick,usageLastMemory;
        Stopwatch pageClock;string trackedPage;bool usageReadyRecorded;

        void StartUsageMonitor(){
            ContentRendered+=(s,e)=>RecordUsageReady();
            if(!UsageEnabled||TestMode)return;
            if(!usageClickHandlerRegistered){
                usageClickHandlerRegistered=true;
                EventManager.RegisterClassHandler(typeof(ButtonBase),ButtonBase.ClickEvent,new RoutedEventHandler(OnUsageClick),true);
            }
            AddHandler(KeyDownEvent,new KeyEventHandler(OnUsageShortcut),true);
            usageTicks=Stopwatch.StartNew();
            // A timer that should tick every 100 ms arrives late exactly when the UI thread was busy.
            usageTimer=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(100)};
            usageTimer.Tick+=(s,e)=>{
                double now=usageTicks.Elapsed.TotalMilliseconds,gap=now-usageLastTick;usageLastTick=now;
                if(gap>=350&&gap<60000)Usage("ui","stall",gap-100,new{page=UsagePage,lastAction=UsageLastAction,sinceAction=usageActionClock.IsRunning?Math.Round(usageActionClock.Elapsed.TotalSeconds,1):(double?)null,busy=busy});
                if(now-usageLastMemory>=600000){usageLastMemory=now;try{Usage("app","memory",null,MemoryInfo());}catch{}}
            };
            usageTimer.Start();
        }

        void StopUsageMonitor(){
            if(usageTimer!=null){usageTimer.Stop();usageTimer=null;}
            if(pageClock!=null&&trackedPage!=null)Usage("ui","page",pageClock.Elapsed.TotalMilliseconds,new{from=trackedPage,to="exit"});
            trackedPage=null;
        }

        void RecordUsageReady(){
            if(usageReadyRecorded||!UsageEnabled)return;usageReadyRecorded=true;
            double dpi=1;try{dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;}catch{}
            Usage("app","ready",MillisecondsSinceProcessStart(),new{theme=harborPreference,width=Math.Round(ActualWidth),height=Math.Round(ActualHeight),dpi=dpi,state=WindowState.ToString()});
            Dispatcher.BeginInvoke(new Action(RecordLibrarySnapshot),DispatcherPriority.ApplicationIdle);
            System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(t=>DailyStorageSnapshot());
        }

        void RecordLibrarySnapshot(){
            try{
                var watch=Stopwatch.StartNew();var games=ReadLibrary().games;
                int pathTracing=0;foreach(var game in games){try{var manifest=ReadGameManifest(game.Folder)??ReadProfileManifest(game.Executable);if(manifest!=null&&UsesPathTracingPackage(manifest))pathTracing++;}catch{}}
                Usage("library","snapshot",watch.Elapsed.TotalMilliseconds,new{
                    games=games.Count,updates=games.Count(x=>x.UpdateAvailable),attention=games.Count(x=>GameIssueKind(x)!=null),
                    missing=games.Count(x=>!File.Exists(x.Executable)),pathTracing=pathTracing,artwork=games.Count(x=>GameArtworkFile(x)!=null),
                    proxies=string.Join(", ",games.GroupBy(x=>x.Proxy??"unknown").OrderByDescending(g=>g.Count()).Select(g=>g.Key+" ×"+g.Count()))});
            }catch(Exception error){Usage("event","USAGE_LIBRARY_SKIPPED",null,new{level="WARN",message=Shorten(DescribeException(error),240)});}
        }

        // Current place in the app: one of the five pages, or a game's own page inside the library.
        void TrackPage(){
            if(!UsageEnabled)return;
            string name=pageIndex==4&&libraryHome!=null&&libraryHome.Visibility!=Visibility.Visible?"Game page":pageIndex>=0&&pageIndex<UsagePageNames.Length?UsagePageNames[pageIndex]:"?";
            if(name==trackedPage)return;
            if(pageClock!=null&&trackedPage!=null)Usage("ui","page",pageClock.Elapsed.TotalMilliseconds,new{from=trackedPage,to=name});
            trackedPage=name;UsagePage=name;pageClock=Stopwatch.StartNew();
        }

        static string UsageLabel(FrameworkElement element){
            if(element==null)return "?";
            string label=System.Windows.Automation.AutomationProperties.GetName(element);
            if(string.IsNullOrWhiteSpace(label)){var content=element is System.Windows.Controls.ContentControl?((System.Windows.Controls.ContentControl)element).Content:null;label=content as string;}
            if(string.IsNullOrWhiteSpace(label))label=element.ToolTip as string;
            if(string.IsNullOrWhiteSpace(label))label=string.IsNullOrEmpty(element.Name)?element.GetType().Name:element.Name;
            return Shorten(label.Trim(),60);
        }

        // Class handlers run before the control's own handlers, so the idle callback measures the whole synchronous
        // reaction to the click, including layout and the first render of whatever it opened.
        static void OnUsageClick(object sender,RoutedEventArgs e){
            if(!UsageEnabled)return;
            var element=sender as FrameworkElement;string label=UsageLabel(element),page=UsagePage??"?",control=sender.GetType().Name;
            UsageLastAction=label;usageActionClock.Restart();var watch=Stopwatch.StartNew();
            element.Dispatcher.BeginInvoke(new Action(()=>Usage("ui","click",watch.Elapsed.TotalMilliseconds,new{label=label,page=page,control=control})),DispatcherPriority.ApplicationIdle);
        }

        void OnUsageShortcut(object sender,KeyEventArgs e){
            if(!UsageEnabled||!e.Handled)return;
            Key key=e.Key==Key.System?e.SystemKey:e.Key;var modifiers=Keyboard.Modifiers;
            bool function=key>=Key.F1&&key<=Key.F12,chord=(modifiers&(ModifierKeys.Control|ModifierKeys.Alt))!=0;
            if(!function&&!chord)return;
            if(modifiers==ModifierKeys.Control&&(key==Key.C||key==Key.V||key==Key.X||key==Key.A||key==Key.Z||key==Key.Y))return;
            string label="Shortcut "+(modifiers==ModifierKeys.None?"":modifiers.ToString().Replace(", ","+")+"+")+key;
            UsageLastAction=label;usageActionClock.Restart();
            Usage("ui","click",null,new{label=label,page=UsagePage??"?",control="Keyboard"});
        }
    }
}
