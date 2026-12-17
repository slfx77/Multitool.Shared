// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One property of two versions of a model.</summary>
/// <param name="Name">The property's localized name.</param>
/// <param name="First">The first version's value.</param>
/// <param name="Second">The second version's value.</param>
public sealed record ComparedValue(string Name, string First, string Second)
{
    /// <summary>Whether the two values differ.</summary>
    public bool Differs => !string.Equals(First, Second, StringComparison.Ordinal);
}

/// <summary>Two versions of a model beside each other, such as its PC and its console file, over a table of what differs.</summary>
/// <remarks>It takes the stage's place through <see cref="ModelStage.Comparison" />. The application draws both models and turns them together.</remarks>
public sealed partial class ModelComparison : UserControl
{
    private const double NameWidth = 136, RowHeight = 33, MarkWidth = 3;
    private readonly Grid _views = new() { ColumnSpacing = WorkspaceMetrics.Inset, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() } };
    private readonly StackPanel _rows = new();

    /// <summary>Creates the comparison.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="first">The first version's name, such as its platform.</param>
    /// <param name="second">The second version's name.</param>
    public ModelComparison(LocalizationController localization, string first, string second)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(first);
        ArgumentException.ThrowIfNullOrWhiteSpace(second);
        var title = new TextBlock { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new Thickness(0, 12, 0, 4) };
        localization.BindShared(title, TextBlock.TextProperty, "ModelComparison.Differences");
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level3);
        var property = Text(string.Empty, muted: true);
        localization.BindShared(property, TextBlock.TextProperty, "ModelComparison.Property");
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Children = { _views, title, Row(property, Text(first, muted: true), Text(second, muted: true), differs: false), _rows }
            }
        };
    }

    /// <summary>The height of both views. The table stands below them and scrolls with them.</summary>
    public double ViewHeight { get; set; } = 300;

    /// <summary>Shows two versions.</summary>
    /// <param name="first">Draws the first version.</param>
    /// <param name="firstCaption">The line below it, such as its size.</param>
    /// <param name="second">Draws the second version.</param>
    /// <param name="secondCaption">The line below it.</param>
    /// <param name="values">What the table compares, in its order.</param>
    public void Show(UIElement first, string firstCaption, UIElement second, string secondCaption, IReadOnlyList<ComparedValue> values)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(values);
        Clear();
        foreach (var (view, caption, column) in new[] { (first, firstCaption, 0), (second, secondCaption, 1) })
        {
            var frame = new Border { Child = view, Height = ViewHeight, BorderThickness = new Thickness(1) }
                .Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreSceneBrush");
            var side = new StackPanel { Spacing = WorkspaceMetrics.Gap, Children = { frame, PanelRow.Note(caption) } };
            Grid.SetColumn(side, column);
            _views.Children.Add(side);
        }
        foreach (var value in values)
        {
            _rows.Children.Add(Row(Text(value.Name, muted: true), Text(value.First), Text(value.Second), value.Differs));
        }
    }

    /// <summary>Lets go of both views, so the application can use them elsewhere.</summary>
    public void Clear()
    {
        foreach (var side in _views.Children.OfType<StackPanel>())
        {
            ((Border)side.Children[0]).Child = null;
        }
        _views.Children.Clear();
        _rows.Children.Clear();
    }

    private static TextBlock Text(string text, bool muted = false)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = !muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) };
        return muted ? block.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush") : block;
    }

    // A row that differs has a mark at its start and a tint, so the color isn't the only sign.
    private static Border Row(TextBlock name, TextBlock first, TextBlock second, bool differs)
    {
        var line = new Grid
        {
            MinHeight = RowHeight - 1,
            ColumnSpacing = WorkspaceMetrics.Inset,
            ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(NameWidth) }, new ColumnDefinition(), new ColumnDefinition() }
        };
        if (differs)
        {
            var tint = new Border { Opacity = .1 }.Paint(Border.BackgroundProperty, "ExploreAccentBrush");
            Grid.SetColumnSpan(tint, 3);
            line.Children.Add(tint);
            line.Children.Add(new Border { Width = MarkWidth, HorizontalAlignment = HorizontalAlignment.Left }.Paint(Border.BackgroundProperty, "ExploreAccentBrush"));
        }
        name.Margin = new Thickness(WorkspaceMetrics.Inset, 6, 0, 6);
        Grid.SetColumn(first, 1);
        Grid.SetColumn(second, 2);
        line.Children.Add(name);
        line.Children.Add(first);
        line.Children.Add(second);
        return new Border { Child = line, BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }
}
