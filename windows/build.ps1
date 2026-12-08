param(
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = (Get-Content (Join-Path $PSScriptRoot '..\VERSION') -Raw).Trim()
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
