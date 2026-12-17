// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The head of a middle pane: what is open and where it comes from, on one line that ends in an ellipsis.</summary>
internal sealed partial class PaneHeading : UserControl
{
    private readonly Run _name = new() { FontWeight = FontWeights.SemiBold };
    private readonly Run _caption = new() { FontSize = 12 };
    private readonly TextBlock _line;

    internal PaneHeading()
    {
        _caption.Foreground = ThemeBrush.Create(this, "ExploreMutedBrush");
        // One text keeps both parts on one baseline; the em space is the 10 wide gap between them.
        var line = new TextBlock { Style = (Style)Application.Current.Resources["WorkspaceTitleStyle"], FontWeight = FontWeights.Normal };
        line.Inlines.Add(_name);
        line.Inlines.Add(new Run { Text = "\u2003", FontSize = 10 });
        line.Inlines.Add(_caption);
        AutomationProperties.SetHeadingLevel(line, AutomationHeadingLevel.Level2);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _line = TrimmedText.NameOnHover(line);
    }

    /// <summary>Shows a name and its source.</summary>
    internal void Show(string name, string? caption)
    {
        _name.Text = name;
        _caption.Text = caption ?? string.Empty;
        TrimmedText.Refresh(_line);
    }
}
