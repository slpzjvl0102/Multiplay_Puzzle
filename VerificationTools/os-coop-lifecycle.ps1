param([Parameter(Mandatory=$true)][int]$HostProcessId,[Parameter(Mandatory=$true)][int]$ExplorerProcessId,[Parameter(Mandatory=$true)][string]$GameDirectory)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class InputCheck {
 [StructLayout(LayoutKind.Sequential)] public struct POINT {public int x,y;}
 [StructLayout(LayoutKind.Sequential)] public struct RECT {public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)] public struct MI {public int dx,dy;public uint mouseData,dwFlags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Sequential)] public struct KI {public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Explicit)] public struct U {[FieldOffset(0)]public MI mi;[FieldOffset(0)]public KI ki;}
 [StructLayout(LayoutKind.Sequential)] public struct IN {public uint type;public U u;}
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a,uint b,bool attach);
 [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd,int mode);
 public static void FocusTarget(IntPtr hwnd){uint pid;uint foreground=GetWindowThreadProcessId(GetForegroundWindow(),out pid);uint current=GetCurrentThreadId();bool attached=foreground!=current&&AttachThreadInput(current,foreground,true);ShowWindow(hwnd,9);BringWindowToTop(hwnd);SetForegroundWindow(hwnd);if(attached)AttachThreadInput(current,foreground,false);}

 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd,out RECT r);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hwnd,ref POINT p);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern uint SendInput(uint n,IN[] inputs,int size);
 public static void Key(ushort key,bool down){var input=new IN{type=1};input.u.ki=new KI{vk=key,flags=down?0u:2u};SendInput(1,new[]{input},Marshal.SizeOf(typeof(IN)));}
 public static void Mouse(uint flag,int x=0,int y=0){var input=new IN{type=0};input.u.mi=new MI{dwFlags=flag,dx=x,dy=y};SendInput(1,new[]{input},Marshal.SizeOf(typeof(IN)));}
}
"@

$GameDirectory=(Resolve-Path -LiteralPath $GameDirectory).Path
$dir=Join-Path $GameDirectory 'Verification'
$expected=Join-Path $GameDirectory 'PriorityVolumesCoop.exe'
$results=[System.Collections.Generic.List[string]]::new()
function ReadState($role){Get-Content (Join-Path $dir "$role-state.json") -Raw -Encoding UTF8 | ConvertFrom-Json}
function FocusRole($targetId){$p=Get-Process -Id $targetId;if($p.Path -ne $expected){throw 'Unexpected target'};$script:window=$p.MainWindowHandle;[InputCheck]::FocusTarget($script:window);Start-Sleep -Milliseconds 400;if([InputCheck]::GetForegroundWindow() -ne $script:window){throw 'Cannot focus designated test window'}}
function Key($code,$ms=140){if([InputCheck]::GetForegroundWindow() -ne $script:window){throw 'Target lost focus'};[InputCheck]::Key($code,$true);Start-Sleep -Milliseconds $ms;[InputCheck]::Key($code,$false)}
function Click($x,$y){if([InputCheck]::GetForegroundWindow() -ne $script:window){throw 'Target lost focus'};$r=New-Object InputCheck+RECT;[InputCheck]::GetClientRect($script:window,[ref]$r)|Out-Null;$pt=New-Object InputCheck+POINT;$pt.x=[int]($x*$r.right/1920);$pt.y=[int]($y*$r.bottom/1080);[InputCheck]::ClientToScreen($script:window,[ref]$pt)|Out-Null;[InputCheck]::SetCursorPos($pt.x,$pt.y)|Out-Null;Start-Sleep -Milliseconds 100;[InputCheck]::Mouse(2);Start-Sleep -Milliseconds 100;[InputCheck]::Mouse(4);Start-Sleep -Milliseconds 350}
function Sync {Start-Sleep -Milliseconds 600;$script:h=ReadState host;$script:e=ReadState explorer}
function Check($ok,$name){$results.Add("$(if($ok){'PASS'}else{'FAIL'}) $name");if(-not $ok){Write-Output "FAILED: $name"}}
function Distance($a,$b){[Math]::Sqrt([Math]::Pow($a.x-$b.x,2)+[Math]::Pow($a.y-$b.y,2)+[Math]::Pow($a.z-$b.z,2))}

$before=ReadState host
$ep=Get-Process -Id $ExplorerProcessId
if($ep.Path -ne $expected){throw 'Unexpected explorer'}
$ep.CloseMainWindow()|Out-Null
Start-Sleep -Seconds 3
$h=ReadState host
Check (-not $h.connected -and $h.hash -eq $before.hash) 'Explorer graceful exit detected; host retains latest photo'
$newExplorer=Start-Process -FilePath $expected -ArgumentList '--join 127.0.0.1 --probe --port 27841 -screen-width 1600 -screen-height 900 -screen-fullscreen 0' -PassThru
Start-Sleep -Seconds 7
Sync
Check ($h.connected -and $e.connected -and $h.geometry -eq $e.geometry -and $h.revision -eq $e.revision) 'New explorer process reconnects to retained host geometry and revision'
Check ($h.hash -eq $before.hash -and $e.hash -eq $h.hash -and $e.photoId -eq $h.photoId) 'Reconnect restores identical cached latest photo'
$hp=Get-Process -Id $HostProcessId
if($hp.Path -ne $expected){throw 'Unexpected host'}
$hp.CloseMainWindow()|Out-Null
Start-Sleep -Seconds 3
$e=ReadState explorer
Check (-not $e.connected -and $e.hash -eq $before.hash) 'Host graceful exit detected; explorer retains last photo'
FocusRole $newExplorer.Id
Click 300 245
Sync
Check (-not $e.connected -and $e.hash -eq $before.hash -and $e.photoStatus -match '실패') 'Disconnected screenshot reports failure and retains previous photo'
$newHost=Start-Process -FilePath $expected -ArgumentList '--host --probe --port 27841 -screen-width 1600 -screen-height 900 -screen-fullscreen 0' -PassThru
Start-Sleep -Seconds 7
FocusRole $newExplorer.Id
Click 180 442
Start-Sleep -Seconds 3
Sync
Check ($h.connected -and $e.connected -and $h.geometry -eq $e.geometry) 'Explorer reconnect UI joins restarted host'
Check ($h.photoId -eq 0 -and $e.photoId -eq 0 -and $h.hash -eq '' -and $e.hash -eq '') 'Restarted host clears stale client photo and starts new session'
$results.Add("TOTAL: $($results.Count) checks; failures: $(($results|Where-Object {$_ -like 'FAIL*'}).Count)")
$results|Set-Content -Encoding UTF8 (Join-Path $dir 'lifecycle-verification.txt')
$results
Write-Output "FINAL HOST PID=$($newHost.Id) EXPLORER PID=$($newExplorer.Id)"
