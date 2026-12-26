using System;
using System.IO;
using System.Linq;

internal static partial class Program
{
    static void DarnerTests(string dir)
    {
        string savedRoot=Root;var savedSettings=Settings;bool savedOpen=NoOpen;
        try
        {
            Root=dir;Settings=new AppSettings();NoOpen=true;Organize();
            string package=Path.Combine(BuildsRoot,"nightly-darner");Directory.CreateDirectory(package);
            File.WriteAllBytes(Path.Combine(package,"OptiScaler.dll"),PeFixture());
            File.WriteAllText(Path.Combine(package,"instalacao.json"),"{\"optiscaler\":\"nightly-darner\",\"streamline\":\"test\"}");
            const string packageIni="[Upscalers]\nDx12Upscaler=auto\n[FrameGen]\nFGInput=nvngxfg\nFGOutput=fsrfg\nFGNvngxReplacement=Combo\n[Spoofing]\n; Keep this comment\nDxgi=auto\nStreamlineSpoofing=auto\n[fakenvapi]\nUseFakenvapi=auto\n";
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
            Check(SpoofingKeys.All(x=>ini.Get("Spoofing",x)=="false")&&ini.Get("fakenvapi","UseFakenvapi")=="false","Installing into Darner turns every kind of GPU spoofing off");
            Check(new[]{"FGInput","FGOutput","FGNvngxReplacement"}.All(x=>ini.Get("FrameGen",x)=="auto")&&ini.Get("Upscalers","Dx12Upscaler")=="auto"&&File.ReadAllText(installed).Contains("; Keep this comment"),"The Darner profile leaves frame generation to Darner and keeps comments");

            ini.Set("Spoofing","SpoofHAGS","auto");ini.Set("Upscalers","Dx12Upscaler","xess");ini.Set("FrameGen","FGInput","fsrfg");ini.Set("FrameGen","FGOutput","xefg");ini.Save(false);
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","SpoofHAGS")=="false"&&ini.Get("Upscalers","Dx12Upscaler")=="xess"&&ini.Get("FrameGen","FGInput")=="fsrfg"&&ini.Get("FrameGen","FGOutput")=="xefg","Updating Darner corrects automatic spoofing and keeps explicit choices");
            File.WriteAllText(installed,packageIni.Replace("Dxgi=auto","Dxgi=true"));
            InstallGame(exe,package,"dxgi","off",true).GetAwaiter().GetResult();ini=new IniDocument(installed);
            Check(ini.Get("Spoofing","Dxgi")=="true"&&ini.Get("Spoofing","StreamlineSpoofing")=="false"&&ini.Get("FrameGen","FGInput")=="auto","An explicit DXGI spoofing choice survives Darner updates");
        }
        finally{Root=savedRoot;Settings=savedSettings;NoOpen=savedOpen;}
    }
}
