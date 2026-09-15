using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Shared native map inspection content mounted in the caller's existing inspector slot.</summary>
[WinRT.GeneratedWinRTExposedType]
internal sealed partial class MapInspectionPanel : StackPanel
{
    private readonly TextBlock _name = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly TextBlock _kind = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _properties = new() { Spacing = 4 };
    private readonly Button _back = new() { MinWidth = 0 };
    private readonly Button _clear = new() { MinWidth = 0 };

    /// <summary>Creates retained properties and commands without adding another selection owner.</summary>
    /// <param name="back">Command on the owning map's history.</param><param name="clear">Command on its selection.</param>
    internal MapInspectionPanel(Action back, Action clear)
    {
        Spacing = 8;
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        commands.Children.Add(_back); commands.Children.Add(_clear);
        Children.Add(_name); Children.Add(_kind); Children.Add(commands); Children.Add(_properties);
        _back.Click += (_, _) => back(); _clear.Click += (_, _) => clear();
        AutomationProperties.SetAutomationId(_name, "MapInspection.Selection");
        AutomationProperties.SetAutomationId(_kind, "MapInspection.Evidence");
        AutomationProperties.SetAutomationId(_properties, "MapInspection.Properties");
        AutomationProperties.SetAutomationId(_back, "MapInspection.Back");
        AutomationProperties.SetAutomationId(_clear, "MapInspection.Clear");
    }

    /// <summary>Expires geometric evidence without rebuilding retained properties during camera movement.</summary>
    internal void ClearEvidence() => _kind.Text = "";

    /// <summary>Refreshes copied property text without querying geometry or changing the source.</summary>
    /// <param name="details">Current immutable description, or null for no selection.</param>
    /// <param name="result">Current hit evidence; null after camera or visibility changes.</param>
    /// <param name="history">Whether the existing selection owner has back history.</param>
    /// <param name="strings">The window's current shared catalog.</param>
    internal void Present(MapInspectionDetails? details, InspectionResult? result, bool history, IStringCatalog strings)
    {
        _back.Content = strings.GetString("Map.Back"); _clear.Content = strings.GetString("Map.ClearSelection");
        _back.IsEnabled = history; _clear.IsEnabled = details is not null;
        _name.Text = details?.DisplayName ?? strings.GetString("Map.SelectObject");
        _kind.Text = result is null ? "" : strings.Format("Map.HitKind", strings.GetString("Map.Hit." + result.Kind));
        _properties.Children.Clear();
        if (details is null) return;
        foreach (var property in details.Properties)
        {
            var row = new TextBlock { Text = property.Key + ": " + property.Value,
                TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 12 };
            AutomationProperties.SetName(row, row.Text);
            _properties.Children.Add(row);
        }
    }
}
