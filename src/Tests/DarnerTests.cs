using System;
using System.IO;
using System.Linq;

internal static partial class Program
{
    static void DarnerTests(string dir)
    {
        string savedRoot=Root,savedProfile=ProfileRootOverride;var savedSettings=Settings;bool savedOpen=NoOpen;
        try
        {
            Root=dir;Settings=new AppSettings();NoOpen=true;ProfileRootOverride=Path.Combine(dir,".profile");LmbNvapiPresent=false;DarnerLogs=Path.Combine(dir,"logs");Directory.CreateDirectory(DarnerLogs);Organize();
            string package=Path.Combine(BuildsRoot,"nightly-darner");Directory.CreateDirectory(package);
            File.WriteAllBytes(Path.Combine(package,"OptiScaler.dll"),PeFixture());
            File.WriteAllText(Path.Combine(package,"instalacao.json"),"{\"optiscaler\":\"nightly-darner\",\"streamline\":\"test\"}");
            Directory.CreateDirectory(Path.Combine(package,"OptiScaler","streamline"));File.WriteAllBytes(Path.Combine(package,"OptiScaler","dlss-enabler-headless.dll"),PeFixture());
            foreach(string name in new[]{"nvngx_dlss.dll","nvngx_dlssg.dll","nvngx_dlssd.dll"})File.WriteAllText(Path.Combine(package,"OptiScaler","streamline",name),"fixture "+name);
            const string packageIni="[Upscalers]\nDx12Upscaler=auto\n[FrameGen]\nFGInput=nvngxfg\nFGOutput=fsrfg\nFGNvngxReplacement=Combo\n[Spoofing]\n; Keep this comment\nDxgi=auto\nStreamlineSpoofing=auto\n[fakenvapi]\nUseFakenvapi=auto\nLowLatencyOutput=auto\n";
            File.WriteAllText(Path.Combine(package,"OptiScaler.ini"),packageIni);

            string game=Path.Combine(dir,"game"),native=Path.Combine(game,"native"),launcher=Path.Combine(game,"darner.exe"),exe=Path.Combine(native,"darner.exe");
            Directory.CreateDirectory(native);File.WriteAllBytes(launcher,PeFixture());File.WriteAllBytes(exe,PeFixture());
            Check(!IsDarner(exe)&&!IsDarnerLauncher(launcher),"An unrelated darner.exe is not treated as Darner");
            File.WriteAllText(Path.Combine(native,"darner_native.dll"),"fixture");
            Check(IsDarner(exe)&&!IsDarnerLauncher(exe)&&IsDarnerLauncher(launcher)&&!IsDarner(launcher)&&!IsDarner(Path.Combine(native,"Game.exe")),"Darner's renderer and its launcher are told apart");

            string code=null,message=null;
            try{InstallGame(launcher,package,"dxgi","off").GetAwaiter().GetResult();}catch(AppError e){code=e.Code;message=e.Message;}
            Check(code=="E_GAME_EXE"&&message.Contains(@"native\darner.exe")&&!File.Exists(Path.Combine(game,"dxgi.dll")),"Installing beside Darner's launcher is refused and names the right executable");

            InstallGame(exe,package,"dxgi","off").GetAwaiter().GetResult();
            string installed=Path.Combine(native,"OptiScaler.ini");var ini=new IniDocument(installed);
            Check(SpoofingKeys.All(x=>ini.Get("Spoofing",x)=="false")&&ini.Get("fakenvapi","UseFakenvapi")=="true"&&ini.Get("fakenvapi","LowLatencyOutput")=="2","Installing into Darner turns GPU spoofing off and gives it Reflex without LatencyFleX 2");
            Check(ini.Get("FrameGen","FGInput")=="nvngxfg"&&ini.Get("FrameGen","FGOutput")=="auto"&&ini.Get("FrameGen","FGNvngxReplacement")=="DarnerDlssEnabler"&&ini.Get("Upscalers","Dx12Upscaler")=="auto"&&File.ReadAllText(installed).Contains("; Keep this comment"),"The Darner profile selects its DLSS Enabler adapter and keeps comments");
            var own=new[]{@"mods\DarnerDlssInput.dll",@"mods\DarnerReflex.dll",DarnerAdapterFile,@"dlss\nvngx_dlss.dll",@"dlss\nvngx_dlssg.dll",@"dlss\nvngx_dlssd.dll"};
            Check(own.All(x=>File.Exists(Path.Combine(native,x))&&ReadGameManifest(native).files.ContainsKey(x))&&own.Take(3).All(x=>IsAmd64(Path.Combine(native,x))),"Darner's libraries are installed as managed files");
            Check(File.ReadAllBytes(launcher).SequenceEqual(PeFixture())&&File.ReadAllBytes(exe).SequenceEqual(PeFixture())&&File.ReadAllText(Path.Combine(native,"darner_native.dll"))=="fixture","No file of Darner's own is changed");

            ini.Set("Spoofing","SpoofHAGS","auto");ini.Set("Upscalers","Dx12Upscaler","xess");ini.Set("FrameGen","FGInput","fsrfg");ini.Set("FrameGen","FGOutput","xefg");ini.Save(false);
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","SpoofHAGS")=="false"&&ini.Get("Upscalers","Dx12Upscaler")=="xess"&&ini.Get("FrameGen","FGInput")=="fsrfg"&&ini.Get("FrameGen","FGOutput")=="xefg","Updating Darner corrects automatic spoofing and keeps explicit choices");
            File.WriteAllText(installed,packageIni.Replace("Dxgi=auto","Dxgi=true"));
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","Dxgi")=="true"&&ini.Get("Spoofing","StreamlineSpoofing")=="false"&&ini.Get("FrameGen","FGInput")=="nvngxfg","An explicit DXGI spoofing choice survives Darner updates");

            // Version 2.5.0 left frame generation and fakenvapi off for Darner.
            File.WriteAllText(installed,packageIni.Replace("nvngxfg","auto").Replace("fsrfg","auto").Replace("Combo","auto").Replace("UseFakenvapi=auto","UseFakenvapi=false"));
            Check(RepairAdaptedGames()==1&&RepairAdaptedGames()==0,"An installation with the earlier Darner profile is corrected once");
            ini=new IniDocument(installed);
            Check(ini.Get("FrameGen","FGNvngxReplacement")=="DarnerDlssEnabler"&&ini.Get("fakenvapi","UseFakenvapi")=="true"&&ini.Get("fakenvapi","LowLatencyOutput")=="2","The correction brings the current Darner profile");
            ini.Set("fakenvapi","UseFakenvapi","false");ini.Set("fakenvapi","LowLatencyOutput","4");ini.Set("Upscalers","Dx12Upscaler","xess");ini.Save(false);
            string choices=File.ReadAllText(installed);
            File.Delete(Path.Combine(native,own[0]));File.WriteAllText(Path.Combine(native,own[1]),"old");File.WriteAllText(Path.Combine(native,own[3]),"chosen by the user");File.Delete(Path.Combine(native,own[4]));
            Check(RepairAdaptedGames()==1&&RepairAdaptedGames()==0&&own.Take(3).All(x=>IsAmd64(Path.Combine(native,x))&&ReadGameManifest(native).files[x]==Hash(Path.Combine(native,x)))&&File.ReadAllText(Path.Combine(native,own[4]))=="fixture nvngx_dlssg.dll","Missing and old Darner libraries are restored");
            Check(File.ReadAllText(installed)==choices&&File.ReadAllText(Path.Combine(native,own[3]))=="chosen by the user","The correction keeps explicit choices and an NVIDIA file that is already there");

            string rrPlugin=Path.Combine(native,"OptiScaler","plugins","OtterRR.asi");Directory.CreateDirectory(Path.GetDirectoryName(rrPlugin));File.WriteAllText(rrPlugin,"user plugin");File.Delete(Path.Combine(native,own[5]));
            string rrModel=Path.Combine(native,"nvngx_dlssd.dll");
            Check(!File.Exists(rrModel),"Without a Ray Reconstruction plugin no model is put beside Darner");
            Check(RepairAdaptedGames()==1&&RepairAdaptedGames()==0&&File.ReadAllText(rrModel)=="fixture nvngx_dlssd.dll"&&File.ReadAllText(Path.Combine(native,own[5]))=="fixture nvngx_dlssd.dll"&&File.ReadAllText(rrPlugin)=="user plugin","A missing Ray Reconstruction model is restored and the user's plugin is kept");
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(File.ReadAllText(rrPlugin)=="user plugin"&&RayReconstructionPlugin(exe)=="OtterRR.asi","Updating Darner keeps the user's Ray Reconstruction plugin");
            Check(File.ReadAllText(rrModel)=="fixture nvngx_dlssd.dll"&&ReadGameManifest(native).files.ContainsKey("nvngx_dlssd.dll"),"With a Ray Reconstruction plugin its model is beside Darner and stays managed after an update");
            File.WriteAllText(rrModel,"chosen by the user");
            Check(RepairAdaptedGames()==0,"A Ray Reconstruction model that is already there is not corrected");
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();
            Check(File.ReadAllText(rrModel)=="chosen by the user"&&!ReadGameManifest(native).files.ContainsKey("nvngx_dlssd.dll"),"Updating Darner keeps a Ray Reconstruction model of the user's");

            // Darner writes its own files anew when it is updated; the installed OptiScaler stays managed.
            File.WriteAllText(Path.Combine(native,"darner_native.dll"),"newer fixture");
            Check(IsDarner(exe)&&RepairAdaptedGames()==0,"A newer Darner keeps its OptiScaler installation");
            string log=Path.Combine(DarnerLogs,"darner-reflex.log"),mod=Path.Combine(native,own[1]);
            File.WriteAllText(log,"Nothing was changed: this version of Darner is not supported.\r\n");File.SetLastWriteTimeUtc(log,File.GetLastWriteTimeUtc(mod).AddMinutes(1));
            Check(string.Join(",",DarnerUnsupportedMods(exe))=="Reflex","A Darner version that a library does not support is reported");
            File.SetLastWriteTimeUtc(log,File.GetLastWriteTimeUtc(mod).AddMinutes(-1));
            Check(DarnerUnsupportedMods(exe).Count==0,"A log from before the library was replaced is not reported");
            File.WriteAllText(log,"Applied: fixture\r\n");File.SetLastWriteTimeUtc(log,File.GetLastWriteTimeUtc(mod).AddMinutes(1));
            Check(DarnerUnsupportedMods(exe).Count==0,"A library that was applied is not reported");

            // A game updater can also replace the whole folder.
            foreach(string file in new[]{"OptiScaler-Tools.install.json","OptiScaler.ini","dxgi.dll"})File.Delete(Path.Combine(native,file));foreach(string folder in new[]{"mods","dlss","OptiScaler"})Directory.Delete(Path.Combine(native,folder),true);
            File.Delete(rrModel);Directory.CreateDirectory(Path.GetDirectoryName(rrPlugin));File.WriteAllText(rrPlugin,"user plugin");
            var batch=UpdateAllGames(false,false).GetAwaiter().GetResult();
            Check(batch.Updated==1&&batch.Missing==0&&batch.Failed==0&&File.Exists(Path.Combine(native,"dxgi.dll"))&&own.All(x=>File.Exists(Path.Combine(native,x)))&&new IniDocument(installed).Get("Upscalers","Dx12Upscaler")=="xess","Update all installs OptiScaler again after a Darner update removed it and keeps the game's settings");
            Check(File.ReadAllText(rrModel)=="fixture nvngx_dlssd.dll","Update all brings a missing Ray Reconstruction model back");
            string plain=Path.Combine(dir,"plain"),plainExe=Path.Combine(plain,"Game.exe");Directory.CreateDirectory(plain);File.WriteAllBytes(plainExe,PeFixture());
            InstallGame(plainExe,package,"dxgi","off").GetAwaiter().GetResult();File.Delete(Path.Combine(plain,"OptiScaler-Tools.install.json"));
            batch=UpdateAllGames(false,false,true).GetAwaiter().GetResult();
            Check(batch.Updated==1&&batch.Missing==1&&!File.Exists(Path.Combine(plain,"mods","DarnerReflex.dll")),"Other games without an installation are still only reported");

            UninstallGame(exe,true);
            Check(own.Take(3).All(x=>!File.Exists(Path.Combine(native,x)))&&!File.Exists(Path.Combine(native,"dxgi.dll"))&&File.Exists(exe)&&File.ReadAllText(Path.Combine(native,"darner_native.dll"))=="newer fixture","Removing OptiScaler takes Darner's libraries back and leaves Darner");
            Check(!File.Exists(rrModel)&&File.ReadAllText(rrPlugin)=="user plugin","Removing OptiScaler takes the app's Ray Reconstruction model back and keeps the plugin");
            LmbNvapiPresent=true;string nvidia=Path.Combine(dir,"nvidia","native"),nvidiaExe=Path.Combine(nvidia,"darner.exe");Directory.CreateDirectory(nvidia);File.WriteAllBytes(nvidiaExe,PeFixture());File.WriteAllText(Path.Combine(nvidia,"darner_native.dll"),"fixture");
            InstallGame(nvidiaExe,package,"dxgi","off").GetAwaiter().GetResult();ini=new IniDocument(Path.Combine(nvidia,"OptiScaler.ini"));
            Check(ini.Get("fakenvapi","UseFakenvapi")=="false"&&ini.Get("FrameGen","FGInput")=="auto"&&!Directory.Exists(Path.Combine(nvidia,"mods"))&&!Directory.Exists(Path.Combine(nvidia,"dlss")),"NVIDIA GPUs keep Darner's own DLSS and Reflex");
        }
        finally{LmbNvapiPresent=null;DarnerLogs=null;ProfileRootOverride=savedProfile;Root=savedRoot;Settings=savedSettings;NoOpen=savedOpen;}
    }
}
