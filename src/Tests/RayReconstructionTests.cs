using System;
using System.IO;

internal static partial class Program
{
    static void RayReconstructionTests(string dir)
    {
        string savedRoot=Root,savedProfile=ProfileRootOverride;var savedSettings=Settings;bool savedOpen=NoOpen;
        try
        {
            Directory.CreateDirectory(dir);Root=dir;Settings=new AppSettings();NoOpen=true;ProfileRootOverride=Path.Combine(dir,".profile");Organize();
            string package=Path.Combine(BuildsRoot,"nightly-rr"),game=Path.Combine(dir,"game"),exe=Path.Combine(game,"Game.exe"),plugin=Path.Combine(game,"OptiScaler","plugins","OtterRR.asi"),settings=Path.Combine(game,"OtterRR.ini");
            Directory.CreateDirectory(package);Directory.CreateDirectory(Path.GetDirectoryName(plugin));
            File.WriteAllBytes(Path.Combine(package,"OptiScaler.dll"),PeFixture());File.WriteAllBytes(exe,PeFixture());
            File.WriteAllText(Path.Combine(package,"instalacao.json"),"{\"optiscaler\":\"nightly-rr\",\"streamline\":\"test\"}");
            File.WriteAllText(Path.Combine(package,"OptiScaler.ini"),"[Plugins]\nLoadAsiPlugins=auto\n");
            Check(RayReconstructionPlugin(exe)==null,"A game without a Ray Reconstruction plugin reports none");
            File.WriteAllText(plugin,"user plugin");File.WriteAllText(settings,"user settings");
            InstallGame(exe,package,"dxgi","off").GetAwaiter().GetResult();InstallGame(exe,package,"winmm","off",true).GetAwaiter().GetResult();
            Check(RayReconstructionPlugin(exe)=="OtterRR.asi"&&File.ReadAllText(plugin)=="user plugin"&&!ReadGameManifest(game).files.ContainsKey(@"OptiScaler\plugins\OtterRR.asi"),"Installing and updating keep a Ray Reconstruction plugin added by the user");
            UninstallGame(exe,true);
            Check(File.ReadAllText(plugin)=="user plugin"&&File.ReadAllText(settings)=="user settings"&&!File.Exists(Path.Combine(game,"winmm.dll")),"Removing OptiScaler keeps the user's Ray Reconstruction plugin");
        }
        finally{ProfileRootOverride=savedProfile;Root=savedRoot;Settings=savedSettings;NoOpen=savedOpen;}
    }
}
