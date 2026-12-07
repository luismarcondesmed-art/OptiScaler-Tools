using System;
using System.Collections.Generic;
using System.IO;

internal static partial class Program
{
    static byte[] PeDllFixture(byte marker)
    {
        var bytes = new byte[128];
        bytes[0] = (byte)'M'; bytes[1] = (byte)'Z';
        bytes[0x3c] = 64; // e_lfanew
        bytes[64] = (byte)'P'; bytes[65] = (byte)'E';
        bytes[68] = 0x64; bytes[69] = 0x86; // IMAGE_FILE_MACHINE_AMD64
        bytes[86] = 0x22; bytes[87] = 0x20; // IMAGE_FILE_EXECUTABLE_IMAGE | IMAGE_FILE_DLL (0x2000)
        bytes[120] = marker;
        return bytes;
    }

    static void DlssEnablerTests(string dir)
    {
        string savedRoot = Root;
        var savedHttp = Http;
        bool savedOpen = NoOpen;
        try
        {
            Root = dir;
            NoOpen = true;
            Directory.CreateDirectory(dir);
            var fixture = new FixtureHandler();
            Http = new System.Net.Http.HttpClient(fixture);

            Check(!ReadDlssEnablerInfo().Exists, "Reports missing DLSS Enabler when source/dlssenabler is empty");

            // Rejects invalid files (empty, plain text, and .exe instead of .dll).
            string downloads = Path.Combine(dir, "downloads");
            Directory.CreateDirectory(downloads);
            string emptyFile = Path.Combine(downloads, "empty.dll");
            File.WriteAllBytes(emptyFile, new byte[0]);
            bool rejected = false;
            try { UpdateDlssEnabler(emptyFile); } catch (AppError e) { rejected = e.Code == "E_SOURCE_ENABLER"; }
            Check(rejected, "Rejects an empty DLSS Enabler file");

            string textFile = Path.Combine(downloads, "not-a-dll.dll");
            File.WriteAllText(textFile, "not a PE dll");
            rejected = false;
            try { UpdateDlssEnabler(textFile); } catch (AppError e) { rejected = e.Code == "E_SOURCE_ENABLER"; }
            Check(rejected, "Rejects a non-PE file when updating DLSS Enabler");

            string exeFile = Path.Combine(downloads, "game.exe");
            File.WriteAllBytes(exeFile, PeFixture());
            rejected = false;
            try { UpdateDlssEnabler(exeFile); } catch (AppError e) { rejected = e.Code == "E_SOURCE_ENABLER"; }
            Check(rejected, "Rejects a Windows x64 executable when a DLL is expected");

            // Valid downloaded version.dll replaces source/dlssenabler/version.dll and is included when preparing OptiScaler.
            string v1 = Path.Combine(downloads, "version.dll");
            File.WriteAllBytes(v1, PeDllFixture(1));
            var r1 = UpdateDlssEnabler(v1);
            Check(File.Exists(DlssEnablerCanonicalPath) && Hash(DlssEnablerCanonicalPath) == Hash(v1) && !r1.SyncedLatestPackage,
                "Imports a downloaded DLSS Enabler version.dll into source/dlssenabler/version.dll");
            Check(ReadDlssEnablerInfo().Exists && ReadDlssEnablerInfo().Summary.Contains("DLSS Enabler"),
                "Reports DLSS Enabler status after import");

            Install().GetAwaiter().GetResult();
            string latest = LatestBuild();
            string pkgDll = Path.Combine(latest, "OptiScaler", "dlss-enabler-headless.dll");
            Check(File.Exists(pkgDll) && Hash(pkgDll) == Hash(v1),
                "Preparing OptiScaler places the updated DLSS Enabler as OptiScaler/dlss-enabler-headless.dll");

            // Updating DLSS Enabler again refreshes the latest prepared package and instalacao.json automatically.
            string v2 = Path.Combine(downloads, "version-v2.dll");
            File.WriteAllBytes(v2, PeDllFixture(2));
            var r2 = UpdateDlssEnabler(v2);
            Check(r2.SyncedLatestPackage && Hash(DlssEnablerCanonicalPath) == Hash(v2) && Hash(pkgDll) == Hash(v2),
                "Updating DLSS Enabler refreshes both source/dlssenabler/version.dll and the latest prepared package");
            Check(File.ReadAllText(Path.Combine(latest, "instalacao.json")).Contains(r2.Sha256),
                "Updating DLSS Enabler updates versionSha256 in instalacao.json");

            // Failed update keeps existing valid version.dll untouched.
            rejected = false;
            try { UpdateDlssEnabler(textFile); } catch (AppError) { rejected = true; }
            Check(rejected && Hash(DlssEnablerCanonicalPath) == Hash(v2),
                "Failed DLSS Enabler update preserves the previous valid DLL");

            // Manual fallback: dropping dlss-enabler-headless.dll directly in source/dlssenabler/ works too.
            File.Delete(DlssEnablerCanonicalPath);
            string manualAlt = Path.Combine(DlssEnablerFolder, "dlss-enabler-headless.dll");
            File.WriteAllBytes(manualAlt, PeDllFixture(3));
            Check(ResolveDlssEnablerSource() == manualAlt,
                "Resolves a manually placed source/dlssenabler/dlss-enabler-headless.dll");
            Install().GetAwaiter().GetResult();
            Check(Hash(pkgDll) == Hash(manualAlt),
                "Preparing OptiScaler picks up a manually placed dlss-enabler-headless.dll");

            // Installing/updating a game places the latest DLSS Enabler into the game folder.
            string gameDir = Path.Combine(dir, "game");
            Directory.CreateDirectory(gameDir);
            string gameExe = Path.Combine(gameDir, "Sample.exe");
            File.WriteAllBytes(gameExe, PeFixture());
            InstallGame(gameExe, latest, "dxgi", "off").GetAwaiter().GetResult();
            string gameEnabler = Path.Combine(gameDir, "OptiScaler", "dlss-enabler-headless.dll");
            Check(File.Exists(gameEnabler) && Hash(gameEnabler) == Hash(manualAlt),
                "Installing OptiScaler into a game copies the current DLSS Enabler as OptiScaler/dlss-enabler-headless.dll");

            // Updating DLSS Enabler and updating the game updates the game's dlss-enabler-headless.dll.
            string v4 = Path.Combine(downloads, "version-v4.dll");
            File.WriteAllBytes(v4, PeDllFixture(4));
            UpdateDlssEnabler(v4);
            Check(!File.Exists(manualAlt) && File.Exists(DlssEnablerCanonicalPath),
                "In-app DLSS Enabler update consolidates to canonical source/dlssenabler/version.dll");
            UpdateOneGame(gameExe, false, false, latest).GetAwaiter().GetResult();
            Check(Hash(gameEnabler) == Hash(v4),
                "Updating OptiScaler in a game installs the updated DLSS Enabler DLL");
        }
        finally
        {
            Http.Dispose();
            Http = savedHttp;
            Root = savedRoot;
            NoOpen = savedOpen;
        }
    }
}
