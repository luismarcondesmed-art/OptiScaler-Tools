using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// larp-more-better translates console shaders for the GPU vendor DXGI reports. OptiScaler's automatic
// spoofing on AMD/Intel therefore selects its NVIDIA shader, ray-tracing and barrier paths on the wrong GPU.
// Its FSR path needs no spoofing, keeps the reactive/transparency masks and is intercepted by OptiScaler.
internal static partial class Program
{
    const string LmbGateFile=@"OptiScaler\plugins\LmbStreamlineGate.asi";
    const string LmbProvider="LmbDlssEnabler",LmbAdapterFile=@"OptiScaler\custom\LmbDlssEnabler\dlssg\nvngx_dlssg.dll";
    // Tests set it; otherwise NVIDIA's own driver library decides.
    static bool? LmbNvapiPresent;
    static readonly string[] SpoofingKeys={"StreamlineSpoofing","Dxgi","Vulkan","VulkanExtensionSpoofing","Registry","User32","SpoofHAGS"};

    static bool IsLarpMoreBetter(string executable) {
        if(string.IsNullOrWhiteSpace(executable))return false;
        string name=Path.GetFileName(executable);
        if(!name.Equals("larp.exe",StringComparison.OrdinalIgnoreCase)&&!name.Equals("larp-znver5.exe",StringComparison.OrdinalIgnoreCase))return false;
        return HasLmbFiles(LmbRoot(executable));
    }
    static bool HasLmbFiles(string folder) {return folder!=null&&(File.Exists(Path.Combine(folder,"larp-launcher.exe"))||File.Exists(Path.Combine(folder,"lmb.toml")));}

    // Replaces automatic values and this tool's own frame-generation defaults; with keepExplicit, other user choices stay.
    static void ApplyLarpMoreBetterProfile(string iniPath,bool keepExplicit,bool rayReconstruction=false) {
        var ini=new IniDocument(iniPath);
        bool enabler=File.Exists(Path.Combine(Path.GetDirectoryName(iniPath),"OptiScaler","dlss-enabler-headless.dll"));
        SetLmbProfile(ini,keepExplicit,enabler,rayReconstruction);
        if(enabler)StageLmbProvider(Path.GetDirectoryName(iniPath));
        if(rayReconstruction)StageLmbGate(Path.GetDirectoryName(iniPath));
        ini.Save(false);
        WriteEvent("INFO","LMB_PROFILE","Applied the larp-more-better profile: GPU spoofing off, native FSR input, DLSS Enabler frame generation when available.",null);
        if(SameValue(ini.Get("Spoofing","Dxgi"),"true"))
            WriteEvent("WARN","W_LMB_SPOOFING","DXGI spoofing is enabled explicitly for larp-more-better. On AMD or Intel GPUs it selects NVIDIA shaders and can corrupt the image; set GPU spoofing to Off.",null);
    }
    static void SetLmbProfile(IniDocument ini,bool keepExplicit,bool enabler,bool rayReconstruction=false) {
        if(keepExplicit) {
            foreach(string key in SpoofingKeys)if(IsAutomatic(ini.Get("Spoofing",key)))ini.Set("Spoofing",key,"false");
        } else ApplySpoofing(ini,"off");
        // Only Streamline's own list of cards; larp-more-better still sees the real one. Without it Streamline refuses Ray Reconstruction.
        if(rayReconstruction)ini.Set("Spoofing","StreamlineSpoofing","true");
        ApplyLmbLowLatency(ini,keepExplicit);
        bool packageDefault=IsPackageFrameGeneration(ini);
        if(packageDefault||new[]{"FGInput","FGOutput","FGNvngxReplacement"}.All(x=>IsAutomatic(ini.Get("FrameGen",x)))) {
            // DLSS Enabler answers larp-more-better's native NGX frame generation; no spoofing is involved.
            ini.Set("FrameGen","FGInput",enabler?"nvngxfg":"auto");ini.Set("FrameGen","FGOutput","auto");ini.Set("FrameGen","FGNvngxReplacement",enabler?LmbProvider:"auto");
        }
        // Calling DLSS Enabler directly never shows a generated frame here, so earlier installations move to the adapter.
        else if(enabler&&SameValue(ini.Get("FrameGen","FGInput"),"nvngxfg")&&SameValue(ini.Get("FrameGen","FGNvngxReplacement"),"Arturs"))ini.Set("FrameGen","FGNvngxReplacement",LmbProvider);
    }
    static bool LmbHasNvidia() {return LmbNvapiPresent??File.Exists(Path.Combine(Environment.SystemDirectory,"nvapi64.dll"));}
    // fakenvapi answers larp-more-better's Reflex calls without GPU spoofing. Its automatic output, Anti-Lag 2, held every frame for
    // about 185 ms with frame generation on; LatencyFleX 2 did not. It lost the device of an RX 9070 XT in a
    // synthetic test; LatencyFleX 1 (2) is the fallback should that happen in the game. NVIDIA GPUs keep their own Reflex.
    static void ApplyLmbLowLatency(IniDocument ini,bool keepExplicit) {
        bool nvidia=LmbHasNvidia();
        if(!keepExplicit||IsAutomatic(ini.Get("fakenvapi","UseFakenvapi")))ini.Set("fakenvapi","UseFakenvapi",nvidia?"false":"true");
        if(!nvidia&&SameValue(ini.Get("fakenvapi","UseFakenvapi"),"true")&&IsAutomatic(ini.Get("fakenvapi","LowLatencyOutput")))ini.Set("fakenvapi","LowLatencyOutput","8");
    }
    // OptiScaler loads custom\<name>\dlssg. The adapter (src/Native) corrects the NGX parameters larp-more-better sends.
    static void StageLmbProvider(string folder) {
        WriteResource("LmbDlssEnabler.dll",Path.Combine(folder,LmbAdapterFile));
    }
    // larp-more-better loads Streamline, its only way to Ray Reconstruction, when some card in the list is NVIDIA's (src/Native).
    static void StageLmbGate(string folder) {WriteResource("LmbStreamlineGate.dll",Path.Combine(folder,LmbGateFile));}
    static void WriteResource(string name,string file) {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using(var resource=typeof(Program).Assembly.GetManifestResourceStream(name))using(var target=File.Create(file))resource.CopyTo(target);
    }
    static bool IsAutomatic(string value) {return string.IsNullOrWhiteSpace(value)||SameValue(value,"auto");}
    static bool SameValue(string a,string b) {return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}

