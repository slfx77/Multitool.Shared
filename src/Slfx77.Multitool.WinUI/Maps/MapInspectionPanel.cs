using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Documents;
using WinRT;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Shared native map commands and virtualized details borrowing the map's selection and source lifetime.</summary>
/// <remarks>
///     The fixed inspector viewport prevents property text from resizing the map after a pick.
///     Hit evidence expires separately from retained properties, scroll position and selection history.
/// </remarks>
[GeneratedWinRTExposedType]
internal sealed partial class MapInspectionPanel : UserControl, IDisposable
{
    private readonly Button _back = new() { MinWidth = 0 };
    private readonly Button _clear = new() { MinWidth = 0 };
    private readonly Action _clearSelection;

    private readonly StructuredDetailsView _details = new()
    {
        ShowTitle = false,
        Visibility = Visibility.Collapsed
    };

    private readonly Action _goBack;

    private readonly TextBlock _kind = new()
    {
        FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock _name = new()
    {
        TextTrimming = TextTrimming.CharacterEllipsis,
        IsTextSelectionEnabled = true, VerticalAlignment = VerticalAlignment.Center
    };

    private bool _disposed;
    private bool _hasDetails;

    /// <summary>Creates retained commands and one bounded shared details viewport without adding a selection owner.</summary>
    /// <param name="back">Command on the owning map's history.</param>
    /// <param name="clear">Command on its selection.</param>
    internal MapInspectionPanel(Action back, Action clear)
    {
        _goBack = back;
        _clearSelection = clear;
        VerticalAlignment = VerticalAlignment.Top;
        Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml") });
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        commands.Children.Add(_back);
        commands.Children.Add(_clear);
        var header = new Grid { ColumnSpacing = 8, Margin = new Thickness(8, 8, 8, 0) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(_name);
        Grid.SetColumn(commands, 1);
        header.Children.Add(commands);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(header);
        _kind.MinHeight = 16;
        _kind.Margin = new Thickness(12, 4, 12, 0);
        Grid.SetRow(_kind, 1);
        Grid.SetRow(_details, 2);
        layout.Children.Add(_kind);
        layout.Children.Add(_details);
        Content = new Border { Style = (Style)Resources["MultitoolCardBorderStyle"], Height = 160, Child = layout };
        _back.Click += BackClicked;
        _clear.Click += ClearClicked;
        AutomationProperties.SetAutomationId(_name, "MapInspection.Selection");
        AutomationProperties.SetAutomationId(_kind, "MapInspection.Evidence");
        AutomationProperties.SetAutomationId(_details, "MapInspection.Properties");
        AutomationProperties.SetAutomationId(_back, "MapInspection.Back");
        AutomationProperties.SetAutomationId(_clear, "MapInspection.Clear");
    }

    /// <summary>Retires detail bindings and native event handlers before the map's source owner is released.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _back.Click -= BackClicked;
        _clear.Click -= ClearClicked;
        _details.Dispose();
    }

    /// <summary>Expires geometric evidence without rebuilding retained properties during camera movement.</summary>
    internal void ClearEvidence()
    {
        _kind.Text = "";
        ToolTipService.SetToolTip(_kind, null);
    }

    /// <summary>Refreshes copied property text without querying geometry or changing the existing selection owner.</summary>
    /// <param name="details">Current immutable description, or null for no selection.</param>
    /// <param name="target">The map's exact authorized occurrence; null when nothing is selected.</param>
    /// <param name="result">Current hit evidence; null after camera or visibility changes.</param>
    /// <param name="history">Whether the existing selection owner has back history.</param>
    /// <param name="strings">The window's current shared catalog.</param>
    /// <param name="sourceCancellation">The existing source lifetime, borrowed by the details view.</param>
    internal void Present(MapInspectionDetails? details, InspectionTarget? target, InspectionResult? result,
        bool history, IStringCatalog strings, CancellationToken sourceCancellation)
    {
        if (_disposed)
        {
            return;
        }

        var selected = details is not null && target is not null && !sourceCancellation.IsCancellationRequested;
        _back.Content = strings.GetString("Map.Back");
        _clear.Content = strings.GetString("Map.ClearSelection");
        _back.IsEnabled = history && !sourceCancellation.IsCancellationRequested;
        _clear.IsEnabled = selected;
        _name.Text = selected ? details!.DisplayName : strings.GetString("Map.SelectObject");
        ToolTipService.SetToolTip(_name, _name.Text);
        _details.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _kind.Text = selected && result is not null && result.Target.Equals(target)
            ? strings.Format("Map.HitKind", strings.GetString("Map.Hit." + result.Kind))
            : "";
        ToolTipService.SetToolTip(_kind, _kind.Text);
        if (selected)
        {
            try
            {
                _details.SetDocument(details!.ToDocument(target!), sourceCancellation: sourceCancellation,
                    preserveView: true);
            }
            catch (OperationCanceledException) when (sourceCancellation.IsCancellationRequested)
            {
                Present(null, null, null, false, strings, sourceCancellation);
                return;
            }
        }
        else if (_hasDetails)
        {
            _details.Clear();
        }

        _hasDetails = selected;
    }

    /// <summary>Disables commands and property interaction while the containing map pane is inactive.</summary>
    /// <param name="active">Whether the map remains visible and interactive.</param>
    internal void SetPresentationActive(bool active)
    {
        if (_disposed)
        {
            return;
        }

        IsEnabled = active;
        _details.SetPresentationActive(active);
    }

    /// <summary>Delegates history to the same map that authorized the current display.</summary>
    /// <param name="sender">The retained Back button.</param>
    /// <param name="args">Its native invocation.</param>
    private void BackClicked(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            _goBack();
        }
    }

    /// <summary>Delegates selection clearing without replacing the map or its source.</summary>
    /// <param name="sender">The retained Clear button.</param>
    /// <param name="args">Its native invocation.</param>
    private void ClearClicked(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            _clearSelection();
        }
    }
}
