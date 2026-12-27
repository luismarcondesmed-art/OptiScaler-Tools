using System;
using System.IO;

internal static partial class Program
{
    // OtterRR is installed by the user. The app only shows it: the installer changes nothing in OptiScaler\plugins that it did not put there.
    static string RayReconstructionPlugin(string executable) {
        const string name="OtterRR.asi";
        return File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"OptiScaler","plugins",name))?name:null;
    }
    // Darner looks for nvngx_dlssd.dll in its dlss folder, the plugin beside the executable. A file there that the app did not install stays as it is.
    // "package" has OptiScaler\streamline. An installation lists its own copy again, so that removing OptiScaler takes it back.
    static void StageRayReconstructionModel(string executable,string package,string target,bool installing) {
        const string name="nvngx_dlssd.dll";
        string folder=Path.GetDirectoryName(Path.GetFullPath(executable)),source=Path.Combine(package,"OptiScaler","streamline",name),present=Path.Combine(folder,name);
        if(LmbHasNvidia()||RayReconstructionPlugin(executable)==null||!File.Exists(source))return;
        if(File.Exists(present)) {
            var manifest=installing?ReadGameManifest(folder):null;string recorded;
            if(manifest==null||manifest.files==null||!manifest.files.TryGetValue(name,out recorded)||recorded!=Hash(present))return;
        }
        File.Copy(source,Path.Combine(target,name));
    }
}
