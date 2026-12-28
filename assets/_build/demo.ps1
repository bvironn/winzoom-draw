#Requires -Version 7
#Requires -RunAsAdministrator
<#
.SYNOPSIS
Records assets\demo\demo.gif from the real app.
.DESCRIPTION
Run build.ts first: it draws the sheet and the captions. The app must be running. Takes over the
screen, mouse and keyboard for about 12 seconds, once nobody has used them for a while. Only the
demo's own sheet is ever captured. Needs a 1920x1080 screen and ImageMagick 7.
#>
param([int]$IdleSeconds = 10)
$ErrorActionPreference = 'Stop'
$demo = Resolve-Path "$PSScriptRoot\..\demo"
$work = Join-Path ([IO.Path]::GetTempPath()) "wzd-demo-$PID"
New-Item -ItemType Directory $work | Out-Null
Add-Type -Path "$PSScriptRoot\..\..\tests\Desktop.cs", "$PSScriptRoot\Demo.cs"
if ([Desktop]::App() -eq 0) { throw 'Start WinZoomDraw first.' }
try {
    magick "$demo\scene.png" -depth 8 "bgra:$work\scene.raw"
    [Demo]::RowY = [double](Get-Content "$demo\row.txt")
    while ([Desktop]::IdleMs() -lt $IdleSeconds * 1000) { Start-Sleep -Milliseconds 200 }
    try {
        [Desktop]::Open(60)
        [Demo]::Record("$work\scene.raw", "$work\frames.raw", "$work\steps.txt")
    }
    finally { [Desktop]::Close() }

    magick -size 960x540 -depth 8 "rgb:$work\frames.raw" "$work\f-%04d.png"
    $i = 0
    foreach ($step in Get-Content "$work\steps.txt") {
        $f = "$work\f-{0:d4}.png" -f $i++
        magick $f '(' "$demo\captions.png" -crop "960x60+0+$(60 * [int]$step)" +repage ')' -append +repage $f
    }
    magick -delay 7 -loop 0 "$work\f-*.png" +dither -colors 24 -layers optimize "$demo\demo.gif"
    Get-Item "$demo\demo.gif" | Select-Object Name, Length
}
finally { Remove-Item $work -Recurse -Force }
