using System;
using System.IO;

internal static partial class Program
{
    // OtterRR and OpenRR are installed by the user. The app only shows them: the installer changes nothing in OptiScaler\plugins that it did not put there.
    static string RayReconstructionPlugin(string executable) {
        string folder=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"OptiScaler","plugins");
        foreach(string name in new[]{"OtterRR.asi","openrr-amd.asi"})if(File.Exists(Path.Combine(folder,name)))return name;
        return null;
    }
    // Darner looks for nvngx_dlssd.dll in its dlss folder, the plugin beside the executable. A file there that the app did not install stays as it is.
    // "package" has OptiScaler\streamline. An installation lists its own copy again, so that removing OptiScaler takes it back.
    static void StageRayReconstructionModel(string executable,string package,string target,bool installing) {
        const string name="nvngx_dlssd.dll";
        string folder=Path.GetDirectoryName(Path.GetFullPath(executable)),source=Path.Combine(package,"OptiScaler","streamline",name),present=Path.Combine(folder,name);
        if(LmbHasNvidia()||RayReconstructionPlugin(executable)!="OtterRR.asi"||!File.Exists(source))return;
        if(File.Exists(present)) {
            var manifest=installing?ReadGameManifest(folder):null;string recorded;
            if(manifest==null||manifest.files==null||!manifest.files.TryGetValue(name,out recorded)||recorded!=Hash(present))return;
        }
        File.Copy(source,Path.Combine(target,name));
    }
}
