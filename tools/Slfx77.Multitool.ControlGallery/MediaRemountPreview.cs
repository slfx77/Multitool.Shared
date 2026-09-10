using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises native media's actual TabView removal and remount with one borrowed player and source.</summary>
internal sealed class MediaRemountPreview : IDisposable
{
    private readonly GeneratedWaveSource _source = new();
    private readonly NativeMediaPreview _preview = new() { IsAudioOnly = true, Height = 72 };
    private readonly TabView _tabs = new() { IsAddTabButtonVisible = false };
    private readonly TabViewItem _media;
    private readonly TabViewItem _other = new() { Header = "Other pane", IsClosable = false, Content = new TextBlock { Text = "The retained media pane has been removed." } };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly object _originalSource;
    private int _loads;
    private int _unloads;

    /// <summary>Creates an actual native WAVE fixture with explicit visual-tree lifecycle commands.</summary>
    /// <param name="localization">The retained window's display owner.</param>
    public MediaRemountPreview(LocalizationController localization)
    {
        _originalSource = _source.Player.Source;
        _preview.SetLocalization(localization);
        _preview.SetPlayer(_source.Player);
        _preview.Loaded += (_, _) => _loads++;
        _preview.Unloaded += (_, _) => _unloads++;
        AutomationProperties.SetAutomationId(_preview, "Gallery.Remount.Playback");
        AutomationProperties.SetAutomationId(_state, "Gallery.Remount.State");
        _media = new TabViewItem { Header = "Native media", IsClosable = false, Content = _preview };
        _tabs.TabItems.Add(_media);
        _tabs.SelectedItem = _media;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddCommand(buttons, "Remove pane", "Remove", Remove);
        AddCommand(buttons, "Restore pane", "Restore", Restore);
        AddCommand(buttons, "Read native state", "Read", Read);
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(24) };
        panel.Children.Add(buttons);
        panel.Children.Add(_tabs);
        panel.Children.Add(_state);
        View = panel;
        Read();
    }

    /// <summary>The retained gallery destination, initially hidden.</summary>
    public FrameworkElement View { get; }

    /// <summary>Creates one explicit development command without implementing playback behavior.</summary>
    private static void AddCommand(Panel panel, string caption, string id, Action execute)
    {
        var button = new Button { Content = caption };
        AutomationProperties.SetAutomationId(button, "Gallery.Remount." + id);
        button.Click += (_, _) => execute();
        panel.Children.Add(button);
    }

    /// <summary>Uses the same TabView item removal path as a pane-policy change in a consumer application.</summary>
    private void Remove()
    {
        _tabs.TabItems.Clear();
        _tabs.TabItems.Add(_other);
        _tabs.SelectedItem = _other;
    }

    /// <summary>Restores the exact retained media content without replacing its player, source or transport.</summary>
    private void Restore()
    {
        _tabs.TabItems.Clear();
        _tabs.TabItems.Add(_media);
        _tabs.SelectedItem = _media;
    }

    /// <summary>Reads authoritative native state on demand without a competing playback timer.</summary>
    private void Read()
    {
        _state.Text = string.Create(CultureInfo.InvariantCulture,
            $"player={RuntimeHelpers.GetHashCode(_source.Player)}; sourceRetained={ReferenceEquals(_originalSource, _source.Player.Source)}; position={_source.Player.PlaybackSession.Position.TotalSeconds:R}; volume={_source.Player.Volume:R}; state={_source.Player.PlaybackSession.PlaybackState}; loaded={_preview.IsLoaded}; loads={_loads}; unloads={_unloads}");
    }

    /// <summary>Detaches native presentation before disposing the fixture's player and generated source file.</summary>
    public void Dispose()
    {
        _preview.SetPlayer(null);
        _source.Dispose();
        _preview.Dispose();
    }
}
