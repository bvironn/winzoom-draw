#Requires -Version 7
#Requires -RunAsAdministrator
<#
.SYNOPSIS
Drives the real dist\WinZoomDraw.exe with injected input and checks what happens on screen.
.DESCRIPTION
Waits until the computer is idle. While the test runs, real keyboard and mouse input is ignored, so it
cannot disturb the test. Everything is checked over a
plain window of the test's own, so other windows don't matter. A copy that was running is started
again at the end, and the autostart choice is put back as it was.
#>
param(
    [string]$Exe = "$PSScriptRoot\..\dist\WinZoomDraw.exe",
    # Start once nobody has used the mouse or keyboard for this long.
    [int]$IdleSeconds = 10,
    [int]$MaxWaitMinutes = 10
)
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path $Exe).Path
Add-Type -Path "$PSScriptRoot\Desktop.cs"

$script:passed = 0
$script:failed = 0
function Check([string]$what, [bool]$ok, $detail = '') {
    if ($ok) { $script:passed++; Write-Host "ok    $what $detail" }
    else { $script:failed++; Write-Host "FAIL  $what $detail [$([Desktop]::Describe())]" -ForegroundColor Red }
}
# Waits for a condition, and returns whether it came true.
function Until([scriptblock]$condition, [int]$ms = 1500) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do { if (& $condition) { return $true }; Start-Sleep -Milliseconds 5 } while ($clock.ElapsedMilliseconds -lt $ms)
    $false
}
function Near($a, $b, $tolerance = 0.001) { [Math]::Abs($a - $b) -le $tolerance }
function ZoomIs($z) { Near ([Desktop]::Zoom()[0]) $z }
function AtRest { (ZoomIs 1) -and ![Desktop]::LayerVisible() }
function Hold { [Desktop]::Win($true); if (!(Until { [Desktop]::LayerVisible() })) { throw 'The layer did not appear.' } }
# A real key repeats its press for as long as it is held, also after the wheel or a button was used.
function KeepHolding { 1..5 | ForEach-Object { [Desktop]::Win($true); Start-Sleep -Milliseconds 30 } }
function LetGo { [Desktop]::Win($false); [void](Until { AtRest }) }
function CloseStart {
    # Start ignores Esc while it is still opening.
    [void](Until { if ([Desktop]::StartIsOpen()) { [Desktop]::Key(0x1B, $true); [Desktop]::Key(0x1B, $false) }; Start-Sleep -Milliseconds 200; ![Desktop]::StartIsOpen() } 4000)
}
function StartApp([string[]]$with = @()) {
    $p = if ($with) { Start-Process $Exe $with -PassThru } else { Start-Process $Exe -PassThru }
    if (!(Until { [Desktop]::App() -ne 0 -and [Desktop]::HasTrayIcon() } 10000)) { throw 'The app did not start.' }
    Start-Sleep -Milliseconds 400
    $p
}
function Task { Get-ScheduledTask WinZoomDraw -TaskPath '\' -ErrorAction Ignore }

if ([Desktop]::IdleMs() -lt $IdleSeconds * 1000) { Write-Host 'Waiting until the mouse and keyboard are idle.' }
$waited = [Diagnostics.Stopwatch]::StartNew()
while ([Desktop]::IdleMs() -lt $IdleSeconds * 1000) {
    if ($waited.Elapsed.TotalMinutes -gt $MaxWaitMinutes) { Write-Host 'The computer is in use; nothing was tested.'; exit 2 }
    Start-Sleep -Milliseconds 200
}
$duration = [Diagnostics.Stopwatch]::StartNew()

$RegKey = 'HKCU:\Software\WinZoomDraw'
$wasRunning = [bool](Get-Process WinZoomDraw -ErrorAction Ignore)
& "$PSScriptRoot\stop.ps1"
$taskBefore = if (Task) { Export-ScheduledTask WinZoomDraw }
$choiceBefore = (Get-ItemProperty $RegKey -ErrorAction Ignore).AutostartConfigured

try {
    [Desktop]::Open(120)

    # --- Zoom ---
    $app = StartApp
    $at = [Desktop]::Move(900, 500)
    Hold
    Check 'the pointer is a cross while Win is held' (Until { [Desktop]::IsCross() })
    [Desktop]::ResetCounts()
    foreach ($n in 1..3) {
        [Desktop]::Wheel(120)
        $want = [Math]::Pow(1.2, $n)
        $ok = Until { ZoomIs $want }
        $z = [Desktop]::Zoom()
        $drift = [Math]::Max([Math]::Abs($at.X - ($at.X - $z[1]) * $z[0]), [Math]::Abs($at.Y - ($at.Y - $z[2]) * $z[0]))
        Check "notch $n zooms to $([Math]::Round($want, 3))x, anchored at the pointer" ($ok -and $drift -le $z[0]) "(zoom $($z[0]), off by $([Math]::Round($drift, 2)) px)"
    }
    1..10 | ForEach-Object { [Desktop]::Wheel(120) }
    Check 'zoom stops at 4x' ((Until { ZoomIs 4 }) -and !(Until { [Desktop]::Zoom()[0] -gt 4.001 } 150))
    [void][Desktop]::Move(1400, 800)
    Check 'the view follows the pointer to its edge' (Until {
        $z = [Desktop]::Zoom()
        1400 -ge $z[1] -and 1400 -lt $z[1] + 480 -and 800 -ge $z[2] -and 800 -lt $z[2] + 270
    })
    1..12 | ForEach-Object { [Desktop]::Wheel(-120) }
    Check 'zoom stops at 1x' ((Until { ZoomIs 1 }) -and !(Until { [Desktop]::Zoom()[0] -lt 0.999 } 150))
    foreach ($b in 'Left', 'Right', 'Middle') { [Desktop]::Button($b, $true); [Desktop]::Button($b, $false) }
    Start-Sleep -Milliseconds 100
    Check 'wheel and clicks do not reach the window below' ([Desktop]::Wheels + [Desktop]::Downs + [Desktop]::Ups -eq 0)
    KeepHolding
    LetGo
    Check 'Start stays closed after zooming' (!(Until { [Desktop]::StartIsOpen() } 700))

    # --- Ink ---
    foreach ($notches in 0, 3, 8) {
        [void][Desktop]::Move(900, 500)
        Hold
        for ($i = 0; $i -lt $notches; $i++) { [Desktop]::Wheel(120) }
        $want = [Math]::Min(4.0, [Math]::Pow(1.2, $notches))
        [void](Until { ZoomIs $want })
        $path = [Collections.Generic.List[Desktop+POINT]]::new()
        $path.Add([Desktop]::Move(820, 450))
        [Desktop]::Button('Left', $true)
        foreach ($p in (870, 450), (905, 480), (940, 540), (900, 560), (850, 510)) { $path.Add([Desktop]::Move($p[0], $p[1])) }
        [Desktop]::Button('Left', $false)
        [void][Desktop]::Move(1000, 600)
        $points = $path.ToArray()
        $ok = Until { [Desktop]::WrongInk($points) -eq 0 }
        Check "ink at $([Math]::Round($want, 2))x is 3 px of #FF3B30 along the pointer's path" $ok "($([Desktop]::WrongInk($points)) wrong pixels)"
        Check '  and was drawn at that zoom' (ZoomIs $want)
        KeepHolding
        $clock = [Diagnostics.Stopwatch]::StartNew()
        [Desktop]::Win($false)
        $ok = Until { AtRest }
        $took = $clock.ElapsedMilliseconds
        Check '  releasing Win resets zoom and layer at once' ($ok -and $took -lt 100) "($took ms)"
        Check '  and the ink is gone' (Until { [Desktop]::Marks() -eq 0 })
        Check '  and Start stays closed' (!(Until { [Desktop]::StartIsOpen() } 500))
    }
    Hold
    Start-Sleep -Milliseconds 100
    Check 'the next hold starts without ink' ([Desktop]::Marks() -eq 0)
    LetGo
    # That hold was a tap on Win, so Start is open now.
    [void](Until { [Desktop]::StartIsOpen() })
    CloseStart

    # --- Start and shortcuts ---
    [Desktop]::Win($true); [Desktop]::Win($false)
    Check 'tapping Win opens Start' (Until { [Desktop]::StartIsOpen() } 3000)
    CloseStart
    [Desktop]::ResetCounts()
    Check 'the test has a Win shortcut of its own' ([Desktop]::HotkeyOk)
    Hold; [Desktop]::Hotkey(); LetGo
    Check 'a Win shortcut still works' (Until { [Desktop]::Hotkeys -eq 1 })
    Check 'and does not open Start' (!(Until { [Desktop]::StartIsOpen() } 500))

    # Shift before Win, and after it.
    foreach ($shiftFirst in $true, $false) {
        if ($shiftFirst) { [Desktop]::Key(0x10, $true); [Desktop]::Win($true) } else { Hold; [Desktop]::Key(0x10, $true) }
        Start-Sleep -Milliseconds 100
        $hidden = ![Desktop]::LayerVisible()
        [Desktop]::ResetCounts()
        [Desktop]::Wheel(120)
        $reached = Until { [Desktop]::Wheels -eq 1 }
        [Desktop]::Hotkey(); [Desktop]::Key(0x10, $false); LetGo
        Check "a shortcut with Shift $(if ($shiftFirst) { 'before' } else { 'after' }) Win hides the layer and frees the wheel" ($hidden -and $reached -and (AtRest))
    }
    [void][Desktop]::Move(900, 500); Hold; [Desktop]::Wheel(240)
    [void](Until { ZoomIs 1.44 })
    [Desktop]::Key(0x10, $true); [Desktop]::Key(0x10, $false)
    Check 'a key does not end the zoom' (!(Until { AtRest } 200))
    LetGo

    # --- Pointer speed ---
    $idle = [Desktop]::MoveCost(500)
    Hold; [Desktop]::Wheel(120); [Desktop]::Button('Left', $true)
    $busy = [Desktop]::MoveCost(500)
    [Desktop]::Button('Left', $false); LetGo
    Check 'zooming and drawing do not hold up the pointer' ($busy -lt 1) "($([Math]::Round($idle, 3)) ms per move idle, $([Math]::Round($busy, 3)) ms while drawing)"

    # --- Nothing stays stuck ---
    function Zoomed { [void][Desktop]::Move(900, 500); Hold; [Desktop]::Wheel(240); if (!(Until { ZoomIs 1.44 })) { throw 'It did not zoom.' } }
    Zoomed
    [Desktop]::HideKeyUps($true)
    [Desktop]::Win($false)
    $ok = Until { AtRest }
    [Desktop]::HideKeyUps($false)
    Check 'a missed key-up resets the zoom' $ok
    [Desktop]::ResetCounts()
    [Desktop]::Wheel(120)
    Check 'and the wheel works normally again' ((Until { [Desktop]::Wheels -eq 1 }) -and (AtRest))
    # WM_WTSSESSION_CHANGE with WTS_SESSION_LOCK, and WM_DISPLAYCHANGE
    foreach ($event in @('a session lock', 0x2B1, 7), @('a display change', 0x7E, 32)) {
        Zoomed
        [Desktop]::Tell($event[1], $event[2], 0)
        Check "$($event[0]) resets the zoom" (Until { AtRest })
        LetGo
        Zoomed; LetGo
        Check 'and the next hold works' (AtRest)
    }

    # --- Tray and disabled mode ---
    [Desktop]::LoseTrayIcon()
    $gone = Until { ![Desktop]::HasTrayIcon() }
    [Desktop]::AnnounceTaskbar()
    Check 'the tray icon comes back when Explorer restarts' ($gone -and (Until { [Desktop]::HasTrayIcon() }))
    function CheckDisabled([string]$how) {
        [Desktop]::ResetCounts()
        [void][Desktop]::Move(900, 500)
        [Desktop]::Win($true)
        [Desktop]::Wheel(120)
        [Desktop]::Button('Left', $true); [void][Desktop]::Move(950, 500); [Desktop]::Button('Left', $false)
        $reached = Until { [Desktop]::Wheels -eq 1 -and [Desktop]::Downs -eq 1 -and [Desktop]::Ups -eq 1 }
        Check "$how, wheel and clicks pass through and nothing zooms or draws" ($reached -and (AtRest) -and [Desktop]::Marks() -eq 0)
        [Desktop]::Hotkey(); [Desktop]::Win($false) # so that Start doesn't open
        Start-Sleep -Milliseconds 200
    }
    Zoomed
    [Desktop]::Tell(0x8030, 1, 0x203) # what the taskbar sends for a double-click
    Check 'disabling while zoomed resets the zoom' (Until { AtRest })
    [Desktop]::Hotkey(); [Desktop]::Win($false)
    CheckDisabled 'when disabled from the tray'
    [Desktop]::Tell(0x8030, 1, 0x203)
    Start-Sleep -Milliseconds 200
    Zoomed; LetGo
    Check 'a second double-click enables it again' (AtRest)

    # --- Exit and restart ---
    $second = Start-Process $Exe -PassThru
    Check 'a second instance exits by itself' ($second.WaitForExit(5000) -and !$app.HasExited)
    Zoomed
    [Desktop]::Tell(0x111, 3, 0) # Exit in the menu
    Check 'Exit while zoomed ends the process at 1x' ($app.WaitForExit(5000) -and (Until { ZoomIs 1 }))
    [Desktop]::Hotkey(); [Desktop]::Win($false)
    $app = StartApp
    Zoomed
    Stop-Process $app -Force
    Check 'killing it while zoomed also gives 1x' (Until { ZoomIs 1 })
    [Desktop]::Hotkey(); [Desktop]::Win($false)
    $app = StartApp '--disabled'
    CheckDisabled 'with --disabled'

    # --- Autostart ---
    $app.Refresh(); & "$PSScriptRoot\stop.ps1"
    Unregister-ScheduledTask WinZoomDraw -Confirm:$false -ErrorAction Ignore
    Remove-ItemProperty $RegKey AutostartConfigured -ErrorAction Ignore
    $app = StartApp '--disabled'
    Check 'autostart is on after the first start' (Until { $t = Task; $t -and $t.Actions[0].Execute -eq $Exe } 5000)
    $t = Task
    Check 'elevated, at logon, no time limit, also on battery' (
        $t.Principal.RunLevel -eq 'Highest' -and $t.Principal.LogonType -eq 'Interactive' -and
        $t.Triggers[0].CimClass.CimClassName -eq 'MSFT_TaskLogonTrigger' -and $t.Settings.ExecutionTimeLimit -eq 'PT0S' -and
        !$t.Settings.DisallowStartIfOnBatteries -and !$t.Settings.StopIfGoingOnBatteries)
    [Desktop]::Tell(0x111, 2, 0) # Start with Windows in the menu
    Check 'the menu turns it off' (Until { !(Task) } 5000)
    & "$PSScriptRoot\stop.ps1"
    $app = StartApp '--disabled'
    Check 'and starting the app leaves it off' (!(Until { Task } 1000))
    [Desktop]::Tell(0x111, 2, 0)
    Check 'the menu turns it on again' (Until { Task } 5000)

    Check 'no key is left down' (![Desktop]::IsWinDown())
}
catch {
    $script:failed++
    Write-Host "FAIL  $_`n$($_.ScriptStackTrace)" -ForegroundColor Red
}
finally {
    [Desktop]::Close()
    try { & "$PSScriptRoot\stop.ps1" } catch { Get-Process WinZoomDraw -ErrorAction Ignore | Stop-Process -Force }
    if ($taskBefore) { [void](Register-ScheduledTask WinZoomDraw -Xml $taskBefore -Force) }
    else { Unregister-ScheduledTask WinZoomDraw -Confirm:$false -ErrorAction Ignore }
    if ($null -ne $choiceBefore) { Set-ItemProperty $RegKey AutostartConfigured $choiceBefore }
    else { Remove-ItemProperty $RegKey AutostartConfigured -ErrorAction Ignore }
    if ($wasRunning) { if ($taskBefore) { Start-ScheduledTask WinZoomDraw } else { Start-Process $Exe } }
}
Write-Host "$passed passed, $failed failed in $([int]$duration.Elapsed.TotalSeconds) s; $([Desktop]::RealInput) real input events ignored"
exit [int]($failed -gt 0)
