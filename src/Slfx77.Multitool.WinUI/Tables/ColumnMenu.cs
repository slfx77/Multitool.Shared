// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>A Columns button that shows and hides a table's columns. A choice stays when the table gets other rows.</summary>
/// <typeparam name="TRow">The table's row type.</typeparam>
public sealed class ColumnMenu<TRow> where TRow : class
{
    private readonly Dictionary<string, bool> _choices = [];
    private readonly MenuFlyout _menu = new();
    private readonly string _fixedColumn;
    private IReadOnlyList<TableColumn<TRow>> _columns = [];
    private LocalizationController? _localization;

    /// <summary>Creates the button, hidden until <see cref="Show" /> names the columns.</summary>
    /// <param name="fixedColumn">The identity of the column that is always shown, such as the one that names a row.</param>
    /// <param name="automationId">The button's stable automation identity.</param>
    public ColumnMenu(string fixedColumn, string automationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fixedColumn);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        _fixedColumn = fixedColumn;
        Button = new DropDownButton { VerticalAlignment = VerticalAlignment.Center, Flyout = _menu, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(Button, automationId);
    }

    /// <summary>The button, for the bar over the table.</summary>
    public DropDownButton Button { get; }

    /// <summary>Raised when the person shows or hides a column, and after <see cref="Hide" />.</summary>
    public event EventHandler? Changed;

    /// <summary>Names the button in the window's display language.</summary>
    /// <param name="localization">The window's display language.</param>
    public void Initialize(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        _localization = localization;
        localization.BindShared(Button, ContentControl.ContentProperty, "Records.Panel.Columns");
    }

    /// <summary>Hides columns until the person asks for them.</summary>
    /// <param name="ids">The columns' identities.</param>
    public void Hide(params IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        foreach (string id in ids)
        {
            _choices.TryAdd(id, false);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Lists the columns a table has now.</summary>
    /// <param name="columns">The columns in display order.</param>
    /// <exception cref="InvalidOperationException">The menu has no display language yet.</exception>
    public void Show(IReadOnlyList<TableColumn<TRow>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var localization = _localization ?? throw new InvalidOperationException("Initialize the column menu first.");
        _columns = columns;
        Button.Visibility = Visibility.Visible;
        _menu.Items.Clear();
        foreach (var column in columns.Where(column => column.Id != _fixedColumn))
        {
            var item = new ToggleMenuFlyoutItem { IsChecked = IsShown(column) };
            localization.Bind(item, MenuFlyoutItem.TextProperty, column.CaptionKey);
            item.Click += (_, _) =>
            {
                _choices[column.Id] = item.IsChecked;
                Changed?.Invoke(this, EventArgs.Empty);
            };
            _menu.Items.Add(item);
        }
    }

    /// <summary>Shows and hides a table's columns as chosen.</summary>
    /// <param name="binding">The table, or null for none.</param>
    public void ApplyTo(ItemTableBinding<TRow>? binding)
    {
        if (binding is null)
        {
            return;
        }
        foreach (var column in _columns)
        {
            binding.SetColumnVisible(column.Id, IsShown(column));
        }
    }

    private bool IsShown(TableColumn<TRow> column) => _choices.TryGetValue(column.Id, out bool shown) ? shown : column.Visible;
}
