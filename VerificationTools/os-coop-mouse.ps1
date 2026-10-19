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
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p); [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
 public static void Wheel(int delta){var input=new IN{type=0};input.u.mi=new MI{dwFlags=0x0800,mouseData=unchecked((uint)delta)};SendInput(1,new[]{input},Marshal.SizeOf(typeof(IN)));}
 public static void Mouse(uint flag,int x=0,int y=0){var input=new IN{type=0};input.u.mi=new MI{dwFlags=flag,dx=x,dy=y};SendInput(1,new[]{input},Marshal.SizeOf(typeof(IN)));}
}
"@

$GameDirectory=(Resolve-Path -LiteralPath $GameDirectory).Path
$dir=Join-Path $GameDirectory 'Verification'
$expected=Join-Path $GameDirectory 'PriorityVolumesCoop.exe'
$results=[System.Collections.Generic.List[string]]::new()
function EnsurePointerTarget {$point=New-Object InputCheck+POINT;[InputCheck]::GetCursorPos([ref]$point)|Out-Null;[uint32]$owner=0;[uint32]$targetOwner=0;[InputCheck]::GetWindowThreadProcessId([InputCheck]::WindowFromPoint($point),[ref]$owner)|Out-Null;[InputCheck]::GetWindowThreadProcessId($script:window,[ref]$targetOwner)|Out-Null;if($owner -ne $targetOwner){throw "Pointer obstructed by another process ($owner); no input sent"}}
function ReadState($role){Get-Content (Join-Path $dir "$role-state.json") -Raw -Encoding UTF8 | ConvertFrom-Json}
function FocusRole($targetId){$p=Get-Process -Id $targetId;if($p.Path -ne $expected){throw 'Unexpected target'};$script:window=$p.MainWindowHandle;$activator=New-Object -ComObject WScript.Shell;$null=$activator.AppActivate($targetId);Start-Sleep -Milliseconds 300;[InputCheck]::FocusTarget($script:window);Start-Sleep -Milliseconds 400;if([InputCheck]::GetForegroundWindow() -ne $script:window){throw 'Cannot focus designated test window'}}
function Key($code,$ms=140){if([InputCheck]::GetForegroundWindow() -ne $script:window){throw ('Target lost focus: target='+$script:window+' actual='+[InputCheck]::GetForegroundWindow()+' caller='+(Get-PSCallStack | Out-String))};[InputCheck]::Key($code,$true);Start-Sleep -Milliseconds $ms;[InputCheck]::Key($code,$false)}
function Click($x,$y){if([InputCheck]::GetForegroundWindow() -ne $script:window){throw ('Target lost focus: target='+$script:window+' actual='+[InputCheck]::GetForegroundWindow()+' caller='+(Get-PSCallStack | Out-String))};$r=New-Object InputCheck+RECT;[InputCheck]::GetClientRect($script:window,[ref]$r)|Out-Null;$pt=New-Object InputCheck+POINT;$pt.x=[int]($x*$r.right/1920);$pt.y=[int]($y*$r.bottom/1080);[InputCheck]::ClientToScreen($script:window,[ref]$pt)|Out-Null;[InputCheck]::SetCursorPos($pt.x,$pt.y)|Out-Null;Start-Sleep -Milliseconds 100;EnsurePointerTarget;[InputCheck]::Mouse(2);Start-Sleep -Milliseconds 100;[InputCheck]::Mouse(4);Start-Sleep -Milliseconds 350}
function Sync {Start-Sleep -Milliseconds 600;$script:h=ReadState host;$script:e=ReadState explorer}
function Check($ok,$name){$results.Add("$(if($ok){'PASS'}else{'FAIL'}) $name");if(-not $ok){Write-Output "FAILED: $name"}}
function Distance($a,$b){[Math]::Sqrt([Math]::Pow($a.x-$b.x,2)+[Math]::Pow($a.y-$b.y,2)+[Math]::Pow($a.z-$b.z,2))}

