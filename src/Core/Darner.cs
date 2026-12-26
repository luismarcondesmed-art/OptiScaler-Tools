using System;
using System.IO;
using System.Linq;

// Darner selects shader workarounds, prepared pipelines and barriers by the GPU vendor DXGI reports, as larp-more-better does.
// Its darner.exe only prepares and starts native\darner.exe, which is the process that renders.
internal static partial class Program
{
    static bool IsDarner(string executable) {
        return IsDarnerName(executable)&&File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"darner_native.dll"));
    }
    static bool IsDarnerLauncher(string executable) {
        return IsDarnerName(executable)&&!IsDarner(executable)&&File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"native","darner_native.dll"));
    }
    static bool IsDarnerName(string executable) {
        return !string.IsNullOrWhiteSpace(executable)&&Path.GetFileName(executable).Equals("darner.exe",StringComparison.OrdinalIgnoreCase);
    }

    // Darner has its own FSR upscaling and frame generation, so the package's NVIDIA frame-generation input stays off.
    // With keepExplicit, only automatic values and this tool's own defaults change.
    static void ApplyDarnerProfile(string iniPath,bool keepExplicit) {
        var ini=new IniDocument(iniPath);
        if(keepExplicit) {
            foreach(string key in SpoofingKeys)if(IsAutomatic(ini.Get("Spoofing",key)))ini.Set("Spoofing",key,"false");
            if(IsAutomatic(ini.Get("fakenvapi","UseFakenvapi")))ini.Set("fakenvapi","UseFakenvapi","false");
        } else ApplySpoofing(ini,"off");
        if(IsPackageFrameGeneration(ini))foreach(string key in new[]{"FGInput","FGOutput","FGNvngxReplacement"})ini.Set("FrameGen",key,"auto");
        ini.Save(false);
        WriteEvent("INFO","DARNER_PROFILE","Applied the Darner profile: GPU spoofing off, Darner's own frame generation.",null);
        if(SameValue(ini.Get("Spoofing","Dxgi"),"true"))
            WriteEvent("WARN","W_DARNER_SPOOFING","DXGI spoofing is enabled explicitly for Darner. On AMD or Intel GPUs it selects NVIDIA paths and can corrupt the image; set GPU spoofing to Off.",null);
    }
    static bool IsPackageFrameGeneration(IniDocument ini) {
        return SameValue(ini.Get("FrameGen","FGInput"),"nvngxfg")&&SameValue(ini.Get("FrameGen","FGOutput"),"fsrfg")&&SameValue(ini.Get("FrameGen","FGNvngxReplacement"),"Combo");
    }
}
