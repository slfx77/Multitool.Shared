// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One element of a file made of nested elements, such as a menu file.</summary>
/// <param name="Kind">The element's tag, such as "image".</param>
/// <param name="Name">Its name.</param>
/// <param name="Detail">What it shows, such as a picture's path, or null.</param>
/// <param name="Depth">How deep it stands, from zero.</param>
public sealed record OutlineElement(string Kind, string Name, string? Detail, int Depth)
{
    /// <summary>The row's inset, which shows its depth.</summary>
    public Thickness Inset => new(8 + (Depth * 18), 0, 8, 0);

    /// <summary>The row's accessible name and hover text.</summary>
    public override string ToString() => string.Join(", ", new[] { Kind, Name, Detail }.Where(static part => !string.IsNullOrWhiteSpace(part)));
}

/// <summary>The elements of a file in their order, each set in by its depth.</summary>
public sealed partial class OutlineList : UserControl
{
    private readonly ListView _rows = new() { SelectionMode = ListViewSelectionMode.Single };
    private bool _showing;

    /// <summary>Creates an empty list.</summary>
    /// <param name="automationId">The list's automation identity.</param>
    public OutlineList(string automationId)
    {
        var resources = Application.Current.Resources;
        _rows.ItemTemplate = (DataTemplate)resources["WorkspaceOutlineTemplate"];
        _rows.ItemContainerStyle = new Style(typeof(ListViewItem))
        {
            BasedOn = (Style)resources["WorkspaceListRowStyle"],
            Setters = { new Setter(MinHeightProperty, 28d), new Setter(PaddingProperty, new Thickness(0)) }
        };
        _rows.ItemContainerTransitions = null;
        AutomationProperties.SetAutomationId(_rows, automationId);
        _rows.SelectionChanged += (_, _) =>
        {
            if (!_showing)
            {
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = _rows }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }

    /// <summary>Raised when the person chooses another element.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>The chosen element, or null.</summary>
    public OutlineElement? Selected => _rows.SelectedItem as OutlineElement;

    /// <summary>The chosen element's place in the file, or -1.</summary>
    public int SelectedIndex => _rows.SelectedIndex;

    /// <summary>Lists a file's elements and chooses one, without raising <see cref="SelectionChanged" />.</summary>
    /// <param name="elements">The elements in the file's order.</param>
    /// <param name="selected">The place of the element to choose.</param>
    public void Show(IReadOnlyList<OutlineElement> elements, int selected = 0)
    {
        ArgumentNullException.ThrowIfNull(elements);
        _showing = true;
        _rows.ItemsSource = elements;
        _rows.SelectedIndex = elements.Count == 0 ? -1 : Math.Clamp(selected, 0, elements.Count - 1);
        _showing = false;
    }
}
