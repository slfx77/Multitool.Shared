// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Shows one shared workspace page in the real shell, filled from the browser concept's own data.</summary>
/// <remarks>With a capture path the window stays outside the desktop, never takes the focus, writes one PNG and closes.</remarks>
internal sealed class WorkspaceWindow : Window
{
    private readonly WorkspaceOptions _options;
    private readonly DisplayLanguage _language = new(WorkspaceStrings.Create, language: "en-US");
    private readonly LocalizationController _localization;
    private readonly ApplicationShell _shell = new();
    private readonly ExploreShell _explore;
    private readonly WindowChrome _chrome;
    private readonly WorkspaceApp _app;
    private readonly List<NavigationViewItem> _tools = [];
    private IAsyncDisposable? _page;

    internal WorkspaceWindow(WorkspaceOptions options)
    {
        _options = options;
        _shell.RequestedTheme = options.Light ? ElementTheme.Light : ElementTheme.Dark;
        _localization = new LocalizationController(_language);
        _shell.BindLocalization(_localization);
        _explore = new ExploreShell(SharedStrings.Create());
        Content = _shell;
        _chrome = new WindowChrome(this, _shell);
        _app = WorkspaceApp.For(options.Route);
        Title = _shell.Title = _app.Title;
        _shell.Workspace = _explore;
        _shell.MountExploreNavigation(_explore);
        if (_app.Rail.Count > 0)
        {
            foreach (var item in _explore.NavigationItems) _shell.ToolItems.Remove(item);
            int at = 0;
            foreach (var (key, glyph) in _app.Rail) _shell.ToolItems.Insert(at++, Tool(key, glyph));
        }
        foreach (var (section, items) in _app.Tools)
            _shell.AddToolSection(section, [.. items.Select(item => Tool(item.Key, item.Glyph))]);
        if (_app.HasDiagnostics) _shell.FooterItems.Insert(0, Tool("Workspace.Diagnostics", "\uE9D9"));
        _explore.SourceHeader = Source();
        _shell.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Places the window and shows it, without the focus when it only takes a picture.</summary>
    internal void Open()
    {
        if (_options.Capture is null)
        {
            Activate();
            return;
        }
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Move(new PointInt32(-32000, -32000));
        AppWindow.Show(activateWindow: false);
    }

    private NavigationViewItem Tool(string key, string glyph)
    {
        var item = new NavigationViewItem { Icon = new FontIcon { Glyph = glyph } };
        AutomationProperties.SetAutomationId(item, key);
        _localization.Bind(item, ContentControl.ContentProperty, key);
        _tools.Add(item);
        return item;
    }

    private SourceBar Source()
    {
        var bar = new SourceBar(_localization, "Workspace.NoSource") { SourcePath = _app.Source };
        // Memory cards and the mobile games have no plugins, so they have no load order either.
        bool hasPlugins = _app.Platform == "PC" && !_options.Route.StartsWith("#saves/", StringComparison.Ordinal);
        string[] commands = [.. _app.Commands.Where(command => command != "Workspace.LoadOrder" || hasPlugins)];
        foreach (string command in commands)
        {
            if (command == "Workspace.LoadOrder") bar.AddCommand("Workspace.Reload", "Workspace.Reload", glyph: "\uE72C");
            bar.AddCommand(command, command, command == "Workspace.LoadOrder" ? async (_, _) => await ShowLoadOrderAsync() : null);
        }
        if (!commands.Contains("Workspace.LoadOrder")) bar.AddCommand("Workspace.Reload", "Workspace.Reload", glyph: "\uE72C");
        bar.SetDetection(_app.Game, _app.Platform, _app.Detail);
        return bar;
    }

    private async Task ShowLoadOrderAsync()
    {
        if (await WorkspaceDialogs.CreateAsync(_options.Site, _localization, _app, "#window/nv/order/filled") is { } frame) await frame.ShowAsync(Content.XamlRoot);
    }

    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _shell.Loaded -= OnLoaded;
        try
        {
            double scale = _shell.XamlRoot.RasterizationScale;
            AppWindow.ResizeClient(new SizeInt32((int)(_options.Width * scale), (int)(_options.Height * scale)));
            if (await WorkspaceDialogs.CreateAsync(_options.Site, _localization, _app, _options.Route) is { } frame)
            {
                // A picture only holds the window's own tree, not the platform's dialog layer, so there the frame is drawn in place.
                if (_options.Capture is null) _ = frame.ShowAsync(Content.XamlRoot);
                else _shell.Workspace = new Grid { Children = { new Border { Child = frame, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } } };
            }
            else if (_options.Route.Split('/') is ["#settings", var settings, ..])
            {
                // A picture keeps the theme it was asked for, whatever the saved choice is.
                var page = WorkspaceSettings.Create(_options.Site, _localization, settings, _options.Capture is null ? _shell : new Grid());
                _page = page;
                _shell.Workspace = page;
                _shell.Navigation.SelectedItem = _shell.SettingsNavigationItem;
                await page.InitializeAsync();
            }
            else if (_options.Route.StartsWith("#files/", StringComparison.Ordinal))
            {
                var (documents, page) = await WorkspaceDocuments.CreateAsync(_options.Site, _localization, _options.Route);
                _page = documents;
                _explore.WorkspaceContent = page;
                _shell.Navigation.SelectedItem = _tools.First(item => AutomationProperties.GetAutomationId(item) == "Workspace.Files");
            }
            else if (_options.Route.StartsWith("#wiki/", StringComparison.Ordinal))
            {
                _explore.WorkspaceContent = await WorkspaceDocuments.CreateWikiAsync(_options.Site);
                _shell.Navigation.SelectedItem = _tools.First(item => AutomationProperties.GetAutomationId(item) == "Workspace.Wiki");
            }
            else if (_options.Route.StartsWith("#models/", StringComparison.Ordinal))
            {
                var (models, page) = await WorkspaceModels.CreateAsync(_options.Site, _localization, _options.Route);
                ShowTool(models, page, "Workspace.Models");
            }
            else if (_options.Route.StartsWith("#hash/", StringComparison.Ordinal))
            {
                var (hashes, page) = await WorkspaceHashes.CreateAsync(_options.Site, _localization);
                ShowTool(hashes, page, "Workspace.Hashes");
            }
            else if (_options.Route.StartsWith("#file/", StringComparison.Ordinal))
            {
                var (carver, page) = await WorkspaceCarver.CreateAsync(_options.Site, _localization, _options.Route);
                ShowTool(carver, page, "Workspace.Carver");
            }
            else if (_options.Route.StartsWith("#diagnostics/", StringComparison.Ordinal))
            {
                var (diagnostics, page) = await WorkspaceDiagnostics.CreateAsync(_options.Site, _localization);
                ShowTool(diagnostics, page, "Workspace.Diagnostics");
            }
            else if (await WorkspaceTools.CreateAsync(_options.Site, _localization, _options.Route) is { } tool)
            {
                ShowTool(tool, tool.Page, tool.Key);
                if (_options.Route.EndsWith("/run", StringComparison.Ordinal)) _ = tool.RunAsync();
            }
            else
            {
                string view = await ShowPageAsync();
                var opened = _explore.NavigationItems.First(item => item.Tag is string tag && tag == view);
                _shell.Navigation.SelectedItem = opened;
                _explore.TrySelectView(opened);
            }
            if (_options.Capture is null) return;
            await Task.Delay(2500);
            if (_options.Walk is not null && _shell.Workspace is FrameworkElement shown)
            {
                await File.WriteAllLinesAsync(_options.Walk, await new WorkspaceWalk(shown).RunAsync());
                await Task.Delay(500);
            }
            await SaveAsync(_options.Capture);
            Console.Out.WriteLine($"{_options.Route} {_shell.ActualWidth}x{_shell.ActualHeight} scale {scale}");
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            await Console.Error.WriteLineAsync(error.ToString());
        }
        if (_options.Capture is not null) Close();
    }

