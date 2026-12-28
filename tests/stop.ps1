#Requires -Version 7
# Asks a running WinZoomDraw to exit, the way its Exit menu item does, and waits until it has.
$ErrorActionPreference = 'Stop'
$running = @(Get-Process WinZoomDraw -ErrorAction Ignore)
if (!$running) { return }
$user32 = Add-Type -PassThru -Namespace WzdStop -Name User32 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string c, string t);
[DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
'@
$hwnd = $user32::FindWindowW('WinZoomDraw', [NullString]::Value)
if ($hwnd -ne [IntPtr]::Zero) { [void]$user32::PostMessageW($hwnd, 0x10, 0, 0) }
foreach ($p in $running) {
    if (!$p.WaitForExit(5000)) { throw "WinZoomDraw (process $($p.Id)) did not exit." }
}
