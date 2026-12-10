param(
    [string]$Version = "1.0.0",
    [string]$Configuration = "Release",
    [string]$Platform = "x64"
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "WebView2_WinUI3_Sample\WebView2_WinUI3_Sample.csproj"
$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$msbuild = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
if (-not $msbuild) {
    throw "MSBuild.exe not found via vswhere.exe"
}

$cleanVer = $Version.TrimStart('v', 'V')
$asmVer = "$cleanVer.0"

Write-Host "Building AuraBrowser v$cleanVer ($Configuration|$Platform)..."
& $msbuild $proj /t:Restore,Rebuild /p:Configuration=$Configuration /p:Platform=$Platform /p:Version=$cleanVer /p:AssemblyVersion=$asmVer /p:FileVersion=$asmVer /v:minimal
if ($LASTEXITCODE -ne 0) {
    throw "MSBuild failed with exit code $LASTEXITCODE"
}

$outDir = Join-Path $root "WebView2_WinUI3_Sample\bin\$Platform\$Configuration\net8.0-windows10.0.19041.0"
$zipName = "AuraBrowser-v$cleanVer-win-$Platform.zip"
$zipPath = Join-Path $distDir $zipName
if (Test-Path $zipPath) {
    Remove-Item -Force $zipPath
}

Write-Host "Packaging $zipPath..."
Compress-Archive -Path "$outDir\*" -DestinationPath $zipPath -CompressionLevel Optimal
Write-Host "Release artifact ready: $zipPath"
