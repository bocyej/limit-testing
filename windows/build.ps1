param(
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = (Get-Content (Join-Path $PSScriptRoot '..\VERSION') -Raw).Trim()
$fontDir = Join-Path $PSScriptRoot 'Fonts'
$fontSource = 'https://raw.githubusercontent.com/google/fonts/main/ofl/spacemono'
New-Item -ItemType Directory -Force -Path $fontDir | Out-Null

foreach ($name in @('SpaceMono-Regular.ttf', 'SpaceMono-Bold.ttf', 'OFL.txt')) {
    $target = Join-Path $fontDir $name
    if ((Test-Path $target) -and ((Get-Item $target).Length -gt 0)) { continue }
    try {
        Invoke-WebRequest -Uri "$fontSource/$name" -OutFile $target -UseBasicParsing
    }
    catch {
        Remove-Item $target -ErrorAction SilentlyContinue
        Write-Host "Couldn't download $name. The app will use Consolas instead."
    }
}

$runtime = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
$output = Join-Path $PSScriptRoot '..\build\windows'
$selfContainedValue = if ($SelfContained) { 'true' } else { 'false' }

dotnet publish (Join-Path $PSScriptRoot 'LimitTesting.Windows.csproj') `
    -c Release `
    -r $runtime `
    --self-contained $selfContainedValue `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:Version=$version `
    -o $output

if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built $(Join-Path $output 'LimitTesting.exe') (v$version)"
