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

$output = if ($OutputPath) { [IO.Path]::GetFullPath($OutputPath) } else { Join-Path $projectRoot 'dist\OptiScaler-Tools-2.0.0-Setup.exe' }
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

& $compiler /nologo /optimize+ /target:winexe /main:SetupApp /platform:anycpu `
    $references `
    "/win32icon:$icon" `
    "/resource:$appExe,OptiScaler-Tools.exe" `
    "/resource:$exampleToml,OptiScaler-Tools.example.toml" `
    "/resource:$readme,README.md" `
    "/resource:$notices,THIRD-PARTY-NOTICES.md" `
    "/out:$output" `
    $setupSource

if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }

$testProcess = Start-Process -FilePath $output -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
if ($testProcess.ExitCode -ne 0) { throw 'Setup self-test failed.' }
Write-Host "Built and verified setup: $output"
