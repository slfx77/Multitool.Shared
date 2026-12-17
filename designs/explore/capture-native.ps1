# Captures the native Explore review using *two* running Control Gallery windows.
# Maps stays behind the foreground gallery so Desktop Acrylic samples real app content.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Executable,
    [Parameter(Mandatory)][string]$ArtworkRoot,
    [Parameter(Mandatory)][string]$Output,
    [ValidateSet('853','1280','2560')][int[]]$Widths = @(1280),
    [ValidateSet('applications','settings','actors','actors-output','actors-inventory','records','record-scripts','record-links','travels-saves','travels-maps','layouts','dialogue','dialogue-sources','unused','unused-scope','maps','map-filters','map-catalog','oregon','genius','employee','nightmare','lights','mesh','assets','assets-audio','assets-pixels','export','export-plans','unpack','setup','nmt-files','nmt-mesh','nmt-surfaces','nmt-rigs','nmt-overview','nmt-layouts','nmt-scripts','awe-scripts','awe-meshes','awe-sounds','awe-archive-data','awe-archive-dialogue','awe-folder-overview','awe-folder-reports','awe-folder-dialogue','awe-actors-ase','awe-actors-grn','oregon-assets','oregon-catalog','guidebook','bmt-overview','bmt-coverage','bmt-diagnostics','bmt-reports','reports',
        'bmt-views','bmt-archive','bmt-models','bmt-repack','bmt-ddx','bmt-dmp','bmt-batch','nmt-archive','nmt-hash','awe-textures','awe-files','awe-recovery','bmt-file-overview','bmt-file-reports','nmt-levels','nmt-worldzone','nmt-gbc','nmt-gba-render','nmt-records','oregon-records','awe-archive-overview','record-terminals')]
    [string[]]$Screens = @('actors','records','layouts','dialogue','unused','maps','mesh','assets','export'),
    [ValidateRange(0,10000)][int]$ArchiveCount = 0,
    [switch]$IncludeOverlap
)
$ErrorActionPreference = 'Stop'
$binary = (Resolve-Path -LiteralPath $Executable).Path
$artwork = (Resolve-Path -LiteralPath $ArtworkRoot).Path
if (!(Test-Path -LiteralPath (Join-Path $artwork 'boards/revised/img/mojave-640.png'))) {
    throw 'The private review artwork is required for the Maps backdrop.'
}
$directory = [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($Output)).FullName
Add-Type -AssemblyName System.Windows.Forms,System.Drawing,UIAutomationClient,UIAutomationTypes
if (!('ExploreCapture' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ExploreCapture {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Rect rect, int size);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr order, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(long point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int command);
    public static uint Owner(IntPtr h) { uint id; GetWindowThreadProcessId(h, out id); return id; }
    public static IntPtr RootAt(int x, int y) { return GetAncestor(WindowFromPoint(((long)y << 32) | (uint)x), 2); }
    public static string Reason;
    public static IntPtr Obstruction(Rect r, IntPtr front, IntPtr behind) {
        Reason = "inactive";
        var active = GetForegroundWindow();
        if (active != front && !(active == behind && Owner(behind) == Owner(front))) return active == IntPtr.Zero ? new IntPtr(-1) : active;
        for (int y = r.Top + 2; y < r.Bottom; y += 16)
            for (int x = r.Left + 2; x < r.Right; x += 16) {
                var h = GetAncestor(WindowFromPoint(((long)y << 32) | (uint)x), 2);
                if (h != front && h != behind) { Reason = "point " + x + "," + y; return h == IntPtr.Zero ? new IntPtr(-1) : h; }
            }
        return IntPtr.Zero;
    }
}
'@
}
$owned = [Collections.Generic.List[Diagnostics.Process]]::new()
$automationId = [System.Windows.Automation.AutomationElement]::AutomationIdProperty
$accessibleName = [System.Windows.Automation.AutomationElement]::NameProperty

function Start-ReviewGallery {
    $app = Start-Process -FilePath $binary -WorkingDirectory (Split-Path $binary) -PassThru -WindowStyle Hidden
    $owned.Add($app)
    $deadline = [DateTime]::UtcNow.AddSeconds(35)
    do {
        Start-Sleep -Milliseconds 150
        $app.Refresh()
        if ($app.HasExited) { throw "Control Gallery exited with code $($app.ExitCode)" }
        if ($app.MainWindowHandle -ne 0) { return $app.MainWindowHandle }
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'Control Gallery did not create a window.'
}

function Set-ReviewFrame($Handle, $X, $Y, $Width, $Height) {
    if (![ExploreCapture]::SetWindowPos($Handle, [IntPtr]::new(-1), $X, $Y, $Width, $Height, 0x40)) {
        throw 'Could not position the gallery.'
    }
    [void][ExploreCapture]::SetForegroundWindow($Handle)
    Start-Sleep -Milliseconds 450
    $frame = [ExploreCapture+Rect]::new()
    # DWM visible bounds exclude Windows' invisible resize margins.
    if ([ExploreCapture]::DwmGetWindowAttribute($Handle, 9, [ref]$frame, 16) -ne 0 -or
        $frame.Left -lt $X -or $frame.Top -lt $Y -or $frame.Right -gt ($X + $Width) -or
        $frame.Bottom -gt ($Y + $Height) -or $frame.Right -le $frame.Left -or $frame.Bottom -le $frame.Top) {
        throw 'Unexpected gallery bounds.'
    }
    return $frame
}

function Get-ReviewControl($Root, $Value, $Property = $automationId) {
    $condition = [System.Windows.Automation.PropertyCondition]::new($Property, $Value)
    $deadline = [DateTime]::UtcNow.AddSeconds(8)
    do {
        $item = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($item) { return $item }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Missing gallery control: $Value"
}

function Invoke-ReviewControl($Root, $Value, $Property = $automationId) {
    $item = Get-ReviewControl $Root $Value $Property
    $pattern = $null
    if ($item.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pattern)) {
        $pattern.Select()
    } elseif ($item.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pattern)) {
        $pattern.Invoke()
    } elseif ($item.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$pattern)) {
        $pattern.Toggle()
    } else {
        throw "Cannot invoke gallery control: $Value"
    }
    Start-Sleep -Milliseconds 420
}

function Select-ReviewTableRow($Root, $Table, $Name) {
    $cell = Get-ReviewControl (Get-ReviewControl $Root $Table) $Name $accessibleName
    $selection = $null
    while ($cell -and !$cell.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$selection)) {
        $cell = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($cell)
    }
    if (!$cell) { throw "Could not select $Name in $Table." }
    $selection.Select()
}

function Get-ReviewRow($Root, $Name) {
    $cell = Get-ReviewControl $Root $Name $accessibleName
    while ($cell -and $cell.Current.ControlType -notin @([System.Windows.Automation.ControlType]::TreeItem, [System.Windows.Automation.ControlType]::ListItem)) {
        $cell = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($cell)
    }
    if (!$cell) { throw "Missing row for $Name" }
    return $cell
}

function Test-ReviewNeversoftRecordLinks($Root) {
    $toolbar = Get-ReviewControl $Root 'Records.Search'
    $search = (Get-ReviewControl $toolbar 'Browser.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    foreach ($case in @(
        @{ Row = 'The Hangar'; File = 'skhan_t.trg' },
        @{ Row = 'The Hangar'; File = 'skhan.psx' },
        @{ Row = 'Bob Burnquist'; File = 's2face1.bmp' }
    )) {
        $search.SetValue($case.Row)
        Select-ReviewTableRow $Root 'Records.Browse' $case.Row
        Invoke-ReviewControl (Get-ReviewControl $Root 'Records.Details') $case.File $accessibleName
        $null = Wait-ReviewStatus $Root 'Nmt.Files.SelectedName' $case.File
        Invoke-ReviewControl $Root 'Explore.data'
        $link = Get-ReviewControl (Get-ReviewControl $Root 'Records.Details') $case.File $accessibleName
        if ($link.Current.IsOffscreen) { throw "Returning to Data lost the $($case.Row) record." }
    }
    $search.SetValue('')
}

function Expand-ReviewBranch($Root, $Name) {
    $row = Get-ReviewRow $Root $Name
    $expander = $row.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    if ($expander.Current.ExpandCollapseState -ne 'Expanded') { $expander.Expand() }
    Start-Sleep -Milliseconds 250
    return $row
}

function Select-MenuOption($Root, $Id, $Name) {
    $picker = Get-ReviewControl $Root $Id
    $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    # Restrict the search to selectable rows to exclude the PC source badge.
    $condition = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($accessibleName, $Name),
        [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem))
    $deadline = [DateTime]::UtcNow.AddSeconds(8)
    do {
        $option = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($option) {
            $option.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
            Start-Sleep -Milliseconds 420
            return
        }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Missing $Name in $Id"
}

function Select-ReviewApplication($Root, $Name) {
    $picker = Get-ReviewControl $Root 'Gallery.Application'
    $selection = $picker.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern)
    if ($selection.GetSelection().Current.Name -contains $Name) { return }
    $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root $Name $accessibleName
    if ($selection.GetSelection().Current.Name -notcontains $Name) { throw "Could not select $Name" }
}

function Restore-ReviewOregonModule($Root, $ArtworkRoot) {
    # Open file now presents a menu. Pick the original DLL before the next tab or width.
    $catalog = Get-Content -LiteralPath (Join-Path $ArtworkRoot 'demo/models/oregon-catalog.json') -Raw | ConvertFrom-Json
    Invoke-ReviewControl $Root 'Catalog.OpenFile'
    Invoke-ReviewControl $Root $catalog.file $accessibleName
    $null = Get-ReviewControl $Root '19 visible · 0 checked · 19 of 521 source assets sampled' $accessibleName
}

function Test-ReviewApplications($Root, $Width, $Frame, $Gallery, $Behind) {
    # Use the common rail and its application picker. Direct sample IDs would bypass this routing.
    Invoke-ReviewControl $Root 'Explore.data'
    foreach ($app in @(
        @{ Name='Neversoft Multitool'; Key='neversoft'; Data='NMT.Data.OpenFolder'; Assets='Nmt.Files.Refresh' },
        @{ Name='AWE Multitool'; Key='awe'; Data='AweScripts.OpenFolder'; Assets='Awe.Cabinet.Source' },
        @{ Name='Oregon Trail Viewer'; Key='oregon'; Data='Catalog.OpenFile'; Assets='Oregon.Assets.File' }
    )) {
        Select-ReviewApplication $Root $app.Name
        $null = Get-ReviewControl $Root $app.Data
        Save-ReviewFrame "application-$($app.Key)-data-$Width" $Frame $Gallery $Behind
        Invoke-ReviewControl $Root 'Explore.assets'
        $null = Get-ReviewControl $Root $app.Assets
        Save-ReviewFrame "application-$($app.Key)-assets-$Width" $Frame $Gallery $Behind
        Invoke-ReviewControl $Root 'Explore.data'
        $null = Get-ReviewControl $Root $app.Data
    }
    Select-ReviewApplication $Root 'Document Multitool'
    $null = Get-ReviewControl $Root 'Documents.Files.Search'
    $null = Get-ReviewControl $Root 'Documents.Viewer.Next'
    Save-ReviewFrame "application-document-files-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Gallery.Link.document-wiki'
    $null = Get-ReviewControl $Root 'Documents.Wiki.Title'
    Save-ReviewFrame "application-document-wiki-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Gallery.Link.document-files'
    $null = Get-ReviewControl $Root 'Documents.Files.Search'
    Select-ReviewApplication $Root 'Bethesda Multitool'
    $null = Get-ReviewControl $Root 'Data.Tab.Actors'
    Test-ExploreSource $Root
}

function Test-ReviewSettings($Root, $Width, $Frame, $Gallery, $Behind) {
    Invoke-ReviewControl $Root 'Navigation.Settings'
    $valuePattern = [System.Windows.Automation.ValuePattern]::Pattern
    $rangePattern = [System.Windows.Automation.RangeValuePattern]::Pattern
    $color = 'Gallery.Background.Hex'
    $volume = 'Gallery.Audio.Volume'
    $blender = 'Gallery.Tools.Blender'
    $midi = @($volume, 'Gallery.Tools.SoundFont', 'Gallery.Tools.FluidSynth')
    $profileControls = @($color, $blender) + $midi
    foreach ($app in @(
        @{ Name='Bethesda Multitool'; Key='bethesda'; Visible=@($color, $blender) },
        @{ Name='Neversoft Multitool'; Key='neversoft'; Visible=@($blender) + $midi },
        @{ Name='AWE Multitool'; Key='awe'; Visible=@($blender) },
        @{ Name='Oregon Trail Viewer'; Key='oregon'; Visible=@() }
    )) {
        Select-ReviewApplication $Root $app.Name
        $null = Get-ReviewControl $Root 'Gallery.Tools.FFmpeg'
        foreach ($id in $profileControls) {
            if ($id -in $app.Visible) {
                $null = Get-ReviewControl $Root $id
            } else {
                $match = [System.Windows.Automation.PropertyCondition]::new($automationId, $id)
                if ($Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $match)) {
                    throw "Unexpected $id on $($app.Name) Settings"
                }
            }
        }
        Save-ReviewFrame "settings-$($app.Key)-$Width" $Frame $Gallery $Behind
        if ($app.Key -eq 'bethesda') {
            $hex = Get-ReviewControl $Root $color
            $hex.SetFocus()
            $hex.GetCurrentPattern($valuePattern).SetValue('234567')
            (Get-ReviewControl $Root 'Gallery.Application').SetFocus()
        } elseif ($app.Key -eq 'neversoft') {
            (Get-ReviewControl $Root $volume).GetCurrentPattern($rangePattern).SetValue(43)
        }
    }
    Select-ReviewApplication $Root 'Document Multitool'
    $null = Get-ReviewControl $Root 'Documents.Settings.DefaultOrigin'
    foreach ($id in ($profileControls + 'Gallery.Tools.FFmpeg')) {
        $match = [System.Windows.Automation.PropertyCondition]::new($automationId, $id)
        if ($Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $match)) {
            throw "Unexpected $id on Document Settings"
        }
    }
    Save-ReviewFrame "settings-document-$Width" $Frame $Gallery $Behind
    Select-ReviewApplication $Root 'Neversoft Multitool'
    $slider = (Get-ReviewControl $Root $volume).GetCurrentPattern($rangePattern)
    if ($slider.Current.Value -ne 43) { throw 'Lost Neversoft volume when switching applications' }
    $slider.SetValue(75)
    Select-ReviewApplication $Root 'Bethesda Multitool'
    $field = (Get-ReviewControl $Root $color).GetCurrentPattern($valuePattern)
    if ($field.Current.Value -ne '#234567') { throw 'Lost Bethesda viewer color when switching applications' }
    Invoke-ReviewControl $Root 'Gallery.Background.Default'
    if ($field.Current.Value -ne '#1A1A2E') { throw 'Viewer background did not reset' }
    Invoke-ReviewControl $Root 'Explore.data'
    $null = Get-ReviewControl $Root 'Data.Tab.Actors'
    Test-ExploreSource $Root
}

function Test-RawViewLayout($Root) {
    $region = (Get-ReviewControl $Root 'BethesdaFile.Regions').Current.BoundingRectangle
    $initial = (Get-ReviewControl $Root 'BethesdaFile.Hex.Offset').Current.BoundingRectangle
    $options = (Get-ReviewControl $Root 'BethesdaFile.Hex.ViewOptions').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if ($options.Current.ToggleState -ne 'Off') { throw 'View should start collapsed.' }
    Invoke-ReviewControl $Root 'BethesdaFile.Hex.ViewOptions'
    $view = (Get-ReviewControl $Root 'BethesdaFile.Hex.View').Current.BoundingRectangle
    $address = (Get-ReviewControl $Root 'BethesdaFile.Hex.Offset').Current.BoundingRectangle
    if ($region.IsEmpty -or $view.IsEmpty -or $address.IsEmpty -or
        [Math]::Abs($region.Left - $view.Left) -gt 1 -or [Math]::Abs($view.Left - $address.Left) -gt 1 -or
        [Math]::Abs($initial.Top - $address.Top) -gt 1 -or
        $region.Bottom -gt $address.Top -or $address.Bottom -gt $view.Top) {
        throw 'Expected separate, left-aligned Region, Byte offset and View rows with stable navigation.'
    }

    $zoom = Get-ReviewControl $Root 'BethesdaFile.Hex.MinimapZoom'
    $bounds = $zoom.Current.BoundingRectangle
    $strip = (Get-ReviewControl $Root 'BethesdaFile.Hex.Minimap').Current.BoundingRectangle
    $status = (Get-ReviewControl $Root 'BethesdaFile.Hex.Range').Current.BoundingRectangle
    if ($bounds.IsEmpty -or $strip.IsEmpty -or $status.IsEmpty -or $bounds.Bottom -gt $strip.Top + 1 -or
        $strip.Bottom -gt $status.Top + 1 -or $bounds.Left -ge $strip.Left) {
        throw 'Expected zoom above the byte area and the minimap to end before the status line.'
    }

    $range = $zoom.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
    $initial = $range.Current.Value
    try {
        foreach ($factor in @(10, 1)) {
            $range.SetValue($factor)
            if ($range.Current.Value -ne $factor) { throw "Minimap did not zoom to $factor." }
            $null = Wait-ReviewStatus $Root 'BethesdaFile.Hex.Range' '*3410*'
        }
    } finally {
        $range.SetValue($initial)
    }
}

function Test-ExploreSource($Root) {
    $game = (Get-ReviewControl $Root 'Explore.DetectedGame').Current.BoundingRectangle
    $platform = (Get-ReviewControl $Root 'Explore.DetectedPlatform').Current
    $label = (Get-ReviewControl $Root 'Explore.SourceLabel').Current.BoundingRectangle
    $detected = (Get-ReviewControl $Root 'Explore.DetectedLabel').Current.BoundingRectangle
    if ([Math]::Abs($label.Left - $detected.Left) -gt 1 -or $platform.Name -ne 'PC' -or
        $platform.BoundingRectangle.Left -le $game.Right -or $platform.BoundingRectangle.Top -ge $game.Bottom) {
        throw 'Expected aligned source labels and a platform badge following the game.'
    }
    $path = (Get-ReviewControl $Root 'Explore.SourcePath').Current.BoundingRectangle
    $file = (Get-ReviewControl $Root 'Explore.OpenFile').Current.BoundingRectangle
    $folder = (Get-ReviewControl $Root 'Explore.OpenFolder').Current.BoundingRectangle
    if ($path.Width -le 0 -or $game.Top -lt $path.Bottom -or [Math]::Abs($game.Left - $path.Left) -gt 1 -or $file.Left -lt $path.Right -or
        $file.Width -le 0 -or $folder.Width -le 0 -or $folder.Left -lt $file.Right) {
        throw 'Expected the game aligned below a visible path with separate file and folder commands.'
    }
}