function Pointer($x,$y){if([InputCheck]::GetForegroundWindow() -ne $script:window){throw ('Target lost focus: target='+$script:window+' actual='+[InputCheck]::GetForegroundWindow()+' caller='+(Get-PSCallStack | Out-String))};$r=New-Object InputCheck+RECT;[InputCheck]::GetClientRect($script:window,[ref]$r)|Out-Null;$pt=New-Object InputCheck+POINT;$pt.x=[int]($x*$r.right/1920);$pt.y=[int]($y*$r.bottom/1080);[InputCheck]::ClientToScreen($script:window,[ref]$pt)|Out-Null;[InputCheck]::SetCursorPos($pt.x,$pt.y)|Out-Null;Start-Sleep -Milliseconds 100}
function Wheel($steps=1){if([InputCheck]::GetForegroundWindow() -ne $script:window){throw ('Target lost focus: target='+$script:window+' actual='+[InputCheck]::GetForegroundWindow()+' caller='+(Get-PSCallStack | Out-String))};[InputCheck]::Wheel(120*$steps);Start-Sleep -Milliseconds 120}
function Snapshot {($h.positions | ConvertTo-Json -Compress)}
function BlockPoint($id){$r=New-Object InputCheck+RECT;[InputCheck]::GetClientRect($script:window,[ref]$r)|Out-Null;$p=$h.blockScreen[$id];$f=$r.bottom/(2*[Math]::Tan([Math]::PI/6));$depth=$p.z-3*[Math]::Sin(38*[Math]::PI/180);$px=$r.right/2+($p.x-$r.right/2)*$p.z/$depth;$py=$r.bottom/2+(($p.y-$r.bottom/2)*$p.z+3*[Math]::Cos(38*[Math]::PI/180)*$f)/$depth;@($px*1920/$r.right,1080-$py*1080/$r.bottom)}
function Drag($x,$y,$dx,$dy){Pointer $x $y;[InputCheck]::Mouse(2);Start-Sleep -Milliseconds 150;for($i=1;$i -le 5;$i++){Pointer ($x+$dx*$i/5) ($y+$dy*$i/5)};[InputCheck]::Mouse(4);Sync}
function CtrlKey($vk){[InputCheck]::Key(162,$true);Key $vk;[InputCheck]::Key(162,$false);Sync}
FocusRole $HostProcessId
Click 1740 945
Click 160 172
Sync
Check ($h.control -and $e.control -and $h.locks[0] -eq 0) 'ON and initial A movement lock preserved'
$frozen=$h.body
Click 160 451
Sync
$before=$h.positions[1];$point=BlockPoint 1
Pointer $point[0] $point[1]
[InputCheck]::Mouse(2)
Sync
Check ((Distance $h.positions[1] $before) -lt .00001) 'Mouse down preserves grab offset with no initial position jump'
Check ($h.active -eq 1 -and $h.selection -contains 1) 'World block hit selects B for drag'
for($i=1;$i -le 5;$i++){Pointer ($point[0]+$i*10) ($point[1]-$i*6)}
[InputCheck]::Mouse(4)
Sync
Check ((Distance $h.positions[1] $before) -gt .2 -and [Math]::Abs($h.positions[1].y-$before.y) -lt .0001) 'Real OS left drag moves continuously in XZ only'
Check ($h.geometry -eq $e.geometry -and $h.revision -eq $e.revision) 'XZ drag geometry and revision match over TCP'
Check ((Distance $h.body $frozen) -lt .001 -and $h.locks[0] -eq 0) 'XZ drag preserves frozen body and session locks'
Check ($h.undoCount -eq 1) 'Entire left drag creates one Undo entry'
$dragged=$h.positions[1]
CtrlKey 90
Check ((Distance $h.positions[1] $before) -lt .001 -and $h.geometry -eq $e.geometry) 'Ctrl Z restores complete drag on both clients'
CtrlKey 89
Check ((Distance $h.positions[1] $dragged) -lt .001) 'Ctrl Y reapplies complete drag'
Pointer 960 540
$before=$h.positions[1];$count=$h.undoCount;$zoom=$h.cameraDistance
Wheel;Wheel;Wheel
Sync
Check ([Math]::Abs($h.positions[1].y-$before.y-.75) -lt .001 -and $h.positions[1].x -eq $before.x -and $h.positions[1].z -eq $before.z) 'Three real wheel ticks move selected block Y by 0.75m without XZ changes'
Check ($h.cameraDistance -eq $zoom -and $h.geometry -eq $e.geometry) 'Selected wheel does not zoom and matches remote geometry'
Check ($h.undoCount -eq $count+1) 'Continuous wheel burst creates only one Undo entry'
CtrlKey 90
Check ((Distance $h.positions[1] $before) -lt .001) 'One Undo restores entire wheel burst'
CtrlKey 89
Check ([Math]::Abs($h.positions[1].y-$before.y-.75) -lt .001) 'Redo restores wheel burst'
$positions=Snapshot;$zoom=$h.cameraDistance
Pointer 150 400;Wheel 2
Drag 150 400 100 30
Sync
Check ((Snapshot) -eq $positions -and $h.cameraDistance -eq $zoom) 'UI hover wheel and drag cannot manipulate world or camera'
$positions=Snapshot
Pointer 1750 150;Wheel 2
Drag 1750 150 -60 35
Sync
Check ((Snapshot) -eq $positions -and $h.cameraDistance -eq $zoom) 'Shared screenshot hover blocks wheel and world drag'
Click 160 396
$positions=Snapshot
Pointer 960 540;Wheel 2
$point=BlockPoint 0;Drag $point[0] $point[1] 40 -25
Check ((Snapshot) -eq $positions -and $h.cameraDistance -eq $zoom) 'Locked A refuses drag and wheel without camera zoom fallback'
Click 160 451
Click 160 172
Sync
Check (-not $h.control -and -not $e.control) 'Control OFF still returns to body'
$positions=Snapshot
Pointer 960 540;Wheel 2
$point=BlockPoint 1;Drag $point[0] $point[1] 40 -25
Check ((Snapshot) -eq $positions) 'Control OFF blocks selected wheel and left drag'
Key 27
Sync
Check ($h.selection.Count -eq 0) 'Esc clears selection'
$positions=Snapshot;$zoom=$h.cameraDistance
Pointer 960 540;Wheel 2
Sync
Check ($h.cameraDistance -lt $zoom -and (Snapshot) -eq $positions) 'No selection wheel zooms camera without moving blocks'
Click 160 451
Click 160 895
Sync
Check ($h.selection.Count -eq 0) 'Explicit deselect UI button works'
Click 160 451
Click 420 120
Sync
Check ($h.selection.Count -eq 0) 'Empty world click clears selection'
Click 160 172
Click 160 451
Sync
$point=BlockPoint 1
Pointer $point[0] $point[1];[InputCheck]::Mouse(2);Start-Sleep -Milliseconds 120
Pointer ($point[0]+20) ($point[1]-15);Sync
Pointer 150 400;Sync
$positions=Snapshot
Pointer ($point[0]+100) ($point[1]-40);Sync
[InputCheck]::Mouse(4)
Check ((Snapshot) -eq $positions) 'Dragging into UI cancels gesture; returning cannot produce delayed movement'
Check ($h.geometry -eq $e.geometry -and (Distance $h.body $frozen) -lt .001) 'Final TCP geometry and frozen body remain consistent'
Key 119
FocusRole $ExplorerProcessId
Key 119
$results.Add("TOTAL: $($results.Count) checks; failures: $(($results|Where-Object {$_ -like 'FAIL*'}).Count)")
$results|Set-Content -Encoding UTF8 (Join-Path $dir 'os-mouse-xz-verification.txt')
$results
