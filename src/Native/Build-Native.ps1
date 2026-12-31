# Rebuilds src/Native/<Name>.dll (LmbDlssEnabler, LmbStreamlineGate, DarnerDlssInput, DarnerDlssEnabler or DarnerReflex). Needs the Visual Studio C++ build tools; the app itself does not.
param([ValidateSet('LmbDlssEnabler','LmbStreamlineGate','DarnerDlssInput','DarnerDlssEnabler','DarnerReflex')][string]$Name='LmbDlssEnabler')
$ErrorActionPreference='Stop'
$where=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $where -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual Studio C++ build tools were not found.'}
# vcvars64.bat looks for vswhere.exe on PATH.
$env:PATH="$(Split-Path $where);$env:PATH"
$work=Join-Path ([IO.Path]::GetTempPath()) ('lmb-native-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory $work|Out-Null
try {
    $dll=Join-Path $PSScriptRoot "$Name.dll"
    # The two frame-generation adapters carry compiled shaders.
    $shaders=if($Name -in 'DarnerDlssEnabler','LmbDlssEnabler'){('Brightness','Movers','Nearest','Correct','Fill'|ForEach-Object{'fxc /nologo /T cs_5_1 /O3 /E {0} /Vn g_{0} /Fh DarnerGuides{0}.h "{1}\DarnerGuides.hlsl" >nul && ' -f $_,$PSScriptRoot}) -join ''}else{''}
    $command='call "{0}\VC\Auxiliary\Build\vcvars64.bat" >nul && cd /d "{1}" && {5}cl /nologo /LD /O2 /MT /W4 /I "{1}" /EHs-c- /GR- "{2}\{4}.cpp" /link /Brepro /OUT:"{3}"' -f $vs,$work,$PSScriptRoot,$dll,$Name,$shaders
    $script=Join-Path $work 'build.cmd';[IO.File]::WriteAllText($script,"@echo off`r`n$command`r`n")
    & cmd.exe /d /c $script
    if($LASTEXITCODE){throw 'The native build failed.'}
    Get-Item $dll|Select-Object Name,Length
} finally {Remove-Item -LiteralPath $work -Recurse -Force}
