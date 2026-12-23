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
    const string LmbProvider="LmbDlssEnabler";
    // Tests set it; otherwise NVIDIA's own driver library decides.
    static bool? LmbNvapiPresent;
    static readonly string[] SpoofingKeys={"StreamlineSpoofing","Dxgi","Vulkan","VulkanExtensionSpoofing","Registry","User32","SpoofHAGS"};

    static bool IsLarpMoreBetter(string executable) {
        if(string.IsNullOrWhiteSpace(executable))return false;
        string name=Path.GetFileName(executable);
        if(!name.Equals("larp.exe",StringComparison.OrdinalIgnoreCase)&&!name.Equals("larp-znver5.exe",StringComparison.OrdinalIgnoreCase))return false;
        string root=Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(executable)));
        return root!=null&&(File.Exists(Path.Combine(root,"larp-launcher.exe"))||File.Exists(Path.Combine(root,"lmb.toml")));
    }

    // Replaces automatic values and this tool's own frame-generation defaults; with keepExplicit, other user choices stay.
    static void ApplyLarpMoreBetterProfile(string iniPath,bool keepExplicit) {
        var ini=new IniDocument(iniPath);
        if(keepExplicit) {
            foreach(string key in SpoofingKeys)if(IsAutomatic(ini.Get("Spoofing",key)))ini.Set("Spoofing",key,"false");
        } else ApplySpoofing(ini,"off");
        ApplyLmbLowLatency(ini,keepExplicit);
        bool enabler=File.Exists(Path.Combine(Path.GetDirectoryName(iniPath),"OptiScaler","dlss-enabler-headless.dll"));
        bool packageDefault=SameValue(ini.Get("FrameGen","FGInput"),"nvngxfg")&&SameValue(ini.Get("FrameGen","FGOutput"),"fsrfg")&&SameValue(ini.Get("FrameGen","FGNvngxReplacement"),"Combo");
        if(packageDefault||new[]{"FGInput","FGOutput","FGNvngxReplacement"}.All(x=>IsAutomatic(ini.Get("FrameGen",x)))) {
            // DLSS Enabler answers larp-more-better's native NGX frame generation; no spoofing is involved.
            ini.Set("FrameGen","FGInput",enabler?"nvngxfg":"auto");ini.Set("FrameGen","FGOutput","auto");ini.Set("FrameGen","FGNvngxReplacement",enabler?LmbProvider:"auto");
        }
        // Calling DLSS Enabler directly never shows a generated frame here, so earlier installations move to the adapter.
        else if(enabler&&SameValue(ini.Get("FrameGen","FGInput"),"nvngxfg")&&SameValue(ini.Get("FrameGen","FGNvngxReplacement"),"Arturs"))ini.Set("FrameGen","FGNvngxReplacement",LmbProvider);
        if(enabler)StageLmbProvider(Path.GetDirectoryName(iniPath));
        ini.Save(false);
        WriteEvent("INFO","LMB_PROFILE","Applied the larp-more-better profile: GPU spoofing off, native FSR input, DLSS Enabler frame generation when available.",null);
        if(SameValue(ini.Get("Spoofing","Dxgi"),"true"))
            WriteEvent("WARN","W_LMB_SPOOFING","DXGI spoofing is enabled explicitly for larp-more-better. On AMD or Intel GPUs it selects NVIDIA shaders and can corrupt the image; set GPU spoofing to Off.",null);
    }
    // fakenvapi answers larp-more-better's Reflex calls without GPU spoofing. Its automatic output, Anti-Lag 2, held every frame for
    // about 185 ms with frame generation on; LatencyFleX 2 did not. NVIDIA GPUs keep their own Reflex.
    static void ApplyLmbLowLatency(IniDocument ini,bool keepExplicit) {
        bool nvidia=LmbNvapiPresent??File.Exists(Path.Combine(Environment.SystemDirectory,"nvapi64.dll"));
        if(!keepExplicit||IsAutomatic(ini.Get("fakenvapi","UseFakenvapi")))ini.Set("fakenvapi","UseFakenvapi",nvidia?"false":"true");
        if(!nvidia&&SameValue(ini.Get("fakenvapi","UseFakenvapi"),"true")&&IsAutomatic(ini.Get("fakenvapi","LowLatencyOutput")))ini.Set("fakenvapi","LowLatencyOutput","8");
    }
    // OptiScaler loads custom\<name>\dlssg. The adapter (src/Native) corrects the NGX parameters larp-more-better sends.
    static void StageLmbProvider(string folder) {
        string file=Path.Combine(folder,"OptiScaler","custom",LmbProvider,"dlssg","nvngx_dlssg.dll");Directory.CreateDirectory(Path.GetDirectoryName(file));
        using(var resource=typeof(Program).Assembly.GetManifestResourceStream("LmbDlssEnabler.dll"))using(var target=File.Create(file))resource.CopyTo(target);
    }
    static bool IsAutomatic(string value) {return string.IsNullOrWhiteSpace(value)||SameValue(value,"auto");}
    static bool SameValue(string a,string b) {return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}

    // lmb.toml belongs to larp-more-better and is only read.
    static List<string> LarpMoreBetterDlssSettings(string executable) {
        var found=new List<string>();
        string file=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(executable))),"lmb.toml");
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
        var dlss=LarpMoreBetterDlssSettings(executable);if(dlss.Count==0)return;
        WriteEvent("WARN","W_LMB_DLSS","larp-more-better is set to DLSS ("+string.Join(", ",dlss.Distinct())+"). On AMD or Intel GPUs, select FSR for the upscaler and frame generation in its launcher or F10 menu; DLSS stays off without spoofing.",null);
    }
}
