param([string]$OutputPath)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x compiler not found.' }
$sources = @('Core','UI','Tests' | ForEach-Object { Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $_) -Filter '*.cs' -File -Recurse } | Sort-Object FullName | ForEach-Object FullName)
$output = if ($OutputPath) { [IO.Path]::GetFullPath($OutputPath) } else { Join-Path $projectRoot 'OptiScaler-Tools.exe' }
New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force | Out-Null
$references = @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
$wpfRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$references += @("/r:$wpfRoot\PresentationFramework.dll", "/r:$wpfRoot\PresentationCore.dll", "/r:$wpfRoot\WindowsBase.dll", '/r:System.Xaml.dll')
$theme = Join-Path $PSScriptRoot 'UI\Theme.xaml'
$icon = Join-Path $PSScriptRoot 'assets\app.ico'
$assemblyName = [IO.Path]::GetFileNameWithoutExtension($output)
$gResources = Join-Path ([IO.Path]::GetTempPath()) ($assemblyName + '.' + [Guid]::NewGuid().ToString('N').Substring(0,8) + '.g.resources')
$fontDir = Join-Path $PSScriptRoot 'assets\fonts'
$fontStreams = @()
try {
    $writer = New-Object System.Resources.ResourceWriter($gResources)
    try {
        if (Test-Path -LiteralPath $fontDir) {
            foreach ($font in (Get-ChildItem -LiteralPath $fontDir -Filter '*.ttf' -File | Sort-Object Name)) {
                $key = 'assets/fonts/' + $font.Name.ToLowerInvariant()
                $stream = [IO.File]::OpenRead($font.FullName)
                $fontStreams += $stream
                $writer.AddResource($key, $stream)
            }
        }
        $writer.Generate()
    } finally {
        $writer.Close()
        foreach ($s in $fontStreams) { $s.Dispose() }
    }
    $nativeResources = @('LmbDlssEnabler', 'LmbStreamlineGate', 'DarnerDlssEnabler', 'DarnerDlssInput', 'DarnerReflex') | ForEach-Object { "/resource:$PSScriptRoot\Native\$_.dll,$_.dll" }
    & $compiler /nologo /optimize+ /target:winexe /main:Program /platform:anycpu $references "/win32icon:$icon" "/resource:$theme,Theme.xaml" "/resource:$PSScriptRoot\fixtures\nightly-20261023.json,NightlyReleaseFixture.json" $nativeResources "/resource:$gResources,$assemblyName.g.resources" "/out:$output" $sources
    if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
} finally {
    if (Test-Path -LiteralPath $gResources) { Remove-Item -LiteralPath $gResources -Force }
}
$testLogDir = Join-Path $projectRoot 'output\.logs'
New-Item -ItemType Directory -Path $testLogDir -Force | Out-Null
$testOutput = Join-Path $testLogDir 'test-results.txt'
$testError = Join-Path $testLogDir 'test-errors.txt'
$testWorkspace = Join-Path ([IO.Path]::GetTempPath()) ('ot-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $testWorkspace -Force | Out-Null
$testProcess = Start-Process -FilePath $output -ArgumentList '--self-test','--no-pause','--dest',('"' + $testWorkspace + '"') -Wait -PassThru -WindowStyle Hidden -RedirectStandardOutput $testOutput -RedirectStandardError $testError
Get-Content -LiteralPath $testOutput
if ($testProcess.ExitCode -ne 0) { throw 'Tests failed.' }
$resolvedTestWorkspace = [IO.Path]::GetFullPath($testWorkspace)
$resolvedTempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
if ($resolvedTestWorkspace.StartsWith($resolvedTempRoot,[StringComparison]::OrdinalIgnoreCase) -and [IO.Path]::GetFileName($resolvedTestWorkspace).StartsWith('ot-')) {
    Remove-Item -LiteralPath $resolvedTestWorkspace -Recurse -Force
}
Write-Host "Built: $output"
