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
FocusRole $HostProcessId
Click 1740 945
Sync
Check ($h.connected -and $e.connected -and -not $h.control -and -not $e.control) 'Two real processes connected; OS reset synchronizes walking state'
Check ($h.structures -eq 0 -and $h.clueCount -eq 0 -and $e.structures -gt 0 -and $e.clueCount -gt 0) 'Role information differs: shell-only placer, interior and clues for explorer'
$before=$e.body
FocusRole $ExplorerProcessId
Click 960 540
Key 87 400
Sync
Check ((Distance $e.body $before) -gt .2 -and (Distance $h.body $e.body) -lt .1) 'OS W walking in explorer replicates actual body to placer'
Key 27
FocusRole $HostProcessId
Click 160 172
Sync
Check ($h.control -and $e.control -and $h.locks.Count -gt 0) 'OS placer Toggle ON synchronizes frozen-body mode and locks'
$frozen=$h.body;$locks=$h.locks|ConvertTo-Json -Compress
FocusRole $ExplorerProcessId
Click 960 540
Key 69 350
Key 87 300
Sync
Check ((Distance $e.body $frozen) -lt .01 -and (Distance $h.body $frozen) -lt .01) 'OS observer flying does not move frozen body'
$eye=[pscustomobject]@{x=$frozen.x;y=$frozen.y+1.5;z=$frozen.z}
Check ((Distance $e.observer $eye) -gt .5 -and (Distance $h.observer $e.observer) -lt .15) 'OS observer motion replicates over TCP separately from body'
Check (($h.locks|ConvertTo-Json -Compress) -eq $locks) 'Observer motion does not change session lock set'
Key 27
FocusRole $HostProcessId
Click 160 451
Sync
$b=$h.positions[1].x
Click 290 625
Sync
Check ([Math]::Abs($h.positions[1].x-$b-.1) -lt .001 -and [Math]::Abs($e.positions[1].x-$h.positions[1].x) -lt .001) 'OS unlocked B movement synchronizes continuously positioned block'
Check ($h.geometry -eq $e.geometry -and $h.revision -eq $e.revision) 'Both geometry hashes and revisions agree after real UI movement'
Click 160 396
$x=$h.positions[0].x
Click 290 625
Sync
Check ($h.positions[0].x -eq $x -and $e.positions[0].x -eq $x) 'OS locked A move button cannot move A'
Click 1820 497
Sync
Check ($h.order[0] -eq 1 -and $e.order[0] -eq 1 -and $h.geometry -eq $e.geometry) 'OS priority reorder is synchronized with identical clipping'
FocusRole $ExplorerProcessId
$first=$e.photoId
Click 300 245
Start-Sleep -Seconds 1
Sync
Check ($h.photoId -gt $first -and $h.photoId -eq $e.photoId -and $h.hash -eq $e.hash -and $h.hash.Length -eq 64) 'OS screenshot click replaces same latest photo on both clients'
$first=$e.photoId
Click 300 245
Start-Sleep -Seconds 1
Sync
Check ($h.photoId -gt $first -and $h.photoId -eq $e.photoId -and $h.hash -eq $e.hash) 'Second OS capture replaces both without gameplay cooldown'
$hh=(Get-FileHash (Join-Path $dir 'host-latest-photo.png') -Algorithm SHA256).Hash
$eh=(Get-FileHash (Join-Path $dir 'explorer-latest-photo.png') -Algorithm SHA256).Hash
Check ($hh -eq $eh -and $hh -eq $h.hash) 'Received screenshot files are byte-identical SHA256'
Key 119
FocusRole $HostProcessId
Key 119
Click 160 172
Sync
Check (-not $h.control -and -not $e.control) 'OS Toggle OFF returns both roles to walking mode'
Check ([Math]::Abs($e.body.x-$frozen.x) -lt .01 -and [Math]::Abs($e.body.z-$frozen.z) -lt .01) 'OFF returns to frozen body, not observer flight position'
# Repeat Toggle with no geometry changes.
Click 160 172
Sync
Check ($h.control -and $e.control) 'Repeated OS Toggle ON works'
Click 160 172
Sync
Check (-not $h.control -and -not $e.control) 'Repeated OS Toggle OFF works'
$results.Add("TOTAL: $($results.Count) checks; failures: $(($results|Where-Object {$_ -like 'FAIL*'}).Count)")
$results|Set-Content -Encoding UTF8 (Join-Path $dir 'os-input-verification.txt')
$results
