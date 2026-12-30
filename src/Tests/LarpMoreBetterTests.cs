using System;
using System.IO;
using System.Linq;

internal static partial class Program
{
    static void LarpMoreBetterTests(string dir)
    {
        string savedRoot=Root;var savedSettings=Settings;bool savedOpen=NoOpen;
        try
        {
            LmbNvapiPresent=false;Root=dir;Settings=new AppSettings();NoOpen=true;Organize();
            File.WriteAllText(Path.Combine(SourceRoot,"dlssenabler","version.dll"),"fixture-enabler");
            string package=Path.Combine(BuildsRoot,"nightly-lmb");Directory.CreateDirectory(package);
            File.WriteAllBytes(Path.Combine(package,"OptiScaler.dll"),PeFixture());
            File.WriteAllText(Path.Combine(package,"instalacao.json"),"{\"optiscaler\":\"nightly-lmb\",\"streamline\":\"test\"}");
            File.WriteAllText(Path.Combine(package,"OptiScaler.ini"),"[Upscalers]\nDx12Upscaler=auto\n[FrameGen]\nFGInput=nvngxfg\nFGOutput=fsrfg\nFGNvngxReplacement=Combo\n[Spoofing]\n; Keep this comment\nDxgi=auto\nStreamlineSpoofing=auto\n[fakenvapi]\nUseFakenvapi=auto\nLowLatencyOutput=auto\n");

            string root=Path.Combine(dir,"lmb"),bin=Path.Combine(root,"bin"),exe=Path.Combine(bin,"larp.exe"),toml=Path.Combine(root,"lmb.toml");
            Directory.CreateDirectory(bin);File.WriteAllBytes(exe,PeFixture());
            Check(!IsLarpMoreBetter(exe),"An unrelated larp.exe is not treated as larp-more-better");
            const string config="[graphics]\nupscaler = \"dlss\"\nfg_backend = \"dlss_ngx\"\n[controls]\nupscaler = \"dlss\"\n";
            File.WriteAllText(toml,config);
            Check(IsLarpMoreBetter(exe)&&IsLarpMoreBetter(Path.Combine(bin,"larp-znver5.exe"))&&!IsLarpMoreBetter(Path.Combine(bin,"Game.exe")),"Both larp-more-better engine builds are recognized by name and folder layout");
            Check(string.Join(",",LarpMoreBetterDlssSettings(exe))=="upscaler,fg_backend","DLSS choices are read only from the graphics section of lmb.toml");

            InstallGame(exe,package,"dxgi","off").GetAwaiter().GetResult();
            string installed=Path.Combine(bin,"OptiScaler.ini");var ini=new IniDocument(installed);
            Check(SpoofingKeys.All(x=>ini.Get("Spoofing",x)=="false")&&ini.Get("Spoofing","Dxgi")=="false","Installing into larp-more-better turns every kind of GPU spoofing off");
            Check(ini.Get("fakenvapi","UseFakenvapi")=="true"&&ini.Get("fakenvapi","LowLatencyOutput")=="8","Without an NVIDIA driver, larp-more-better's Reflex goes to LatencyFleX 2");
            Check(ini.Get("FrameGen","FGInput")=="nvngxfg"&&ini.Get("FrameGen","FGOutput")=="auto"&&ini.Get("FrameGen","FGNvngxReplacement")=="LmbDlssEnabler"&&ini.Get("Upscalers","Dx12Upscaler")=="auto"&&File.ReadAllText(installed).Contains("; Keep this comment"),"The larp-more-better profile offers DLSS Enabler frame generation and keeps comments");
            string adapter=Path.Combine(bin,"OptiScaler","custom","LmbDlssEnabler","dlssg","nvngx_dlssg.dll");
            Check(IsAmd64(adapter)&&ReadGameManifest(bin).files.ContainsKey(@"OptiScaler\custom\LmbDlssEnabler\dlssg\nvngx_dlssg.dll"),"The DLSS Enabler adapter for larp-more-better is installed as a managed file");
            Func<string,int> count=key=>File.ReadAllLines(toml).Count(x=>x.StartsWith(key+" ="));
            Check(File.ReadAllText(toml)==config+"\n[overrides]\nLARP_FG_BACKEND = \"fsr\"\nLARP_FRAME_GENERATOR = \"dlss\"\nLARP_UPSCALER = \"dittosr\"\nLARP_REFLEX = \"on\"\n"&&File.ReadAllText(toml+".optiscaler-tools.bak")==config&&ReadGameManifest(bin).lmbOverrides.Length==4,"Installing adds the DLSS Enabler overrides to lmb.toml, keeps the rest and saves a backup");
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();
            Check(count("LARP_UPSCALER")==1&&ReadGameManifest(bin).lmbOverrides.Length==4,"Updating does not repeat the lmb.toml overrides");
            File.WriteAllText(toml,File.ReadAllText(toml).Replace("LARP_FRAME_GENERATOR = \"dlss\"\n","").Replace("LARP_REFLEX = \"on\"","LARP_REFLEX = \"off\""));
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();
            Check(count("LARP_FRAME_GENERATOR")==0&&File.ReadAllText(toml).Contains("LARP_REFLEX = \"off\""),"Overrides the user removed or changed stay that way after updates");
            RemoveLmbOverrides(exe,ReadGameManifest(bin).lmbOverrides);
            Check(File.ReadAllText(toml)==config+"\n[overrides]\nLARP_REFLEX = \"off\"\n","Removing OptiScaler takes back only the unchanged lmb.toml lines the app added");
            File.WriteAllText(toml,"[overrides]\r\nLARP_UPSCALER = \"fsr\"\r\n[ui]\r\n");Directory.CreateDirectory(Path.Combine(bin,"dittosr"));
            string[] own=AddLmbOverrides(exe,null);
            Check(File.ReadAllText(toml)=="[overrides]\r\nLARP_FG_BACKEND = \"fsr\"\r\nLARP_FRAME_GENERATOR = \"dlss\"\r\nLARP_REFLEX = \"on\"\r\nLARP_UPSCALER = \"fsr\"\r\n[ui]\r\n"&&own.Length==3,"An existing overrides section is extended and explicit values are kept");
            File.WriteAllText(toml,"[ui]\n");AddLmbOverrides(exe,null);
            Check(LmbOverrides(exe)["LARP_UPSCALER"]=="fsr","With DittoSR installed, FSR is requested so OptiScaler still answers the upscaler");
            Directory.Delete(Path.Combine(bin,"dittosr"));
            File.WriteAllText(toml,"overrides = { LARP_REFLEX = \"on\" }\n");AddLmbOverrides(exe,null);
            Check(File.ReadAllText(toml)=="overrides = { LARP_REFLEX = \"on\" }\n","An inline overrides table is left alone");
            LmbNvapiPresent=true;File.WriteAllText(toml,config);AddLmbOverrides(exe,null);
            Check(File.ReadAllText(toml)==config,"NVIDIA GPUs keep lmb.toml unchanged");LmbNvapiPresent=false;

            // Between updates, OptiScaler's menu can save automatic values and files can go missing.
            RegisterGame(ReadGameManifest(bin));
            Check(RepairAdaptedGames()==0,"A healthy larp-more-better installation is not changed");
            ini=new IniDocument(installed);ini.Set("Spoofing","SpoofHAGS","auto");ini.Set("Upscalers","Dx12Upscaler","xess");ini.Save(false);File.WriteAllText(adapter,"old adapter");
            string untouched=File.ReadAllText(toml);
            Check(RepairAdaptedGames()==1&&RepairAdaptedGames()==0,"A drifted larp-more-better installation is corrected once");
            ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","SpoofHAGS")=="false"&&ini.Get("Upscalers","Dx12Upscaler")=="xess"&&File.ReadAllText(installed).Contains("; Keep this comment")&&IsAmd64(adapter)&&ReadGameManifest(bin).files[LmbAdapterFile]==Hash(adapter)&&File.ReadAllText(toml)==untouched,"The automatic correction restores the profile and adapter and keeps choices, comments and lmb.toml");
            Check(File.ReadAllText(Path.Combine(GameProfileDirectory(exe),"OptiScaler.ini"))==File.ReadAllText(installed),"The corrected INI is saved to the game's profile");
            ini.Set("Upscalers","Dx12Upscaler","auto");ini.Save(false);

            // 0.9 has the launcher beside larp.exe. A Ray Reconstruction plugin added by the user turns on what it needs, and only that.
            string flat=Path.Combine(dir,"lmb09"),flatExe=Path.Combine(flat,"larp.exe"),flatToml=Path.Combine(flat,"lmb.toml"),sl=Path.Combine(flat,"bin","streamline"),rrPlugin=Path.Combine(flat,"OptiScaler","plugins","openrr-amd.asi"),gate=Path.Combine(flat,LmbGateFile),quoted=sl.Replace("\\","\\\\");
            const string flatConfig="[graphics]\nfg_multiplier = \"3x\"\nupscaler = \"dlss\"\n",flatBase="LARP_FG_BACKEND = \"fsr\"\nLARP_FRAME_GENERATOR = \"dlss\"\nLARP_UPSCALER = \"dittosr\"\nLARP_REFLEX = \"on\"\n";
            Directory.CreateDirectory(sl);File.WriteAllBytes(flatExe,PeFixture());File.WriteAllText(flatToml,flatConfig);
            foreach(string file in new[]{"sl.interposer.dll","sl.dlss_d.dll","nvngx_dlssd.dll"})File.WriteAllText(Path.Combine(sl,file),"fixture");
            Check(IsLarpMoreBetter(flatExe)&&LmbRoot(flatExe)==flat&&LmbRoot(exe)==root,"larp-more-better is recognized with the launcher beside larp.exe and above it");
            InstallGame(flatExe,package,"dxgi","off").GetAwaiter().GetResult();string flatIni=Path.Combine(flat,"OptiScaler.ini");
            Check(File.ReadAllText(flatToml)==flatConfig+"\n[overrides]\n"+flatBase&&!File.Exists(gate)&&SpoofingKeys.All(x=>new IniDocument(flatIni).Get("Spoofing",x)=="false"),"Without a Ray Reconstruction plugin the profile does not ask for it");
            Directory.CreateDirectory(Path.GetDirectoryName(rrPlugin));File.WriteAllText(rrPlugin,"user plugin");
            InstallGame(flatExe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(flatIni);
            string rrToml=File.ReadAllText(flatToml);
            Check(IsAmd64(gate)&&ReadGameManifest(flat).files.ContainsKey(LmbGateFile)&&!ReadGameManifest(flat).files.ContainsKey(@"OptiScaler\plugins\openrr-amd.asi")&&SpoofingKeys.All(x=>ini.Get("Spoofing",x)==(x=="StreamlineSpoofing"?"true":"false")),"A Ray Reconstruction plugin adds the Streamline gate and spoofs only Streamline's own list");
            Check(rrToml.Contains("LARP_UPSCALER = \"dlss-rr\"\n")&&rrToml.Contains("LARP_STREAMLINE_DIR = \""+quoted+"\"\n")&&rrToml.Contains("LARP_DLSS_PATH = \""+quoted+"\"\n")&&rrToml.Contains("LARP_FRAME_GENERATION = \"3x\"\n")&&rrToml.Contains("LARP_FG_BACKEND = \"fsr\"\n"),"lmb.toml asks for Ray Reconstruction and keeps the chosen frame multiplier");
            File.WriteAllText(flatToml,rrToml.Replace("\"dlss-rr\"","\"dittosr\""));InstallGame(flatExe,package,"dxgi","off",true).GetAwaiter().GetResult();
            Check(LmbOverrides(flatExe)["LARP_UPSCALER"]=="dittosr","Turning Ray Reconstruction off in lmb.toml survives updates");
            File.WriteAllText(flatToml,rrToml);File.Delete(rrPlugin);InstallGame(flatExe,package,"dxgi","off",true).GetAwaiter().GetResult();
            Check(!File.Exists(gate)&&File.ReadAllText(flatToml)==flatConfig+"\n[overrides]\n"+flatBase&&ReadGameManifest(flat).lmbOverrides.Length==4,"Without the plugin, lmb.toml and the installation return to the normal profile");
            File.WriteAllText(rrPlugin,"user plugin");InstallGame(flatExe,package,"dxgi","off",true).GetAwaiter().GetResult();
            File.Delete(gate);RegisterGame(ReadGameManifest(flat));
            Check(RepairLarpMoreBetter(flatExe)&&IsAmd64(gate)&&!RepairLarpMoreBetter(flatExe),"A missing Streamline gate is restored once");
            RemoveLmbOverrides(flatExe,ReadGameManifest(flat).lmbOverrides);
            Check(File.ReadAllText(flatToml)==flatConfig+"\n[overrides]\n","Removing OptiScaler also takes back the Ray Reconstruction lines");
            ForgetGame(flatExe);

            string described=Path.Combine(dir,"described.ini");
            File.WriteAllText(described,"[FrameGen]\n; Or the name of a custom FG\nFGNvngxReplacement=auto\n[fakenvapi]\n; 8 - LatencyFleX 2\nLowLatencyOutput=auto\n");
            Check(LmbMissingFeatures(described).Count==0&&LmbMissingFeatures(Path.Combine(package,"OptiScaler.ini")).Count==0,"A nightly that documents the larp-more-better features is accepted");
            File.WriteAllText(described,"[FrameGen]\n; None, Arturs\nFGNvngxReplacement=auto\n[fakenvapi]\n; 9 - LatencyFleX 2\nLowLatencyOutput=auto\n");
            Check(LmbMissingFeatures(described).Count==2,"A nightly that renames the larp-more-better features is reported");
            string bare=Path.Combine(dir,"OptiScaler.ini");File.WriteAllText(bare,"[FrameGen]\nFGInput=nvngxfg\nFGOutput=fsrfg\nFGNvngxReplacement=Combo\n");ApplyLarpMoreBetterProfile(bare,false);
            Check(new[]{"FGInput","FGOutput","FGNvngxReplacement"}.All(x=>new IniDocument(bare).Get("FrameGen",x)=="auto")&&!Directory.Exists(Path.Combine(dir,"OptiScaler")),"Without DLSS Enabler the larp-more-better profile leaves DLSS frame generation off");

            // OptiScaler's menu saves values equal to its defaults as auto, and automatic SpoofHAGS turns on with FGInput=nvngxfg.
            ini.Set("Spoofing","SpoofHAGS","auto");ini.Set("Spoofing","Registry","auto");ini.Set("Spoofing","User32","auto");ini.Save(false);
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(SpoofingKeys.All(x=>ini.Get("Spoofing",x)=="false")&&ini.Get("FrameGen","FGInput")=="nvngxfg","Updating larp-more-better restores spoofing keys that OptiScaler's menu saved as automatic");

            // DLSS Enabler without the adapter never shows a generated frame in larp-more-better.
            ini.Set("FrameGen","FGNvngxReplacement","Arturs");ini.Save(false);File.Delete(adapter);
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();
            Check(new IniDocument(installed).Get("FrameGen","FGNvngxReplacement")=="LmbDlssEnabler"&&File.Exists(adapter),"Updating larp-more-better moves DLSS Enabler to its adapter");

            // An installation made before this profile existed is corrected by a normal update.
            File.WriteAllText(installed,File.ReadAllText(Path.Combine(package,"OptiScaler.ini")).Replace("Dx12Upscaler=auto","Dx12Upscaler=xess"));
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","Dxgi")=="false"&&ini.Get("FrameGen","FGInput")=="nvngxfg"&&ini.Get("FrameGen","FGNvngxReplacement")=="LmbDlssEnabler"&&ini.Get("Upscalers","Dx12Upscaler")=="xess","Updating an older larp-more-better installation corrects automatic spoofing and keeps the chosen upscaler");
            ini.Set("Spoofing","Dxgi","true");ini.Set("FrameGen","FGInput","fsrfg");ini.Set("FrameGen","FGOutput","xefg");ini.Save(false);
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","Dxgi")=="true"&&ini.Get("FrameGen","FGInput")=="fsrfg"&&ini.Get("FrameGen","FGOutput")=="xefg","Explicit larp-more-better choices survive updates");

            ini.Set("fakenvapi","UseFakenvapi","false");ini.Set("fakenvapi","LowLatencyOutput","3");ini.Save(false);InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("fakenvapi","UseFakenvapi")=="false"&&ini.Get("fakenvapi","LowLatencyOutput")=="3","Explicit low-latency choices survive larp-more-better updates");
            LmbNvapiPresent=true;File.Copy(Path.Combine(package,"OptiScaler.ini"),bare,true);ApplyLarpMoreBetterProfile(bare,true);ini=new IniDocument(bare);
            Check(ini.Get("fakenvapi","UseFakenvapi")=="false"&&ini.Get("fakenvapi","LowLatencyOutput")=="auto","NVIDIA GPUs keep their own Reflex in larp-more-better");
            string other=Path.Combine(dir,"other");Directory.CreateDirectory(other);string otherExe=Path.Combine(other,"Game.exe");File.WriteAllBytes(otherExe,PeFixture());
            InstallGame(otherExe,package,"dxgi","off").GetAwaiter().GetResult();ini=new IniDocument(Path.Combine(other,"OptiScaler.ini"));
            Check(ini.Get("Spoofing","Dxgi")=="auto"&&ini.Get("FrameGen","FGInput")=="nvngxfg"&&!Directory.Exists(Path.Combine(other,"OptiScaler","custom")),"Other games keep the package profile");
        }
        finally{LmbNvapiPresent=null;Root=savedRoot;Settings=savedSettings;NoOpen=savedOpen;}
    }
}
