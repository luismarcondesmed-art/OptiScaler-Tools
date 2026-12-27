using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Darner selects shader workarounds, prepared pipelines and barriers by the GPU vendor DXGI reports, as larp-more-better does.
// Its darner.exe only prepares and starts native\darner.exe, which is the process that renders. A new Darner rewrites only its own
// files in that folder, so OptiScaler stays, and it loads libraries from native\mods; no executable is ever changed.
internal static partial class Program
{
    const string DarnerProvider="DarnerDlssEnabler",DarnerAdapterFile=@"OptiScaler\custom\DarnerDlssEnabler\dlssg\nvngx_dlssg.dll";
    // Sources in src/Native: DLSS reaches OptiScaler without NVIDIA's driver, and Reflex waits by Darner's own reckoning.
    static readonly string[] DarnerMods={"DarnerDlssInput.dll","DarnerReflex.dll"};
    // Tests set it; otherwise Darner's own log folder, where both libraries say what they did at the last start.
    static string DarnerLogs;

    static bool IsDarner(string executable) {
        return IsDarnerName(executable)&&File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"darner_native.dll"));
    }
    static bool IsDarnerLauncher(string executable) {
        return IsDarnerName(executable)&&!IsDarner(executable)&&File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"native","darner_native.dll"));
    }
    static bool IsDarnerName(string executable) {
        return !string.IsNullOrWhiteSpace(executable)&&Path.GetFileName(executable).Equals("darner.exe",StringComparison.OrdinalIgnoreCase);
    }

    // With keepExplicit, only automatic values and this tool's own defaults change.
    static void ApplyDarnerProfile(string iniPath,bool keepExplicit,string executable) {
        string folder=Path.GetDirectoryName(iniPath);var ini=new IniDocument(iniPath);
        SetDarnerProfile(ini,keepExplicit,HasDlssEnabler(folder));StageDarnerFiles(folder,folder,ini);StageRayReconstructionModel(executable,folder,folder,true);ini.Save(false);
        WriteEvent("INFO","DARNER_PROFILE",LmbHasNvidia()?"Applied the Darner profile: GPU spoofing off, Darner's own DLSS, Reflex and frame generation.":"Applied the Darner profile: GPU spoofing off, DLSS input, Reflex, and DLSS Enabler frame generation when available.",null);
        if(SameValue(ini.Get("Spoofing","Dxgi"),"true"))
            WriteEvent("WARN","W_DARNER_SPOOFING","DXGI spoofing is enabled explicitly for Darner. On AMD or Intel GPUs it selects NVIDIA paths and can corrupt the image; set GPU spoofing to Off.",null);
    }
    static bool HasDlssEnabler(string folder) {return File.Exists(Path.Combine(folder,"OptiScaler","dlss-enabler-headless.dll"));}
    static void SetDarnerProfile(IniDocument ini,bool keepExplicit,bool enabler) {
        if(keepExplicit) {
            foreach(string key in SpoofingKeys)if(IsAutomatic(ini.Get("Spoofing",key)))ini.Set("Spoofing",key,"false");
        } else ApplySpoofing(ini,"off");
        bool nvidia=LmbHasNvidia(),untouched=IsPackageFrameGeneration(ini)||new[]{"FGInput","FGOutput","FGNvngxReplacement"}.All(x=>IsAutomatic(ini.Get("FrameGen",x)));
        bool generates=!nvidia&&enabler;
        if(untouched) {ini.Set("FrameGen","FGInput",generates?"nvngxfg":"auto");ini.Set("FrameGen","FGOutput","auto");ini.Set("FrameGen","FGNvngxReplacement",generates?DarnerProvider:"auto");}
        // Version 2.5.0 wrote fakenvapi=false together with automatic frame generation, so that pair is not the user's choice.
        if(!keepExplicit||IsAutomatic(ini.Get("fakenvapi","UseFakenvapi"))||(untouched&&generates))ini.Set("fakenvapi","UseFakenvapi",nvidia?"false":"true");
        // Darner does the waiting. LatencyFleX 2 (8) lost the device of an RX 9070 XT at the 28 submissions this game makes a frame.
        if(!nvidia&&SameValue(ini.Get("fakenvapi","UseFakenvapi"),"true")&&IsAutomatic(ini.Get("fakenvapi","LowLatencyOutput")))ini.Set("fakenvapi","LowLatencyOutput","2");
    }
    // NVIDIA's driver answers Darner itself. "game" is the folder with OptiScaler and any files that are already there.
    static void StageDarnerFiles(string game,string target,IniDocument ini) {
        if(LmbHasNvidia())return;
        foreach(string name in DarnerMods)WriteResource(name,Path.Combine(target,"mods",name));
        if(SameValue(ini.Get("FrameGen","FGNvngxReplacement"),DarnerProvider))WriteResource("DarnerDlssEnabler.dll",Path.Combine(target,DarnerAdapterFile));
        // Darner offers DLSS only with NVIDIA's files in its own folder; the package brings them for Streamline.
        // Ray Reconstruction also needs a plugin that can run nvngx_dlssd.dll on this GPU, which the user installs.
        foreach(string name in new[]{"nvngx_dlss.dll","nvngx_dlssg.dll","nvngx_dlssd.dll"}) {
            string source=Path.Combine(game,"OptiScaler","streamline",name),file=Path.Combine("dlss",name);
            if(!File.Exists(source)||File.Exists(Path.Combine(game,file)))continue;
            Directory.CreateDirectory(Path.Combine(target,"dlss"));File.Copy(source,Path.Combine(target,file));
        }
    }
    static bool RepairDarner(string executable) {
        string folder=Path.GetDirectoryName(Path.GetFullPath(executable));
        return IsDarner(executable)&&RepairInstallation(executable,"darner",ini=>SetDarnerProfile(ini,true,HasDlssEnabler(folder)),(work,ini)=>{StageDarnerFiles(folder,work,ini);StageRayReconstructionModel(executable,folder,work,false);});
    }
    // A new Darner can change what a library looks for. It then changes nothing and says so in its log.
    static List<string> DarnerUnsupportedMods(string executable) {
        var found=new List<string>();
        string logs=DarnerLogs??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"darner","logs");
        foreach(var pair in new[]{new[]{"DarnerDlssInput.dll","darner-dlss-input.log","DLSS input"},new[]{"DarnerReflex.dll","darner-reflex.log","Reflex"}})try {
            string mod=Path.Combine(Path.GetDirectoryName(executable),"mods",pair[0]),log=Path.Combine(logs,pair[1]);
            // An older log is about the library this one replaced.
            if(!File.Exists(mod)||!File.Exists(log)||File.GetLastWriteTimeUtc(log)<File.GetLastWriteTimeUtc(mod))continue;
            string said=File.ReadAllText(log);if(said.StartsWith("Nothing was changed",StringComparison.Ordinal)||said.StartsWith("FAILED",StringComparison.Ordinal))found.Add(pair[2]);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        return found;
    }
    static void WarnDarnerMods(string executable) {
        var missing=DarnerUnsupportedMods(executable);
        if(missing.Count>0)WriteEvent("WARN","W_DARNER_MOD","This Darner version does not work with the app's "+string.Join(" and ",missing)+" support, so Darner runs without it. Check for a newer OptiScaler Tools.",new{executable=executable});
    }
    static bool IsPackageFrameGeneration(IniDocument ini) {
        return SameValue(ini.Get("FrameGen","FGInput"),"nvngxfg")&&SameValue(ini.Get("FrameGen","FGOutput"),"fsrfg")&&SameValue(ini.Get("FrameGen","FGNvngxReplacement"),"Combo");
    }
}
