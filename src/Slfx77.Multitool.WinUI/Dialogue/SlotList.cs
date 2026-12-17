// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Dialogue;

/// <summary>One of the answers a game offers at fixed places, such as Positive or Question.</summary>
/// <param name="Slot">The place's name.</param>
/// <param name="Text">What the player reads there.</param>
public sealed record DialogueSlot(string Slot, string Text);

/// <summary>The answers of one moment in a scene, each with its place above it. One is open.</summary>
public sealed partial class SlotList : UserControl
{
    private readonly ListView _rows = new() { SelectionMode = ListViewSelectionMode.Single };

    /// <summary>Creates an empty list.</summary>
    /// <param name="name">The list's accessible name.</param>
    /// <param name="automationId">The stable automation identity.</param>
    public SlotList(string name, string automationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        _rows.ItemContainerStyle = (Style)Application.Current.Resources["WorkspaceListRowStyle"];
        AutomationProperties.SetName(_rows, name);
        AutomationProperties.SetAutomationId(_rows, automationId);
        _rows.SelectionChanged += (_, _) =>
        {
            if (_rows.SelectedIndex >= 0)
            {
                SelectionChanged?.Invoke(this, _rows.SelectedIndex);
            }
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        IsTabStop = false;
        Content = _rows;
    }

    /// <summary>Raised with the place in the list of the answer that opened.</summary>
    public event EventHandler<int>? SelectionChanged;

    /// <summary>Shows the answers and opens the first one, which raises <see cref="SelectionChanged" />.</summary>
    public void Show(IReadOnlyList<DialogueSlot> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        _rows.ItemsSource = slots.Select(static slot => Row(slot)).ToArray();
        _rows.SelectedIndex = slots.Count > 0 ? 0 : -1;
    }

    private static StackPanel Row(DialogueSlot slot)
    {
        var row = new StackPanel
        {
            Padding = new Thickness(0, 7, 0, 7),
            Children = { PanelRow.Note(slot.Slot), new TextBlock { Text = slot.Text, LineHeight = 20, TextWrapping = TextWrapping.Wrap } }
        };
        AutomationProperties.SetName(row, slot.Slot + ": " + slot.Text);
        return row;
    }
}
