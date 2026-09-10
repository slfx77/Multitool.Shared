param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class GalleryNativeWindow {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
'@
$binary = (Resolve-Path -LiteralPath $Executable).Path
$outputPath = [IO.Path]::GetFullPath($Output)
[void][IO.Directory]::CreateDirectory($outputPath)
$checks = [Collections.Generic.List[object]]::new()
$preferences = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Slfx77.Multitool.ControlGallery/preferences.json'
$hadPreferences = [IO.File]::Exists($preferences)
$priorPreferences = if ($hadPreferences) { [IO.File]::ReadAllBytes($preferences) } else { $null }
$owned = Start-Process -FilePath $binary -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput (Join-Path $outputPath 'stdout.log') -RedirectStandardError (Join-Path $outputPath 'stderr.log')
try {
    # Waits only while the exact process launched by this harness remains alive.
    function Wait-For([scriptblock]$Condition, [string]$Failure) {
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        do {
            $owned.Refresh()
            if ($owned.HasExited) { throw "Owned gallery process exited with $($owned.ExitCode): $Failure" }
            if (& $Condition) { return }
            Start-Sleep -Milliseconds 100
        } while ([DateTime]::UtcNow -lt $deadline)
        throw $Failure
    }
    Wait-For { $owned.MainWindowHandle -ne 0 } 'Gallery window absent.'
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($owned.MainWindowHandle)
    [void][GalleryNativeWindow]::ShowWindow($owned.MainWindowHandle, 9)
    [void][GalleryNativeWindow]::SetForegroundWindow($owned.MainWindowHandle)
    # Includes only elements belonging to this process, including its native popup windows.
    function Find-Id([string]$Id) {
        [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.AndCondition]::new(
                [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $owned.Id),
                [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)))
    }
    # Returns whether a retained control is actually presented to the user.
    function Visible($Control) { $null -ne $Control -and -not $Control.Current.IsOffscreen -and $Control.Current.BoundingRectangle.Width -gt 0 }
    # Executes only a scoped UI Automation invoke pattern; no global keyboard or mouse input is used.
    function Invoke-Id([string]$Id) {
        $control = Find-Id $Id
        if ($null -eq $control) { throw "Missing invoke target: $Id" }
        $control.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        Start-Sleep -Milliseconds 150
    }
    # Selects the existing native navigation item without rebuilding destination content.
    function Select-Id([string]$Id) {
        $control = Find-Id $Id
        if ($null -eq $control) { throw "Missing selection target: $Id" }
        $control.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep -Milliseconds 200
    }
    # Selects an invariant language choice through the actual shared settings control.
    function Language([string]$Id) {
        Select-Id 'Navigation.Settings'
        $combo = Find-Id 'Settings.Language'
        Wait-For { $combo.Current.IsEnabled } 'Settings did not finish loading.'
        $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        Wait-For { $null -ne (Find-Id $Id) } 'Language choice absent.'
        Select-Id $Id
        Select-Id 'Gallery.Media'
    }
    # Locates a platform template part under the actual native player, not under the external fallback.
    function Stock([string]$Id) {
        (Find-Id 'Gallery.NativePlayback').FindFirst([System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $Id))
    }
    # Reads normalized progress without depending on the SDK's slider range.
    function Position {
        $range = (Stock 'ProgressSlider').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current
        100 * ($range.Value - $range.Minimum) / ($range.Maximum - $range.Minimum)
    }
    # Sends a seek gesture through the platform's actual slider.
    function Seek([double]$Percentage) {
        $pattern = (Stock 'ProgressSlider').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
        $range = $pattern.Current
        $pattern.SetValue($range.Minimum + ($range.Maximum - $range.Minimum) * $Percentage / 100)
    }
    # Finds the currently visible standard play/pause template button.
    function PlayButton {
        $left = Stock 'PlayPauseButtonOnLeft'
        if (Visible $left) { return $left }
        Stock 'PlayPauseButton'
    }
    # Invokes an actual stock control rather than calling a playback API directly.
    function Invoke-Stock($Control) {
        if ($null -eq $Control) { throw 'Expected native control is absent.' }
        $Control.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        Start-Sleep -Milliseconds 150
    }
    # Records a requirement only after its actual runtime observation succeeds.
    function Check([bool]$Condition, [string]$Name, $Evidence = $null) {
        if (-not $Condition) { throw $Name }
        $checks.Add(@{ name = $Name; passed = $true; evidence = $Evidence })
    }
    Wait-For { Visible (Find-Id 'Gallery.NativePlayback') } 'Actual native media player absent.'
    Language 'Settings.Language.en-US'
    (Find-Id 'Gallery.Media').SetFocus()
    Wait-For {
        [uint32]$foregroundProcess = 0
        [void][GalleryNativeWindow]::GetWindowThreadProcessId([GalleryNativeWindow]::GetForegroundWindow(), [ref]$foregroundProcess)
        $foregroundProcess -eq $owned.Id
    } 'Owned gallery needs foreground focus for native popup validation.'
    Wait-For { (Visible (PlayButton)) -and (Stock 'ProgressSlider').Current.IsEnabled } 'Stock media controls did not open generated WAV.'
    $nativeId = [string]::Join(',', (Find-Id 'Gallery.NativePlayback').GetRuntimeId())
    $playId = [string]::Join(',', (PlayButton).GetRuntimeId())
    Check ((PlayButton).Current.Name.StartsWith('Play')) 'The real WAV source begins with native manual Play.'
    Check ($null -eq (Stock 'CastButton')) 'The SDK transport excludes casting from its actual command tree.'
    $zoom = Find-Id 'ZoomModeCombo'
    if ($null -eq $zoom) { throw 'Shared image zoom selector absent.' }
    $zoomSelection = $zoom.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern)
    $fit = $zoomSelection.Current.GetSelection()[0]
    $fitId = [string]::Join(',', $fit.GetRuntimeId())
    Check ($fit.Current.Name -eq 'Zoom to fit') 'The selected fit caption starts in English without opening its dropdown.'
    Invoke-Stock (PlayButton)
    Wait-For { (Position) -gt 0.5 } 'Actual Windows MediaPlayer clock did not advance.'
    Check ((PlayButton).Current.Name.StartsWith('Pause')) 'Stock playing state exposes Pause.'
    Invoke-Stock (PlayButton)
    $paused = Position
    Start-Sleep -Milliseconds 400
    Check ([Math]::Abs((Position) - $paused) -lt 0.15) 'Stock Pause retains actual WAV source position.' $paused
    Seek 40
    Wait-For { [Math]::Abs((Position) - 40) -lt 1 } 'Stock paused seek did not apply.'
    Check ((PlayButton).Current.Name.StartsWith('Play')) 'Stock seek preserves paused playback.' (Position)
    Invoke-Stock (Stock 'VolumeMuteButton')
    Wait-For { Visible (Find-Id 'VolumeSlider') } 'Stock volume flyout absent.'
    $volume = (Find-Id 'VolumeSlider').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
    $volume.SetValue(35)
    Check ([Math]::Abs($volume.Current.Value - 35) -lt 0.1) 'Stock volume flyout accepts a real native volume gesture.'
    Select-Id 'Navigation.Settings'
    Check (-not (Visible (Find-Id 'VolumeSlider'))) 'Leaving Media closes its stock volume popup.'
    Select-Id 'Gallery.Media'
    Wait-For { (Position) -lt 0.15 -and (PlayButton).Current.Name.StartsWith('Play') } 'Leaving Media did not stop and reset the native player.'
    Start-Sleep -Milliseconds 500
    Check ((Position) -lt 0.15 -and (PlayButton).Current.Name.StartsWith('Play')) 'Returning to the retained Media pane requires explicit Play.'
    Invoke-Stock (Stock 'VolumeMuteButton')
    Wait-For { Visible (Find-Id 'VolumeSlider') } 'Volume popup did not reopen after navigation.'
    $retainedVolume = (Find-Id 'VolumeSlider').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current.Value
    Check ([Math]::Abs($retainedVolume - 35) -lt 0.1) 'Pane departure retains the actual volume setting.' $retainedVolume
    Select-Id 'Navigation.Settings'
    Select-Id 'Gallery.Media'
    Invoke-Stock (PlayButton)
    Wait-For { (Position) -gt 0.5 } 'Explicit native replay did not advance from the beginning.'
    $beforeLanguage = Position
    $beforeNativeCaption = (PlayButton).Current.Name
    $languageFixture = Find-Id 'Gallery.NativeFixture'
    $languageFixture.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-Id 'Gallery.InPaneLanguage'
    $languageFixture.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    Start-Sleep -Milliseconds 250
    $nativeLanguageProbe = @{ before = $beforeNativeCaption; after = (PlayButton).Current.Name; requested = 'qps-ploc' }
    Check ((Position) -gt $beforeLanguage -and (PlayButton).Current.Name.StartsWith('Pause')) 'Changing display language within Media preserves advancing real WAV playback.' @{ before = $beforeLanguage; after = (Position) }
    Check ([string]::Join(',', (Find-Id 'Gallery.NativePlayback').GetRuntimeId()) -eq $nativeId) 'Language changes retain the same native MediaPlayerElement.'
    Check ([string]::Join(',', (PlayButton).GetRuntimeId()) -eq $playId) 'Language changes retain the same stock transport control.'
    $localizedFit = $zoomSelection.Current.GetSelection()[0]
    Check ($localizedFit.Current.Name.StartsWith('[Zoom to fit')) 'The selected image-fit caption refreshes without changing selection.'
    Check ([string]::Join(',', $localizedFit.GetRuntimeId()) -eq $fitId) 'Image localization retains the selected item instance.'
    $zoom.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Start-Sleep -Milliseconds 150
    $zoomItems = $zoom.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::ListItem))
    Check (@($zoomItems | Where-Object { $_.Current.Name.StartsWith('[Zoom to fit') }).Count -eq 1) 'Previously unopened fit option is localized on first opening.'
    Check (@($zoomItems | Where-Object { $_.Current.Name -eq '100%' }).Count -eq 1) 'The numeric actual-size option remains invariant.'
    $zoom.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    $capture = Join-Path $PSScriptRoot 'capture-owned-window.py'
    & python $capture $owned.MainWindowHandle.ToInt64() $owned.Id (Join-Path $outputPath 'gallery-pseudo.png')
    if ($LASTEXITCODE -ne 0) { throw 'Owned gallery capture failed.' }
    Invoke-Stock (Stock 'StopButton')
    Wait-For { (Position) -lt 0.15 } 'Stock Stop did not reset actual WAV position.'
    Check ((PlayButton).Current.Name.StartsWith('Play')) 'The stock Stop control resets the real player.'
    Invoke-Stock (Stock 'VolumeMuteButton')
    Wait-For { Visible (Find-Id 'VolumeSlider') } 'Stock volume popup did not open before source replacement.'
    Invoke-Id 'Gallery.ReplaceNativeSource'
    Wait-For { (Stock 'ProgressSlider').Current.IsEnabled } 'Replacement WAV did not open.'
    Check ((Position) -lt 0.15 -and (PlayButton).Current.Name.StartsWith('Play')) 'Source replacement binds a fresh stopped native player.'
    Check (-not (Visible (Find-Id 'VolumeSlider'))) 'Source replacement dismisses the retired source volume popup.'
    Check ([string]::Join(',', (Find-Id 'Gallery.NativePlayback').GetRuntimeId()) -eq $nativeId) 'Native source replacement retains its stock view.'
    Check ($null -eq (Stock 'CastButton')) 'Replacing the native source does not restore casting.'
    $languageFixture.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-Id 'Gallery.InPaneLanguage'
    $languageFixture.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    Start-Sleep -Milliseconds 250
    Check ($zoomSelection.Current.GetSelection()[0].Current.Name -eq 'Zoom to fit') 'The same selected image-fit item immediately returns to English.'
    $zoom.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $actualSize = $zoom.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, '100%'))
    $actualSize.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 200
    $actualId = [string]::Join(',', $zoomSelection.Current.GetSelection()[0].GetRuntimeId())
    & python $capture $owned.MainWindowHandle.ToInt64() $owned.Id (Join-Path $outputPath 'gallery-image-actual.png')
    if ($LASTEXITCODE -ne 0) { throw 'Owned actual-size image capture failed.' }
    Invoke-Stock (PlayButton)
    Wait-For { (Position) -gt 0.5 } 'Replacement native source did not start.'
    $beforeResize = Position
    $window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Resize(600, 800)
    Start-Sleep -Milliseconds 400
    Check ((Visible (Stock 'ProgressSlider')) -and (Stock 'ProgressSlider').Current.IsEnabled) 'Compact native audio retains an accessible seek control.'
    Check (Visible (Stock 'VolumeMuteButton')) 'Compact native audio retains access to the stock volume flyout.'
    Check ($null -eq (Stock 'CastButton')) 'Native responsive layout does not restore casting.'
    Check ((Position) -ge $beforeResize) 'Resizing retains the advancing native source.'
    Check ($zoomSelection.Current.GetSelection()[0].Current.Name -eq '100%' -and [string]::Join(',', $zoomSelection.Current.GetSelection()[0].GetRuntimeId()) -eq $actualId) 'Narrowing the window retains actual-size zoom and its selected item.'
    $nativeBounds = (Find-Id 'Gallery.NativePlayback').Current.BoundingRectangle
    $compactEvidence = @{ nativeWidth = $nativeBounds.Width; windowWidth = $window.Current.BoundingRectangle.Width; imageZoom = '100%' }
    & python $capture $owned.MainWindowHandle.ToInt64() $owned.Id (Join-Path $outputPath 'gallery-compact.png')
    if ($LASTEXITCODE -ne 0) { throw 'Owned compact gallery capture failed.' }
    $window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Resize(1100, 850)
    Start-Sleep -Milliseconds 200
    Invoke-Stock (Stock 'StopButton')
    Invoke-Id 'Gallery.TitleAction'
    Check ((Find-Id 'Gallery.TitleAction').Current.Name -eq 'Action 1') 'Native titlebar retains a usable action control.'
    Invoke-Id 'Gallery.ToggleTitleAction'
    Check (Visible (Find-Id 'Gallery.OptionalTitleAction')) 'Native titlebar presents a dynamically shown sibling action.'
    Invoke-Id 'Gallery.OptionalTitleAction'
    Check ((Find-Id 'Gallery.TitleAction').Current.Name -eq 'Action 2') 'Dynamically shown title action remains interactive.'
    Invoke-Id 'Gallery.ToggleTitleAction'
    Check (-not (Visible (Find-Id 'Gallery.OptionalTitleAction'))) 'Native titlebar removes the hidden sibling from the visible layout.'
    & python $capture $owned.MainWindowHandle.ToInt64() $owned.Id (Join-Path $outputPath 'gallery-english.png')
    if ($LASTEXITCODE -ne 0) { throw 'Owned English gallery capture failed.' }
    $fixture = Find-Id 'Gallery.NativeFixture'
    $fixture.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-Stock (PlayButton)
    Wait-For { (Position) -gt 0.5 } 'Native source did not resume before template check.'
    $beforeRetemplate = Position
    $beforeRetemplateId = [string]::Join(',', (PlayButton).GetRuntimeId())
    Invoke-Stock (Stock 'VolumeMuteButton')
    Wait-For { Visible (Find-Id 'VolumeSlider') } 'Stock volume popup did not open before template replacement.'
    Invoke-Id 'Gallery.RetemplateNative'
    Wait-For { (Visible (PlayButton)) -and (Stock 'ProgressSlider').Current.IsEnabled } 'Reapplied native template did not attach to its existing player.'
    Check ($null -eq (Stock 'CastButton')) 'Reapplying the SDK template removes its new casting part.'
    Check (-not (Visible (Find-Id 'VolumeSlider'))) 'Reapplying the SDK template dismisses the former template volume popup.'
    Check ([string]::Join(',', (PlayButton).GetRuntimeId()) -ne $beforeRetemplateId) 'The template check creates a new stock button instance.'
    Check ((Position) -gt $beforeRetemplate -and (PlayButton).Current.Name.StartsWith('Pause')) 'Reapplying the SDK template retains advancing native playback.'
    Invoke-Id 'Gallery.NarrowNative'
    Start-Sleep -Milliseconds 300
    $narrowBounds = (Find-Id 'Gallery.NativePlayback').Current.BoundingRectangle
    $seekBounds = (Stock 'ProgressSlider').Current.BoundingRectangle
    $volumeBounds = (Stock 'VolumeMuteButton').Current.BoundingRectangle
    Check ([Math]::Abs($narrowBounds.Width - 320) -lt 1) 'The narrow fixture measures an actual 320-pixel audio strip.'
    Check ([Math]::Abs($narrowBounds.Height - 72) -lt 1) 'Audio height includes the whole stock compact panel and its margins.'
    Check ((Visible (Stock 'ProgressSlider')) -and (Stock 'ProgressSlider').Current.IsEnabled -and $seekBounds.Left -ge $narrowBounds.Left -and $seekBounds.Right -le $narrowBounds.Right) 'The minimum-width stock seek control stays inside the rounded audio surface.'
    Check ((Visible (Stock 'VolumeMuteButton')) -and $volumeBounds.Left -ge $narrowBounds.Left -and $volumeBounds.Right -le $narrowBounds.Right) 'The minimum-width stock volume action stays inside the rounded audio surface.'
    Seek 60
    Wait-For { (Position) -ge 60 -and (Position) -lt 63 } 'The minimum-width stock slider did not apply seeking.'
    Check $true 'The minimum-width stock slider performs an actual seek.'
    $bounds = $window.Current.BoundingRectangle
    $narrowEvidence = @{ native = @{ x = $narrowBounds.X; y = $narrowBounds.Y; width = $narrowBounds.Width; height = $narrowBounds.Height }; window = @{ x = $bounds.X; y = $bounds.Y; width = $bounds.Width; height = $bounds.Height } }
    & python $capture $owned.MainWindowHandle.ToInt64() $owned.Id (Join-Path $outputPath 'gallery-audio-minimum.png')
    if ($LASTEXITCODE -ne 0) { throw 'Owned minimum audio capture failed.' }
    Invoke-Stock (Stock 'StopButton')
    Invoke-Id 'Gallery.LateNativePlay'
    Select-Id 'Navigation.Settings'
    Start-Sleep -Milliseconds 1200
    Select-Id 'Gallery.Media'
    Wait-For { (Position) -lt 0.15 -and (PlayButton).Current.Name.StartsWith('Play') } 'A late backend start continued after pane departure.'
    Start-Sleep -Milliseconds 400
    Check ((Position) -lt 0.15 -and (PlayButton).Current.Name.StartsWith('Play')) 'A delayed native backend Play while hidden is stopped and reset before returning.'
    $fixture.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    $external = Find-Id 'Gallery.ExternalBackend'
    $external.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Wait-For { $null -ne (Find-Id 'Gallery.ExternalPlayback.PlayPause') } 'External fallback transport was not mounted.'
    $externalPosition = (Find-Id 'Gallery.ExternalPlayback.Position').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
    Invoke-Id 'Gallery.ExternalPlayback.PlayPause'
    Wait-For { $externalPosition.Current.Value -gt 0 } 'External fallback clock did not advance.'
    $externalPosition.SetValue(400)
    Select-Id 'Navigation.Settings'
    Select-Id 'Gallery.Media'
    Wait-For { $externalPosition.Current.Value -eq 0 } 'Leaving Media did not stop the external backend.'
    Start-Sleep -Milliseconds 400
    Check ($externalPosition.Current.Value -eq 0 -and (Find-Id 'Gallery.ExternalPlayback.PlayPause').Current.Name -eq 'Play') 'External fallback stops and resets on pane departure without automatic replay.'
    Invoke-Id 'Gallery.ExternalPlayback.PlayPause'
    Wait-For { $externalPosition.Current.Value -gt 0 } 'External fallback could not play after returning.'
    Check $true 'External fallback remains available for explicit replay after returning.'
    Invoke-Id 'Gallery.ExternalPlayback.Stop'
    @{
        passed = $true; processId = $owned.Id; checks = @($checks); source = 'generated silent PCM WAV'; stockControls = $true; nativeLanguageProbe = $nativeLanguageProbe; compact = $compactEvidence; narrow = $narrowEvidence
        executableSha256 = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
        managedSha256 = (Get-FileHash -LiteralPath ([IO.Path]::ChangeExtension($binary, '.dll')) -Algorithm SHA256).Hash
        helperSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash
    } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $outputPath 'receipt.json') -Encoding utf8
    Write-Output "$($checks.Count) native gallery checks passed."
}
catch {
    $failure = $_
    if ($window) {
        @($window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object {
            @{ id = $_.Current.AutomationId; name = $_.Current.Name; type = $_.Current.ControlType.ProgrammaticName; offscreen = $_.Current.IsOffscreen }
        }) | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $outputPath 'failure-uia.json') -Encoding utf8
    }
    @{ passed = $false; error = $failure.ToString(); checks = @($checks) } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $outputPath 'failure.json') -Encoding utf8
    throw $failure
}
finally {
    $owned.Refresh()
    if (-not $owned.HasExited) {
        [void]$owned.CloseMainWindow()
        if (-not $owned.WaitForExit(5000)) { Stop-Process -Id $owned.Id }
    }
    if ($hadPreferences) { [IO.File]::WriteAllBytes($preferences, $priorPreferences) }
    elseif ([IO.File]::Exists($preferences)) { Remove-Item -LiteralPath $preferences }
}
