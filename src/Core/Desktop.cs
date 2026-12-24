using System;
using System.IO;
using System.Linq;

using System.Threading.Tasks;

using System.Runtime.InteropServices;

internal static partial class Program
{
    [DllImport("kernel32.dll")] static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll")] static extern bool AllocConsole();
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int kind);
    static void AttachCli() {
        IntPtr output=GetStdHandle(-11);
        if(output!=IntPtr.Zero && output!=new IntPtr(-1))return;
        if(!AttachConsole(0xffffffff))AllocConsole();
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()){AutoFlush=true});
        Console.SetError(new StreamWriter(Console.OpenStandardError()){AutoFlush=true});
        Console.SetIn(new StreamReader(Console.OpenStandardInput()));
    }

    // Only move known legacy paths within the selected app folder; never overwrite.
    static void MoveLegacy(string source,string destination) {
        string basePath=Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        source=Path.GetFullPath(source); destination=Path.GetFullPath(destination);
        if(!source.StartsWith(basePath,StringComparison.OrdinalIgnoreCase) || !destination.StartsWith(basePath,StringComparison.OrdinalIgnoreCase)) throw new Exception("Migration path is outside the selected workspace.");
        if(!File.Exists(source) && !Directory.Exists(source)) return;
        if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0) throw new Exception("Migration does not support links: "+source);
        if(File.Exists(destination) || Directory.Exists(destination)) { Log("WARNING: A conflicting legacy file was kept: "+source); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        if(Directory.Exists(source)) Directory.Move(source,destination); else File.Move(source,destination);
    }
    static void Organize() {
        Directory.CreateDirectory(DataRoot); Directory.CreateDirectory(BuildsRoot);
        foreach(string name in new[]{"dlssenabler","amd_files","asi_loader"})Directory.CreateDirectory(Path.Combine(SourceRoot,name));
        MergeLegacy(Path.Combine(Root,"pacotes"),BuildsRoot);
        MergeLegacy(Path.Combine(Root,"dados","downloads"),DownloadsRoot);
        MergeLegacy(Path.Combine(Root,"dados","streamline"),StreamlineRoot);
        MergeLegacy(Path.Combine(Root,"dados","logs"),Path.Combine(LogsRoot,"legacy"));
        MoveLegacy(Path.Combine(Root,"dados","ultima_versao_baixada.txt"),Path.Combine(DataRoot,"ultima_versao_baixada.txt"));
        MoveLegacy(Path.Combine(Root,"plugins","version.dll"),Path.Combine(SourceRoot,"dlssenabler","version.dll"));
        foreach(string file in new[]{"amdxcffx64.dll","amdvkffx64.dll"})MoveLegacy(Path.Combine(Root,"plugins",file),Path.Combine(SourceRoot,"amd_files",file));
        MoveLegacy(Path.Combine(Root,"asiloader.dll"),Path.Combine(SourceRoot,"asi_loader","asiloader.dll"));
        MoveLegacy(Path.Combine(Root,"plugins","streamline"),StreamlineRoot);
        MoveLegacy(Path.Combine(Root,"streamline"),StreamlineRoot);
        MoveLegacy(Path.Combine(Root,"streamline-downloads"),Path.Combine(DownloadsRoot,"streamline"));
        MoveLegacy(Path.Combine(Root,"ultima_versao_baixada.txt"),Path.Combine(DataRoot,"ultima_versao_baixada.txt"));
        MoveLegacy(Path.Combine(Root,"log.txt"),Path.Combine(LogsRoot,"historico.log"));
        MoveLegacy(Path.Combine(Root,"tests.log"),Path.Combine(LogsRoot,"testes-anteriores.log"));
        foreach(string file in Directory.GetFiles(Root,"OptiScaler*")) if(IsArchive(file)) MoveLegacy(file,Path.Combine(DownloadsRoot,"optiscaler",Path.GetFileName(file)));
        foreach(string dir in Directory.GetDirectories(Root)) if(File.Exists(Path.Combine(dir,"instalacao.json"))) MoveLegacy(dir,Path.Combine(BuildsRoot,Path.GetFileName(dir)));
        foreach(string name in new[]{"dados","plugins","pacotes"}) {
            string old=Path.Combine(Root,name);
            if(Directory.Exists(old)) {
                string oldLock=Path.Combine(old,".optiscaler.lock");
                if(File.Exists(oldLock) && new FileInfo(oldLock).Length==0) {try{File.Delete(oldLock);}catch{}}
                if(!Directory.EnumerateFileSystemEntries(old).Any())Directory.Delete(old);
            }
        }
        MigrateUserProfile();
        if(!TestMode)ArchiveLegacyLogs();
    }
    static void ArchiveLegacyLogs() {
        string marker=Path.Combine(DataRoot,"english-logs.migrated");if(File.Exists(marker))return;
        string archive=Path.Combine(LogsRoot,"legacy","pre-english");
        if(Directory.Exists(LogsRoot))foreach(string file in Directory.GetFiles(LogsRoot,"*.jsonl")) {
            bool legacy=File.ReadLines(file).Take(24).Any(line=>System.Text.RegularExpressions.Regex.IsMatch(line,@"(?i)\b(Iniciando|Operacao|Instalacao|Baixando|Consultando|Concluido|Extraindo|AVISO|ERRO|PACOTE PRONTO)\b"));
            if(!legacy)continue;MoveLegacy(file,Path.Combine(archive,Path.GetFileName(file)));string text=Path.ChangeExtension(file,".log");if(File.Exists(text))MoveLegacy(text,Path.Combine(archive,Path.GetFileName(text)));
        }
        foreach(string name in new[]{"aplicativo.log","aplicativo.jsonl","ultima-execucao.json"})MoveLegacy(Path.Combine(LogsRoot,name),Path.Combine(archive,name));
        File.WriteAllText(marker,DateTime.UtcNow.ToString("o"));
    }
    static void MergeLegacy(string from,string to) {
        if(!Directory.Exists(from))return;
        if((File.GetAttributes(from)&FileAttributes.ReparsePoint)!=0)throw new AppError("E_MIGRATE_LINK",50,"Migration does not support links: "+from);
        Directory.CreateDirectory(to);
        foreach(string file in Directory.GetFiles(from))MoveLegacy(file,Path.Combine(to,Path.GetFileName(file)));
        foreach(string sub in Directory.GetDirectories(from))MergeLegacy(sub,Path.Combine(to,Path.GetFileName(sub)));
        if(!Directory.EnumerateFileSystemEntries(from).Any())Directory.Delete(from);
    }
    static string LatestBuild() {
        string marker=Path.Combine(DataRoot,"ultima_versao_baixada.txt");
        try { string path=Child(BuildsRoot,File.ReadAllText(marker).Trim()); if(Directory.Exists(path)) return path; } catch { }
        return Directory.Exists(BuildsRoot)?Directory.GetDirectories(BuildsRoot).Where(x=>File.Exists(Path.Combine(x,"instalacao.json"))).OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault():null;
    }
    static void MigrationTest(string dir) {
        string previous=Root;
        try {
            Root=dir;Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(dir,"streamline"));File.WriteAllText(Path.Combine(dir,"streamline","fixture.dll"),"keep");
            Directory.CreateDirectory(Path.Combine(dir,"nightly-fixture"));File.WriteAllText(Path.Combine(dir,"nightly-fixture","instalacao.json"),"{}");
            File.WriteAllText(Path.Combine(dir,"ultima_versao_baixada.txt"),"nightly-fixture");File.WriteAllText(Path.Combine(dir,"OptiScaler-fixture.7z"),"archive");
            Organize();Organize();
            Check(File.ReadAllText(Path.Combine(StreamlineRoot,"fixture.dll"))=="keep" && LatestBuild()==Path.Combine(BuildsRoot,"nightly-fixture") && File.ReadAllText(Path.Combine(DownloadsRoot,"optiscaler","OptiScaler-fixture.7z"))=="archive","Migration preserves files and is repeatable");
            Directory.CreateDirectory(Path.Combine(dir,"streamline"));File.WriteAllText(Path.Combine(dir,"streamline","local.dll"),"legacy");Organize();
            Check(File.Exists(Path.Combine(dir,"streamline","local.dll")) && File.ReadAllText(Path.Combine(StreamlineRoot,"fixture.dll"))=="keep","Migration preserves both copies on conflict");
        } finally {Root=previous;}
    }
    static void RunWindow() {
        var app=new System.Windows.Application {ShutdownMode=System.Windows.ShutdownMode.OnMainWindowClose};
        // Button handlers are often async void: an exception after their first await bypasses every local
        // try/catch and would close the app without a log. Record it and keep the window alive instead.
        app.DispatcherUnhandledException+=(s,e)=>{
            e.Handled=true;
            var window=app.MainWindow as MainWindow;
            if(window!=null)window.ReportUnexpected(e.Exception);else LogUnexpected("E_UI_UNHANDLED",e.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException+=(s,e)=>LogUnexpected("E_FATAL",e.ExceptionObject as Exception);
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException+=(s,e)=>{LogUnexpected("E_TASK_UNOBSERVED",e.Exception);e.SetObserved();};
        var build=System.Diagnostics.Stopwatch.StartNew();var mainWindow=new MainWindow();Usage("startup","window-build",build.Elapsed.TotalMilliseconds);
        app.Run(mainWindow);
    }
    static void LogUnexpected(string code,Exception error) {
        Usage("error",code,null,new{type=error==null?null:error.GetType().FullName,message=error==null?null:Shorten(DescribeException(error),240),frame=FirstFrame(error),page=UsagePage,lastAction=UsageLastAction});
        try{WriteEvent("ERROR",code,error==null?"Unknown failure.":DescribeException(error),new{exception=error==null?null:error.GetType().FullName,stack=error==null?null:error.ToString()});}catch{}
    }
    static string UiCaptureFolder;
    static string CaptureDir {
        get {
            string folder=UiCaptureFolder??Path.Combine(Root,"src");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }
    sealed class BindingErrorTraceListener : System.Diagnostics.TraceListener {
        internal readonly System.Collections.Generic.List<string> Errors = new System.Collections.Generic.List<string>();
        public override void Write(string message) { }
        public override void WriteLine(string message) { if(!string.IsNullOrWhiteSpace(message)) Errors.Add(message.Trim()); }
    }
    static void UiTest() {
        string savedRoot=Root,savedCapture=UiCaptureFolder;
        bool cleanupBase=!ExplicitDest;
        string baseRoot=ExplicitDest?Root:Path.Combine(Path.GetTempPath(),"ot-ui-"+Guid.NewGuid().ToString("N"));
        string shellSandbox=Path.Combine(baseRoot,".ui-shell-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(shellSandbox);
        UiCaptureFolder=Path.Combine(baseRoot,"src");
        Directory.CreateDirectory(UiCaptureFolder);
        var bindingListener=new BindingErrorTraceListener();
        var bindingSource=System.Diagnostics.PresentationTraceSources.DataBindingSource;
        var previousLevel=bindingSource.Switch.Level;
        bindingSource.Listeners.Add(bindingListener);
        bindingSource.Switch.Level=System.Diagnostics.SourceLevels.Error;
        var app=new System.Windows.Application {ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
        try {
            using(var scope=new UiSnapshotScope()) {
                Root=shellSandbox;
                var window=new MainWindow();window.SourceInitialized+=(s,e)=>((System.Windows.Interop.HwndSource)System.Windows.PresentationSource.FromVisual(window)).AddHook(AllowLargeTestWindow);window.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;window.Left=-20000;window.Top=-20000;
                window.Show();PumpDispatcher();window.TestHarborThemes();window.TestFluentNavigation();window.CapturePages(CaptureDir);
                Check(window.IsLoaded,"All five WPF pages render without downloading files");window.Close();
                Root=baseRoot;
                HttpClientStateTest();
                Check(bindingListener.Errors.Count==0,"WPF visual tree and dialogs complete without data-binding errors"+(bindingListener.Errors.Count==0?"":": "+bindingListener.Errors[0]));
            }
            Console.WriteLine("All UI tests passed.");
        } finally {
            bindingSource.Listeners.Remove(bindingListener);
            bindingSource.Switch.Level=previousLevel;
            Root=savedRoot;UiCaptureFolder=savedCapture;
            app.Shutdown();
            try { if(Directory.Exists(shellSandbox)) Directory.Delete(shellSandbox,true); } catch { }
            try { if(cleanupBase && Directory.Exists(baseRoot)) Directory.Delete(baseRoot,true); } catch { }
        }
    }
    // Windows limits a window to the size of the desktop. Layout tests need ultrawide sizes on any monitor.
    static IntPtr AllowLargeTestWindow(IntPtr window,int message,IntPtr wide,IntPtr data,ref bool handled) {
        if(message==0x0024){System.Runtime.InteropServices.Marshal.WriteInt32(data,32,8000);System.Runtime.InteropServices.Marshal.WriteInt32(data,36,8000);}
        return IntPtr.Zero;
    }
    sealed class UiSnapshotScope:IDisposable {public void Dispose(){LogReceived=null;}}
    static void HttpClientStateTest() {
        string original=Root;var originalHttp=Http;bool originalTest=TestMode;
        string testDir=Path.Combine(Root,".ui-test-"+Guid.NewGuid().ToString("N"));Exception failure=null;
        try {
            Root=testDir;TestMode=true;Directory.CreateDirectory(Root);var fixture=new FixtureHandler();Http=new System.Net.Http.HttpClient(fixture);
            Directory.CreateDirectory(Path.Combine(SourceRoot,"dlssenabler"));File.WriteAllText(Path.Combine(SourceRoot,"dlssenabler","version.dll"),"fixture-enabler");
            var window=new MainWindow();window.SourceInitialized+=(s,e)=>((System.Windows.Interop.HwndSource)System.Windows.PresentationSource.FromVisual(window)).AddHook(AllowLargeTestWindow);window.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;window.Left=-20000;window.Top=-20000;
            var frame=new System.Windows.Threading.DispatcherFrame();
            window.ContentRendered+=async(s,e)=> {
                try {await window.TestUpdate();Check(File.Exists(Path.Combine(LatestBuild(),"optiscaler","streamline","sl.test.dll"))&&window.ReadyAfterTest,"Update completes through the WPF interface without blocking the window");await window.TestDlssEnablerUi();window.TestIniEditor();await window.TestGameLibrary();await window.TestEditorWorkflow();await window.TestPathTracingPackages();await window.TestAutomation();await window.TestAppUpdateUi(fixture);window.TestBusyGameList();await window.TestModernInterface();}
                catch(Exception ex){failure=ex;}
                finally{window.Close();frame.Continue=false;}
            };
            window.Show();System.Windows.Threading.Dispatcher.PushFrame(frame);
            if(failure!=null)throw failure;
        }finally{Http.Dispose();Http=originalHttp;Root=original;TestMode=originalTest;if(Directory.Exists(testDir))Directory.Delete(testDir,true);}
    }
}

