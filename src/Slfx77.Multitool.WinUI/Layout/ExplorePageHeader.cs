using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Places the source and page title above an Explore view or a tool's local layout.</summary>
public sealed partial class ExplorePageHeader : UserControl
{
    private readonly TextBlock _source = new();
    private readonly Border _sourceRow = new();
    private string? _platformLabel;
    private readonly TextBlock _title = new() { Visibility = Visibility.Collapsed };

    /// <summary>Creates a theme-aware page heading with room for long or localized names.</summary>
    public ExplorePageHeader()
    {
        var styles = Application.Current.Resources;
        _source.Style = (Style)styles["ExploreMetadataStyle"];
        _title.Style = (Style)styles["ExplorePageHeadingStyle"];
        var text = new StackPanel { Spacing = 2 };
        _sourceRow.Child = _source;
        text.Children.Add(_sourceRow);
        text.Children.Add(_title);
        Content = new Border
        {
            Style = (Style)styles["ExploreMastheadStyle"],
            Child = text
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>The active source or game, supplied by the application.</summary>
    public string SourceLabel
    {
        get => _source.Text;
        set
        {
            _source.Text = value;
            Toolbar?.SetDetection(value, PlatformLabel);
        }
    }

    /// <summary>The optional platform badge beside the detected game when a source toolbar is present.</summary>
    public string? PlatformLabel
    {
        get => _platformLabel;
        set
        {
            _platformLabel = value;
            Toolbar?.SetDetection(SourceLabel, value);
        }
    }

    /// <summary>
    ///     The application's retained file and folder commands. Mount this header in ExploreShell.SourceHeader
    ///     so the path and command state survive navigation between Assets, Data and Maps.
    /// </summary>
    public SourceToolbar? Toolbar
    {
        get => _sourceRow.Child as SourceToolbar;
        set
        {
            if (ReferenceEquals(Toolbar, value))
            {
                return;
            }

            Toolbar?.SetDetection(null);
            value?.SetDetection(SourceLabel, PlatformLabel);
            _sourceRow.Child = (UIElement?)value ?? _source;
        }
    }

    /// <summary>Optional screen name. Leave empty when a selected tab already names the view.</summary>
    public string Title
    {
        get => _title.Text;
        set
        {
            _title.Text = value;
            _title.Visibility = string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
