param([Parameter(Mandatory)][string]$Executable,[Parameter(Mandatory)][string]$Output,[switch]$ExpectStale)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class StyleNative {
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd,int command);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
}
"@
[void][StyleNative]::SetThreadDpiAwarenessContext([IntPtr]::new(-4))
$binary=(Resolve-Path -LiteralPath $Executable).Path
$outputPath=[IO.Path]::GetFullPath($Output)
if(Test-Path -LiteralPath $outputPath){throw 'Use a fresh native remount acceptance directory.'}
if(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($binary)) -ErrorAction SilentlyContinue){throw 'An existing gallery process owns its preferences.'}
[void][IO.Directory]::CreateDirectory($outputPath)
$preferences=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Slfx77.Multitool.ControlGallery/preferences.json'
$hadPreferences=[IO.File]::Exists($preferences)
$priorPreferences=if($hadPreferences){[IO.File]::ReadAllBytes($preferences)}else{$null}
$checks=[Collections.Generic.List[object]]::new()
$owned=$null
try {
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($preferences))
 [IO.File]::WriteAllText($preferences,'{"version":1,"theme":"dark","language":"en-US"}',[Text.UTF8Encoding]::new($false))
 $owned=Start-Process -FilePath $binary -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $outputPath 'stdout.log') -RedirectStandardError (Join-Path $outputPath 'stderr.log')
 $retainedProcessHandle=$owned.Handle
 function Wait-For([scriptblock]$condition,[string]$failure){
  $limit=[DateTime]::UtcNow.AddSeconds(15)
  do {$owned.Refresh();if($owned.HasExited){throw "Owned gallery exited: $failure"};if(& $condition){return};Start-Sleep -Milliseconds 100}while([DateTime]::UtcNow -lt $limit)
  throw $failure
 }
 Wait-For {$owned.MainWindowHandle -ne 0} 'Owned window absent.'
 $hwnd=$owned.MainWindowHandle
 $window=[System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
 $window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Resize(1250,900)
 function Find-Id([string]$id,$root=$window){
  $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
  foreach($element in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){if(-not $element.Current.IsOffscreen){return $element}}
  return $null
 }
 function Require-Id([string]$id,$root=$window){
  $limit=[DateTime]::UtcNow.AddSeconds(15)
  do{$found=Find-Id $id $root;if($found){return $found};$owned.Refresh();if($owned.HasExited){throw 'Owned gallery exited.'};Start-Sleep -Milliseconds 100}while([DateTime]::UtcNow -lt $limit)
  throw "Visible control absent: $id"
 }
 function Invoke-Id([string]$id,$root=$window){(Require-Id $id $root).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke();Start-Sleep -Milliseconds 180}
 function Select-View([string]$id){(Require-Id $id).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select();Start-Sleep -Milliseconds 200}
 function Check([bool]$passed,[string]$name,$evidence=$null){$checks.Add(@{name=$name;passed=$passed;evidence=$evidence});if(-not $passed){throw $name}}
 function Capture([string]$name){
  & python (Join-Path $PSScriptRoot 'capture-owned-window.py') $hwnd.ToInt64() $owned.Id (Join-Path $outputPath ($name+'.png'))
  if($LASTEXITCODE -ne 0){throw 'Owned screenshot capture failed.'}
 }
 function Focus-Owned($element){
  [void][StyleNative]::ShowWindow($hwnd,9)
  [void][StyleNative]::SetWindowPos($hwnd,[IntPtr]::new(-1),0,0,0,0,0x53)
  [void][StyleNative]::SetForegroundWindow($hwnd)
  $element.SetFocus()
  Wait-For {[uint32]$foregroundProcess=0;[void][StyleNative]::GetWindowThreadProcessId([StyleNative]::GetForegroundWindow(),[ref]$foregroundProcess);$foregroundProcess -eq $owned.Id} 'Foreground ownership unavailable; no input sent.'
 }
 Select-View 'Gallery.Remount'
 $preview=Require-Id 'Gallery.Remount.Playback'
 function Native-State {
  Invoke-Id 'Gallery.Remount.Read'
  $text=(Require-Id 'Gallery.Remount.State').Current.Name
  $value=@{}
  foreach($part in $text.Split(';')){$pair=$part.Trim().Split('=',2);$value[$pair[0]]=$pair[1]}
  return $value
 }
 function Remount-Play {
  $root=Require-Id 'Gallery.Remount.Playback'
  $button=Find-Id 'PlayPauseButtonOnLeft' $root
  if(-not $button){$button=Require-Id 'PlayPauseButton' $root}
  return $button
 }
 function Remount-Toggle {(Remount-Play).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()}
 Wait-For {(Find-Id 'Playback.ElapsedAndDuration' $preview).Current.Name -eq '0:00 / 1:30'} 'Generated remount WAVE not ready.'
 Focus-Owned (Remount-Play)
 $hostIdentity=[string]::Join(',',$preview.GetRuntimeId())
 $buttonIdentity=[string]::Join(',',(Remount-Play).GetRuntimeId())
 $initial=Native-State
 Check ($initial.state -eq 'Paused' -and $initial.loaded -eq 'True') 'Initial loaded native input is paused and ready' $initial
 Invoke-Id 'VolumeMuteButton' $preview
 $volume=Require-Id 'VolumeSlider'
 $volume.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue(27)
 Invoke-Id 'Gallery.Remount.Read'
 # Focusing an outside command dismisses the SDK popup without touching its player.
 (Require-Id 'Gallery.Remount.Read').SetFocus()
 Invoke-Id 'VolumeMuteButton' $preview
 $repeat=if($ExpectStale){1}else{3}
 foreach($cycle in 1..$repeat){
  Remount-Toggle
  Wait-For { $state=Native-State; $state.state -eq 'Playing' -and [double]$state.position -gt 0.4 } 'Manual native Play did not advance.'
  Check ((Remount-Play).Current.Name -eq 'Pause') 'Stock caption follows actual playing state before removal' $cycle
  Invoke-Id 'Gallery.Remount.Remove'
  Wait-For { $state=Native-State; $state.loaded -eq 'False' -and [double]$state.position -eq 0 -and $state.state -eq 'Paused' } 'Actual removal did not unload and stop/reset the native player.'
  $removed=Native-State
  Check ($removed.player -eq $initial.player -and $removed.sourceRetained -eq 'True' -and [double]$removed.volume -eq 0.27) 'Removal retains exact player/source and native volume27' $removed
  Invoke-Id 'Gallery.Remount.Restore'
  Wait-For { $state=Native-State; $state.loaded -eq 'True' } 'Retained content did not remount.'
  Start-Sleep -Milliseconds 450
  $restored=Native-State
  $caption=(Remount-Play).Current.Name
  Check ($restored.state -eq 'Paused' -and [double]$restored.position -eq 0) 'Remount does not resume hidden or retained audio' $restored
  Check ($restored.player -eq $initial.player -and $restored.sourceRetained -eq 'True' -and [double]$restored.volume -eq 0.27) 'Remount preserves player/source/volume identity' $restored
  Check ([string]::Join(',',(Require-Id 'Gallery.Remount.Playback').GetRuntimeId()) -eq $hostIdentity) 'Remount retains the actual preview UIA identity' $hostIdentity
  Check ([string]::Join(',',(Remount-Play).GetRuntimeId()) -eq $buttonIdentity) 'Remount retains the stock Play button UIA identity' $buttonIdentity
  if($ExpectStale){
   Check ($caption -eq 'Pause') 'Baseline reproduces stale Pause caption while native player is Paused at zero' @{caption=$caption;state=$restored}
  }else{
   Check ($caption -eq 'Play') 'Remount refreshes the SDK caption to Play from actual stopped native state' @{caption=$caption;state=$restored}
   Check ((Find-Id 'Playback.ElapsedAndDuration' (Require-Id 'Gallery.Remount.Playback')).Current.Name -eq '0:00 / 1:30') 'Duration and custom native timeline remain intact after remount'
  }
 }
 if(-not $ExpectStale){
  Remount-Toggle
  Wait-For {$state=Native-State;$state.state -eq 'Playing' -and [double]$state.position -gt 0.4} 'Final explicit manual replay did not advance.'
  Check $true 'Final manual replay advances the same native player after repeated remount'
  Invoke-Id 'StopButton' (Require-Id 'Gallery.Remount.Playback')
  Wait-For {$state=Native-State;$state.state -eq 'Paused' -and [double]$state.position -eq 0} 'Explicit native Stop failed after remount.'
  Check $true 'Explicit stock Stop still resets the retained player after remount'
 }
 Capture 'remount'
 $nativeReceipt=@{passed=$true;checks=@($checks);expectStale=[bool]$ExpectStale;processId=$owned.Id;assemblySha256=(Get-FileHash ([IO.Path]::ChangeExtension($binary,'.dll')) -Algorithm SHA256).Hash;sharedSha256=(Get-FileHash (Join-Path ([IO.Path]::GetDirectoryName($binary)) 'Slfx77.Multitool.WinUI.dll') -Algorithm SHA256).Hash;harnessSha256=(Get-FileHash $PSCommandPath -Algorithm SHA256).Hash;scope='Actual TabView removal/readdition of the same native preview and borrowed player/source; actual native state plus retained stock UIA identities.'}

}catch{
 $failure=$_
 @($checks)|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $outputPath 'observations-before-failure.json')
 if($window){try{@($window.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)|ForEach-Object{@{id=$_.Current.AutomationId;name=$_.Current.Name;offscreen=$_.Current.IsOffscreen;type=$_.Current.ControlType.ProgrammaticName}})|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $outputPath 'failure-uia.json');Capture 'failure'}catch{Write-Output $_}}
 throw $failure
}finally{
 if($owned){$owned.Refresh();if(-not $owned.HasExited){[void]$owned.CloseMainWindow();if(-not $owned.WaitForExit(8000)){$owned.Kill();$owned.WaitForExit();$shutdownTimedOut=$true}};Write-Output "Owned gallery process $($owned.Id) closed."}
 if($hadPreferences){[IO.File]::WriteAllBytes($preferences,$priorPreferences)}elseif([IO.File]::Exists($preferences)){[IO.File]::Delete($preferences)}
}
if($nativeReceipt){if($shutdownTimedOut){throw 'Owned gallery failed to complete normal cleanup.'};if($owned.ExitCode -ne 0){throw ('Owned gallery exited with '+$owned.ExitCode)};$nativeReceipt.preferencesRestored=$true;$nativeReceipt.exitCode=$owned.ExitCode;$nativeReceipt|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $outputPath 'receipt.json')}
