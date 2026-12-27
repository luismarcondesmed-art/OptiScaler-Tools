using System;
using System.IO;

internal static partial class Program
{
    // OtterRR is installed by the user. The app only shows it: the installer changes nothing in OptiScaler\plugins that it did not put there.
    static string RayReconstructionPlugin(string executable) {
        const string name="OtterRR.asi";
        return File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)),"OptiScaler","plugins",name))?name:null;
    }
}
