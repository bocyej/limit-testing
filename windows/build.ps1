param(
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$versionFile = @((Join-Path $PSScriptRoot '..\VERSION'), (Join-Path $PSScriptRoot 'VERSION')) |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if ($versionFile) {
    $version = (Get-Content $versionFile -Raw).Trim()
}
else {
    $project = [xml](Get-Content (Join-Path $PSScriptRoot 'LimitTesting.Windows.csproj') -Raw)
    $version = $project.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    Write-Host "No VERSION file found, so using $version from the project file. Copy the whole limit_testing folder to use VERSION."
}
if (-not $version) { throw 'Could not find the version number.' }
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
if (Test-Path $output) { Remove-Item -Path $output -Recurse -Force }

dotnet publish (Join-Path $PSScriptRoot 'LimitTesting.Windows.csproj') `
    -c Release `
    -r $runtime `
    --self-contained $selfContainedValue `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:Version=$version `
    -p:DebugType=None `
    -o $output

if ($LASTEXITCODE -ne 0) { throw "Build failed." }

$exe = Join-Path $output "LimitTesting-$version.exe"
Move-Item -Path (Join-Path $output 'LimitTesting.exe') -Destination $exe -Force
Copy-Item -Path (Join-Path $PSScriptRoot 'Uninstall.ps1'), (Join-Path $PSScriptRoot 'Uninstall.cmd') -Destination $output

Write-Host "Built $((Resolve-Path $exe).Path) (v$version)"
Write-Host "To remove it later, run Uninstall.cmd in the same folder."
