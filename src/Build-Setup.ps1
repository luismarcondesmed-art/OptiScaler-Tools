param(
    [string]$AppExePath,
    [string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x compiler not found.' }

$appExe = if ($AppExePath) { [IO.Path]::GetFullPath($AppExePath) } else { Join-Path $projectRoot 'OptiScaler-Tools.exe' }
if (-not (Test-Path -LiteralPath $appExe)) { throw "Application executable not found: $appExe. Run src/Build.ps1 first." }

# The setup always carries the version of the application it embeds.
$fileVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($appExe).FileVersion
if ($fileVersion -notmatch '^(\d+)\.(\d+)\.(\d+)') { throw "Cannot read the version of $appExe." }
$appVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3])"

$output = if ($OutputPath) { [IO.Path]::GetFullPath($OutputPath) } else { Join-Path $projectRoot "dist\OptiScaler-Tools-$appVersion-Setup.exe" }
New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force | Out-Null

$wpfRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$references = @(
    '/r:System.Windows.Forms.dll',
    "/r:$wpfRoot\PresentationFramework.dll",
    "/r:$wpfRoot\PresentationCore.dll",
    "/r:$wpfRoot\WindowsBase.dll",
    '/r:System.Xaml.dll'
)
$icon = Join-Path $PSScriptRoot 'assets\app.ico'
$setupSource = Join-Path $PSScriptRoot 'Setup\SetupApp.cs'
$exampleToml = Join-Path $projectRoot 'OptiScaler-Tools.example.toml'
$readme = Join-Path $projectRoot 'README.md'
$notices = Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md'

$versionSource = Join-Path ([IO.Path]::GetTempPath()) ('OptiScaler-SetupVersion-' + [Guid]::NewGuid().ToString('N') + '.cs')
@"
using System.Reflection;
[assembly: AssemblyTitle("OptiScaler Tools $appVersion Setup")]
[assembly: AssemblyVersion("$appVersion.0")]
[assembly: AssemblyFileVersion("$appVersion.0")]
internal static partial class SetupApp { const string AppVersion = "$appVersion"; }
"@ | Set-Content -LiteralPath $versionSource -Encoding UTF8

try {
    & $compiler /nologo /optimize+ /target:winexe /main:SetupApp /platform:anycpu `
        $references `
        "/win32icon:$icon" `
        "/resource:$appExe,OptiScaler-Tools.exe" `
        "/resource:$exampleToml,OptiScaler-Tools.example.toml" `
        "/resource:$readme,README.md" `
        "/resource:$notices,THIRD-PARTY-NOTICES.md" `
        "/out:$output" `
        $setupSource $versionSource
    $compileExit = $LASTEXITCODE
}
finally { Remove-Item -LiteralPath $versionSource -Force -ErrorAction SilentlyContinue }
if ($compileExit -ne 0) { throw 'Setup compilation failed.' }

$testProcess = Start-Process -FilePath $output -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
if ($testProcess.ExitCode -ne 0) { throw 'Setup self-test failed.' }
Write-Host "Built and verified setup $appVersion`: $output"