function Set-ReviewPixelSwitch($Root, $Control, [bool]$Checked) {
    $box = Get-ReviewControl $Root $Control
    $toggle = $box.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if (($toggle.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) -eq $Checked) {
        throw "Unexpected starting state for $Control"
    }
    $box.SetFocus()
    [Windows.Forms.SendKeys]::SendWait(' ')
    Start-Sleep -Milliseconds 420
    if (($toggle.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) -ne $Checked) {
        throw "Could not change $Control"
    }
}

function Wait-ReviewReport($Root) {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        $find = Get-ReviewControl $Root 'Reports.Find'
        if ($find.Current.IsEnabled) { break }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    if (!$find.Current.IsEnabled) { throw 'The selected report never became searchable.' }
    $table = Get-ReviewControl $Root 'Reports.Table'
    if ($table.Current.IsOffscreen) { throw 'The selected report list is hidden.' }
}

function Wait-ReviewStatus($Root, $Control, $Expected) {
    $deadline = [DateTime]::UtcNow.AddSeconds(35)
    do {
        $actual = (Get-ReviewControl $Root $Control).Current.Name
        if ($actual -like $Expected) { return $actual }
        Start-Sleep -Milliseconds 180
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Expected $Expected, observed $actual"
}

function Select-ActorOutputChoice($Root, $Window, $Field, [int]$Index) {
    $combo = Get-ReviewControl $Root "Actors.Output.$Field"
    $combo.SetFocus()
    Start-Sleep -Milliseconds 200
    if ([ExploreCapture]::GetForegroundWindow() -ne $Window -or !$combo.Current.HasKeyboardFocus) {
        throw "Expected keyboard focus on the actor $Field selector."
    }
    [Windows.Forms.SendKeys]::SendWait('%{DOWN}{HOME}' + ('{DOWN}' * $Index) + '{ENTER}')
    Start-Sleep -Milliseconds 300
}

function Test-ActorInventory($Root, $Width, $Frame, $Window, $Backdrop) {
    Invoke-ReviewControl $Root 'Actors.Inventory'
    $null = Wait-ReviewStatus $Root 'Actors.Inventory.Status' 'Authored * 6 stacks'
    $value = [System.Windows.Automation.ValuePattern]::Pattern
    $level = (Get-ReviewControl $Root 'Actors.Inventory.Level').GetCurrentPattern($value)
    $seed = (Get-ReviewControl $Root 'Actors.Inventory.Seed').GetCurrentPattern($value)
    $level.SetValue("12")
    $seed.SetValue("0")
    Invoke-ReviewControl $Root 'Actors.Inventory.Generate'
    $null = Wait-ReviewStatus $Root 'Actors.Inventory.Status' 'Preview * Level 12 * Seed 0 * 6 stacks'
    (Get-ReviewControl $Root 'Browser.Search').SetFocus()
    Save-ReviewFrame "actors-inventory-$Width" $Frame $Window $Backdrop
    Invoke-ReviewControl $Root 'Actors.Inventory.Item.000CCEBF'
    $null = Get-ReviewControl $Root 'Open actor inventory' $accessibleName
    Invoke-ReviewControl $Root 'Open actor inventory' $accessibleName
    $null = Wait-ReviewStatus $Root 'Actors.Inventory.Status' 'Preview * Level 12 * Seed 0 * 6 stacks'
    Invoke-ReviewControl $Root 'Actors.Inventory.Authored'
    $null = Wait-ReviewStatus $Root 'Actors.Inventory.Status' 'Authored * 6 stacks'
    $level = (Get-ReviewControl $Root 'Actors.Inventory.Level').GetCurrentPattern($value)
    $seed = (Get-ReviewControl $Root 'Actors.Inventory.Seed').GetCurrentPattern($value)
    $level.SetValue("")
    $seed.SetValue("1")
    Invoke-ReviewControl $Root 'Display' $accessibleName
}

function Test-ActorOutputPlan($Root, $Width, $Frame, $Window, $Backdrop) {
    # The saved assembly belongs to the active NPC. Only exercise the planner, never a picker.
    $null = Get-ReviewControl $Root 'Actors.Output.Glb'
    Invoke-ReviewControl $Root 'Actors.Output.Blender'
    $null = Wait-ReviewStatus $Root 'Actors.Output.Summary' '1 NPC * 1 Blender (.blend) file'
    Save-ReviewFrame "actors-blender-$Width" $Frame $Window $Backdrop
    Select-ActorOutputChoice $Root $Window 'Scope' 1
    $null = Wait-ReviewStatus $Root 'Actors.Output.Summary' 'Check a visible NPC*'
    if ((Get-ReviewControl $Root 'Actors.Output.Copy').Current.IsEnabled) {
        throw 'An empty checked selection must never become an all-NPC export.'
    }
    Select-ActorOutputChoice $Root $Window 'Scope' 2
    $null = Wait-ReviewStatus $Root 'Actors.Output.Summary' '101 NPCs * 101 Blender (.blend) files'
    Select-ActorOutputChoice $Root $Window 'Format' 1
    $null = Wait-ReviewStatus $Root 'Actors.Output.Summary' '101 NPCs * 101 GLB files'
    Select-ActorOutputChoice $Root $Window 'Format' 0
    Select-ActorOutputChoice $Root $Window 'Perspective' 1
    $null = Wait-ReviewStatus $Root 'Actors.Output.Summary' '101 NPCs * 404 PNG files *'
    Save-ReviewFrame "actors-all-$Width" $Frame $Window $Backdrop
    Select-ActorOutputChoice $Root $Window 'Perspective' 0
    Select-ActorOutputChoice $Root $Window 'Scope' 0
    $null = Wait-ReviewStatus $Root 'Actors.Output.Summary' '1 NPC * 1 PNG file *'
    (Get-ReviewControl $Root 'Browser.Search').SetFocus()
}

function Test-ReviewOverview($Root, $Query, $Group, $Title) {
    $null = Get-ReviewControl $Root 'Data.Overview.Copy'
    $search = (Get-ReviewControl $Root 'Data.Overview.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $search.SetValue('no-such-overview-row')
    $null = Wait-ReviewStatus $Root 'Data.Overview.Status' 'No matching counts'
    $search.SetValue($Query)
    $null = Wait-ReviewStatus $Root 'Data.Overview.Status' '1 matching count'
    $search.SetValue('')
    $null = Wait-ReviewStatus $Root $Group $Title
}

function Test-SkyrimLinks($Root, $Width, $Frame, $Gallery, $Behind) {
    # 02002819.xml, node 6. This topic, its response and speaker are in the private catalog.
    $null = Get-ReviewControl $Root 'Data.Tab.Views'
    Invoke-ReviewControl $Root 'DialogueViews.Node.6'
    Invoke-ReviewControl $Root 'Skyrim.Open.Dialogue.020026B8'
    $null = Wait-ReviewStatus $Root 'Skyrim.Dialogue.Identity' 'HNT.esm*DIAL*020026B8'
    Save-ReviewFrame "bmt-skyrim-topic-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Skyrim.Open.Records.020026E5'
    $null = Wait-ReviewStatus $Root 'Skyrim.Records.Identity' 'HNT.esm*INFO*020026E5'
    Invoke-ReviewControl $Root 'Skyrim.Open.Records.02002804'
    $null = Wait-ReviewStatus $Root 'Skyrim.Records.Identity' 'HNT.esm*NPC_*02002804'
    Save-ReviewFrame "bmt-skyrim-speaker-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Skyrim.Records.Back'
    $null = Wait-ReviewStatus $Root 'Skyrim.Records.Identity' '*INFO*020026E5'
    Invoke-ReviewControl $Root 'Skyrim.Records.Forward'
    $null = Wait-ReviewStatus $Root 'Skyrim.Records.Identity' '*NPC_*02002804'
    Invoke-ReviewControl $Root 'Skyrim.Records.Back'
    Invoke-ReviewControl $Root 'Skyrim.Records.Back'
    $null = Wait-ReviewStatus $Root 'Skyrim.Dialogue.Identity' '*DIAL*020026B8'
    Invoke-ReviewControl $Root 'Skyrim.Dialogue.Back'
    $null = Get-ReviewControl $Root 'Skyrim.Open.Dialogue.020026B8'

    Select-MenuOption $Root 'DialogueViews.Mode' 'Plugin records'
    $searchViews = (Get-ReviewControl $Root 'DialogueViews.Filter').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $searchViews.SetValue('0003964E')
    $null = Wait-ReviewStatus $Root 'DialogueViews.Title' 'MS13ArvelView'
    $null = Wait-ReviewStatus $Root 'DialogueViews.Summary' '0003964E * 6 branches * 5 with no lines'
    Select-MenuOption $Root 'DialogueViews.Scope' 'Same quest'
    $null = Wait-ReviewStatus $Root 'DialogueViews.Count' '5 matching'
    Save-ReviewFrame "bmt-skyrim-golden-claw-$Width" $Frame $Gallery $Behind
    $searchViews.SetValue('No such Skyrim quest')
    $null = Wait-ReviewStatus $Root 'DialogueViews.Title' 'No matching views'
    $searchViews.SetValue('')
    $null = Wait-ReviewStatus $Root 'DialogueViews.Title' 'MS13ArvelView'
    Select-MenuOption $Root 'DialogueViews.Scope' 'Branches with no lines'
    $null = Wait-ReviewStatus $Root 'DialogueViews.Count' '7 matching'
    Select-MenuOption $Root 'DialogueViews.Scope' "Other quest’s branch"
    $null = Wait-ReviewStatus $Root 'DialogueViews.Count' '14 matching'
    Select-MenuOption $Root 'DialogueViews.Scope' 'Outside any view'
    $null = Wait-ReviewStatus $Root 'DialogueViews.Count' '72 matching'
    Save-ReviewFrame "bmt-skyrim-outside-$Width" $Frame $Gallery $Behind
    Select-MenuOption $Root 'DialogueViews.Mode' 'Creation Kit XML'
    $null = Wait-ReviewStatus $Root 'DialogueViews.Count' '9 matching'
    $null = Get-ReviewControl $Root 'Skyrim.Open.Dialogue.020026B8'

    # Restore New Vegas so a subsequent width starts with the normal Data tabs.
    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.FalloutNV.esm'
    $null = Get-ReviewControl $Root 'Data.Tab.Actors'
}

function Test-WorldCatalog($Root, $Width, $Frame, $Gallery, $Behind) {
    $null = Wait-ReviewStatus $Root 'Map.World.Status' '*WastelandNV*'
    $null = Get-ReviewControl $Root 'Map.Time'
    $viewport = Get-ReviewControl $Root 'Map.Viewport'
    Save-ReviewWorldFrame "mojave-terrain-$Width" $Frame $Gallery $viewport
    Select-MenuOption $Root 'Map.Layer' 'Terrain textures'
    Save-ReviewWorldFrame "mojave-textures-$Width" $Frame $Gallery $viewport
    Select-MenuOption $Root 'Map.Layer' 'Heightmap'
    Select-MenuOption $Root 'Map.Mode' '3D View'
    $null = Wait-ReviewStatus $Root 'Map.World.Hint' 'Sampled terrain*'
    $scene = Get-ReviewControl $Root 'Map.Terrain.Viewport'
    Save-ReviewWorldFrame "mojave-3d-$Width" $Frame $Gallery $scene
    Select-MenuOption $Root 'Map.Mode' '2D Map'
    Invoke-ReviewControl $Root 'Map.Cells'
    $null = Get-ReviewControl $Root 'Map.Catalog'
    $search = (Get-ReviewControl $Root 'Map.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $search.SetValue('Hoover Dam')
    Save-ReviewFrame "mojave-cells-$Width" $Frame $Gallery $Behind
    $search.SetValue('000DACAA')
    Invoke-ReviewControl $Root 'Map.Open'
    $null = Get-ReviewControl $Root 'View cell' $accessibleName
    Save-ReviewWorldFrame "mojave-selected-$Width" $Frame $Gallery $viewport
    Invoke-ReviewControl $Root 'Map.Rail.Export'
    $group = Get-ReviewControl $Root 'Current view and terrain' $accessibleName
    $group.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    if (!(Get-ReviewControl $Root 'Map.SaveCell').Current.IsEnabled) { throw 'Cell export is unavailable for BlackMountainStart.' }
    $worldZoom = (Get-ReviewControl $Root 'Map.World.Zoom').Current.Name
    Invoke-ReviewControl $Root 'Map.Interiors'
    $search = (Get-ReviewControl $Root 'Map.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $search.SetValue('001206D8')
    Invoke-ReviewControl $Root 'Map.Open'
    $null = Get-ReviewControl $Root 'Return to world' $accessibleName
    $null = Wait-ReviewStatus $Root 'Map.World.Zoom' '100%'
    Save-ReviewFrame "mojave-interior-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Zoom in' $accessibleName
    $null = Wait-ReviewStatus $Root 'Map.World.Zoom' '115%'
    Save-ReviewFrame "mojave-interior-zoom-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Fit map' $accessibleName
    $null = Wait-ReviewStatus $Root 'Map.World.Zoom' '100%'
    Invoke-ReviewControl $Root 'Return to world' $accessibleName
    $null = Wait-ReviewStatus $Root 'Map.World.Zoom' $worldZoom
    Invoke-ReviewControl $Root 'Fit map' $accessibleName
    Invoke-ReviewControl $Root 'Map.Rail.Settings'
}

function Test-RecordTerminals($Root, $Width, $Frame, $Gallery, $Maps) {
    Invoke-ReviewControl $Root 'Data.Tab.Records'
    Invoke-ReviewControl $Root 'Records.Type.Terminals'
    Invoke-ReviewControl $Root 'Records.Details'
    Invoke-ReviewControl $Root 'Records.View.Simple'
    $null = Get-ReviewControl $Root 'Records.Export'
    $query = (Get-ReviewControl $Root 'Records.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    # The parent and child share a name. Verify identity and menu ordinal across both directions.
    $query.SetValue('00166B52')
    $null = Wait-ReviewStatus $Root 'Records.Status' '1 of 344 records'
    Invoke-ReviewControl $Root 'Records.Terminal.00166B52.Submenu.1'
    $null = Wait-ReviewStatus $Root 'Records.Status' '344 of 344 records'
    $null = Get-ReviewControl $Root 'Records.Terminal.00166B53.Result.1'
    $null = Get-ReviewControl $Root 'Records.Terminal.00166B53.Result.2'
    Save-ReviewFrame "records-terminal-$Width" $Frame $Gallery $Maps
    Invoke-ReviewControl $Root 'Records.Terminal.00166B53.Result.2'
    $null = Get-ReviewControl $Root 'Layouts.Terminal.00166B53.Result.2'
    Save-ReviewFrame "layouts-terminal-result-$Width" $Frame $Gallery $Maps
    Invoke-ReviewControl $Root 'Layouts.Terminal.Record'
    $null = Get-ReviewControl $Root 'Records.Terminal.00166B53.Layout'
    Invoke-ReviewControl $Root 'Records.Back'
    $null = Get-ReviewControl $Root 'Records.Terminal.00166B52.Submenu.1'
    if ($query.Current.Value -ne '00166B52') { throw 'Terminal Back lost the parent search.' }
    Invoke-ReviewControl $Root 'Records.Forward'
    $null = Get-ReviewControl $Root 'Records.Terminal.00166B53.Layout'
    $query.SetValue('000E88AC')
    $null = Wait-ReviewStatus $Root 'Records.Status' '1 of 344 records'
    $places = Get-ReviewControl $Root 'Records.Terminal.000E88AC.Placements'
    $places.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $null = Get-ReviewControl $Root 'Reference 000E8892 · Cell 000E6A6E' $accessibleName
    Invoke-ReviewControl $Root 'Records.Terminal.000E88AC.Note.1'
    $null = Get-ReviewControl $Root 'Records.Terminal.Note.000E88A0'
    Save-ReviewFrame "records-terminal-note-$Width" $Frame $Gallery $Maps
    Invoke-ReviewControl $Root 'Records.Terminal.Back'
    Invoke-ReviewControl $Root 'Records.Links'
    $entry = Get-ReviewControl $Root 'Records.Terminal.000E88AC.Entry.1'
    $entry.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $null = Get-ReviewControl $Root 'Records.Terminal.000E88AC.Note.1'
    Invoke-ReviewControl $Root 'Records.Details'
    Invoke-ReviewControl $Root 'Records.View.Detailed'
    Invoke-ReviewControl $Root 'Records.Type.Actors'
    $null = Wait-ReviewStatus $Root 'Records.Status' '101 of 101 records'
}

function Test-TerminalRow($Root) {
    $list = Get-ReviewControl $Root 'Layouts.List'
    $row = Get-ReviewControl $list "Inner Station Terminal, InnerStationTerminal01" $accessibleName
    $title = (Get-ReviewControl $row "Inner Station Terminal" $accessibleName).Current.BoundingRectangle
    $id = (Get-ReviewControl $row 'InnerStationTerminal01' $accessibleName).Current.BoundingRectangle
    if ($id.Width -le 0 -or $id.Top -lt $title.Bottom -or [Math]::Abs($id.Left - $title.Left) -gt 1) {
        throw 'Expected the terminal editor ID directly under its title in the list.'
    }
}

function Test-DialogueReplies($Root) {
    $replies = foreach ($text in @('Can you mend a rope?', 'I will help with the lamp.')) {
        $matchesByName = $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.PropertyCondition]::new($accessibleName, $text))
        $matchesByName | Where-Object { $_.Current.ClassName -eq 'Button' } |
            ForEach-Object { $_.Current.BoundingRectangle }
    }
    if ($replies.Count -ne 2 -or [Math]::Abs($replies[1].Top - $replies[0].Bottom - 5) -gt 1) {
        throw 'Expected a five-pixel gap between consecutive reply buttons.'
    }
}

function Test-DialogueSources($Root, $Width, $Frame, $Gallery, $Behind) {
    Invoke-ReviewControl $Root 'Data.Tab.Dialogue'
    Test-DialogueReplies $Root
    $null = Get-ReviewControl $Root '6 of 10 available' $accessibleName
    foreach ($state in @('The Night Ferry under way','New game')) {
        $quest = Get-ReviewControl $Root 'Dialogue.QuestState'
        $quest.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        Invoke-ReviewControl $Root $state $accessibleName
        $summary = if ($state -eq 'New game') { '6 of 10 available' } else { '10 of 10 available' }
        $null = Get-ReviewControl $Root $summary $accessibleName
    }
    Invoke-ReviewControl $Root 'Dialogue.Mode.Flow'
    $null = Get-ReviewControl $Root 'Linked topics' $accessibleName
    Save-ReviewFrame "dialogue-flow-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Dialogue.Mode.Lines'
    $null = Get-ReviewControl $Root 'Dialogue.Lines.Export'
    Save-ReviewFrame "dialogue-lines-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Explore.OpenFolder'
    Invoke-ReviewControl $Root 'Dialogue.Source.Morrowind.esm'
    $null = Wait-ReviewStatus $Root 'Explore.DetectedGame' '*Morrowind*'
    $null = Get-ReviewControl $Root 'Story order' $accessibleName
    $null = Get-ReviewControl $Root '10 of 10 responses' $accessibleName
    $search = (Get-ReviewControl $Root 'Gallery.DialogueLines.SearchSources').GetCurrentPattern(
        [System.Windows.Automation.ValuePattern]::Pattern)
    $search.SetValue('')
    Invoke-ReviewControl $Root "Fargoth's hiding place · All speakers in this topic" $accessibleName
    $null = Get-ReviewControl $Root 'Dialogue.Lines.Browse'
    $null = Get-ReviewControl $Root 'Dialogue.Lines.Order'
    $null = Get-ReviewControl $Root 'Dialogue.Lines.Columns'
    $null = Get-ReviewControl $Root 'Dialogue.Lines.ExportSelected'
    Save-ReviewFrame "dialogue-morrowind-$Width" $Frame $Gallery $Behind
    $search.SetValue('Hello')
    Invoke-ReviewControl $Root 'Hello · One voiced response from 3,260' $accessibleName
    $null = Get-ReviewControl $Root 'Dialogue.Lines.Audio'
    $null = Wait-ReviewStatus $Root 'Playback.Waveform' 'Waveform channels: 1'
    Save-ReviewFrame "dialogue-hello-$Width" $Frame $Gallery $Behind
    $search.SetValue('')
    Invoke-ReviewControl $Root "Fargoth's hiding place · All speakers in this topic" $accessibleName

    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.Fallout4.esm'
    $null = Wait-ReviewStatus $Root 'Dialogue.Scene.Title' 'Phase 8*'
    Invoke-ReviewControl $Root 'Dialogue.Scene.Reply.Question'
    $null = Get-ReviewControl $Root 'Speech check passed' $accessibleName
    $null = Get-ReviewControl $Root 'Speech check failed' $accessibleName
    Save-ReviewFrame "dialogue-scene-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Dialogue.Scene.Phase.2'
    $picker = Get-ReviewControl $Root 'Dialogue.Scene.Player'
    $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root 'Female player' $accessibleName
    $null = Wait-ReviewStatus $Root 'Dialogue.Scene.Reply.Negative' '*They Killed Him'
    Invoke-ReviewControl $Root 'Dialogue.Scene.Reply.Negative'
    Invoke-ReviewControl $Root 'Dialogue.Scene.Continue'
    $null = Wait-ReviewStatus $Root 'Dialogue.Scene.Title' 'Phase 3*'
    $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root 'Male player' $accessibleName
    Invoke-ReviewControl $Root 'Dialogue.Scene.Phase.8'

    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.6r51.app'
    $null = Wait-ReviewStatus $Root 'Explore.DetectedGame' '*Shadowkey*'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'Init (line 23)'
    Save-ReviewFrame "dialogue-shadowkey-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Dialogue.Mobile.Reply1'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'MoreResponse'
    $null = Get-ReviewControl $Root 'You gain 500 gold.' $accessibleName
    Save-ReviewFrame "dialogue-shadowkey-reward-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Dialogue.Mobile.Back'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'Init (line 23)'
    Invoke-ReviewControl $Root 'Dialogue.Mobile.Forward'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'MoreResponse'
    Invoke-ReviewControl $Root 'Explore.OpenFolder'
    Invoke-ReviewControl $Root 'Dialogue.Source.iND-TESTO270407.chd'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'State 0 (slot 1)'
    Save-ReviewFrame "dialogue-psp-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Dialogue.Mobile.Reply2'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'State 2 (slot 3)'
    foreach ($reply in 'Reply1','Reply2') {
        Invoke-ReviewControl $Root "Dialogue.Mobile.$reply"
        $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'State 3 (slot 4)'
        Invoke-ReviewControl $Root 'Dialogue.Mobile.Back'
        $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Page' 'State 2 (slot 3)'
    }
    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.iND-TESTO090606.chd'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Empty' 'No conversation states*'
    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.No menus (sample)'
    $null = Wait-ReviewStatus $Root 'Dialogue.Mobile.Empty' 'No menu pages*'
    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.Skyrim.esm'
    $null = Get-ReviewControl $Root 'DialogueViews.Canvas'
    Save-ReviewFrame "dialogue-skyrim-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Explore.OpenFile'
    Invoke-ReviewControl $Root 'Dialogue.Source.FalloutNV.esm'
    $null = Get-ReviewControl $Root 'Dialogue.Lines.Search'
    Invoke-ReviewControl $Root 'Dialogue.Mode.Play'
    Test-DialogueReplies $Root
    Test-ExploreSource $Root
}

function Test-FindingColumns($Root) {
    # Column fitting occurs after the first layout pass. Wait for the same widths when returning
    # to a retained table after resizing the window on a different tab.
    $deadline = [DateTime]::UtcNow.AddSeconds(4)
    do {
        $row = Get-ReviewControl $Root 'Table.Row'
        $file = (Get-ReviewControl $row 'narrowcharthead_00c0184c_1.ogg' $accessibleName).Current
        $voice = (Get-ReviewControl $row 'paintedchartpier' $accessibleName).Current
        $fileWidth = $file.BoundingRectangle.Width
        $voiceWidth = $voice.BoundingRectangle.Width
        if ($fileWidth -ge 238 -and $voiceWidth -ge 78) {
            Write-Host "Finding widths $fileWidth and $voiceWidth"
            return
        }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "The first finding must fit its filename and voice type. Widths were $fileWidth and $voiceWidth."
}

function Test-FindingScope($Root, $Width, $Frame, $Gallery, $Behind) {
    Invoke-ReviewControl $Root 'Data.Tab.Unused'
    $null = Wait-ReviewStatus $Root 'Unused.Summary' '*17 unused recordings*169 missing paths*55 found in Fallout 3'
    $search = (Get-ReviewControl $Root 'Unused.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $search.SetValue('granitetiller')
    $null = Wait-ReviewStatus $Root 'Unused.Status' '4 of 17 entries'
    $null = Get-ReviewControl $Root 'Unused.SaveOriginal'
    foreach ($line in @('00C01899','00C018A0','00C018A7','00C01892')) {
        Invoke-ReviewControl $Root "Unused.Doc.$line"
        if ((Get-ReviewControl $Root "Unused.Doc.$line").Current.IsEnabled) { throw "Did not select $line" }
    }
    Save-ReviewFrame "unused-voice-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Unused.Export'
    $null = Wait-ReviewStatus $Root 'Unused.Export.Count' '4 entries*'
    $scope = Get-ReviewControl $Root 'Unused.Export.Scope'
    $scope.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root 'Current entry' $accessibleName
    $null = Wait-ReviewStatus $Root 'Unused.Export.Count' '1 entry*'
    $scope.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root 'Visible results' $accessibleName
    $search.SetValue('no-such-recording-in-review')
    $null = Wait-ReviewStatus $Root 'Unused.Status' '0 of 17 entries'
    if ((Get-ReviewControl $Root 'Unused.Export').Current.IsEnabled) { throw 'Empty search still allows export' }
    $search.SetValue('')
    Invoke-ReviewControl $Root 'Unused.Group.Missing'
    $null = Wait-ReviewStatus $Root 'Unused.Status' '169 of 169 entries'
    $scope = Get-ReviewControl $Root 'Unused.Scope'
    $scope.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root 'Base archives' $accessibleName
    $null = Wait-ReviewStatus $Root 'Unused.Status' '217 of 217 entries'
    Invoke-ReviewControl $Root 'Unused.Compare'
    $summary = Wait-ReviewStatus $Root 'Unused.Summary' '*217 missing paths'
    if ($summary -like '*Fallout 3*') { throw 'Archive comparison stayed enabled' }
    Save-ReviewFrame "unused-archives-$Width" $Frame $Gallery $Behind
    $scope.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Invoke-ReviewControl $Root 'Base + loose files' $accessibleName
    Invoke-ReviewControl $Root 'Unused.Compare'
    Invoke-ReviewControl $Root 'Unused.Group.Matches'
    $null = Wait-ReviewStatus $Root 'Unused.Status' '55 of 55 entries'
    Save-ReviewFrame "unused-comparison-$Width" $Frame $Gallery $Behind
    Invoke-ReviewControl $Root 'Unused.Group.Voice'
    $null = Wait-ReviewStatus $Root 'Unused.Status' '17 of 17 entries'
    Test-FindingColumns $Root
}

function Test-FolderRow($Root) {
    $heading = (Get-ReviewControl $Root 'Folders and containers' $accessibleName).Current.BoundingRectangle
    $allButtons = $Root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Button))
    $buttons = @($allButtons | ForEach-Object { $_.Current } | Where-Object {
        $_.AutomationId -like 'Gallery.Assets.Folder.*' -or $_.AutomationId -eq 'Browser.MoreLocations'
    })
    if (!$buttons.Count -or ($ArchiveCount -ge 100 -and 'Browser.MoreLocations' -notin $buttons.AutomationId)) {
        throw 'Expected visible location commands with overflow when needed.'
    }
    $bounds = $buttons[0].BoundingRectangle
    foreach ($item in $buttons) {
        $box = $item.BoundingRectangle
        if ($box.IsEmpty -or $box.Top -ne $bounds.Top -or $box.Left -lt $heading.Left -or $box.Right -gt $heading.Right) {
            throw "Wrapped or clipped location command: $($item.Name)"
        }
    }
    $first = Get-ReviewControl $Root 'lantern01.nif' $accessibleName
    Write-Host "Locations: $($buttons.Count) buttons, $($bounds.Height) DIP high, first file at $($first.Current.BoundingRectangle.Top)"
}

function Select-ReviewAssetFormat($Root, $Kind, [int]$Index) {
    (Get-ReviewControl $Root "Assets.Extract.Format.$Kind").SetFocus()
    $keys = '%{DOWN}{HOME}' + ('{DOWN}' * $Index) + '{ENTER}'
    [Windows.Forms.SendKeys]::SendWait($keys)
    Start-Sleep -Milliseconds 300
}

function Set-MixedReviewSelection($Root) {
    # Match the seven checked files in the export board, including when a tile is virtualized.
    Invoke-ReviewControl $Root 'Gallery.Assets.SelectAll'
    $search = (Get-ReviewControl $Root 'Gallery.Assets.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    foreach ($name in @('monument_01_n.dds','mojave-640.png','nvbisonstevedescription.dds')) {
        $match = [System.Windows.Automation.AndCondition]::new(
            [System.Windows.Automation.PropertyCondition]::new($automationId, 'Gallery.Check'),
            [System.Windows.Automation.PropertyCondition]::new($accessibleName, $name))
        $box = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $match)
        if (!$box) {
            $search.SetValue($name)
            Start-Sleep -Milliseconds 400
            $box = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $match)
        }
        if (!$box) { throw "Missing export check for $name" }
        $toggle = $box.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        if ($toggle.Current.ToggleState -ne [System.Windows.Automation.ToggleState]::On) { throw "Expected $name to be checked" }
        $toggle.Toggle()
        Start-Sleep -Milliseconds 200
        if ($search.Current.Value) {
            $search.SetValue('')
            Start-Sleep -Milliseconds 400
        }
    }
    $null = Get-ReviewControl $Root '7 selected' $accessibleName
}

function Save-ReviewWorldFrame($Name, $Frame, $Front, $Viewport) {
    $box = $Viewport.Current.BoundingRectangle
    $file = Join-Path $directory "$Name.png"
    $deadline = [DateTime]::UtcNow.AddSeconds(18)
    do {
        Save-ReviewFrame $Name $Frame $Front
        $image = [Drawing.Bitmap]::new($file)
        try {
            $hits = 0
            $left = [Math]::Max(0, [int]($box.Left - $Frame.Left + 4))
            $right = [Math]::Min($image.Width, [int]($box.Right - $Frame.Left - 4))
            $top = [Math]::Max(0, [int]($box.Top - $Frame.Top + 4))
            $bottom = [Math]::Min($image.Height, [int]($box.Bottom - $Frame.Top - 4))
            for ($y = $top; $y -lt $bottom -and $hits -lt 12; $y += 5) {
                for ($x = $left; $x -lt $right -and $hits -lt 12; $x += 5) {
                    $rgb = $image.GetPixel($x, $y)
                    if ($Name.StartsWith('nightmare')) {
                        if ($rgb.G -gt 95 -and $rgb.G -gt $rgb.R + 30 -and $rgb.G -gt $rgb.B + 30) { $hits++ }
                    } elseif (([Math]::Max($rgb.R, [Math]::Max($rgb.G, $rgb.B)) -
                        [Math]::Min($rgb.R, [Math]::Min($rgb.G, $rgb.B))) -gt 50) { $hits++ }
                }
            }
            if ($hits -ge 12) { return }
        } finally { $image.Dispose() }
        Start-Sleep -Milliseconds 300
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "The expected world pixels did not appear in $Name."
}

function Save-ReviewFrame($Name, $Frame, $Front, $Behind = $Front) {
    # Screen composition preserves acrylic. Never accept an obscured or inactive test window.
    $deadline = [DateTime]::UtcNow.AddSeconds(8)
    $bitmap = [Drawing.Bitmap]::new($Frame.Right - $Frame.Left, $Frame.Bottom - $Frame.Top)
    try {
        while ([DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 450
            $obstruction = [ExploreCapture]::Obstruction($Frame, $Front, $Behind)
            if ($obstruction -eq [IntPtr]::Zero) {
                $graphics = [Drawing.Graphics]::FromImage($bitmap)
                try { $graphics.CopyFromScreen($Frame.Left, $Frame.Top, 0, 0, $bitmap.Size) }
                finally { $graphics.Dispose() }
                if ([ExploreCapture]::Obstruction($Frame, $Front, $Behind) -ne [IntPtr]::Zero) { continue }
                $bitmap.Save((Join-Path $directory "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
                Write-Host "Captured $Name"
                return
            }
            # Keyboard navigation can show a native tab tooltip over the application.
            if ([ExploreCapture]::Owner($obstruction) -in $owned.Id -and $obstruction -notin @($gallery, $maps)) {
                try { $popup = [System.Windows.Automation.AutomationElement]::FromHandle($obstruction).Current }
                catch [System.Windows.Automation.ElementNotAvailableException] { continue }
                if ($popup.ClassName -eq 'Microsoft.UI.Content.PopupWindowSiteBridge' -and
                    $popup.BoundingRectangle.Height -le 86 -and $popup.BoundingRectangle.Width -le 400) {
                    [void][ExploreCapture]::ShowWindowAsync($obstruction, 0)
                }
            }
            [void][ExploreCapture]::SetForegroundWindow($Front)
        }
        throw "Gallery is obscured or inactive for $Name ($([ExploreCapture]::Reason))"
    } finally { $bitmap.Dispose() }
}

$oldDpi = [ExploreCapture]::SetThreadDpiAwarenessContext([IntPtr]::new(-4))
$oldArtwork = $env:MULTITOOL_DESIGN_PUBLIC
$oldArchives = $env:MULTITOOL_DESIGN_ARCHIVES
try {
    $env:MULTITOOL_DESIGN_PUBLIC = $artwork
    $env:MULTITOOL_DESIGN_ARCHIVES = [string]$ArchiveCount
    $requiredWidth = ($Widths | Measure-Object -Maximum).Maximum
    if ($IncludeOverlap) { $requiredWidth = [Math]::Max(1984, [int]$requiredWidth) }
    $requiredHeight = if ($IncludeOverlap -or $requiredWidth -gt 853) { 1440 } else { 960 }
    $display = [Windows.Forms.Screen]::AllScreens |
        Where-Object { $_.Bounds.Width -ge $requiredWidth -and $_.Bounds.Height -ge $requiredHeight } |
        Sort-Object Primary | Select-Object -First 1
    if (!$display) { throw "No display fits the requested $requiredWidth x $requiredHeight desktop area." }
    $bounds = $display.Bounds
    $backWidth = [Math]::Min(1984, $bounds.Width)
    $backHeight = [Math]::Min(1440, $bounds.Height)
    $gallery = [IntPtr]::Zero
    $maps = Start-ReviewGallery
    $outer = Set-ReviewFrame $maps $bounds.Left $bounds.Top $backWidth $backHeight
    $mapRoot = [System.Windows.Automation.AutomationElement]::FromHandle($maps)
    Invoke-ReviewControl $mapRoot 'Explore.maps'
    Start-Sleep -Milliseconds 950
    if ($IncludeOverlap) { Save-ReviewFrame 'live-maps' $outer $maps }

    $gallery = Start-ReviewGallery
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($gallery)
    Invoke-ReviewControl $root 'Browser.View.Thumbnails'
    if ($IncludeOverlap) {
        $inner = Set-ReviewFrame $gallery ($bounds.Left + 130) ($bounds.Top + 95) 1280 1240
        (Get-ReviewControl $root 'Browser.Search').SetFocus()
        Save-ReviewFrame 'live-actors-maps' $outer $gallery $maps
        Save-ReviewFrame 'live-frame' $inner $gallery
    }

    $tabs = [ordered]@{ records='Records'; layouts='Layouts'; dialogue='Dialogue'; unused='Unused' }
    $routes = [ordered]@{ maps='Explore.maps'; mesh='Gallery.Mesh'; assets='Explore.assets'; unpack='Gallery.Panel.unpack'; setup='Gallery.Panel.setup'; 'awe-scripts'='Gallery.Panel.scripts'; 'awe-meshes'='Gallery.Panel.awe-meshes'; 'awe-sounds'='Gallery.Panel.awe-sounds'; 'nmt-scripts'='Gallery.Panel.nmt-scripts'; 'nmt-files'='Gallery.Panel.nmt-files'; 'nmt-mesh'='Gallery.Panel.nmt-mesh'; 'nmt-overview'='Gallery.Panel.nmt-overview'; 'oregon-assets'='Gallery.Panel.oregon-assets'; 'oregon-catalog'='Gallery.Panel.oregon-catalog'; 'bmt-overview'='Gallery.Panel.bmt-overview'; 'bmt-coverage'='Gallery.Panel.bmt-coverage'; 'bmt-diagnostics'='Gallery.Panel.bmt-diagnostics' }
    # The first value identifies the application's Gallery panel. The second must
    # appear on the destination before a screenshot can count as that screen.
    $sampleChecks = [ordered]@{
        'bmt-views' = @('bmt-views', 'DialogueViews.Canvas')
        'bmt-archive' = @('archive', 'BSA.Extension')
        'bmt-models' = @('bmt-models', 'Models.Source')
        'bmt-repack' = @('bmt-repack', 'Repack.Source')
        'bmt-ddx' = @('bmt-ddx', 'Gallery.DDX.Open')
        'bmt-dmp' = @('bmt-dmp', 'Conversion.Dump')
        'bmt-batch' = @('bmt-batch', 'Batch.Input')
        'nmt-archive' = @('nmt-archive', 'Nmt.Archive.Input')
        'nmt-hash' = @('hash', 'Nmt.Hash.Source')
        'awe-textures' = @('awe-textures', 'Awe.Media.textures.File')
        'awe-files' = @('awe-assets', 'Awe.Cabinet.Source')
        'awe-recovery' = @('awe-recovery', 'Recovery.Kind')
    }
    foreach ($entry in $sampleChecks.GetEnumerator()) {
        $routes[$entry.Key] = 'Gallery.Panel.' + $entry.Value[0]
    }
    $first = $true
    foreach ($width in $Widths) {
        $height = if ($width -eq 853) { 960 } else { 1440 }
        $backWidth = [Math]::Max([int]$width, [Math]::Min(1984, $bounds.Width))
        $offset = [Math]::Min(130, $backWidth - $width)
        $null = Set-ReviewFrame $maps $bounds.Left $bounds.Top $backWidth $backHeight
        $frame = Set-ReviewFrame $gallery ($bounds.Left + $offset) $bounds.Top $width $height
        if (!$first) {
            Select-ReviewApplication $root 'Bethesda Multitool'
            Invoke-ReviewControl $root 'Explore.data'
            Invoke-ReviewControl $root 'Data.Tab.Actors'
        }
        $first = $false
        Test-ExploreSource $root
        if ('applications' -in $Screens) {
            Test-ReviewApplications $root $width $frame $gallery $maps
        }
        if ('settings' -in $Screens) {
            Test-ReviewSettings $root $width $frame $gallery $maps
        }
        if ('actors' -in $Screens) {
            (Get-ReviewControl $root 'Browser.Search').SetFocus()
            Save-ReviewFrame "actors-$width" $frame $gallery
        }
        if ('actors-inventory' -in $Screens) {
            Test-ActorInventory $root $width $frame $gallery $maps
        }
        if ('actors-output' -in $Screens) {
            Test-ActorOutputPlan $root $width $frame $gallery $maps
        }
        foreach ($key in $tabs.Keys) {
            if ($key -notin $Screens) { continue }
            Invoke-ReviewControl $root "Data.Tab.$($tabs[$key])"
            if ($key -eq 'layouts') { Test-TerminalRow $root }
            if ($key -eq 'dialogue') { Test-DialogueReplies $root }
            if ($key -eq 'unused') { Test-FindingColumns $root }
            Save-ReviewFrame "$key-$width" $frame $gallery
            if ($key -eq 'records') {
                $query = (Get-ReviewControl $root 'Records.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $query.SetValue('RustedPorter')
                $null = Wait-ReviewStatus $root 'Records.Status' '1 of 101 records'
                $null = Get-ReviewControl $root 'Records.HairColor'
                foreach ($stat in 'Strength','Perception','Endurance','Charisma','Intelligence','Agility','Luck') {
                    $null = Get-ReviewControl $root "Records.$stat"
                }
                Invoke-ReviewControl $root 'Records.View.Simple'
                $query.SetValue('')
                $null = Wait-ReviewStatus $root 'Records.Status' '101 of 101 records'
                foreach ($sort in 'By Editor ID','By Form ID','By Name') {
                    Select-MenuOption $root 'Records.Sort' $sort
                }
                Save-ReviewFrame "records-simple-$width" $frame $gallery
                Invoke-ReviewControl $root 'Records.View.Detailed'
                Save-ReviewFrame "records-detail-$width" $frame $gallery
            }
        }
        if ('dialogue-sources' -in $Screens) {
            Test-DialogueSources $root $width $frame $gallery $maps
        }
        if ('unused-scope' -in $Screens) {
            Test-FindingScope $root $width $frame $gallery $maps
        }
        if ('travels-saves' -in $Screens) {
            Invoke-ReviewControl $root 'Data.Tab.Records'
            Invoke-ReviewControl $root 'Explore.OpenFolder'
            Invoke-ReviewControl $root 'Travels.Open.Stormhold'
            $null = Wait-ReviewStatus $root 'Travels.Count' '339 of 339 fields'
            $old = Get-ReviewControl $root 'Travels.Save.es_gamestate5548'
            $old.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
            $null = Wait-ReviewStatus $root 'Travels.Count' '340 of 340 fields'
            $null = Get-ReviewControl $root 'Travels.Export'
            Save-ReviewFrame "travels-stormhold-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Show newest save' $accessibleName
            $null = Wait-ReviewStatus $root 'Travels.Count' '339 of 339 fields'
            Invoke-ReviewControl $root 'Explore.OpenFile'
            Invoke-ReviewControl $root 'Travels.Open.Dawnstar'
            $null = Wait-ReviewStatus $root 'Travels.Count' '800 of 800 fields'
            $filter = Get-ReviewControl $root 'Travels.Search'
            $filter.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Monsters')
            $null = Wait-ReviewStatus $root 'Travels.Count' '540 of 800 fields'
            $range = "Monsters $([char]0xB7) 501$([char]0x2013)540 of 540"
            $last = Get-ReviewControl $root $range $accessibleName
            $last.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
            Save-ReviewFrame "travels-dawnstar-$width" $frame $gallery $maps
            Select-MenuOption $root 'Travels.State' 'Unreadable save'
            $null = Wait-ReviewStatus $root 'Travels.Count' 'This save could not be read.'
            Select-MenuOption $root 'Travels.State' 'No saves'
            $null = Wait-ReviewStatus $root 'Travels.Count' 'No saved games'
            Invoke-ReviewControl $root 'Explore.OpenFile'
            Invoke-ReviewControl $root 'Travels.Direct.Dawnstar'
            $null = Wait-ReviewStatus $root 'Travels.Count' '800 of 800 fields'
            $null = Get-ReviewControl $root 'Travels.Save.es_gamestate2269'
            $null = Get-ReviewControl $root 'Travels.Filter'
            Select-MenuOption $root 'Travels.Sort' 'By Form ID'
            Save-ReviewFrame "travels-direct-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Explore.OpenFile'
            Invoke-ReviewControl $root 'FalloutNV.esm' $accessibleName
            Invoke-ReviewControl $root 'Data.Tab.Records'
            $null = Get-ReviewControl $root 'Records.Search'
        }
        if ('travels-maps' -in $Screens) {
            Invoke-ReviewControl $root 'Data.Tab.Records'
            Invoke-ReviewControl $root 'Explore.OpenFolder'
            Invoke-ReviewControl $root 'Travels.Open.Stormhold'
            $null = Wait-ReviewStatus $root 'Travels.Count' '339 of 339 fields'
            Invoke-ReviewControl $root 'Explore.maps'
            $null = Wait-ReviewStatus $root 'Travels.Map.Position' '*Dungeon Camp*9, 6*'
            Save-ReviewFrame "travels-maps-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'North doorway' $accessibleName
            Invoke-ReviewControl $root 'Travels.Map.Move.1'
            $null = Wait-ReviewStatus $root 'Travels.Map.Position' '*North Slope*17, 34*'
            Select-MenuOption $root 'Travels.Map.Mode' '3D View'
            Invoke-ReviewControl $root 'Travels.Map.Rail.Export'
            $null = Get-ReviewControl $root 'Review Blender plan' $accessibleName
            Save-ReviewFrame "travels-exports-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Travels.Map.Rail.Settings'
            Invoke-ReviewControl $root 'Explore.OpenFile'
            Invoke-ReviewControl $root 'Travels.Map.Open.Dawnstar'
            $null = Wait-ReviewStatus $root 'Travels.Map.Position' '*Dawnstar*9, 9*'
            Save-ReviewFrame "travels-town-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Explore.OpenFolder'
            Invoke-ReviewControl $root 'Zones.Open.shadowkey'
            $null = Wait-ReviewStatus $root 'Zones.Count' '21 of 21 zones*'
            $null = Wait-ReviewStatus $root 'Zones.Status' '282 placements*99 markers*'
            Invoke-ReviewControl $root 'Zones.Rail.Filters'
            Save-ReviewFrame "zone-azra-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Explore.OpenFile'
            Invoke-ReviewControl $root 'Zones.Open.psp'
            $null = Wait-ReviewStatus $root 'Zones.Count' '72 of 72 zones*'
            $null = Wait-ReviewStatus $root 'Zones.Status' '267 placements*Recorded 3D view'
            Invoke-ReviewControl $root 'Zones.Rail.Filters'
            Save-ReviewFrame "zone-rhalta-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Zones.Rail.Inspection'
            Invoke-ReviewControl $root 'Open rhalta_1 · Entrance 2' $accessibleName
            $null = Wait-ReviewStatus $root 'Zones.Status' '320 placements*Recorded 3D view'
            Save-ReviewFrame "zone-exit-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Explore.assets'
            $null = Get-ReviewControl $root 'Gallery.Assets.OpenMap'
            $find = (Get-ReviewControl $root 'Gallery.Assets.Search').GetCurrentPattern(
                [System.Windows.Automation.ValuePattern]::Pattern)
            $find.SetValue('Rhalta_3')
            $null = Get-ReviewControl $root 'Gallery.Assets.OpenMap'
            Save-ReviewFrame "zone-files-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Gallery.Assets.OpenMap'
            $null = Wait-ReviewStatus $root 'Zones.Status' '251 placements*2D positions only*'
            Invoke-ReviewControl $root 'Explore.assets'
            Invoke-ReviewControl $root 'Explore.OpenFolder'
            Invoke-ReviewControl $root 'Shadowkey/system/apps/6R51' $accessibleName
            $find = (Get-ReviewControl $root 'Gallery.Assets.Search').GetCurrentPattern(
                [System.Windows.Automation.ValuePattern]::Pattern)
            $find.SetValue('crypt1.pth')
            $null = Get-ReviewControl $root 'Gallery.Assets.OpenMap'
            Invoke-ReviewControl $root 'Explore.maps'
            $null = Wait-ReviewStatus $root 'Zones.Status' '438 placements*2D tile map*'
            Save-ReviewFrame "zone-path-$width" $frame $gallery $maps
            Select-MenuOption $root 'Map.Source' 'Mojave'
            Invoke-ReviewControl $root 'Explore.data'
            Invoke-ReviewControl $root 'Explore.OpenFile'
            Invoke-ReviewControl $root 'FalloutNV.esm' $accessibleName
            Invoke-ReviewControl $root 'Data.Tab.Records'
            $null = Get-ReviewControl $root 'Records.Search'
        }
        if ('record-terminals' -in $Screens) {
            Test-RecordTerminals $root $width $frame $gallery $maps
        }
        if ('record-scripts' -in $Screens) {
            Invoke-ReviewControl $root 'Data.Tab.Records'
            Invoke-ReviewControl $root 'Records.View.Simple'
            $query = (Get-ReviewControl $root 'Records.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
            $query.SetValue('RustedPorter')
            $null = Wait-ReviewStatus $root 'Records.Status' '1 of 101 records'
            Invoke-ReviewControl $root 'Records.OpenScript'
            $null = Wait-ReviewStatus $root 'Records.Status' '2576 of 2576 records'
            $null = Get-ReviewControl $root 'Records.Script.source.Copy'
            Save-ReviewFrame "records-script-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Records.Script.compiled.Toggle'
            $null = Get-ReviewControl $root 'Records.Script.compiled'
            Invoke-ReviewControl $root 'Records.Back'
            $null = Wait-ReviewStatus $root 'Records.Status' '1 of 101 records'
            $query.SetValue('')
            Invoke-ReviewControl $root 'Records.View.Detailed'
        }
        if ('record-links' -in $Screens) {
            Invoke-ReviewControl $root 'Data.Tab.Records'
            Invoke-ReviewControl $root 'Weapons' $accessibleName
            $search = Get-ReviewControl $root 'Records.Search'
            $search.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Lower Chart')
            Start-Sleep -Milliseconds 400
            Select-ReviewTableRow $root 'Records.Table' 'Lower Chart'
            Invoke-ReviewControl $root 'Records.Links'
            $null = Get-ReviewControl $root 'Files (10)' $accessibleName
            Save-ReviewFrame "record-links-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Records.Columns'
            $column = Get-ReviewControl $root 'Critical damage' $accessibleName
            $toggle = $column.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
            $before = $toggle.Current.ToggleState
            $toggle.Toggle()
            if ($toggle.Current.ToggleState -eq $before) { throw 'Critical damage column did not toggle.' }
            $toggle.Toggle()
            Invoke-ReviewControl $root 'Records.Links'
            Invoke-ReviewControl $root 'BrokenNetJunction' $accessibleName
            $null = Get-ReviewControl $root '00C03794' $accessibleName
            Invoke-ReviewControl $root 'Back' $accessibleName
            Invoke-ReviewControl $root 'SilverWhistleReach' $accessibleName
            $null = Get-ReviewControl $root 'Sound variant' $accessibleName
            Invoke-ReviewControl $root 'Back' $accessibleName
            Invoke-ReviewControl $root 'lightropeweir.nif' $accessibleName
            $deadline = [DateTime]::UtcNow.AddSeconds(8)
            do {
                Start-Sleep -Milliseconds 200
                $model = Get-ReviewControl $root 'Records.Model.Viewport'
            } while ($model.Current.BoundingRectangle.Height -lt 100 -and [DateTime]::UtcNow -lt $deadline)
            if ($model.Current.BoundingRectangle.Height -lt 100) { throw 'The model controls left insufficient space for the rendered scene.' }
            Start-Sleep -Milliseconds 1050
            Save-ReviewFrame "record-model-$width" $frame $gallery $maps
            Invoke-ReviewControl $root 'Records.Details'
            $weaponKind = Get-ReviewRow $root 'Weapons'
            $typeList = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($weaponKind)
            Invoke-ReviewControl $typeList 'Actors' $accessibleName
        }
        if ('actors' -in $Screens) {
            Invoke-ReviewControl $root 'Data.Tab.Actors'
            $actorTab = Get-ReviewControl $root 'Data.Tab.Actors'
            $actorTab.SetFocus()
            Start-Sleep -Milliseconds 200
            # UI Automation focus alone does not put WinUI in keyboard navigation mode.
            if ([ExploreCapture]::GetForegroundWindow() -ne $gallery -or !$actorTab.Current.HasKeyboardFocus) {
                throw 'Expected the Actors tab to have keyboard focus.'
            }
            [Windows.Forms.SendKeys]::SendWait('{LEFT}{RIGHT}')
            Start-Sleep -Milliseconds 300
            $selection = $actorTab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
            if (!$actorTab.Current.HasKeyboardFocus -or !$selection.Current.IsSelected) {
                throw 'Keyboard focus and selection did not return to Actors.'
            }
            Save-ReviewFrame "actors-focus-$width" $frame $gallery
        }
        foreach ($key in $routes.Keys) {
            if ($key -notin $Screens -and !($key -eq 'assets' -and ('export' -in $Screens -or 'export-plans' -in $Screens)) -and
                !($key -eq 'bmt-overview' -and 'bmt-reports' -in $Screens) -and
                !($key -eq 'bmt-coverage' -and ('bmt-file-overview' -in $Screens -or 'bmt-file-reports' -in $Screens)) -and
                !($key -eq 'nmt-overview' -and ('nmt-records' -in $Screens -or 'nmt-layouts' -in $Screens)) -and
                !($key -eq 'nmt-mesh' -and ('nmt-surfaces' -in $Screens -or 'nmt-rigs' -in $Screens)) -and
                !($key -eq 'oregon-catalog' -and ('reports' -in $Screens -or 'guidebook' -in $Screens -or 'oregon-records' -in $Screens)) -and
                !($key -eq 'awe-scripts' -and ($Screens | Where-Object { $_ -in 'awe-archive-overview','awe-archive-data','awe-archive-dialogue','awe-folder-overview','awe-folder-reports','awe-folder-dialogue','awe-actors-ase','awe-actors-grn' })) -and
                !($key -eq 'maps' -and ($Screens | Where-Object { $_ -in 'map-filters','map-catalog','oregon','nmt-levels','nmt-worldzone','nmt-gbc','nmt-gba-render','genius','employee','nightmare','lights' }))) { continue }
            if ($key -eq 'mesh' -or $routes[$key] -like 'Gallery.Panel.*') {
                $samples = (Get-ReviewControl $root 'Navigation.Explore').GetCurrentPattern(
                    [System.Windows.Automation.ExpandCollapsePattern]::Pattern)
                $samples.Expand()
                Start-Sleep -Milliseconds 350
                $sampleItem = Get-ReviewControl $root $routes[$key]
                try {
                    Invoke-ReviewControl $root $routes[$key]
                } catch {
                    if ($_.Exception.GetBaseException() -isnot [NullReferenceException] -and
                        $_.Exception.Message -notlike '*Object reference*') { throw }
                    $sampleItem.SetFocus()
                    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
                    Start-Sleep -Milliseconds 420
                }
                if ($samples.Current.ExpandCollapseState -eq 'Expanded') { $samples.Collapse() }
            } else {
                Invoke-ReviewControl $root $routes[$key]
            }
            if ($sampleChecks.Contains($key)) {
                $expected = $sampleChecks[$key][1]
                $control = Get-ReviewControl $root $expected
                if ($control.Current.IsOffscreen -or $control.Current.BoundingRectangle.IsEmpty) {
                    throw "The $key sample did not show its expected control $expected."
                }
                Save-ReviewFrame "$key-$width" $frame $gallery $maps
                if ($key -eq 'nmt-hash') {
                    $pattern = [System.Windows.Automation.ValuePattern]::Pattern
                    $null = Wait-ReviewStatus $root 'Nmt.Hash.Current' '0x8EBB0ED8*'
                    Invoke-ReviewControl $root 'Nmt.Hash.More'
                    $null = Wait-ReviewStatus $root 'Nmt.Hash.Count' 'Candidates (11*12 of 12)'
                    Invoke-ReviewControl $root 'Nmt.Hash.Back'
                    Invoke-ReviewControl $root 'Nmt.Hash.Queue'
                    $field = Get-ReviewControl $root 'Nmt.Hash.Filter'
                    $field.GetCurrentPattern($pattern).SetValue('ec879a81')
                    Start-Sleep -Milliseconds 350
                    Save-ReviewFrame "nmt-hash-pending-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'Go to hash' $accessibleName
                    $null = Wait-ReviewStatus $root 'Nmt.Hash.Current' '0xEC879A81*'
                    Invoke-ReviewControl $root 'Nmt.Hash.Queue'
                    $field = Get-ReviewControl $root 'Nmt.Hash.Filter'
                    $field.GetCurrentPattern($pattern).SetValue('globe_0cundvo1')
                    Invoke-ReviewControl $root 'Go to hash' $accessibleName
                    $null = Wait-ReviewStatus $root 'Nmt.Hash.Current' '0x8EBB0ED8*'
                }
                if ($key -eq 'bmt-archive') {
                    $null = Wait-ReviewStatus $root 'BSA.Selection' '142 of 142 files*142 selected*'
                    Select-MenuOption $root 'BSA.Extension' '.xml'
                    Invoke-ReviewControl $root 'BSA.None'
                    $null = Wait-ReviewStatus $root 'BSA.Selection' '121 of 142 files*0 selected*21 hidden checks excluded'
                    Save-ReviewFrame "bmt-archive-filtered-$width" $frame $gallery $maps
                    Select-MenuOption $root 'BSA.Extension' 'All types'
                    $null = Wait-ReviewStatus $root 'BSA.Selection' '142 of 142 files*21 selected*'
                    Invoke-ReviewControl $root 'BSA.All'
                    Invoke-ReviewControl $root 'BSA.Picker'
                    Invoke-ReviewControl $root 'SFBGS047 - Textures.ba2 · Starfield · PC' $accessibleName
                    $null = Wait-ReviewStatus $root 'BSA.Name' 'SFBGS047 - Textures.ba2'
                    $chunks = Get-ReviewControl $root 'BSA.Chunks'
                    $chunks.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                    Start-Sleep -Milliseconds 350
                    Save-ReviewFrame "bmt-archive-textures-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'BSA.Picker'
                    Invoke-ReviewControl $root 'Fallout - Misc.bsa · Fallout: New Vegas · PC' $accessibleName
                    $null = Wait-ReviewStatus $root 'BSA.Selection' '142 of 142 files*142 selected*'
                }
                if ($key -eq 'nmt-archive') {
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '23 of 23 shown*0 checked'
                    $query = (Get-ReviewControl $root 'Nmt.Archive.Query').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                    $query.SetValue('equipsel.bin')
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '1 of 23 shown*'
                    Invoke-ReviewControl $root 'Nmt.Archive.All'
                    $query.SetValue('.psx')
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '2 of 23 shown*1 checked*1 hidden check included'
                    Invoke-ReviewControl $root 'Nmt.Archive.All'
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '2 of 23 shown*3 checked*1 hidden check included'
                    Save-ReviewFrame "nmt-archive-checked-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'Nmt.Archive.Clear'
                    if ((Get-ReviewControl $root 'Nmt.Archive.Checked').Current.IsEnabled) {
                        throw 'Save checked stayed enabled after clearing the hidden check.'
                    }
                    Invoke-ReviewControl $root 'Nmt.Archive.Input'
                    Invoke-ReviewControl $root 'CD.WAD' $accessibleName
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '20 of 20 shown*0 checked'
                    Save-ReviewFrame "nmt-archive-wad-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'Nmt.Archive.Enter'
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '23 of 23 shown*0 checked'
                    Invoke-ReviewControl $root 'Nmt.Archive.Back'
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '20 of 20 shown*0 checked'
                    # Exclude the table row with the same name as the menu item.
                    $query.SetValue('CDPARKS.TXT')
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '1 of 20 shown*0 checked'
                    Invoke-ReviewControl $root 'Nmt.Archive.Input'
                    Invoke-ReviewControl $root 'equipsel.pre' $accessibleName
                    $null = Wait-ReviewStatus $root 'Nmt.Archive.Count' '23 of 23 shown*0 checked'
                }
                if ($key -eq 'bmt-models') {
                    Invoke-ReviewControl $root 'Models.Batch'
                    $null = Wait-ReviewStatus $root 'Models.Count' '3 of 6 checked'
                    Save-ReviewFrame "bmt-models-batch-$width" $frame $gallery $maps
                    Select-MenuOption $root 'Models.Input' 'PC'
                    $null = Wait-ReviewStatus $root 'Models.Count' '0 of 3 checked'
                    if ((Get-ReviewControl $root 'Models.Preview').Current.IsEnabled) {
                        throw 'Preview conversion was enabled with no models checked.'
                    }
                    Select-MenuOption $root 'Models.Input' 'Xbox 360 and PC'
                    Select-MenuOption $root 'Models.Output' 'Review / Flat'
                    Invoke-ReviewControl $root 'Models.All'
                    Invoke-ReviewControl $root 'Models.PreserveStructure'
                    Invoke-ReviewControl $root 'Models.VerboseOutput'
                    Invoke-ReviewControl $root 'Models.Preview'
                    Invoke-ReviewControl $root 'Models.Cancel'
                    $null = Wait-ReviewStatus $root 'Models.Status' 'Preview canceled'
                    Invoke-ReviewControl $root 'Models.Preview'
                    $null = Wait-ReviewStatus $root 'Models.Status' 'Preview complete*6 files*3 duplicate names'
                    Save-ReviewFrame "bmt-models-conflicts-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'Models.VerboseOutput'
                    Invoke-ReviewControl $root 'Models.PreserveStructure'
                    Select-MenuOption $root 'Models.Output' 'Review / Converted'
                    Select-MenuOption $root 'Models.Input' 'Xbox 360'
                    Select-MenuOption $root 'Models.Input' 'Xbox 360 and PC'
                    Invoke-ReviewControl $root 'Models.Viewer'
                }
                if ($key -eq 'bmt-batch') {
                    $null = Wait-ReviewStatus $root 'Batch.Count' '3 of 3 checked*'
                    Invoke-ReviewControl $root 'Batch.SelectNone'
                    $null = Wait-ReviewStatus $root 'Batch.Count' '0 of 3 checked*'
                    if ((Get-ReviewControl $root 'Batch.Start').Current.IsEnabled) {
                        throw 'Extract selected was enabled with no dumps checked.'
                    }
                    Invoke-ReviewControl $root 'Batch.SelectAll'
                    Invoke-ReviewControl $root 'Batch.CrossDumpCompare'
                    $null = Get-ReviewControl $root 'Batch.Comparison'
                    Save-ReviewFrame "bmt-batch-compare-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'Batch.CrossDumpCompare'
                    Select-MenuOption $root 'Batch.Input' 'Empty folder'
                    $null = Wait-ReviewStatus $root 'Batch.Count' '0 of 0 checked*'
                    Select-MenuOption $root 'Batch.Input' 'Review dumps'
                    $null = Wait-ReviewStatus $root 'Batch.Count' '3 of 3 checked*'
                }
                if ($key -eq 'bmt-views') { Test-SkyrimLinks $root $width $frame $gallery $maps }
                continue
            }
            if ($key -eq 'assets') {
                Invoke-ReviewControl $root 'GalleryAssets.PreviewRail.Tab'
                (Get-ReviewControl $root 'Gallery.Assets.Search').SetFocus()
                $save = Get-ReviewControl $root 'Gallery.Assets.SaveRender'
                $deadline = [DateTime]::UtcNow.AddSeconds(12)
                while (!$save.Current.IsEnabled -and [DateTime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
                if (!$save.Current.IsEnabled) { throw 'The native mesh preview did not present a frame.' }
                Test-FolderRow $root
            }
            if ($key -in 'unpack','setup') {
                $start = if ($key -eq 'unpack') { 'Operation.Unpack.Start' } else { 'Operation.Setup.Preview' }
                if ((Get-ReviewControl $root $start).Current.IsEnabled) { Invoke-ReviewControl $root $start }
                $status = if ($key -eq 'unpack') { 'Operation.Unpack.Status' } else { 'Operation.Setup.Status' }
                $expected = if ($key -eq 'unpack') { 'Finished · 15 unpacked · 1 error.' } else { 'Preview complete · 0 files changed.' }
                $null = Wait-ReviewStatus $root $status $expected
                if ($key -eq 'setup') { (Get-ReviewControl $root $start).SetFocus() }
            }
            if ($key -eq 'awe-scripts') {
                $catalog = Get-Content -LiteralPath (Join-Path $artwork 'demo/models/awe-scripts/catalog.json') -Raw | ConvertFrom-Json
                if ('awe-folder-overview' -in $Screens -or 'awe-folder-reports' -in $Screens) {
                    $jimmy = $catalog.sources | Where-Object id -eq 'jimmy'
                    Invoke-ReviewControl $root 'AweScripts.OpenFolder'
                    Invoke-ReviewControl $root $jimmy.path $accessibleName
                    Invoke-ReviewControl $root 'Data.Tab.Overview'
                    Test-ReviewOverview $root '3299' 'Data.Overview.Group.0' 'Levels'
                    if ('awe-folder-overview' -in $Screens) { Save-ReviewFrame "awe-folder-overview-$width" $frame $gallery }
                    if ('awe-folder-reports' -in $Screens) {
                        Invoke-ReviewControl $root 'Data.Tab.Reports'
                        Select-ReviewTableRow $root 'Reports.Table' 'Level1.gam.txt'
                        $row = Get-ReviewRow (Get-ReviewControl $root 'Reports.Table') 'Level1.gam.txt'
                        $checkbox = $row.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::CheckBox))
                        if ($checkbox) {
                            $checked = $checkbox.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
                            if ($checked.Current.ToggleState -eq 'Off') { $checked.Toggle() }
                        }
                        Wait-ReviewReport $root
                        Save-ReviewFrame "awe-folder-reports-$width" $frame $gallery
                    }
                }
                if ('awe-actors-ase' -in $Screens -or 'awe-actors-grn' -in $Screens) {
                    $actorSources = (Get-Content -LiteralPath (Join-Path $artwork 'demo/models/awe-actors/catalog.json') -Raw | ConvertFrom-Json).sources
                    foreach ($sample in @(@('awe-actors-ase','boy-genius','boy-genius-001'),@('awe-actors-grn','jimmy-negatron','jimmy-negatron-002'))) {
                        if ($sample[0] -notin $Screens) { continue }
                        $installation = $actorSources | Where-Object id -eq $sample[1]
                        $art = $installation.actors | Where-Object id -eq $sample[2]
                        Invoke-ReviewControl $root 'AweScripts.OpenFolder'
                        Invoke-ReviewControl $root $installation.path $accessibleName
                        Invoke-ReviewControl $root 'Data.Tab.Actors'
                        Invoke-ReviewControl $root 'Browser.View.Thumbnails'
                        $tile = Get-ReviewControl $root $art.automationKey
                        $selectionPattern = $null
                        $row = $tile
                        while ($row -and !$row.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$selectionPattern)) {
                            $row = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($row)
                        }
                        if (!$row) { throw "Actor row not found: $($art.automationKey)" }
                        $selectionPattern.Select()
                        $null = Wait-ReviewStatus $root 'Awe.Actors.Status' ("Original artwork: " + $art.artPath)
                        $null = Get-ReviewControl $root 'Awe.Actors.Native.Viewport'
                        Save-ReviewFrame "$($sample[0])-$width" $frame $gallery
                    }
                }
                if (!($Screens | Where-Object { $_ -in 'awe-scripts','awe-archive-data','awe-archive-dialogue','awe-folder-dialogue' })) { continue }
                $source = $catalog.sources | Where-Object id -eq 'lights'
                Invoke-ReviewControl $root 'AweScripts.OpenFolder'
                Invoke-ReviewControl $root $source.path $accessibleName
                if ('awe-folder-dialogue' -in $Screens) {
                    Invoke-ReviewControl $root 'Data.Tab.Dialogue'
                    $tree = Get-ReviewControl $root 'Dialogue.Browse.Tree'
                    $null = Expand-ReviewBranch $tree 'Dialogue\BM_Front.sbt'
                    $null = Expand-ReviewBranch $tree 'BM_Front'
                    $topic = Get-ReviewRow $tree 'a'
                    $topic.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
                    $null = Wait-ReviewStatus $root 'AweFolderDialogue.Title' 'a'
                    $lines = Get-ReviewControl $root 'Dialogue.Lines'
                    $header = Get-ReviewControl $lines 'Dialogue.Lines.GroupHeader'
                    $expand = $null
                    if ($header.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$expand)) { $expand.Invoke() }
                    Select-ReviewTableRow $root 'Dialogue.Lines' '1'
                    $null = Get-ReviewControl $root 'AweScripts.ExportVoice'
                    $null = Wait-ReviewStatus $root 'AweFolderDialogue.SpokenText' 'Welcome to Barg-N-Mart*'
                    $null = Wait-ReviewStatus $root 'AweFolderDialogue.When' '*setchar manager*shocked*'
                    Save-ReviewFrame "awe-folder-dialogue-$width" $frame $gallery
                    Invoke-ReviewControl $root 'AweFolderDialogue.Fields'
                    Select-ReviewTableRow $root 'Dialogue.Lines' '2'
                    Invoke-ReviewControl $root 'AweFolderDialogue.Reading'
                    $null = Wait-ReviewStatus $root 'AweFolderDialogue.SpokenText' '*whipped cream*'
                    $null = Wait-ReviewStatus $root 'AweFolderDialogue.When' '*setchar sb*confused2*'
                }
                Invoke-ReviewControl $root 'Data.Tab.Records'
                $null = Wait-ReviewStatus $root 'AweScripts.Status' 'BM_Front.sbt *31 lines'
                Invoke-ReviewControl $root 'AweScripts.DetailsTab'
                Select-ReviewTableRow $root 'AweScripts.Items' '1'
                $null = Get-ReviewControl $root 'AweScripts.ExportVoice'
            }
            if ($key -eq 'oregon-assets') {
                Invoke-ReviewControl $root 'Oregon.Assets.Folder'
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 2'
                Save-ReviewFrame "oregon-assets-midi-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Filter' $accessibleName
                Invoke-ReviewControl $root 'LooseWav' $accessibleName
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 1'
                Save-ReviewFrame "oregon-assets-recording-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Oregon.Assets.File'
                Invoke-ReviewControl $root 'Filter' $accessibleName
                Invoke-ReviewControl $root 'EmbeddedWav' $accessibleName
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 1'
                Save-ReviewFrame "oregon-assets-embedded-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Oregon.Assets.File'
                continue
            }
            if ($key -eq 'awe-meshes') {
                $null = Wait-ReviewStatus $root 'Awe.Actors.Status' 'Original artwork*jimmybase.grn'
                $null = Get-ReviewControl $root 'Awe.Actors.Native.Viewport'
                foreach ($tab in @(@(0, 'Details'), @(1, 'Export'), @(2, 'Source checks'))) {
                    $picker = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                        [System.Windows.Automation.PropertyCondition]::new($automationId, 'Awe.Meshes.Picker'))
                    if ($picker -and !$picker.Current.IsOffscreen) {
                        Select-MenuOption $root 'Awe.Meshes.Picker' $tab[1]
                    } else {
                        Invoke-ReviewControl $root ('Awe.Meshes.Tab' + $tab[0])
                    }
                    if ($tab[0] -eq 1) {
                        if (!(Get-ReviewControl $root 'Awe.Meshes.Textures').Current.IsEnabled) {
                            throw 'Missing Jimmy texture export.'
                        }
                    }
                    if ($tab[0] -eq 2) {
                        Invoke-ReviewControl $root 'Awe.Meshes.Inspect'
                        $null = Wait-ReviewStatus $root 'Awe.Meshes.CheckStatus' 'jimmybase.grn*Both files match'
                    }
                    Save-ReviewFrame "awe-meshes-$($tab[0])-$width" $frame $gallery $maps
                    if ($tab[0] -eq 1) {
                        $sourceOptions = Get-ReviewControl $root 'Awe.Meshes.Source'
                        $sourceExpander = $sourceOptions.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
                        if ($sourceExpander.Current.ExpandCollapseState -ne 'Expanded') { $sourceExpander.Expand() }
                        Select-MenuOption $root 'Awe.Meshes.Source.Action' 'Prepare Blender package'
                        Select-MenuOption $root 'Awe.Meshes.Source.Clip' 'jimmyidle.grn'
                        Invoke-ReviewControl $root 'Awe.Meshes.Source.Review'
                        $null = Wait-ReviewStatus $root 'Awe.Meshes.Source.Result' 'Enter positive meters*'
                        Save-ReviewFrame "awe-meshes-package-$width" $frame $gallery $maps
                        Select-MenuOption $root 'Awe.Meshes.Source.Action' 'Source JSON'
                        Invoke-ReviewControl $root 'Awe.Meshes.Source.Review'
                        $null = Wait-ReviewStatus $root 'Awe.Meshes.Source.Result' '*Unknown units*'
                        Save-ReviewFrame "awe-meshes-json-$width" $frame $gallery $maps
                        $sourceExpander.Collapse()
                    }
                }
                continue
            }
            if ($key -eq 'awe-sounds') {
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 2'
                if (!(Get-ReviewControl $root 'Awe.Audio.Loop').Current.IsEnabled) {
                    throw 'Expected the power plant sampler loop.'
                }
                Save-ReviewFrame "awe-sounds-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Awe.Media.sounds.Folder'
                Invoke-ReviewControl $root 'Boy Genius / OMT recovery' $accessibleName
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 1'
                if ((Get-ReviewControl $root 'Awe.Audio.Loop').Current.IsEnabled) {
                    throw 'The recovered recordings do not have authored loops.'
                }
                Save-ReviewFrame "awe-sounds-recovered-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Awe.Audio.Recovered'
                $null = Get-ReviewControl $root 'No sounds shown' $accessibleName
                Invoke-ReviewControl $root 'Awe.Audio.Recovered'
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 1'
                Invoke-ReviewControl $root 'Awe.Media.sounds.Folder'
                Invoke-ReviewControl $root 'Negatron / DATA1' $accessibleName
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 2'
                continue
            }
            if ($key -eq 'nmt-files') {
                $search = (Get-ReviewControl $root 'Nmt.Files.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $search.SetValue('skhan.psx')
                $null = Get-ReviewControl $root 'Nmt.Files.Render.Tab'
                $viewport = Get-ReviewControl $root 'Nmt.Files.Preview.Viewport'
                Save-ReviewWorldFrame "nmt-files-hangar-$width" $frame $gallery $viewport
                Invoke-ReviewControl $root 'Nmt.Files.Render.Tab'
                $null = Get-ReviewControl $root 'Nmt.Files.FourViews'
                Save-ReviewFrame "nmt-files-render-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Gallery.Neversoft.Files.PreviewRail.Tab'
                $search.SetValue('ware.vab')
                $null = Get-ReviewControl $root 'Nmt.Files.Clip'
                $null = Get-ReviewControl $root 'Save WAV' $accessibleName
                Save-ReviewFrame "nmt-files-sound-$width" $frame $gallery $maps
                Select-MenuOption $root 'Nmt.Files.Audio.Context' 'MIDI settings example'
                if ((Get-ReviewControl $root 'Nmt.Files.Audio.Review').Current.IsEnabled) {
                    throw 'MIDI sample should require both dependencies.'
                }
                Save-ReviewFrame "nmt-files-midi-$width" $frame $gallery $maps
                Select-MenuOption $root 'Nmt.Files.Audio.Context' 'N64 reference example'
                if ((Get-ReviewControl $root 'Nmt.Files.Audio.Review').Current.IsEnabled) {
                    throw 'N64 sample should require its ROM.'
                }
                Save-ReviewFrame "nmt-files-n64-$width" $frame $gallery $maps
                Select-MenuOption $root 'Nmt.Files.Audio.Context' 'Selected VAB bank'
                $search.SetValue('')
                continue
            }
            if ($key -eq 'nmt-mesh') {
                if ('nmt-surfaces' -in $Screens) {
                    Invoke-ReviewControl $root 'NMT.Mesh.OpenFile'
                    Invoke-ReviewControl $root 'CD/skhan.psx' $accessibleName
                    $null = Wait-ReviewStatus $root 'NMT.Mesh.SurfaceStatus' 'Playing both effects'
                    $viewport = Get-ReviewControl $root 'NMT.Mesh.Preview.Viewport'
                    Save-ReviewWorldFrame "nmt-surfaces-$width" $frame $gallery $viewport
                    Invoke-ReviewControl $root 'NMT.Mesh.Pulses'
                    $null = Wait-ReviewStatus $root 'NMT.Mesh.SurfaceStatus' 'Playing texture wibbles'
                    Invoke-ReviewControl $root 'NMT.Mesh.Wibbles'
                    $null = Wait-ReviewStatus $root 'NMT.Mesh.SurfaceStatus' 'Original colors and texture coordinates'
                    Save-ReviewFrame "nmt-surfaces-off-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'NMT.Mesh.Pulses'
                    $null = Wait-ReviewStatus $root 'NMT.Mesh.SurfaceStatus' 'Playing color pulses'
                    Invoke-ReviewControl $root 'NMT.Mesh.Wibbles'
                    $null = Wait-ReviewStatus $root 'NMT.Mesh.SurfaceStatus' 'Playing both effects'
                }
                if ('nmt-rigs' -in $Screens) {
                    Invoke-ReviewControl $root 'NMT.Mesh.OpenFolder'
                    Invoke-ReviewControl $root 'NMT.Mesh.RigFolder'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Mapping' '50 of 50 source tracks mapped*'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Matches' '49 matching*'
                    Save-ReviewFrame "nmt-rigs-character-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'NMT.Rig.File'
                    Invoke-ReviewControl $root 'NMT.Rig.Loose.thps7_human.ske.ngc'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Mapping' '48 of 52 source tracks mapped*'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Matches' '14 matching*'
                    Invoke-ReviewControl $root 'NMT.Rig.Archive'
                    Invoke-ReviewControl $root 'NMT.Rig.Entry.car.ske.ngc'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Message' 'car.ske.ngc*'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Mapping' '48 of 52 source tracks mapped*'
                    Invoke-ReviewControl $root 'NMT.Rig.Archive'
                    Invoke-ReviewControl $root 'NMT.Rig.Entry.thps7_human.ske.ngc'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Source' 'global_s.apk.ngc*'
                    Save-ReviewFrame "nmt-rigs-archive-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'NMT.Rig.Reset'
                    $null = Wait-ReviewStatus $root 'NMT.Rig.Matches' '49 matching*'
                }
                if ('nmt-mesh' -notin $Screens -and 'nmt-rigs' -notin $Screens) { continue }
                Invoke-ReviewControl $root 'NMT.Mesh.OpenFolder'
                Invoke-ReviewControl $root 'Skater model review' $accessibleName
                $null = Wait-ReviewStatus $root 'NMT.Mesh.Title' 'skater_m.skn'
                if ('nmt-mesh' -notin $Screens) { continue }
                Invoke-ReviewControl $root 'Browser.View.Thumbnails'
                Invoke-ReviewControl $root 'NMT.Mesh.Panel.Animations'
                $viewport = Get-ReviewControl $root 'NMT.Mesh.Preview.Viewport'
                Save-ReviewWorldFrame "nmt-mesh-$width" $frame $gallery $viewport
                continue
            }
            if ($key -eq 'nmt-scripts') {
                $null = Wait-ReviewStatus $root 'Scripts.Status' 'skhan_t.trg *713 items'
                $null = Get-ReviewControl $root 'Scripts.Nodes'
                if (!(Get-ReviewControl $root 'Scripts.ContentsTab').Current.IsEnabled) { throw 'Hangar bytes are unavailable.' }
            }
            if ($key -eq 'nmt-overview') {
                Test-ReviewOverview $root 'Levels' 'Data.Overview.Group.0' 'Decoded records'
            }
            if ($key -in 'bmt-overview','oregon-catalog') {
                Invoke-ReviewControl $root 'Data.Tab.Overview'
            }
            if ($key -eq 'bmt-overview') {
                Test-ReviewOverview $root 'AMEF' 'Data.Overview.Heading' '*778*666*'
            }
            if ($key -eq 'bmt-coverage') {
                $null = Get-ReviewControl $root 'BethesdaFile.Gap.1'
            }
            if ($key -eq 'oregon-catalog') {
                $null = Get-ReviewControl $root 'Catalog.Contents.Go'
                $null = Get-ReviewControl $root '19 visible · 0 checked · 19 of 521 source assets sampled' $accessibleName
            }
            if ($key -eq 'oregon-catalog' -and 'guidebook' -in $Screens) {
                Invoke-ReviewControl $root 'Catalog.OpenFolder'
                Invoke-ReviewControl $root 'Data.Tab.Layouts'
                $null = Wait-ReviewStatus $root 'Guidebook.Number' 'Page 14 of 73'
                Save-ReviewFrame "guidebook-$width" $frame $gallery
                Invoke-ReviewControl $root 'Next' $accessibleName
                $null = Wait-ReviewStatus $root 'Guidebook.Number' 'Page 15 of 73'
                Invoke-ReviewControl $root 'Open record' $accessibleName
                $null = Get-ReviewControl $root 'Chinook Indians' $accessibleName
                Invoke-ReviewControl $root 'Browse guidebook entries' $accessibleName
                $null = Wait-ReviewStatus $root 'GuideRecord.Number' 'Page 15 of 73'
                Invoke-ReviewControl $root 'All Win95 records' $accessibleName
                Invoke-ReviewControl $root 'Browse guidebook entries' $accessibleName
                Invoke-ReviewControl $root 'Open guidebook page' $accessibleName
                Invoke-ReviewControl $root 'Previous' $accessibleName
                $null = Wait-ReviewStatus $root 'Guidebook.Number' 'Page 14 of 73'
                Invoke-ReviewControl $root 'Data.Tab.Overview'
                Restore-ReviewOregonModule $root $artwork
            }
            if ($key -eq 'maps' -and 'map-catalog' -in $Screens) {
                Test-WorldCatalog $root $width $frame $gallery $maps
            }
            if ($key -eq 'bmt-diagnostics') {
                $null = Wait-ReviewStatus $root 'Diagnostics.Updated' 'Control Gallery*'
                $null = Get-ReviewControl $root 'Diagnostics.Resources'
                Save-ReviewFrame "bmt-diagnostics-live-$width" $frame $gallery
                Select-MenuOption $root 'Diagnostics.Source' 'Registry example'
                $null = Wait-ReviewStatus $root 'Diagnostics.Total' '32.0 MB'
                if ((Get-ReviewControl $root 'Diagnostics.Pause').Current.IsEnabled) {
                    throw 'A fixed registry example must not offer live refresh.'
                }
            }
            if ($key -in $Screens) { Save-ReviewFrame "$key-$width" $frame $gallery }
            if ($key -eq 'bmt-overview' -and $key -in $Screens) {
                Invoke-ReviewControl $root 'BethesdaFile.Order'
                foreach ($plugin in 'FalloutNV.esm','DeadMoney.esm','HonestHearts.esm','OldWorldBlues.esm') {
                    Select-MenuOption $root 'Order.Available' $plugin
                    Invoke-ReviewControl $root 'Order.Add'
                }
                Invoke-ReviewControl $root 'Order.Compare'
                $null = Wait-ReviewStatus $root 'Order.Count' '670 of 670 overlaps *62 flagged'
                $find = (Get-ReviewControl $root 'Order.Find').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $find.SetValue('00029FB1')
                $null = Wait-ReviewStatus $root 'Order.Winner' 'File 00029FB1 *OldWorldBlues.esm*Set'
                Save-ReviewFrame "bmt-overlaps-$width" $frame $gallery $maps
                $find.SetValue('')
                Select-MenuOption $root 'Order.Filter' 'Flag set'
                $null = Wait-ReviewStatus $root 'Order.Count' '62 of 670 overlaps *62 flagged'
                Invoke-ReviewControl $root 'Back to order' $accessibleName
                Invoke-ReviewControl $root 'Order.Up'
                Invoke-ReviewControl $root 'Order.Up'
                Invoke-ReviewControl $root 'Order.Compare'
                (Get-ReviewControl $root 'Order.Find').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('00029FB1')
                $null = Wait-ReviewStatus $root 'Order.Winner' 'File 00029FB1 *DeadMoney.esm*Clear'
                Invoke-ReviewControl $root 'Back to order' $accessibleName
                Invoke-ReviewControl $root 'Cancel' $accessibleName
            }
            if ($key -eq 'bmt-diagnostics') {
                Select-MenuOption $root 'Diagnostics.Source' 'Live Gallery'
                $null = Wait-ReviewStatus $root 'Diagnostics.Updated' 'Control Gallery*'
            }
            if (($key -eq 'nmt-overview' -and 'nmt-records' -in $Screens) -or
                ($key -eq 'oregon-catalog' -and 'oregon-records' -in $Screens)) {
                $recordsKey = if ($key -eq 'oregon-catalog') { 'oregon-records' } else { 'nmt-records' }
                if ($key -eq 'oregon-catalog') { Invoke-ReviewControl $root 'Catalog.OpenFolder' }
                Invoke-ReviewControl $root 'Data.Tab.Records'
                $browse = Get-ReviewControl $root 'Records.Browse'
                if ($browse.Current.IsOffscreen) { throw "The $recordsKey list is hidden." }
                Save-ReviewFrame "$recordsKey-$width" $frame $gallery $maps
                if ($recordsKey -eq 'nmt-records') { Test-ReviewNeversoftRecordLinks $root }
                Invoke-ReviewControl $root 'Data.Tab.Overview'
                if ($key -eq 'oregon-catalog') {
                    Restore-ReviewOregonModule $root $artwork
                }
            }
            if ($key -eq 'nmt-overview' -and 'nmt-layouts' -in $Screens) {
                Invoke-ReviewControl $root 'NMT.Data.OpenFolder'
                Invoke-ReviewControl $root "Tony Hawk's Underground 2/Game/Data" $accessibleName
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Status' 'Schematic * 7 of 19 items shown * 1 unknown'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Item.66' 'SCREEN MODE'
                Save-ReviewFrame "nmt-layouts-pc-$width" $frame $gallery $maps
                Select-MenuOption $root 'Layouts.Thug2.Platform' 'Xbox'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Item.64' 'ADJUST GAMMA'
                Invoke-ReviewControl $root 'Layouts.Thug2.Net'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Status' 'Schematic * 4 of 19 items shown * 3 unknown'
                Select-MenuOption $root 'Layouts.Thug2.Mode' 'Lobby'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Status' 'Schematic * 4 of 19 items shown * 8 unknown'
                Invoke-ReviewControl $root 'Layouts.Thug2.Hidden'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Item.66' 'SCREEN MODE, Condition false'
                Save-ReviewFrame "nmt-layouts-lobby-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Layouts.Thug2.Hidden'
                Invoke-ReviewControl $root 'Layouts.Thug2.Net'
                Select-MenuOption $root 'Layouts.Thug2.Mode' 'Single session'
                Select-MenuOption $root 'Layouts.Thug2.Platform' 'PC'
                Select-MenuOption $root 'Layouts.Thug2.View' 'Authored list'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Status' '19 authored item declarations'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Count' '9 menus'
                Select-ReviewTableRow $root 'Layouts.Thug2.Items' 'SAVE GAME'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Selection' 'SAVE GAME'
                Save-ReviewFrame "nmt-layouts-authored-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Layouts.Thug2.Header'
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Selection' 'OPTIONS'
                Select-MenuOption $root 'Layouts.Thug2.View' 'Preview'
                Invoke-ReviewControl $root 'NMT.Data.OpenFile'
                Invoke-ReviewControl $root 'gamemenu_pause.qb' $accessibleName
                $null = Wait-ReviewStatus $root 'Layouts.Thug2.Status' 'Schematic * of 39 items shown*'
                $baseline = Get-Content -LiteralPath (Join-Path $artwork 'demo/models/neversoft-data/t2.json') -Raw | ConvertFrom-Json
                Invoke-ReviewControl $root 'NMT.Data.OpenFolder'
                Invoke-ReviewControl $root $baseline.folder $accessibleName
                Invoke-ReviewControl $root 'Data.Tab.Overview'
            }
            if ($key -eq 'nmt-scripts' -and $width -eq 1280) {
                Select-ReviewTableRow $root 'Scripts.Nodes' '#000'
                $null = Wait-ReviewStatus $root 'StructuredDetails.Title' 'RESTART'
                Save-ReviewFrame "hangar-node-$width" $frame $gallery
                Invoke-ReviewControl $root 'Scripts.OpenFolder'
                $catalog = Get-Content -LiteralPath (Join-Path $artwork 'demo/models/neversoft-scripts/catalog.json') -Raw | ConvertFrom-Json
                Invoke-ReviewControl $root $catalog.sources[0].path $accessibleName
                $null = Wait-ReviewStatus $root 'Scripts.Status' 'skhan_t.trg *713 items'
            }
            if ($key -eq 'awe-scripts' -and 'awe-archive-dialogue' -in $Screens) {
                Invoke-ReviewControl $root 'AweScripts.OpenArchive'
                Invoke-ReviewControl $root 'Employee of the Month / data1.cab' $accessibleName
                Invoke-ReviewControl $root 'Data.Tab.Records'
                $null = Wait-ReviewStatus $root 'AweArchive.Status' '1440 of 1440 records visible*'
                $archiveSearch = (Get-ReviewControl $root 'AweArchive.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $archiveSearch.SetValue('sceneart/c4l4s5.omt')
                $null = Wait-ReviewStatus $root 'AweArchive.Status' '1 of 1440 records visible*0 selected*'
                Select-ReviewTableRow $root 'AweArchive.Entries' 'sceneart/c4l4s5.omt'
                $null = Wait-ReviewStatus $root 'AweArchive.Inspected' 'sceneart/c4l4s5.omt'
                Invoke-ReviewControl $root 'AweArchive.Check.records/00001026'
                $null = Wait-ReviewStatus $root 'AweArchive.Plan' '1 original file * OMT kept intact'
                Invoke-ReviewControl $root 'AweArchive.Expand'
                $null = Wait-ReviewStatus $root 'AweArchive.Plan' '1 OMT * 3 files after expansion'
                Save-ReviewFrame "awe-archive-expand-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'AweArchive.Clear'
                Invoke-ReviewControl $root 'Data.Tab.Dialogue'
                $tree = Get-ReviewControl $root 'Dialogue.Browse.Tree'
                $null = Expand-ReviewBranch $tree 'dialogue/c1l2s1.sb2'
                $null = Expand-ReviewBranch $tree '121'
                $topic = Get-ReviewRow $tree 'A'
                $topic.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
                $null = Wait-ReviewStatus $root 'AweArchiveDialogue.Origin' 'dialogue/c1l2s1.sb2 * records/*'
                $lines = Get-ReviewControl $root 'Dialogue.Lines'
                $header = Get-ReviewControl $lines 'Dialogue.Lines.GroupHeader'
                $expand = $null
                if ($header.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$expand)) { $expand.Invoke() }
                Select-ReviewTableRow $root 'Dialogue.Lines' '0'
                $null = Wait-ReviewStatus $root 'AweArchiveDialogue.SpokenText' '*faithful customer*'
                Select-ReviewTableRow $root 'Dialogue.Lines' '7'
                $null = Wait-ReviewStatus $root 'AweArchiveDialogue.When' '*Povent*emoexplain*'
                Invoke-ReviewControl $root 'AweArchiveDialogue.Fields'
                Save-ReviewFrame "awe-archive-fields-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'AweArchiveDialogue.Reading'
                if ($height -ge 1440) {
                    Select-ReviewTableRow $root 'Dialogue.Lines' '17'
                    $null = Wait-ReviewStatus $root 'AweArchiveDialogue.SpokenText' '*wonderful to see you*'
                }
                Save-ReviewFrame "awe-archive-dialogue-$width" $frame $gallery $maps
                $water = Get-Content -LiteralPath (Join-Path $artwork 'demo/models/awe-archive/water.json') -Raw | ConvertFrom-Json
                Invoke-ReviewControl $root 'AweScripts.OpenArchive'
                Invoke-ReviewControl $root $water.path $accessibleName
                Invoke-ReviewControl $root 'Data.Tab.Records'
                $null = Wait-ReviewStatus $root 'AweArchive.Status' $water.status
                $tab = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                    [System.Windows.Automation.PropertyCondition]::new($automationId,'Data.Tab.Dialogue'))
                if ($tab -and !$tab.Current.IsOffscreen) { throw 'Dialogue should be absent for water.omt.' }
            }
            if ($key -eq 'awe-scripts' -and ('awe-archive-overview' -in $Screens -or 'awe-archive-data' -in $Screens)) {
                $archive = Get-Content -LiteralPath (Join-Path $artwork 'demo/models/awe-archive/water.json') -Raw | ConvertFrom-Json
                Invoke-ReviewControl $root 'AweScripts.OpenArchive'
                Invoke-ReviewControl $root $archive.path $accessibleName
                if ('awe-archive-overview' -in $Screens) {
                    Invoke-ReviewControl $root 'Data.Tab.Overview'
                    # water.omt has no totals heading. Its empty Tables group retains index 0.
                    Test-ReviewOverview $root 'Image' 'Data.Overview.Group.1' 'Records by type'
                    $null = Get-ReviewControl $root 'Data.Overview.OpenRecords'
                    Save-ReviewFrame "awe-archive-overview-$width" $frame $gallery $maps
                }
                if ('awe-archive-data' -in $Screens) {
                    Invoke-ReviewControl $root 'Data.Tab.Records'
                    $null = Wait-ReviewStatus $root 'AweArchive.Status' $archive.status
                    $null = Wait-ReviewStatus $root 'AweArchive.Inspected' 'Canv/water'
                    Save-ReviewFrame "awe-archive-data-$width" $frame $gallery $maps
                    Invoke-ReviewControl $root 'AweArchive.Check.records/00000000'
                    $archiveSearch = (Get-ReviewControl $root 'AweArchive.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                    $archiveSearch.SetValue('Material #180')
                    $null = Wait-ReviewStatus $root 'AweArchive.Inspected' '3DMa/Material #180'
                    $null = Wait-ReviewStatus $root 'AweArchive.Status' '1 of 14 records visible*1 selected*'
                    Invoke-ReviewControl $root 'AweArchive.SelectVisible'
                    $archiveSearch.SetValue('absent entry')
                    $null = Wait-ReviewStatus $root 'AweArchive.Status' '0 of 14 records visible*2 selected*'
                    Invoke-ReviewControl $root 'AweArchive.ClearFilters'
                    $null = Wait-ReviewStatus $root 'AweArchive.Status' '14 of 14 records visible*2 selected*'
                    Invoke-ReviewControl $root 'AweArchive.Clear'
                    $null = Wait-ReviewStatus $root 'AweArchive.Status' $archive.status
                }
            }
            $reportKey = if ($key -eq 'bmt-overview') { 'bmt-reports' } elseif ($key -eq 'oregon-catalog') { 'reports' }
            if ($reportKey -and $reportKey -in $Screens) {
                Invoke-ReviewControl $root 'Data.Tab.Reports'
                Wait-ReviewReport $root
                $fileSearch = Get-ReviewControl $root 'Browser.Search'
                if ($fileSearch.Current.IsOffscreen) { throw 'The report filename search is hidden.' }
                Save-ReviewFrame "$reportKey-$width" $frame $gallery
                if ($width -eq $Widths[-1]) {
                    $isBethesda = $reportKey -eq 'bmt-reports'
                    if ((Get-ReviewControl $root 'Reports.ExportSelected').Current.IsEnabled -ne $isBethesda) {
                        throw 'Unexpected focused-report export state.'
                    }
                    Invoke-ReviewControl $root 'Reports.Find'
                    $query = Get-ReviewControl $root 'Reports.Preview.Search'
                    $term = if ($isBethesda) { 'Summary' } else { 'OREGON32' }
                    $query.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($term)
                    Invoke-ReviewControl $root 'Reports.Preview.SearchRun'
                    $null = Wait-ReviewStatus $root 'Reports.Preview.SearchResults' '1 of *'
                    Invoke-ReviewControl $root 'Reports.Preview.Find'
                    $null = Wait-ReviewStatus $root 'Reports.Preview.SearchResults' '2 of *'
                    $filterValue = $fileSearch.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                    $filterValue.SetValue('summary')
                    $null = Get-ReviewControl (Get-ReviewControl $root 'Reports.Table') $(if ($isBethesda) { 'summary.txt' } else { 'resource-summary.csv' }) $accessibleName
                    $filterValue.SetValue('')
                }
                Invoke-ReviewControl $root 'Data.Tab.Overview'
            }
            if ($key -eq 'bmt-overview' -and $width -eq $Widths[-1]) {
                Invoke-ReviewControl $root 'BethesdaFile.Folder'
                Invoke-ReviewControl $root 'Fallout New Vegas/Data' $accessibleName
                $null = Wait-ReviewStatus $root 'Data.Overview.Heading' '*465,016*121,838*'
            }
            if ($key -eq 'bmt-coverage' -and ('bmt-file-overview' -in $Screens -or 'bmt-file-reports' -in $Screens)) {
                if ('bmt-file-overview' -in $Screens) {
                    Invoke-ReviewControl $root 'Data.Tab.Overview'
                    $null = Get-ReviewControl $root 'Data.Overview.Heading'
                    Save-ReviewFrame "bmt-file-overview-$width" $frame $gallery $maps
                }
                if ('bmt-file-reports' -in $Screens) {
                    Invoke-ReviewControl $root 'Data.Tab.Reports'
                    Wait-ReviewReport $root
                    $null = Get-ReviewControl (Get-ReviewControl $root 'Reports.Table') 'dialogue_tree.txt' $accessibleName
                    Save-ReviewFrame "bmt-file-reports-$width" $frame $gallery $maps
                }
                Invoke-ReviewControl $root 'Data.Tab.Coverage'
            }
            if ($key -eq 'bmt-coverage' -and 'bmt-coverage' -in $Screens) {
                Invoke-ReviewControl $root 'BethesdaFile.Sort.2'
                Invoke-ReviewControl $root 'BethesdaFile.Gap.4'
                $null = Wait-ReviewStatus $root 'BethesdaFile.Hex.Range' '*3410*'
                Save-ReviewFrame "bmt-raw-$width" $frame $gallery
                Test-RawViewLayout $root
                Save-ReviewFrame "bmt-raw-options-$width" $frame $gallery
                $offsetBox = (Get-ReviewControl $root 'BethesdaFile.Hex.Offset').GetCurrentPattern(
                    [System.Windows.Automation.ValuePattern]::Pattern)
                if ($offsetBox.Current.Value -ne '00003410') { throw 'Raw View did not show the selected gap in hex.' }
                Select-MenuOption $root 'BethesdaFile.Hex.OffsetFormat' 'Dec'
                if ($offsetBox.Current.Value -ne '13328') { throw 'Decimal display moved the gap offset.' }
                Select-MenuOption $root 'BethesdaFile.Hex.OffsetFormat' 'Hex'
                if ($offsetBox.Current.Value -ne '00003410') { throw 'Returning to hex moved the gap offset.' }
                Select-MenuOption $root 'BethesdaFile.Hex.View' 'Hex'
                $null = Wait-ReviewStatus $root 'BethesdaFile.Hex.Range' '*3410*'
                Select-MenuOption $root 'BethesdaFile.Hex.View' 'Text'
                Select-MenuOption $root 'BethesdaFile.Hex.View' 'Hex and text'
                Invoke-ReviewControl $root 'BethesdaFile.Hex.ViewOptions'
                $null = Wait-ReviewStatus $root 'BethesdaFile.Hex.Range' '*3410*'
                $null = Wait-ReviewStatus $root 'BethesdaFile.FileCount' '1 of 1'
                $filter = (Get-ReviewControl $root 'BethesdaFile.FilterFiles').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $filter.SetValue('no-such-carved-file')
                $null = Wait-ReviewStatus $root 'BethesdaFile.FileCount' '0 of 1'
                $filter.SetValue('dds')
                $null = Wait-ReviewStatus $root 'BethesdaFile.FileCount' '1 of 1'
                $filter.SetValue('')
                Invoke-ReviewControl $root 'BethesdaFile.ToggleFiles'
                Invoke-ReviewControl $root 'BethesdaFile.ToggleFiles'
                Invoke-ReviewControl $root 'Data.Tab.Coverage'
                Invoke-ReviewControl $root 'BethesdaFile.Sort.0'
                if ($width -eq $Widths[-1]) {
                    Invoke-ReviewControl $root 'BethesdaFile.Open'
                    Invoke-ReviewControl $root 'GunRunnersArsenal.esm' $accessibleName
                    $null = Get-ReviewControl $root 'Select Analyze to read this file.' $accessibleName
                    Invoke-ReviewControl $root 'BethesdaFile.Analyze'
                    $null = Wait-ReviewStatus $root 'Data.Overview.Heading' '*778*666*'
                    if ($root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                        [System.Windows.Automation.PropertyCondition]::new($automationId, 'Data.Tab.Coverage'))) {
                        throw 'The plugin source retained a dump-only Coverage Gaps tab.'
                    }
                    Invoke-ReviewControl $root 'BethesdaFile.Open'
                    Invoke-ReviewControl $root 'NewVegas-Review.dmp' $accessibleName
                    Invoke-ReviewControl $root 'BethesdaFile.Analyze'
                    Invoke-ReviewControl $root 'Data.Tab.Coverage'
                    Invoke-ReviewControl $root 'BethesdaFile.Gap.1'
                    $null = Wait-ReviewStatus $root 'BethesdaFile.Hex.Range' '*D0*'
                }
            }
            if ($width -eq $Widths[-1] -and $key -eq 'oregon-catalog') {
                $firstId = 'OREGON32.DLL#type=id:0006&name=id:0005&language=0409'
                $null = Wait-ReviewStatus $root 'Catalog.Identity' $firstId
                $null = Get-ReviewControl $root 'Catalog.CopyId'
                $search = (Get-ReviewControl $root 'Catalog.Search').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $search.SetValue('BitmapDescriptor')
                $null = Wait-ReviewStatus $root 'Catalog.Count' '3 visible * 0 checked *'
                $null = Wait-ReviewStatus $root 'Catalog.Identity' $firstId
                Invoke-ReviewControl $root 'Catalog.Reveal'
                $null = Wait-ReviewStatus $root 'Catalog.Count' '19 visible * 0 checked *'
                Invoke-ReviewControl $root 'Check visible assets' $accessibleName
                $null = Get-ReviewControl $root '19 visible · 19 checked · 19 of 521 source assets sampled' $accessibleName
                Invoke-ReviewControl $root 'Catalog.OpenFolder'
                $null = Get-ReviewControl $root '36 visible · 0 checked · 36 of 1,129 source assets sampled' $accessibleName
                $search = (Get-ReviewControl $root 'Search catalog' $accessibleName).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $search.SetValue('RcDataText')
                $null = Wait-ReviewStatus $root 'Catalog.Count' '4 visible * 0 checked *'
                Select-ReviewTableRow $root 'Catalog.Entries' 'OREGON32.DLL#type=id:000a&name=id:5dc1&language=0409'
                $null = Wait-ReviewStatus $root 'Catalog.Contents.Range' 'Bytes 0*'
                Invoke-ReviewControl $root 'Check visible assets' $accessibleName
                $null = Wait-ReviewStatus $root 'Catalog.Count' '4 visible * 4 checked *'
                Invoke-ReviewControl $root 'Catalog.Sort.SizeBytes'
                $search.SetValue('OREGON.INI')
                $null = Wait-ReviewStatus $root 'Catalog.Count' '1 visible * 4 checked *'
                $null = Wait-ReviewStatus $root 'Catalog.Identity' 'OREGON32.DLL#type=id:000a&name=id:5dc1&language=0409'
                Select-ReviewTableRow $root 'Catalog.Entries' 'OREGON.INI'
                $null = Wait-ReviewStatus $root 'Catalog.Contents.Range' 'Bytes 0*43*'
                Invoke-ReviewControl $root 'Catalog.Reload'
                $null = Get-ReviewControl $root '36 visible · 0 checked · 36 of 1,129 source assets sampled' $accessibleName
            }
            if ($width -eq $Widths[-1] -and $key -eq 'unpack') {
                Invoke-ReviewControl $root 'Operation.Unpack.Browse'
                [Windows.Forms.SendKeys]::SendWait('{HOME}{ENTER}')
                $null = Wait-ReviewStatus $root $status 'Scan complete.'
                Invoke-ReviewControl $root 'Operation.Unpack.Start'
                $null = Wait-ReviewStatus $root $status 'Finished · 0 unpacked · 1 error.'
            }
            if ($width -eq $Widths[-1] -and $key -eq 'setup') {
                Invoke-ReviewControl $root 'Operation.Setup.Apply'
                $null = Wait-ReviewStatus $root $status 'Finished · 5 files changed in the sample installation.'
                (Get-ReviewControl $root 'Operation.Setup.Mode').SetFocus()
                [Windows.Forms.SendKeys]::SendWait('{END}')
                $restore = Get-ReviewControl $root 'Operation.Setup.Apply'
                if ($restore.Current.Name -ne 'Restore installation') { throw 'Restore mode did not become active.' }
                Invoke-ReviewControl $root 'Operation.Setup.Apply'
                Invoke-ReviewControl $root 'Operation.Setup.Cancel'
                $stopped = Wait-ReviewStatus $root $status 'Canceled · * completed file changes retained.'
                if ($stopped -notmatch 'Canceled · ([1-4]) completed') { throw "Expected partial restore, observed $stopped" }
                $remaining = 5 - [int]$Matches[1]
                Invoke-ReviewControl $root 'Operation.Setup.Apply'
                $null = Wait-ReviewStatus $root $status "Finished · $remaining files changed in the sample installation."
            }
            if ($key -eq 'maps' -and 'nmt-levels' -in $Screens) {
                Select-MenuOption $root 'Map.Source' 'Hangar'
                $viewport = Get-ReviewControl $root 'Maps.Hangar.Viewport'
                Save-ReviewWorldFrame "nmt-levels-$width" $frame $gallery $viewport
                Select-MenuOption $root 'Map.Source' 'Mojave'
            }
            if ($key -eq 'maps' -and 'nmt-worldzone' -in $Screens) {
                Select-MenuOption $root 'Map.Source' 'Hangar'
                Invoke-ReviewControl $root 'Explore.OpenFile'
                Invoke-ReviewControl $root 'Levels.Open.thaw'
                $null = Wait-ReviewStatus $root 'Maps.Worldzone.Image' 'Day*640*'
                Set-ReviewPixelSwitch $root 'Maps.Worldzone.Compare' $true
                $null = Wait-ReviewStatus $root 'Maps.Worldzone.Image' 'Day 50%*Night 50%*'
                Save-ReviewFrame "nmt-worldzone-$width" $frame $gallery $maps
                Select-MenuOption $root 'Maps.Worldzone.Lighting' 'Night'
                $null = Wait-ReviewStatus $root 'Maps.Worldzone.Image' 'Night*'
                Invoke-ReviewControl $root 'Select all' $accessibleName
                Invoke-ReviewControl $root 'Maps.Worldzone.Export'
                $null = Wait-ReviewStatus $root 'Maps.Worldzone.Scope' 'Santa Monica*Day*'
                Save-ReviewFrame "nmt-worldzone-export-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Display' $accessibleName
                Select-MenuOption $root 'Maps.Worldzone.Lighting' 'Day'
                Invoke-ReviewControl $root 'Clear selection' $accessibleName
                Select-MenuOption $root 'Map.Source' 'Mojave'
            }
            if ($key -eq 'maps' -and 'nmt-gbc' -in $Screens) {
                Select-MenuOption $root 'Map.Source' 'Hangar'
                Invoke-ReviewControl $root 'Explore.OpenFolder'
                Invoke-ReviewControl $root 'Levels.Open.gbc2'
                $null = Wait-ReviewStatus $root 'Maps.GBC.Image' 'level_00*Artwork'
                Select-MenuOption $root 'Maps.GBC.Layer' 'Collision diagnostic'
                $null = Wait-ReviewStatus $root 'Maps.GBC.Image' 'level_00*Height profile'
                Save-ReviewFrame "nmt-gbc-height-$width" $frame $gallery $maps
                Invoke-ReviewControl $root 'Explore.OpenFile'
                Invoke-ReviewControl $root 'Levels.Open.gbc3'
                $null = Wait-ReviewStatus $root 'Maps.GBC.Image' 'RIO*Initial map*'
                Select-MenuOption $root 'Maps.GBC.State' 'Map copy 10'
                $null = Wait-ReviewStatus $root 'Maps.GBC.Image' 'RIO*Map copy 10*Artwork'
                Save-ReviewFrame "nmt-gbc-rio-$width" $frame $gallery $maps
                Select-MenuOption $root 'Map.Source' 'Mojave'
            }
            if ($key -eq 'maps' -and 'nmt-gba-render' -in $Screens) {
                Select-MenuOption $root 'Map.Source' 'THPS2 · Game Boy Advance'
                Invoke-ReviewControl $root 'Maps.GBA.Orbit'
                $viewport = Get-ReviewControl $root 'Maps.GBA.Terrain.Viewport'
                Invoke-ReviewControl $root 'Maps.GBA.Export'
                $null = Wait-ReviewStatus $root 'Maps.GBA.Scope' 'Hangar*'
                Select-MenuOption $root 'Maps.GBA.Projection' 'Trimetric'
                Select-MenuOption $root 'Maps.GBA.Direction' 'From the NW'
                $null = Wait-ReviewStatus $root 'Maps.GBA.Angles' '120°*25*'
                Invoke-ReviewControl $root 'Maps.GBA.Test'
                $null = Get-ReviewControl $root 'Hangar render preview' $accessibleName
                Save-ReviewWorldFrame "nmt-gba-render-$width" $frame $gallery $viewport
                Invoke-ReviewControl $root 'Maps.GBA.Flat'
                Select-MenuOption $root 'Map.Source' 'Mojave'
            }
            if ($key -eq 'maps' -and 'oregon' -in $Screens) {
                $choose = {
                    param($control,$name)
                    (Get-ReviewControl $root $control).GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                    Invoke-ReviewControl $root $name $accessibleName
                }
                & $choose 'Map.Source' 'Oregon Trail'
                & $choose 'Oregon.Maps.Details' 'Travel'
                $slider = (Get-ReviewControl $root 'Oregon.Maps.Distance').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
                $slider.SetValue(340)
                $null = Wait-ReviewStatus $root 'Oregon.Maps.Next' '*Chimney Rock*'
                $viewport = Get-ReviewControl $root 'World.Map'
                Save-ReviewWorldFrame "oregon-$width" $frame $gallery $viewport
                if ($width -eq 1280) {
                    # Test itinerary mileage separately from the earlier endpoint of the map polyline.
                    $assertTrailPosition = {
                        param([int]$Mile, [int]$End, [string]$Status)
                        $null = Wait-ReviewStatus $root 'Oregon.Maps.Next' $Status
                        $current = $slider.Current
                        if ($current.Value -ne $Mile -or $current.Maximum -ne $End) {
                            throw "Expected mile $Mile of $End, observed $($current.Value) of $($current.Maximum)."
                        }
                    }
                    Invoke-ReviewControl $root 'Oregon.Maps.Visit.7'
                    & $assertTrailPosition 933 1940 'South Pass*Next Green River Crossing*'
                    Invoke-ReviewControl $root 'Oregon.Maps.Fork.8.Via'
                    & $assertTrailPosition 933 2034 'South Pass*Next Fort Bridger*'
                    Save-ReviewWorldFrame "oregon-south-pass-$width" $frame $gallery $viewport
                    Invoke-ReviewControl $root 'Next stop' $accessibleName
                    & $assertTrailPosition 990 2034 'Fort Bridger*Next Green River Crossing*'
                    Invoke-ReviewControl $root 'Previous stop' $accessibleName
                    & $assertTrailPosition 933 2034 'South Pass*Next Fort Bridger*'
                    Invoke-ReviewControl $root 'Oregon.Maps.Visit.14'
                    & $assertTrailPosition 1809 2034 'Grande Ronde*Next The Dalles*'
                    Invoke-ReviewControl $root 'Oregon.Maps.Fork.15.Via'
                    & $assertTrailPosition 1809 2084 'Grande Ronde*Next Fort Walla Walla*'
                    Invoke-ReviewControl $root 'Oregon.Maps.Fork.8.Direct'
                    & $assertTrailPosition 1715 1990 'Grande Ronde*Next Fort Walla Walla*'
                    Save-ReviewWorldFrame "oregon-grande-ronde-$width" $frame $gallery $viewport
                    Invoke-ReviewControl $root 'Oregon.Maps.Visit.17'
                    & $assertTrailPosition 1990 1990 'The Willamette Valley'
                    Invoke-ReviewControl $root 'Oregon.Maps.Fork.15.Direct'
                    & $assertTrailPosition 1940 1940 'The Willamette Valley'
                    Invoke-ReviewControl $root 'Explore.OpenFile'
                    Invoke-ReviewControl $root 'OTWIN32/OREGON32.DLL' $accessibleName
                    $null = Wait-ReviewStatus $root 'Oregon.Maps.Message' '*no trail map*'
                    Invoke-ReviewControl $root 'Explore.OpenFolder'
                    Invoke-ReviewControl $root 'Oregon trail editions' $accessibleName
                    & $choose 'Oregon.Maps.Edition' 'Win95'
                    & $choose 'Oregon.Maps.Route' 'Fort Bridger'
                    $slider = (Get-ReviewControl $root 'Oregon.Maps.Distance').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
                    if ($slider.Current.Maximum -ne 2034) { throw 'The Fort Bridger route must reach Willamette Valley at mile 2034.' }
                    & $choose 'Oregon.Maps.Route' 'Hide route'
                    Invoke-ReviewControl $root 'Explore.OpenFolder'
                    Invoke-ReviewControl $root 'Oregon Trail CD' $accessibleName
                    $null = Wait-ReviewStatus $root 'Oregon.Maps.Message' '*Named resource*'
                    Invoke-ReviewControl $root 'Explore.OpenFolder'
                    Invoke-ReviewControl $root 'OTWIN32' $accessibleName
                }
                # Return to Mojave so selecting another sample or capturing the next width begins from the same state.
                & $choose 'Map.Source' 'Mojave'
            }
            if ($key -eq 'maps' -and 'map-filters' -in $Screens) {
                Invoke-ReviewControl $root 'Map.Rail.Filters'
                foreach ($name in 'Landscape','Vehicles') {
                    $toggle = (Get-ReviewControl $root "Map.Filter.$name").GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
                    if ($toggle.Current.ToggleState -eq 'On') { $toggle.Toggle() }
                    if ($toggle.Current.ToggleState -ne 'Off') { throw "Map filter did not toggle: $name" }
                }
                # UI Automation can see Filters before DWM has presented the new rail.
                # Check the actual captured pixels inside the teal and orange category buttons.
                $swatches = foreach ($category in 'Static','Architecture') {
                    $button = Get-ReviewControl $root "Map.Filter.$category"
                    $bounds = $button.Current.BoundingRectangle
                    [Drawing.Point]::new([int]($bounds.Left + $bounds.Width * .65 - $frame.Left),
                        [int]($bounds.Top + $bounds.Height * .5 - $frame.Top))
                }
                $name = "map-filters-$width"
                $deadline = [DateTime]::UtcNow.AddSeconds(15)
                do {
                    Save-ReviewFrame $name $frame $gallery
                    $image = [Drawing.Bitmap]::new((Join-Path $directory "$name.png"))
                    try {
                        $teal = $image.GetPixel($swatches[0].X, $swatches[0].Y)
                        $orange = $image.GetPixel($swatches[1].X, $swatches[1].Y)
                        $ready = ($teal.G - $teal.R -gt 14) -and ($orange.R - $orange.G -gt 14)
                    } finally { $image.Dispose() }
                } until ($ready -or [DateTime]::UtcNow -ge $deadline)
                if (!$ready) { throw "The captured Filters rail did not show its category colors at width $width." }
                Invoke-ReviewControl $root 'Map.Rail.Settings'
            }
            if ($key -eq 'maps') {
                $worlds = [ordered]@{genius=@('Boy Genius · Levels','NativeViewport.Input');employee=@('Employee of the Month · Scenes','World.Map');nightmare=@('Nighty Nightmare · Gen4 grids','World.Map');lights=@('Lights, Camera, Pants! · Chapters','World.Map')}
                foreach ($name in $worlds.Keys) {
                    if ($name -notin $Screens) { continue }
                    $combo = Get-ReviewControl $root 'Map.Source'
                    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                    Invoke-ReviewControl $root $worlds[$name][0] $accessibleName
                    $viewport = Get-ReviewControl $root $worlds[$name][1]
                    if ($name -ne 'genius') {
                        Invoke-ReviewControl $root 'Zoom to fit' $accessibleName
                    }
                    Start-Sleep -Milliseconds 1600
                    if ($name -eq 'genius') {
                        Invoke-ReviewControl $root 'World.Panel.Settings'
                        $null = Wait-ReviewStatus $root 'Maps.Level.Count' '322 of 322 entities in story'
                        Save-ReviewWorldFrame "genius-native-$width" $frame $gallery $viewport
                        Select-MenuOption $root 'Maps.Level.Story' 'Story 0'
                        $null = Wait-ReviewStatus $root 'Maps.Level.Count' '262 of 322 entities in story'
                        $null = Get-ReviewControl $root 'Levels.Layers.Layer.Collision'
                        Invoke-ReviewControl $root 'World.Panel.Export'
                        $null = Get-ReviewControl $root 'Maps.Level.PreserveScene'
                        $null = Get-ReviewControl $root 'Maps.Level.Save'
                        Save-ReviewWorldFrame "genius-export-native-$width" $frame $gallery $viewport
                        Invoke-ReviewControl $root 'World.Panel.Settings'
                        Select-MenuOption $root 'Maps.Level.Story' 'Whole story'
                        $null = Wait-ReviewStatus $root 'Maps.Level.Count' '322 of 322 entities in story'
                    } elseif ($name -eq 'lights') {
                        Invoke-ReviewControl $root 'Map.Chapters.Open'
                        $chapterBox = Get-ReviewControl $root 'Map.Chapters.Index'
                        $null = Wait-ReviewStatus $root 'Map.Chapters.Summary' '11 entries · 1 start scene · 9 linked'
                        $rect = $chapterBox.Current.BoundingRectangle
                        $flyout = [ExploreCapture]::RootAt([int]($rect.Left + 12), [int]($rect.Top + 12))
                        if ([ExploreCapture]::Owner($flyout) -ne [ExploreCapture]::Owner($gallery)) { throw 'Unexpected chapter flyout owner.' }
                        Save-ReviewFrame "lights-native-$width" $frame $gallery $flyout
                        $chapterBox.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                        Invoke-ReviewControl $root 'scenes/Location4c.loc' $accessibleName
                        $null = Wait-ReviewStatus $root 'Map.Chapters.Summary' '4 entries · 1 start scene · 0 linked'
                        $chapterBox.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                        Invoke-ReviewControl $root 'scenes/Location5d.loc' $accessibleName
                        Invoke-ReviewControl $root 'Map.Chapters.Scene.l5d_digsite-ds_6'
                        $tree = Get-ReviewControl $root 'World.Catalog.Tree'
                        $selected = $tree.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
                            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.SelectionItemPattern]::IsSelectedProperty, $true))
                        if (!$selected -or $selected.Current.Name -ne 'DS_6') {
                            throw "The chapter link did not select DS_6 in the world catalog."
                        }
                        Save-ReviewWorldFrame "lights-room-native-$width" $frame $gallery $viewport
                    } else {
                        Save-ReviewWorldFrame "$name-native-$width" $frame $gallery $viewport
                    }
                }
                if ($Screens | Where-Object { $_ -in $worlds.Keys }) {
                    (Get-ReviewControl $root 'Map.Source').SetFocus()
                    [Windows.Forms.SendKeys]::SendWait('%{DOWN}{HOME}{ENTER}')
                }
            }
        }
        if ('assets-audio' -in $Screens -or 'assets-pixels' -in $Screens) {
            Select-ReviewApplication $root 'Bethesda Multitool'
            Invoke-ReviewControl $root 'Explore.assets'
            Invoke-ReviewControl $root 'GalleryAssets.PreviewRail.Tab'
            $find = (Get-ReviewControl $root 'Gallery.Assets.Search').GetCurrentPattern(
                [System.Windows.Automation.ValuePattern]::Pattern)
            if ('assets-audio' -in $Screens) {
                $find.SetValue('keeper.wav')
                $null = Get-ReviewControl $root 'Assets.Audio.Playback'
                $null = Wait-ReviewStatus $root 'Playback.Waveform' 'Waveform channels: 1'
                Save-ReviewFrame "assets-audio-$width" $frame $gallery $maps
            }
            $find.SetValue('FNVIntro.bik')
            $null = Get-ReviewControl $root 'Assets.Video.Playback'
            $playback = Wait-ReviewStatus $root 'Assets.Video.Status' 'MP4 preview*'
            Save-ReviewFrame "assets-video-$width" $frame $gallery $maps
            if ('assets-pixels' -in $Screens) {
                $filter = Get-ReviewControl $root 'Assets.Video.Filtering'
                if ($filter.Current.IsEnabled -ne ($playback -like '*Decoded playback')) {
                    throw "Unexpected video filtering availability for $playback"
                }
                if ($filter.Current.IsEnabled) {
                    Set-ReviewPixelSwitch $root 'Assets.Video.Filtering' $true
                    Save-ReviewFrame "assets-video-filtered-$width" $frame $gallery $maps
                    Set-ReviewPixelSwitch $root 'Assets.Video.Filtering' $false
                }
                Set-ReviewPixelSwitch $root 'Assets.Video.FitWidth' $false
                Save-ReviewFrame "assets-video-actual-$width" $frame $gallery $maps
                foreach ($sample in @(
                    @('mojave-640.png', '640 × 675', 'image'),
                    @('monument_01_n.dds', '256 × 256', 'texture')
                )) {
                    $find.SetValue($sample[0])
                    $null = Wait-ReviewStatus $root 'Image.Dimensions' $sample[1]
                    Save-ReviewFrame "assets-$($sample[2])-fit-$width" $frame $gallery $maps
                    Set-ReviewPixelSwitch $root 'Image.Filtering' $true
                    Save-ReviewFrame "assets-$($sample[2])-filtered-$width" $frame $gallery $maps
                    Set-ReviewPixelSwitch $root 'Image.Filtering' $false
                    Set-ReviewPixelSwitch $root 'Image.FitWidth' $false
                    Save-ReviewFrame "assets-$($sample[2])-actual-$width" $frame $gallery $maps
                }
            }
            $find.SetValue('lantern01.nif')
            $find.SetValue('')
        }
        if ('export' -in $Screens -or 'export-plans' -in $Screens) {
            Select-ReviewApplication $root 'Bethesda Multitool'
            Invoke-ReviewControl $root 'Explore.assets'
            Set-MixedReviewSelection $root
            Invoke-ReviewControl $root 'Gallery.Assets.Export.Tab'
            (Get-ReviewControl $root 'Gallery.Assets.Search').SetFocus()
            if ('export' -in $Screens) { Save-ReviewFrame "export-$width" $frame $gallery $maps }
            if ('export-plans' -in $Screens) {
                Select-ReviewAssetFormat $root 'Mesh' 2
                Select-ReviewAssetFormat $root 'Audio' 3
                Select-ReviewAssetFormat $root 'Texture' 2
                Set-ReviewPixelSwitch $root 'Assets.Extract.Mips' $true
                Set-ReviewPixelSwitch $root 'Assets.Extract.Atlas' $true
                Invoke-ReviewControl $root 'Assets.Extract.Preview'
                $null = Wait-ReviewStatus $root 'Assets.Extract.PlanSummary' '7 planned outputs'
                Save-ReviewFrame "export-expanded-$width" $frame $gallery $maps
                Set-ReviewPixelSwitch $root 'Assets.Extract.Expand' $false
                if ((Get-ReviewControl $root 'Assets.Extract.Format.Mesh').Current.IsEnabled) {
                    throw 'Retained archive must bypass mesh conversion'
                }
                Invoke-ReviewControl $root 'Assets.Extract.Preview'
                $null = Wait-ReviewStatus $root 'Assets.Extract.PlanSummary' '5 planned outputs'
                Save-ReviewFrame "export-retained-$width" $frame $gallery $maps
                Set-ReviewPixelSwitch $root 'Assets.Extract.Expand' $true
                Set-ReviewPixelSwitch $root 'Assets.Extract.Mips' $false
                Set-ReviewPixelSwitch $root 'Assets.Extract.Atlas' $false
                foreach ($kind in @('Mesh','Texture','Audio')) { Select-ReviewAssetFormat $root $kind 0 }
            }
            # The first click completes the partial selection. The second clears it.
            Invoke-ReviewControl $root 'Select visible' $accessibleName
            Invoke-ReviewControl $root 'Select visible' $accessibleName
            if ('export-plans' -in $Screens) {
                $find = (Get-ReviewControl $root 'Gallery.Assets.Search').GetCurrentPattern(
                    [System.Windows.Automation.ValuePattern]::Pattern)
                $find.SetValue('FNVIntro.bik')
                Start-Sleep -Milliseconds 420
                Invoke-ReviewControl $root 'Select visible' $accessibleName
                Select-ReviewAssetFormat $root 'Video' 1
                $null = Get-ReviewControl $root 'Assets.Extract.Movie'
                $null = Get-ReviewControl $root 'Assets.Extract.ClipEnd'
                Invoke-ReviewControl $root 'Assets.Extract.Preview'
                $null = Wait-ReviewStatus $root 'Assets.Extract.PlanSummary' '1 planned output'
                Save-ReviewFrame "export-clip-$width" $frame $gallery $maps
                Select-ReviewAssetFormat $root 'Video' 0
                Invoke-ReviewControl $root 'Select visible' $accessibleName
                $find.SetValue('lantern01.nif')
                $find.SetValue('')
                Invoke-ReviewControl $root 'GalleryAssets.PreviewRail.Tab'
            }
        }
    }
} finally {
    foreach ($app in $owned) {
        if (!$app.HasExited) {
            [void]$app.CloseMainWindow()
            if (!$app.WaitForExit(4000)) { $app.Kill() }
        }
        $app.Dispose()
    }
    $env:MULTITOOL_DESIGN_PUBLIC = $oldArtwork
    $env:MULTITOOL_DESIGN_ARCHIVES = $oldArchives
    [void][ExploreCapture]::SetThreadDpiAwarenessContext($oldDpi)
}
