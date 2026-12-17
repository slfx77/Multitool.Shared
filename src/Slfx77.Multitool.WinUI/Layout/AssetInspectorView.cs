// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Reusable vertical preview and export layout with the same title, controls and disclosure rows for each file type.</summary>
public sealed partial class AssetInspectorView : UserControl
{
    private readonly StackPanel _sections = Group();
    private StackPanel? _details;

    /// <summary>The preview surface and commands below the heading.</summary>
    public StackPanel Body { get; } = new() { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset) };

    /// <summary>Creates a scrollable inspector for a selected file or an export plan.</summary>
    public AssetInspectorView(string category, string title) : this(category, title, null) { }

    /// <summary>Uses the file browser's type glyph alongside the localized category, above the filename.</summary>
    public AssetInspectorView(string category, string title, string? categoryGlyph)
    {
        var heading = new StackPanel { Spacing = WorkspaceMetrics.Inset };
        var caption = new TextBlock
        {
            Style = AssetResultsView.ResolveStyle("ExploreMetadataStyle"),
            Text = category,
            LineHeight = 18,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (string.IsNullOrEmpty(categoryGlyph))
        {
            heading.Children.Add(caption);
        }
        else
        {
            var typeRow = new Grid { ColumnSpacing = 5 };
            typeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            typeRow.ColumnDefinitions.Add(new ColumnDefinition());
            var glyph = new FontIcon
            {
                Glyph = categoryGlyph,
                Style = AssetResultsView.ResolveStyle("ExploreAssetTypeIconStyle")
            };
            // The adjacent caption already announces the type.
            AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);
            typeRow.Children.Add(glyph);
            Grid.SetColumn(caption, 1);
            typeRow.Children.Add(caption);
            heading.Children.Add(typeRow);
        }
        heading.Children.Add(new TextBlock
        {
            Style = AssetResultsView.ResolveStyle("ExploreSectionHeadingStyle"),
            Text = title,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 18,
            LineHeight = 24
        });
        Body.Children.Add(heading);
        Compose(null);
    }

    private AssetInspectorView(string summary) => Compose(new TextBlock
    {
        Text = summary,
        Style = AssetResultsView.ResolveStyle("ExplorePropertyLabelStyle"),
        TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    });

    /// <summary>Creates an inspector for a folder or another place: one line in the middle, its sections below.</summary>
    /// <param name="summary">The localized line, such as the folder's name and number of items.</param>
    public static AssetInspectorView ForFolder(string summary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        return new AssetInspectorView(summary);
    }

    // The sections keep to the pane's foot until the content needs the room.
    private void Compose(TextBlock? summary)
    {
        var page = new Grid
        {
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } },
            Children = { Body, _sections }
        };
        Grid.SetRow(_sections, 2);
        if (summary is not null)
        {
            Grid.SetRowSpan(summary, 2);
            page.Children.Add(summary);
        }
        var scroller = new ScrollViewer
        {
            Content = page,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        scroller.SizeChanged += (_, args) => page.MinHeight = args.NewSize.Height;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = scroller;
    }

    /// <summary>Pairs a wrapping caption with an aligned option field.</summary>
    public static Grid Option(string label, FrameworkElement field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var row = new Grid { ColumnSpacing = 8, MinHeight = 32 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        field.MinWidth = 0;
        field.VerticalAlignment = VerticalAlignment.Center;
        field.HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(field, label);
        Grid.SetColumn(field, 1);
        row.Children.Add(field);
        return row;
    }

    /// <summary>Adds a folding section at the pane's foot, such as the file's properties.</summary>
    /// <param name="title">The localized heading.</param>
    /// <param name="content">The section's rows, kept while it is folded.</param>
    /// <param name="expanded">Whether it starts open.</param>
    public void AddSection(string title, UIElement content, bool expanded = false)
    {
        ArgumentNullException.ThrowIfNull(content);
        _sections.Children.Add(new PanelSection(title, true, expanded, content));
    }

    /// <summary>Adds a folding section below what <see cref="Body" /> holds so far, such as a model's details. Consecutive ones form one block.</summary>
    /// <param name="title">The localized heading.</param>
    /// <param name="expanded">Whether it starts open.</param>
    /// <param name="items">The section's rows in order, kept while it is folded.</param>
    public PanelSection AddDetails(string title, bool expanded, params UIElement[] items)
    {
        if (_details is null || Body.Children.LastOrDefault() != _details)
        {
            _details = Group();
            _details.Margin = new Thickness(-WorkspaceMetrics.Inset, 0, -WorkspaceMetrics.Inset, 0);
            Body.Children.Add(_details);
        }
        var section = new PanelSection(title, true, expanded, items);
        _details.Children.Add(section);
        return section;
    }

    // A section draws no divider when it stands first, where a panel's head has one; here a picture or nothing stands above.
    private static StackPanel Group() => new() { Children = { new Border() } };
}
