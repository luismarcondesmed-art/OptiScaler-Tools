using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;

internal static partial class Program
{
    static void AppUpdateTests(string ws)
    {
        string savedRoot = Root; var savedHttp = Http; var fixture = new FixtureHandler();
        try
        {
            Root = ws; Directory.CreateDirectory(ws); Http = new HttpClient(fixture);
            Check(ParseAppVersion("v2.1.0") == new Version(2, 1, 0) && ParseAppVersion("2.1") == new Version(2, 1, 0) && ParseAppVersion("v2026.10.22") == null && ParseAppVersion("nightly") == null,
                "App versions are read from release tags and date-style tags are ignored");

            byte[] self = FixtureAppBinary(Path.Combine(ws, "fixture"), Normalize(CurrentAppVersion));
            string current = "v" + Normalize(CurrentAppVersion);
            Func<string, byte[], Release> release = (tag, bytes) => new Release {
                tag_name = tag, html_url = "https://fixture/release", body = "Fixture notes",
                assets = new[] {
                    new Asset { id = 6, name = "OptiScaler-Tools-x-Setup.exe", size = 1, browser_download_url = "https://fixture/setup" },
                    new Asset { id = 7, name = AppAssetName, size = bytes.Length, digest = "sha256:" + Sha256(bytes), browser_download_url = "https://fixture/app-exe" }
                }
            };

            fixture.AppExe = self;
            fixture.AppRelease = release("v99.0.0", self);
            var newer = CheckAppUpdate().GetAwaiter().GetResult();
            Check(newer.Newer && newer.Version == new Version(99, 0, 0) && newer.Executable.name == AppAssetName && newer.Notes == "Fixture notes", "A newer GitHub release with an executable is offered");
            fixture.AppRelease = release(current, self);
            Check(!CheckAppUpdate().GetAwaiter().GetResult().Newer, "The running version is not offered again");
            fixture.AppRelease = release("v2026.10.22", self);
            Check(!CheckAppUpdate().GetAwaiter().GetResult().Newer, "Date-style release tags never count as app updates");
            fixture.AppRelease = null; string code = null;
            try { CheckAppUpdate().GetAwaiter().GetResult(); } catch (AppError e) { code = e.Code; }
            Check(code == "E_APP_UPDATE_NONE", "A repository without a published release reports a clear error");

            string folder = Path.Combine(ws, "install"); Directory.CreateDirectory(folder);
            string target = Path.Combine(folder, "OptiScaler-Tools.exe"); File.WriteAllText(target, "previous");
            Func<Release, string> apply = r => { try { ApplyAppUpdate(ReadAppRelease(r), target).GetAwaiter().GetResult(); return "OK"; } catch (AppError e) { return e.Code; } catch (Exception e) { return e.GetType().Name; } };

            Check(apply(release("v99.0.0", self)) == "E_APP_UPDATE_INVALID" && File.ReadAllText(target) == "previous", "An executable whose version differs from the release tag is refused and the current one is kept");
            byte[] junk = Encoding.UTF8.GetBytes("not an executable"); fixture.AppExe = junk;
            Check(apply(release(current, junk)) == "E_APP_UPDATE_INVALID" && File.ReadAllText(target) == "previous", "A file that is not OptiScaler Tools is refused");
            fixture.AppExe = self; var tampered = release(current, self); tampered.assets[1].digest = "sha256:" + new string('0', 64);
            Check(apply(tampered) != "OK" && File.ReadAllText(target) == "previous", "A download that does not match GitHub's SHA-256 digest is refused");
            var unsigned = release(current, self); unsigned.assets[1].digest = null;
            Check(apply(unsigned) == "E_APP_UPDATE_INVALID" && File.ReadAllText(target) == "previous", "A release without a SHA-256 digest is not installed");

            string applied = apply(release(current, self));
            Check(applied == "OK" && File.ReadAllBytes(target).SequenceEqual(self) && File.ReadAllText(target + ".old") == "previous" && !Directory.Exists(AppUpdateStaging),
                "A verified update replaces the executable, keeps the previous one as .old and cleans its staging folder" + (applied == "OK" ? "" : ": " + applied));
        }
        finally { Http.Dispose(); Http = savedHttp; Root = savedRoot; }
    }

    // A tiny stand-in for a release executable: same title and version metadata, no code. Tests never read or copy
    // the running executable itself — security software treats a program that copies its own file as self-replicating.
    static byte[] FixtureAppBinary(string folder, Version version)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "fixture-app-" + version + ".dll");
        if (!File.Exists(path))
        {
            string source = "[assembly: System.Reflection.AssemblyTitle(\"OptiScaler Tools\")]\n[assembly: System.Reflection.AssemblyVersion(\"" + version + ".0\")]\n[assembly: System.Reflection.AssemblyFileVersion(\"" + version + ".0\")]\npublic static class Fixture {}\n";
            using (var provider = new Microsoft.CSharp.CSharpCodeProvider())
            {
                var options = new System.CodeDom.Compiler.CompilerParameters { GenerateExecutable = false, GenerateInMemory = false, OutputAssembly = path };
                var result = provider.CompileAssemblyFromSource(options, source);
                if (result.Errors.HasErrors) throw new Exception("Could not build the update fixture: " + result.Errors[0].ErrorText);
            }
        }
        return File.ReadAllBytes(path);
    }

    static string Sha256(byte[] bytes)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }
}