    private void ShowTool(IAsyncDisposable owner, UIElement page, string key)
    {
        _page = owner;
        _shell.Workspace = page;
        _shell.Navigation.SelectedItem = _tools.First(item => AutomationProperties.GetAutomationId(item) == key);
    }

    /// <summary>Fills the Explore view the address names and returns that view.</summary>
    private async Task<string> ShowPageAsync()
    {
        switch (_options.Route.Split('/', '?'))
        {
            case ["#assets", var tool, .. var tab]:
                string shown = tab.FirstOrDefault() ?? "files";
                var (assets, files) = await WorkspaceAssets.CreateAsync(_options.Site, _localization, Content.XamlRoot.RasterizationScale, tool, shown);
                _page = assets;
                var tabs = new DataTabHost();
                tabs.Initialize(_localization);
                // Oregon Trail has no models.
                tabs.SetTabs(
                [
                    .. new[] { ("files", "Files"), ("models", "ModelFiles"), ("textures", "Textures"), ("audio", "Audio"), ("batch", "Export") }
                        .Where(item => tool != "ot" || item.Item1 != "models")
                        .Select(item => new DataTabSpec(item.Item1, "Workspace." + item.Item2, () => item.Item1 == shown ? files : new Grid()))
                ]);
                _explore.AssetsContent = tabs;
                if (shown != "files") tabs.TrySelect(shown);
                return "assets";
            case ["#records" or "#scripts", "jimmy", ..]:
                var (scripted, held) = await WorkspaceAweRecords.CreateAsync(_options.Site, _localization, _options.Route);
                _page = scripted;
                return ShowData("records", held);
            case ["#unused", "jimmy", ..] or ["#awe-archive", _, _, "unused", ..]:
                var (recovery, recovered) = await WorkspaceAweUnused.CreateAsync(_options.Site, _localization, Content.XamlRoot.RasterizationScale, _options.Route);
                _page = recovery;
                return ShowData("unused", recovered);
            case ["#records", ..] or ["#awe-archive", _, _, "records", ..]:
                var (records, browser) = await WorkspaceRecords.CreateAsync(_options.Site, _localization, _options.Route);
                _page = records;
                return ShowData("records", browser);
            case ["#actors", ..]:
                var (actors, people) = await WorkspaceActors.CreateAsync(_options.Site, _localization, Content.XamlRoot.RasterizationScale, _options.Route);
                _page = actors;
                return ShowData("actors", people);
            case ["#views", ..]:
                var (diagrams, sources) = await WorkspaceDiagrams.CreateAsync(_options.Site, _localization, _options.Route);
                _page = diagrams;
                return ShowData("dialogueviews", sources);
            case ["#dialogue", "fo4", ..]:
                var (scene, phases) = await WorkspaceBethesdaScene.CreateAsync(_options.Site, _localization);
                _page = scene;
                return ShowData("dialogue", phases);
            case ["#dialogue", "shadowkey-empty"]:
                return ShowData("dialogue", null, "Workspace.MobileDialogue.NoMenus");
            case ["#dialogue", "psp-empty"]:
                return ShowData("dialogue", null, "Workspace.MobileDialogue.NoStates");
            case ["#dialogue", "shadowkey" or "psp", ..]:
                return ShowData("dialogue", await WorkspaceMobileDialogue.CreateAsync(_options.Site, _localization, _options.Route.StartsWith("#dialogue/shadowkey", StringComparison.Ordinal)));
            case ["#dialogue", "nv" or "mw", .. var mode]:
                var (talk, modes) = await WorkspaceBethesdaDialogue.CreateAsync(_options.Site, _localization, _options.Route.StartsWith("#dialogue/mw", StringComparison.Ordinal) ? "mw" : "nv", mode.FirstOrDefault(),
                    _options.Route.EndsWith("voice=choose", StringComparison.Ordinal));
                _page = talk;
                return ShowData("dialogue", modes);
            case ["#awe-archive", _, "employee", "dialogue", ..]:
                var (stored, storedLines) = await WorkspaceDialogue.CreateAsync(_options.Site, _localization, "employee", archive: true);
                _page = stored;
                return ShowData("dialogue", storedLines);
            case ["#dialogue", "jimmy", var game, .. var chosen]:
                var (dialogue, lines) = await WorkspaceDialogue.CreateAsync(_options.Site, _localization, game,
                    chosen is [var first, ..] && int.TryParse(first.Replace("line=", ""), out int number) ? number : null);
                _page = dialogue;
                return ShowData("dialogue", lines);
            case ["#overview", "ot", ..]:
                var (catalog, catalogPage) = await WorkspaceCatalog.CreateAsync(_options.Site, _localization);
                _page = catalog;
                return ShowData("overview", catalogPage);
            case ["#overview" or "#awe-archive", ..]:
                return ShowData("overview", await WorkspaceOverview.CreateAsync(_options.Site, _localization, _options.Route));
            case ["#reports", ..]:
                var (reports, list) = await WorkspaceReports.CreateAsync(_options.Site, _localization, _options.Route);
                _page = reports;
                return ShowData("reports", list);
            case ["#unused", ..]:
                var (unused, content) = await WorkspaceUnused.CreateAsync(_options.Site, _localization, _options.Route);
                _page = unused;
                return ShowData("unused", content);
            case ["#scripts", "t2", .. var source]:
                var (scripts, decompiler) = await WorkspaceScripts.CreateAsync(_options.Site, _localization, source.FirstOrDefault() ?? "thps2-psx");
                _page = scripts;
                return ShowData("scripts", decompiler);
            case ["#layouts", "t2", ..]:
                var (menus, menuPage) = await WorkspaceNeversoftLayouts.CreateAsync(_options.Site, _localization, _options.Route);
                _page = menus;
                return ShowData("layouts", menuPage);
            case ["#layouts", "ot", ..]:
                var (guide, guidePage) = await WorkspaceOregonLayouts.CreateAsync(_options.Site, _localization);
                _page = guide;
                return ShowData("layouts", guidePage);
            case ["#layouts", _, .. var document]:
                var (layouts, documents) = await WorkspaceLayouts.CreateAsync(_options.Site, _localization, document,
                    _options.Route.Contains("view=source", StringComparison.Ordinal) ? "source" : null);
                _page = layouts;
                return ShowData("layouts", documents);
            case ["#saves", .. var plugin] when WorkspacePluginSaves.Holds(plugin):
                var (pluginSaves, savedPages) = await WorkspacePluginSaves.CreateAsync(_options.Site, _localization, plugin);
                _page = pluginSaves;
                return ShowData("savedgames", savedPages);
            case ["#saves", .. var open]:
                var (saves, games) = await WorkspaceSaves.CreateAsync(_options.Site, _localization, Content.XamlRoot.RasterizationScale, open);
                _page = saves;
                return ShowData("savedgames", games);
            case ["#maps", "nv" or "t2", .. var place] when WorkspaceMapSources.Holds(_options.Route.Split('/')[1], place):
                var (mapSources, sourcePage) = await WorkspaceMapSources.CreateAsync(_options.Site, _localization, place);
                _page = mapSources;
                _explore.MapsContent = sourcePage;
                return "maps";
            case ["#maps", "ot", "dll" or "cd"]:
                var empty = PanelRow.Note(_options.Route.EndsWith("cd", StringComparison.Ordinal) ? "Could not open SETUP31.EXE." : "No trail map.");
                (empty.HorizontalAlignment, empty.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
                _explore.MapsContent = empty;
                return "maps";
            case [_, "nv", .. var rest]:
                var places = await WorkspaceWorld.CreateAsync(_options.Site, _localization, rest.FirstOrDefault() ?? string.Empty);
                _page = places;
                _explore.MapsContent = places.View;
                return "maps";
            case ["#maps", "ot", ..]:
                var (trail, trailPage) = await WorkspaceTrail.CreateAsync(_options.Site, _localization, _options.Route);
                _page = trail;
                _explore.MapsContent = trailPage;
                return "maps";
            case ["#maps", "jimmy", .. var folder]:
                _explore.MapsContent = await WorkspaceAweMaps.CreateAsync(_options.Site, _localization, folder.FirstOrDefault() ?? "genius", folder.Length > 1 ? folder[^1] : null);
                return "maps";
            default:
                var (levels, map) = await WorkspaceLevels.CreateAsync(_options.Site, _localization, _options.Route.EndsWith("?view=thumbnails", StringComparison.Ordinal));
                _page = levels;
                _explore.MapsContent = map;
                return "maps";
        }
    }

    /// <summary>Opens the Data view with its seven tabs at the one that has a sample, or that says why it is empty.</summary>
    private string ShowData(string open, UIElement? page, string? empty = null)
    {
        var tabs = new DataTabHost();
        tabs.Initialize(_localization);
        tabs.SetTabs([.. _app.DataTabs.Select(name =>
        {
            string id = name.ToLowerInvariant();
            return new DataTabSpec(id, "Workspace." + name, () => id == open && page is not null ? page : new Grid(), id == open && empty is not null ? Fill : null);
        })]);
        _explore.DataContent = tabs;
        tabs.TrySelect(open);
        if (empty is not null) tabs.MarkSourceReady();
        return "data";

        Task Fill(DataTabFillContext fill)
        {
            fill.MarkEmpty(DocumentText.Resource(empty!));
            return Task.CompletedTask;
        }
    }

    private async Task SaveAsync(string path)
    {
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(_shell, _options.Width, 0);
        var pixels = await bitmap.GetPixelsAsync();
        byte[] bytes = new byte[pixels.Length];
        using (var reader = DataReader.FromBuffer(pixels)) reader.ReadBytes(bytes);
        // The window material isn't part of the XAML tree: lay the page over the material's neutral tone.
        int material = _options.Light ? 0xF3 : 0x20;
        for (int i = 0; i < bytes.Length; i += 4)
        {
            int rest = 255 - bytes[i + 3];
            for (int c = 0; c < 3; c++) bytes[i + c] = (byte)Math.Min(255, bytes[i + c] + (material * rest + 127) / 255);
            bytes[i + 3] = 255;
        }
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth,
            (uint)bitmap.PixelHeight, 96, 96, bytes);
        await encoder.FlushAsync();
        stream.Seek(0);
        using var input = stream.AsStreamForRead();
        await using var output = File.Create(path);
        await input.CopyToAsync(output);
    }

    private async void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _chrome.Dispose();
        if (_page is not null) await _page.DisposeAsync();
        _localization.Dispose();
    }
}
