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
            Check(File.ReadAllText(toml)==config,"lmb.toml is never modified");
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
