#Requires -Version 7
<#
.SYNOPSIS
Builds dist\WinZoomDraw.exe.
.DESCRIPTION
Blood compiles and links the program. mt.exe then replaces the manifest Blood embeds, which has no
setting for administrator rights. A running copy started from dist is asked to exit first.
#>
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$mt = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\mt.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
if (!$mt) { throw 'mt.exe not found: install a Windows 10 or 11 SDK.' }

New-Item -ItemType Directory -Force build, dist | Out-Null
$built = Join-Path $PSScriptRoot 'build\WinZoomDraw.exe'
$target = Join-Path $PSScriptRoot 'dist\WinZoomDraw.exe'

blood build wzd.main -o $built
if ($LASTEXITCODE) { throw "blood build failed ($LASTEXITCODE)" }
& $mt.FullName -nologo -manifest assets\app.manifest "-outputresource:$built;#1"
if ($LASTEXITCODE) { throw "mt.exe failed ($LASTEXITCODE)" }

$running = Get-Process WinZoomDraw -ErrorAction Ignore | Where-Object Path -eq $target
if ($running) {
    & "$PSScriptRoot\tests\stop.ps1"
    Write-Host 'Stopped the running copy.'
}
Copy-Item $built $target -Force
Get-Item $target | Select-Object FullName, Length
