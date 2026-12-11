using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Places the source and page title above an Explore view or a tool's local layout.</summary>
public sealed partial class ExplorePageHeader : UserControl
{
    private readonly TextBlock _source = new();
    private readonly TextBlock _title = new();

    /// <summary>Creates a theme-aware page heading with room for long or localized names.</summary>
    public ExplorePageHeader()
    {
        var styles = Application.Current.Resources;
        _source.Style = (Style)styles["ExploreMetadataStyle"];
        _title.Style = (Style)styles["ExplorePageHeadingStyle"];
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(_source);
        text.Children.Add(_title);
        Content = new Border
        {
            Style = (Style)styles["ExploreMastheadStyle"], Child = text
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>The active source or game, supplied by the application.</summary>
    public string SourceLabel { get => _source.Text; set => _source.Text = value; }

    /// <summary>The current screen name.</summary>
    public string Title { get => _title.Text; set => _title.Text = value; }
}
