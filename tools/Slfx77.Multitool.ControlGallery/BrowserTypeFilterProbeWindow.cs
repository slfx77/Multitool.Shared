using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks native type-filter toggles, retained localization and retirement without application payloads.</summary>
internal sealed class BrowserTypeFilterProbeWindow : Window, IAsyncDisposable
{
    private readonly string _receipt;
    private readonly BrowserTypeFilterControl _control = new() { ShowFolderOption = true };
    private readonly BrowserTypeFilterSelection _selection = new();
    private readonly DisplayLanguage _language = new(GalleryStrings.Create, language: "en-US");
    private readonly LocalizationController _localization;
    private readonly Grid _root = new();
    private int _changes;
    private int _checks;

    /// <summary>Mounts the production native control after binding its initially detached captions.</summary>
    /// <param name="receipt">New JSON-lines output path in an existing directory.</param>
    public BrowserTypeFilterProbeWindow(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _localization = new(_language);
        _selection.ReplaceOptions([new("Image", "Browser.AssetType.Image", 2), new("Custom", "Gallery.AudioGroups", 1)]);
        _selection.Changed += OnChanged;
        _control.Initialize(_selection, _localization, "Probe.Types");
        _language.SetLanguage(DisplayLanguage.PseudoLanguage);
        _root.Children.Add(_control);
        Content = _root;
        Title = "Asset-type filter probe";
        _root.Loaded += OnLoaded;
    }

    /// <summary>Counts authoritative notifications to detect a native checkbox feedback loop.</summary>
    /// <param name="sender">The borrowed portable selection.</param>
    /// <param name="args">One committed change.</param>
    private void OnChanged(object? sender, EventArgs args) => _changes++;

    /// <summary>Exercises real checkbox automation peers and reports terminal success or the exact failure.</summary>
    /// <param name="sender">The realized fixture root.</param>
    /// <param name="args">Its initial load event.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        var passed = false;
        try
        {
            var image = Find("Image");
            var custom = Find("Custom");
            var all = Find("All");
            Check("detached-shared-caption-translated", AutomationProperties.GetName(image).StartsWith("[Images", StringComparison.Ordinal));
            Check("detached-domain-caption-translated", AutomationProperties.GetName(custom).Contains("Grouped audio browser", StringComparison.Ordinal));
            Check("initial-all-without-echo", all.IsChecked == true && _changes == 0);
            var folders = Find("Folders");
            var folderChanges = 0;
            _control.FoldersChanged += (_, _) => folderChanges++;
            Check("folders-visible-at-start", folders.IsChecked == true && _control.IncludeFolders && folderChanges == 0);
            Toggle(folders);
            Check("folders-independent-of-types", !_control.IncludeFolders && folderChanges == 1
                && all.IsChecked == true && _changes == 0);
            Toggle(image);
            Check("one-toggle-one-change", !_selection.IsSelected("Image") && _changes == 1 && all.IsChecked is null);
            _selection.SelectAll(false);
            Check("external-selection-without-echo", image.IsChecked == false && custom.IsChecked == false && _changes == 2);
            Toggle(all);
            Check("aggregate-native-toggle", _selection.AllSelected == true && _changes == 3);
            Check("type-changes-keep-folders-hidden", !_control.IncludeFolders && folderChanges == 1);
            Toggle(folders);
            Check("folders-visible-again", _control.IncludeFolders && folderChanges == 2 && _changes == 3);
            image.Focus(FocusState.Programmatic);
            _selection.ReplaceOptions([new("Image", "Browser.AssetType.Image", 1234), new("Custom", "Gallery.AudioGroups", 1)]);
            Check("count-refresh-retains-control", ReferenceEquals(image, Find("Image")) && AutomationProperties.GetName(image).Contains("1,234", StringComparison.Ordinal));
            Check("count-refresh-retains-focus", ReferenceEquals(FocusManager.GetFocusedElement(_root.XamlRoot), image));
            _language.SetLanguage("en-US");
            Check("language-retains-state-and-focus", _changes == 4 && _selection.AllSelected == true
                && ReferenceEquals(FocusManager.GetFocusedElement(_root.XamlRoot), image)
                && AutomationProperties.GetName(image) == "Images (1,234)");
            _selection.ReplaceOptions([new("Video", "Browser.AssetType.Video", 1)], resetSelection: true);
            Toggle(image);
            Check("retired-row-cannot-change-source", _changes == 5 && _selection.SelectedIds.SetEquals(["Video"]));
            var video = Find("Video");
            _control.Dispose();
            // Retired native input is disabled; changing its property cannot command the borrowed state.
            video.IsChecked = false;
            folders.IsChecked = false;
            Check("retired-folders-silent", folderChanges == 2);
            _selection.SelectAll(false);
            _language.SetLanguage(DisplayLanguage.PseudoLanguage);
            Check("borrowed-services-survive-retirement", _changes == 6 && _selection.AllSelected == false
                && AutomationProperties.GetName(video) == "Videos (1)");
            passed = true;
        }
        catch (Exception error) { Record("failure", false, error.ToString()); }
        finally
        {
            await DisposeAsync();
            Record("completed", passed, $"checks={_checks}");
            Close();
        }
    }

    /// <summary>Finds an actual realized checkbox by its public automation identity.</summary>
    /// <param name="id">Type identity or the independent All and Folders identifiers.</param>
    /// <returns>The realized checkbox.</returns>
    /// <exception cref="InvalidOperationException">The requested control is absent from the native tree.</exception>
    private CheckBox Find(string id)
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(_control);
        while (pending.TryPop(out var node))
        {
            if (node is CheckBox box && AutomationProperties.GetAutomationId(box)
                == (id is "All" or "Folders" ? "Probe.Types." + id : "Probe.Types.Type." + id)) return box;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }
        throw new InvalidOperationException("Missing type checkbox: " + id);
    }

    /// <summary>Requests a native user toggle through the checkbox's accessibility provider.</summary>
    /// <param name="box">The production checkbox.</param>
    private static void Toggle(CheckBox box) =>
        ((IToggleProvider)new CheckBoxAutomationPeer(box).GetPattern(PatternInterface.Toggle)).Toggle();

    /// <summary>Records and enforces a single observed native invariant.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">The observed result.</param>
    private void Check(string name, bool passed)
    {
        _checks++;
        Record(name, passed);
        if (!passed) throw new InvalidOperationException(name);
    }

    /// <summary>Appends bounded evidence without replacing an earlier run.</summary>
    /// <param name="name">The check or terminal stage.</param>
    /// <param name="passed">Whether the observation passed.</param>
    /// <param name="detail">Optional failure or terminal check count.</param>
    private void Record(string name, bool passed, string? detail = null) =>
        File.AppendAllText(_receipt, JsonSerializer.Serialize(new { name, passed, detail }) + Environment.NewLine);

    /// <summary>Retires the native control before its borrowed localization owner and releases the mounted content.</summary>
    /// <returns>Completion of synchronous idempotent native retirement.</returns>
    public ValueTask DisposeAsync()
    {
        _root.Loaded -= OnLoaded;
        _selection.Changed -= OnChanged;
        _control.Dispose();
        _localization.Dispose();
        _root.Children.Clear();
        return ValueTask.CompletedTask;
    }
}
