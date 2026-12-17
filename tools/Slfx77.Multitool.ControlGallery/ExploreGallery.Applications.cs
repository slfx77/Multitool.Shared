// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private enum PreviewApp { Bethesda, Neversoft, Awe, Oregon, Document }

    private readonly Grid _pages = new();
    private readonly ComboBox _applicationPicker = Options("Gallery.Application", "Preview application",
        ["Bethesda Multitool", "Neversoft Multitool", "AWE Multitool", "Oregon Trail Viewer", "Document Multitool"]);
    private readonly Dictionary<NavigationViewItem, PreviewApp> _appItems = [];
    private readonly Dictionary<NavigationViewItem, NavigationViewItem> _destinations = [];
    private readonly Dictionary<string, NavigationViewItem> _samples = [];
    private readonly Dictionary<PreviewApp, string> _lastMap = new()
    {
        [PreviewApp.Bethesda] = "nv",
        [PreviewApp.Neversoft] = "t2",
        [PreviewApp.Awe] = "genius",
        [PreviewApp.Oregon] = "ot"
    };
    private PreviewApp _application;
    private ComboBox? _mapPicker;

    private static PreviewApp PanelOwner(string key) => key switch
    {
        "document-files" or "document-wiki" => PreviewApp.Document,
        "hash" or "unpack" => PreviewApp.Neversoft,
        "scripts" or "setup" => PreviewApp.Awe,
        _ when key.StartsWith("nmt-", StringComparison.Ordinal) => PreviewApp.Neversoft,
        _ when key.StartsWith("awe-", StringComparison.Ordinal) => PreviewApp.Awe,
        _ when key.StartsWith("oregon-", StringComparison.Ordinal) => PreviewApp.Oregon,
        _ => PreviewApp.Bethesda
    };

    private void RegisterApplications()
    {
        foreach (var (item, sample) in _panelItems) _samples.Add(sample.Key, item);
        var rail = _shell.ToolItems;
        var assetIndex = rail.IndexOf(_explore.NavigationItems.Single(i => i.Tag is "assets")) + 1;

        // Aliases retain the existing Samples entries, automation IDs, and lazy page instances.
        NavigationViewItem Link(string key, string title)
        {
            var target = _samples[key];
            var link = new NavigationViewItem { Content = title, Icon = new FontIcon { Glyph = ((FontIcon)target.Icon).Glyph } };
            AutomationProperties.SetAutomationId(link, "Gallery.Link." + key);
            AutomationProperties.SetName(link, title);
            ToolTipService.SetToolTip(link, title);
            _destinations.Add(link, target);
            return link;
        }

        void AssetPage(string key, string title)
        {
            var item = Link(key, title);
            _appItems.Add(item, PanelOwner(key));
            rail.Insert(assetIndex++, item);
        }

        void Tools(PreviewApp owner, params (string Key, string Title)[] pages)
        {
            var group = new NavigationViewItem
            {
                Content = "Application tools",
                Icon = new SymbolIcon(Symbol.AllApps),
                SelectsOnInvoked = false
            };
            AutomationProperties.SetAutomationId(group, "Gallery.Tools." + owner);
            foreach (var (key, name) in pages) group.MenuItems.Add(Link(key, name));
            _appItems.Add(group, owner);
            rail.Insert(rail.IndexOf(_shell.ExploreNavigationItem), group);
        }

        void DocumentPage(NavigationViewItem item, string key, string label, string icon)
        {
            item.Content = label;
            item.Icon = new FontIcon { Glyph = icon };
            AutomationProperties.SetAutomationId(item, "Gallery.Link." + key);
            AutomationProperties.SetName(item, label);
            ToolTipService.SetToolTip(item, label);
            _panelItems.Add(item, (key, label));
            _appItems.Add(item, PreviewApp.Document);
            rail.Insert(assetIndex++, item);
        }

        DocumentPage(_documentFiles, "document-files", "Files", "\uE8B7");
        DocumentPage(_documentWiki, "document-wiki", "Wiki", "\uE8F1");
        AssetPage("nmt-mesh", "Meshes");
        AssetPage("awe-meshes", "Meshes");
        AssetPage("awe-textures", "Textures");
        AssetPage("awe-sounds", "Audio");
        Tools(PreviewApp.Bethesda,
            ("bmt-overview", "File overview"), ("bmt-views", "Dialogue Views"), ("archive", "Archive Extractor"),
            ("bmt-models", "Model Tools"), ("bmt-coverage", "File Carver"), ("bmt-repack", "Game Repacker"),
            ("bmt-ddx", "DDX to DDS Converter"), ("bmt-dmp", "DMP to ESM Converter"),
            ("bmt-batch", "Batch Dump Analysis"), ("bmt-diagnostics", "Diagnostics"));
        Tools(PreviewApp.Neversoft, ("nmt-scripts", "Script Decompiler"), ("nmt-archive", "Archive Extractor"),
            ("unpack", "Game Unpacker"), ("hash", "Hash Reviewer"));
        Tools(PreviewApp.Awe, ("awe-recovery", "OMT carving"), ("setup", "Game setup"));

        var label = Label("Preview application", "ExploreMetadataStyle");
        label.VerticalAlignment = VerticalAlignment.Center;
        var bar = new Grid { Style = StyleFor("ExploreAssetCommandBarStyle"), ColumnSpacing = 12 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.Children.Add(label);
        _applicationPicker.MaxWidth = 250;
        _applicationPicker.HorizontalAlignment = HorizontalAlignment.Left;
        _applicationPicker.Width = 222;
        Grid.SetColumn(_applicationPicker, 1);
        bar.Children.Add(_applicationPicker);
        bar.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < 400;
            label.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            Grid.SetColumn(_applicationPicker, narrow ? 0 : 1);
            Grid.SetColumnSpan(_applicationPicker, narrow ? 2 : 1);
            _applicationPicker.Width = Math.Min(222, Math.Max(0, e.NewSize.Width - 32));
        };
        var host = WithToolbar(bar, _pages);
        host.RowSpacing = 0;
        View.Children.Add(host);
        SetApplication(PreviewApp.Bethesda);
        _applicationPicker.SelectionChanged += (_, _) =>
        {
            if (_applicationPicker.SelectedIndex < 0 || (int)_application == _applicationPicker.SelectedIndex) return;
            var next = (PreviewApp)_applicationPicker.SelectedIndex;
            var current = _shell.Navigation.SelectedItem as NavigationViewItem;
            if (ReferenceEquals(current, _shell.SettingsNavigationItem))
            {
                SetApplication(next);
                return;
            }
            var target = next == PreviewApp.Document ? _documentFiles :
                current?.Tag is "maps" or "assets" or "data" ? current : DataItem;
            // Navigate explicitly when switching apps on the same rail item.
            SetApplication(next);
            if (ReferenceEquals(current, target)) Navigate(target);
            else _shell.Navigation.SelectedItem = target;
        };
    }

    private void SetApplication(PreviewApp app)
    {
        _application = app;
        _applicationPicker.SelectedIndex = (int)app;
        _showSettings?.Invoke(app);
        foreach (var item in _explore.NavigationItems)
        {
            item.Visibility = app == PreviewApp.Document ? Visibility.Collapsed : Visibility.Visible;
        }
        foreach (var (item, owner) in _appItems)
        {
            item.Visibility = owner == app && (item != _documentWiki || _documentSource == "folder")
                ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private object? ResolveApplicationPage(object? item)
    {
        if (item is not NavigationViewItem navigation) return item;
        if (_destinations.TryGetValue(navigation, out var linked)) navigation = linked;
        if (_panelItems.TryGetValue(navigation, out var panel))
        {
            SetApplication(PanelOwner(panel.Key));
            return navigation;
        }
        if (navigation == _studio || navigation.Tag is "actors") SetApplication(PreviewApp.Bethesda);
        string? key = (_application, navigation.Tag) switch
        {
            (PreviewApp.Neversoft, "assets") => "nmt-files",
            (PreviewApp.Neversoft, "data") => "nmt-overview",
            (PreviewApp.Awe, "assets") => "awe-assets",
            (PreviewApp.Awe, "data") => "scripts",
            (PreviewApp.Oregon, "assets") => "oregon-assets",
            (PreviewApp.Oregon, "data") => "oregon-catalog",
            _ => null
        };
        return key is null ? navigation : _samples[key];
    }

    private void RememberMap(string code)
    {
        var owner = code switch
        {
            "nv" or "stormhold" or "dawnstar" or "shadowkey" or "psp" => PreviewApp.Bethesda,
            "ot" => PreviewApp.Oregon,
            "genius" or "employee" or "nightmare" or "lights" => PreviewApp.Awe,
            _ when code.StartsWith("om-", StringComparison.Ordinal) => PreviewApp.Bethesda,
            _ => PreviewApp.Neversoft
        };
        _lastMap[owner] = code;
        SetApplication(owner);
    }
}