    // Releases before 0.9 keep larp.exe in "bin", below the launcher; 0.9 has both in one folder.
    static string LmbRoot(string executable) {
        string folder=Path.GetDirectoryName(Path.GetFullPath(executable));
        return HasLmbFiles(folder)?folder:Path.GetDirectoryName(folder);
    }
    // Streamline and NVIDIA's models come with larp-more-better, which looks for them only beside larp.exe.
    static string LmbStreamlineFolder(string executable) {
        return new[]{Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"streamline"),Path.Combine(LmbRoot(executable),"bin","streamline")}
            .FirstOrDefault(x=>new[]{"sl.interposer.dll","sl.dlss_d.dll","nvngx_dlssd.dll"}.All(file=>File.Exists(Path.Combine(x,file))));
    }
    // The user's own Ray Reconstruction plugin is what turns this on.
    static bool LmbUsesRayReconstruction(string executable) {return !LmbHasNvidia()&&RayReconstructionPlugin(executable)!=null&&LmbStreamlineFolder(executable)!=null;}
    static bool LmbUsesEnabler(string executable) {
        string folder=Path.GetDirectoryName(Path.GetFullPath(executable)),file=Path.Combine(folder,"OptiScaler.ini");
        if(LmbHasNvidia()||!File.Exists(file)||!File.Exists(Path.Combine(folder,"OptiScaler","dlss-enabler-headless.dll")))return false;
        var ini=new IniDocument(file);
        return SameValue(ini.Get("FrameGen","FGInput"),"nvngxfg")&&SameValue(ini.Get("FrameGen","FGNvngxReplacement"),LmbProvider);
    }

    // OptiScaler's own menu, older app versions and updates of the game itself can undo parts of a profile. Automatic values and this
    // tool's own files are corrected with a backup; explicit choices and the game's settings are not touched. Returns whether anything changed.
    static bool RepairInstallation(string executable,string tag,Action<IniDocument> profile,Action<string,IniDocument> stage) {
        executable=Path.GetFullPath(executable);
        string folder=Path.GetDirectoryName(executable),file=Path.Combine(folder,"OptiScaler.ini");
        var manifest=ReadGameManifest(folder);
        if(!File.Exists(file)||manifest==null||manifest.files==null||string.IsNullOrEmpty(manifest.executable)||!SameExecutable(manifest.executable,executable))return false;
        if(RunningProcessIn(folder)!=null)return false;
        var ini=new IniDocument(file);string before=IniValues(ini);profile(ini);
        bool settings=IniValues(ini)!=before;
        string work=Path.Combine(DataRoot,tag+"-"+Guid.NewGuid().ToString("N")),files=Path.Combine(work,"files");
        try {
            Directory.CreateDirectory(files);stage(files,ini);
            var changed=SafeFiles(files).Select(x=>x.Substring(files.Length+1)).Where(x=>!File.Exists(Path.Combine(folder,x))||Hash(Path.Combine(folder,x))!=Hash(Path.Combine(files,x))).ToList();
            if(!settings&&changed.Count==0)return false;
            string backup=Path.Combine(BackupRoot,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+tag+"-"+Guid.NewGuid().ToString("N")),next=Path.Combine(work,"OptiScaler.ini"),record=Path.Combine(work,"install.json");
            using(var gameLock=LockGameFolder(folder))
            using(var transaction=new FileTransaction(folder,backup)) {
                if(settings){File.Copy(file,next);var fixedIni=new IniDocument(next);profile(fixedIni);fixedIni.Save(false);transaction.Put(next,"OptiScaler.ini");}
                foreach(string relative in changed){transaction.Put(Path.Combine(files,relative),relative);manifest.files[relative]=Hash(Path.Combine(files,relative));}
                if(changed.Count>0){File.WriteAllText(record,Json.Serialize(manifest));transaction.Put(record,"OptiScaler-Tools.install.json");}
                transaction.Commit();
            }
            SnapshotEditedGame(file);
            WriteEvent("INFO",tag.ToUpperInvariant()+"_REPAIRED","Corrected the "+(tag=="lmb"?"larp-more-better":"Darner")+" installation: "+string.Join(", ",(settings?new[]{"automatic INI values"}:new string[0]).Concat(changed.Select(x=>x.Replace('\\','/'))))+". Explicit choices were kept.",new{executable=executable,backup=backup});
            return true;
        } finally {DeleteScratch(work);}
    }
    static bool RepairLarpMoreBetter(string executable) {
        string folder=Path.GetDirectoryName(Path.GetFullPath(executable));
        if(!IsLarpMoreBetter(executable))return false;
        bool rr=LmbUsesRayReconstruction(executable);
        bool repaired=RepairInstallation(executable,"lmb",ini=>SetLmbProfile(ini,true,HasDlssEnabler(folder),rr),(work,ini)=>{if(SameValue(ini.Get("FrameGen","FGNvngxReplacement"),LmbProvider))StageLmbProvider(work);if(rr)StageLmbGate(work);});
        // A Ray Reconstruction plugin added or removed since the last installation also changes what lmb.toml has to ask for.
        var manifest=ReadGameManifest(folder);
        if(manifest==null||manifest.files==null||!manifest.files.ContainsKey(LmbGateFile)||rr==HasLmbRayReconstruction(manifest.lmbOverrides)||RunningProcessIn(folder)!=null)return repaired;
        var owned=AddLmbOverrides(executable,manifest.lmbOverrides);
        if(rr!=HasLmbRayReconstruction(owned))return repaired;
        manifest.lmbOverrides=owned;File.WriteAllText(Path.Combine(folder,"OptiScaler-Tools.install.json"),Json.Serialize(manifest));
        return true;
    }
    static void WarnLmbGate(string executable) {
        string log=Path.ChangeExtension(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),LmbGateFile),".log");
        if(LmbUsesRayReconstruction(executable)&&File.Exists(log)&&File.ReadAllText(log).StartsWith("Nothing was changed"))
            WriteEvent("WARN","W_LMB_RR","This version of larp-more-better is not supported by LmbStreamlineGate, so Ray Reconstruction stays off. Nothing else is affected.",new{executable=executable});
    }
    static string IniValues(IniDocument ini) {return string.Join("\n",ini.Entries().Select(x=>x.Id+"="+x.Value));}
    // Games with a profile of their own. They are updated often, by programs that know nothing of OptiScaler.
    static bool IsAdaptedGame(string executable) {return IsLarpMoreBetter(executable)||IsDarner(executable);}
    static int RepairAdaptedGames() {
        int repaired=0;
        foreach(var game in ReadLibrary().games)if(IsAdaptedGame(game.Executable)) {
            bool darner=IsDarner(game.Executable);
            try{if(darner?RepairDarner(game.Executable):RepairLarpMoreBetter(game.Executable))repaired++;if(darner)WarnDarnerMods(game.Executable);else WarnLmbGate(game.Executable);}
            catch(Exception e){WriteEvent("WARN",darner?"W_DARNER_REPAIR":"W_LMB_REPAIR","Could not check the "+(darner?"Darner":"larp-more-better")+" installation. Update it to apply its profile again.",new{executable=game.Executable,code=ErrorCode(e),error=DescribeException(e)});}
        }
        return repaired;
    }

    const string CustomProviders="custom frame-generation providers";
    // Newer nightlies can rename what the profile depends on. The options' own descriptions in the package INI tell.
    static List<string> LmbMissingFeatures(string packageIni) {
        var missing=new List<string>();var entries=new IniDocument(packageIni).Entries();
        Action<string,string,string,string> need=(section,key,text,name)=>{
            var entry=entries.FirstOrDefault(x=>SameValue(x.Section,section)&&SameValue(x.Key,key));
            if(entry!=null&&!string.IsNullOrWhiteSpace(entry.Description)&&entry.Description.IndexOf(text,StringComparison.OrdinalIgnoreCase)<0)missing.Add(name);
        };
        need("FrameGen","FGNvngxReplacement","custom",CustomProviders);
        need("fakenvapi","LowLatencyOutput","8 - LatencyFleX 2","LatencyFleX 2 as low-latency output 8");
        return missing;
    }

    // The launcher accepts DLSS only on NVIDIA RTX GPUs, so these overrides are what sends DLSS to OptiScaler elsewhere.
    // Only absent keys are added. Keys in "owned" were added before: when one is gone, the user removed it and it stays out.
    static string[] AddLmbOverrides(string executable,string[] owned) {
        owned=owned??new string[0];
        string file=Path.Combine(LmbRoot(executable),"lmb.toml");
        if(!File.Exists(file))return owned;
        bool enabler=LmbUsesEnabler(executable),rr=LmbUsesRayReconstruction(executable),changed=false;
        if(!enabler&&!rr&&!HasLmbRayReconstruction(owned))return owned;
        // Without DittoSR, larp-more-better falls back to DLSS, which OptiScaler answers. An installed DittoSR would be used instead.
        bool ditto=new[]{Path.GetDirectoryName(Path.GetFullPath(executable)),Path.Combine(LmbRoot(executable),"bin")}.Any(x=>Directory.Exists(Path.Combine(x,"dittosr")));
        var wanted=new List<KeyValuePair<string,string>>();Action<string,string> want=(key,value)=>wanted.Add(new KeyValuePair<string,string>(key,value));
        // "fsr" keeps frame generation on larp-more-better's direct NGX path; Streamline then carries only the upscaler.
        if(enabler){want("LARP_FG_BACKEND","fsr");want("LARP_FRAME_GENERATOR","dlss");}
        string upscaler=ditto?"fsr":"dittosr";
        if(enabler||rr)want("LARP_UPSCALER",rr?"dlss-rr":upscaler);
        if(rr) {
            string streamline=LmbStreamlineFolder(executable),multiplier=LmbMultiplier(file);
            want("LARP_STREAMLINE_DIR",streamline);want(LmbRayReconstructionKey,streamline);
            // With DLSS asked for on another vendor's card, larp-more-better turns frame generation off unless the multiplier is given here.
            if(enabler&&multiplier!=null)want("LARP_FRAME_GENERATION",multiplier);
        }
        if((enabler||rr)&&SameValue(new IniDocument(Path.Combine(Path.GetDirectoryName(executable),"OptiScaler.ini")).Get("fakenvapi","UseFakenvapi"),"true"))wanted.Add(new KeyValuePair<string,string>("LARP_REFLEX","on"));
        var present=LmbOverrides(executable);
        bool switches=rr!=HasLmbRayReconstruction(owned);string current;
        // The upscaler follows the plugin once, when it appears or goes away. A value chosen after that stays.
        bool replace=switches&&owned.Contains("LARP_UPSCALER")&&present.TryGetValue("LARP_UPSCALER",out current)&&(rr?current=="dittosr"||current=="fsr":current=="dlss-rr");
        var add=wanted.Where(x=>!present.ContainsKey(x.Key)&&!owned.Contains(x.Key)).ToList();
        if(add.Count==0&&!switches)return owned;
        if(RunningProcessIn(LmbRoot(executable))!=null){WriteEvent("WARN","W_LMB_SETTINGS","lmb.toml was not changed because larp-more-better is running. Close its launcher and update this installation again.",null);return owned;}
        string text=File.ReadAllText(file),newline=text.Contains("\r\n")?"\r\n":"\n";
        // An inline or dotted table cannot be extended by adding a [overrides] section.
        if(Regex.IsMatch(text,@"(?m)^\s*overrides\s*[.=]")){WriteEvent("WARN","W_LMB_SETTINGS","lmb.toml uses an inline overrides table. Add the lines from the README yourself.",null);return owned;}
        if(replace){text=Regex.Replace(text,@"(?m)^(\s*LARP_UPSCALER\s*=\s*)""[^""\r\n]*""",m=>m.Groups[1].Value+"\""+(rr?"dlss-rr":upscaler)+"\"");changed=true;}
        if(switches&&!rr) {
            string before=text;text=WithoutLmbOverrides(text,executable,LmbRayReconstructionKeys.Where(x=>owned.Contains(x)).ToArray());changed|=text!=before;
            owned=owned.Except(LmbRayReconstructionKeys).ToArray();
        }
        if(add.Count==0) {
            if(changed){SaveLmbSettings(file,text);WriteEvent("INFO","LMB_SETTINGS","Changed lmb.toml "+(rr?"to ask for":"back from")+" Ray Reconstruction.",new{backup=file+LmbSettingsBackup});}
            return owned;
        }
        string added=string.Join(newline,add.Select(x=>x.Key+" = \""+x.Value.Replace("\\","\\\\")+"\""))+newline;
        var header=Regex.Match(text,@"(?m)^[ \t]*\[[ \t]*overrides[ \t]*\][^\r\n]*(\r?\n|\z)");
        if(header.Success)text=text.Insert(header.Index+header.Length,(header.Value.EndsWith("\n")?"":newline)+added);
        else text=text+(text.Length==0||text.EndsWith("\n")?"":newline)+newline+"[overrides]"+newline+added;
        SaveLmbSettings(file,text);
        WriteEvent("INFO","LMB_SETTINGS","Added to lmb.toml: "+string.Join(", ",add.Select(x=>x.Key+"="+x.Value))+". Values already there were kept. To opt out, change or delete a line; updates do not add it again.",new{backup=file+LmbSettingsBackup});
        return owned.Concat(add.Select(x=>x.Key)).ToArray();
    }
    const string LmbSettingsBackup=".optiscaler-tools.bak";
    static void SaveLmbSettings(string file,string text) {
        File.Copy(file,file+LmbSettingsBackup,true);
        string temp=file+".optiscaler-tools.tmp";File.WriteAllText(temp,text,new System.Text.UTF8Encoding(false));File.Replace(temp,file,null);
    }
    // Without OptiScaler nothing answers these requests, so removing it takes back the lines this app added and nobody changed.
    static void RemoveLmbOverrides(string executable,string[] owned) {
        if(owned==null||owned.Length==0||!IsLarpMoreBetter(executable))return;
        string file=Path.Combine(LmbRoot(executable),"lmb.toml");if(!File.Exists(file))return;
        if(RunningProcessIn(LmbRoot(executable))!=null){WriteEvent("WARN","W_LMB_SETTINGS","lmb.toml still has the lines this app added, because larp-more-better is running: "+string.Join(", ",owned)+". Remove them from [overrides].",null);return;}
        string text=File.ReadAllText(file),kept=WithoutLmbOverrides(text,executable,owned);
        if(kept.Length==text.Length)return;
        SaveLmbSettings(file,kept);
        WriteEvent("INFO","LMB_SETTINGS","Removed from lmb.toml the lines this app had added.",new{backup=file+LmbSettingsBackup});
    }
    const string LmbRayReconstructionKey="LARP_DLSS_PATH";
    static readonly string[] LmbRayReconstructionKeys={LmbRayReconstructionKey,"LARP_STREAMLINE_DIR","LARP_FRAME_GENERATION"};
    static bool HasLmbRayReconstruction(string[] owned) {return owned!=null&&owned.Contains(LmbRayReconstructionKey);}
    static string LmbMultiplier(string file) {
        var found=Regex.Match(File.ReadAllText(file),@"(?m)^\s*fg_multiplier\s*=\s*[""']([2-6]x)[""']");
        return found.Success?found.Groups[1].Value:null;
    }
    static string WithoutLmbOverrides(string text,string executable,string[] owned) {
        string streamline=LmbStreamlineFolder(executable)??"";
        var values=new Dictionary<string,string>{{"LARP_FG_BACKEND","fsr"},{"LARP_FRAME_GENERATOR","dlss"},{"LARP_UPSCALER","dittosr|fsr|dlss-rr"},{"LARP_REFLEX","on"},{"LARP_STREAMLINE_DIR",streamline},{LmbRayReconstructionKey,streamline},{"LARP_FRAME_GENERATION","2x|3x|4x|5x|6x"}};
        string section="";var kept=new System.Text.StringBuilder();
        foreach(System.Text.RegularExpressions.Match line in Regex.Matches(text,@"[^\n]*\n|[^\n]+\z")) {
            var header=Regex.Match(line.Value,@"^\s*\[([^\]]+)\]");if(header.Success)section=header.Groups[1].Value.Trim();
            var entry=Regex.Match(line.Value,@"^\s*(\w+)\s*=\s*""([^""]*)""\s*$");
            if(section=="overrides"&&entry.Success&&owned.Contains(entry.Groups[1].Value)&&values.ContainsKey(entry.Groups[1].Value)&&values[entry.Groups[1].Value].Split('|').Contains(entry.Groups[2].Value.Replace("\\\\","\\")))continue;
            kept.Append(line.Value);
        }
        return kept.ToString();
    }
    static Dictionary<string,string> LmbOverrides(string executable) {
        var found=new Dictionary<string,string>(StringComparer.Ordinal);string file=Path.Combine(LmbRoot(executable),"lmb.toml"),section="";
        if(!File.Exists(file))return found;
        foreach(string line in File.ReadAllLines(file)) {
            var header=Regex.Match(line,@"^\s*\[([^\]]+)\]");if(header.Success){section=header.Groups[1].Value.Trim();continue;}
            var entry=Regex.Match(line,@"^\s*[""']?(\w+)[""']?\s*=\s*(.*?)\s*$");
            if(section=="overrides"&&entry.Success)found[entry.Groups[1].Value]=entry.Groups[2].Value.Trim('"','\'');
        }
        return found;
    }
    static List<string> LarpMoreBetterDlssSettings(string executable) {
        var found=new List<string>();
        string file=Path.Combine(LmbRoot(executable),"lmb.toml");
        try {
            if(!File.Exists(file))return found;
            string section="";
            foreach(string line in File.ReadAllLines(file)) {
                var header=Regex.Match(line,@"^\s*\[([^\]]+)\]");if(header.Success){section=header.Groups[1].Value.Trim();continue;}
                if(section!="graphics")continue;
                var entry=Regex.Match(line,@"^\s*(upscaler|fg_backend)\s*=\s*[""']([^""']*)[""']");
                if(entry.Success&&entry.Groups[2].Value.StartsWith("dlss",StringComparison.OrdinalIgnoreCase))found.Add(entry.Groups[1].Value);
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        return found;
    }
    static void WarnLarpMoreBetterSettings(string executable) {
        // NVIDIA GPUs run DLSS themselves, and an override decides in place of the launcher's own choice.
        if(LmbHasNvidia())return;
        var overrides=LmbOverrides(executable);
        var dlss=LarpMoreBetterDlssSettings(executable).Where(x=>!overrides.ContainsKey(x=="upscaler"?"LARP_UPSCALER":"LARP_FG_BACKEND")).ToList();if(dlss.Count==0)return;
        WriteEvent("WARN","W_LMB_DLSS","larp-more-better is set to DLSS ("+string.Join(", ",dlss.Distinct())+"). On AMD or Intel GPUs, select FSR for the upscaler and frame generation in its launcher or F10 menu; DLSS stays off without spoofing.",null);
    }
}
