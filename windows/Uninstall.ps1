$ErrorActionPreference = 'Continue'

Write-Host 'This removes Limit Testing and its settings from this PC.'
Write-Host 'Your Claude, ChatGPT, Gemini and Copilot sign-ins are not touched.'
$answer = Read-Host 'Continue? [y/N]'
if ($answer -notmatch '^[yY]') {
    Write-Host 'Nothing was removed.'
    exit 0
}

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$settingsKey = 'HKCU:\Software\LimitTesting'
$candidates = New-Object System.Collections.Generic.List[string]

$startup = (Get-ItemProperty -Path $runKey -Name 'LimitTesting' -ErrorAction SilentlyContinue).LimitTesting
if ($startup) { $candidates.Add($startup.Trim('"')) }

Get-Process -Name 'LimitTesting*' -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Path) { $candidates.Add($_.Path) }
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
    Write-Host "Closed $($_.ProcessName)"
}
Start-Sleep -Milliseconds 800

Get-ChildItem -Path $PSScriptRoot -Filter 'LimitTesting*.exe' -ErrorAction SilentlyContinue |
    ForEach-Object { $candidates.Add($_.FullName) }

if ($startup) {
    Remove-ItemProperty -Path $runKey -Name 'LimitTesting' -ErrorAction SilentlyContinue
    Write-Host 'Removed open at sign-in'
}
if (Test-Path $settingsKey) {
    Remove-Item -Path $settingsKey -Recurse -ErrorAction SilentlyContinue
    Write-Host 'Removed settings'
}

foreach ($exe in ($candidates | Select-Object -Unique)) {
    $name = [System.IO.Path]::GetFileName($exe)
    if ($name -like 'LimitTesting*.exe' -and (Test-Path -LiteralPath $exe)) {
        Remove-Item -LiteralPath $exe -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $exe) { Write-Host "Couldn't delete $exe. Delete it yourself." }
        else { Write-Host "Deleted $exe" }
    }
}

Write-Host ''
Write-Host 'Limit Testing is uninstalled. You can delete this folder.'
