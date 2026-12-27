param([string]$Destination)
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
if (-not $Destination) { $Destination = Join-Path $repoRoot 'dist' }
$exportRoot = [IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Path $exportRoot -Force | Out-Null
$stage = Join-Path $exportRoot ('source-' + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $stage 'optiscaler-tools'
New-Item -ItemType Directory -Path $package -Force | Out-Null
$files = @('README.md','AGENTS.md','.gitignore','OptiScaler-Tools.example.toml','PUBLISHING.md','THIRD-PARTY-NOTICES.md')
$files += @(Get-ChildItem $PSScriptRoot -File | Where-Object { $_.Extension -in '.ps1' } | ForEach-Object { 'src/' + $_.Name })
foreach ($folder in @('src/Core','src/UI','src/Tests','src/Setup','src/Native','src/fixtures','src/assets','.github')) {
    $absolute = Join-Path $repoRoot $folder
    if (Test-Path -LiteralPath $absolute) {
        $files += @(Get-ChildItem -LiteralPath $absolute -File -Recurse | Where-Object { $_.Extension -in '.cs','.xaml','.json','.ico','.png','.ttf','.yml','.yaml','.md','.cpp','.h','.hlsl','.ps1' -or ($_.Extension -eq '.dll' -and $_.Directory.Name -eq 'Native') } | ForEach-Object { $_.FullName.Substring($repoRoot.Length + 1) })
    }
}
$files += @('docs/HARBOR-DESIGN-GUIDE.md','docs/PROJECT-BRIEF.md','docs/DESIGN-DECISIONS.md')
foreach ($relative in $files) {
    $source = Join-Path $repoRoot $relative
    $target = Join-Path $package $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $target
    if ([IO.Path]::GetExtension($target) -eq '.md') {
        $text = [IO.File]::ReadAllText($target).Replace('C:/HUB/Codex/_execution/design/docs/HARBOR-DESIGN-GUIDE.md','docs/HARBOR-DESIGN-GUIDE.md').Replace('C:/HUB/Codex/_execution/design','<design-guide-root>').Replace('C:/HUB/Codex/Project_Optiscaler','<project-root>').Replace('C:\HUB\Codex\Project_Optiscaler','<project-root>').Replace('C:/HUB/Dev/Projects/Project_Optiscaler','<project-root>').Replace('C:\HUB\Dev\Projects\Project_Optiscaler','<project-root>').Replace('c:/HUB/Dev/Projects/Project_Optiscaler','<project-root>').Replace('c:\HUB\Dev\Projects\Project_Optiscaler','<project-root>')
        [IO.File]::WriteAllText($target,$text,[Text.UTF8Encoding]::new($false))
    }
}
$manifest = Get-ChildItem -LiteralPath $package -File -Recurse | Sort-Object FullName | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.FullName.Substring($package.Length + 1).Replace('\','/') }
[IO.File]::WriteAllLines((Join-Path $package 'MANIFEST.sha256'),$manifest,[Text.UTF8Encoding]::new($false))
$zip = Join-Path $exportRoot 'OptiScaler-Tools-GitHub-source.zip'
# .NET ZipFile includes dotfiles such as .gitignore and .github.
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
$resolvedStage = [IO.Path]::GetFullPath($stage)
if (-not $resolvedStage.StartsWith($exportRoot.TrimEnd('\') + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Export staging path escaped destination.' }
Remove-Item -LiteralPath $resolvedStage -Recurse -Force
Get-Item -LiteralPath $zip | Select-Object FullName,Length
