$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
if (-not $msbuild) { Write-Error "找不到 MSBuild,請安裝 VS Build Tools 2022"; exit 1 }
Write-Host "MSBuild: $msbuild"
& $msbuild "Plain Craft Launcher 2.sln" /t:Restore,Build /p:Configuration=Debug /p:Platform="Any CPU" /m /nologo /clp:Summary
exit $LASTEXITCODE
