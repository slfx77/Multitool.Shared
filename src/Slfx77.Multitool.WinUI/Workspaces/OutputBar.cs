// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One line at the foot of a page: a label, a path that takes the width, and the commands that use it.</summary>
/// <remarks>Empty, it takes no space.</remarks>
public sealed partial class OutputBar : UserControl
{
    private readonly Grid _row = new() { Style = (Style)Application.Current.Resources["WorkspaceActionBarStyle"], ColumnSpacing = WorkspaceMetrics.Gap };

    /// <summary>Composes the line without content.</summary>
    public OutputBar()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _row;
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Whether the line stands over a page's content instead of at its foot.</summary>
    public bool IsAtTop
    {
        get;
        init
        {
            field = value;
            if (!value)
            {
                return;
            }
            _row.Style = (Style)Application.Current.Resources["WorkspaceBarStyle"];
            _row.Padding = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0);
        }
    }

    /// <summary>Shows the path and its commands.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="label">Reads the localized label, which also names the path.</param>
    /// <param name="path">The path box.</param>
    /// <param name="commands">The commands after it, the main one last.</param>
    public void Show(LocalizationController localization, Func<IStringCatalog, string> label, FrameworkElement path, params FrameworkElement[] commands)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(commands);
        _row.Children.Clear();
        _row.ColumnDefinitions.Clear();
        var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };
        localization.Bind(name, TextBlock.TextProperty, label);
        localization.Bind(path, AutomationProperties.NameProperty, label);
        path.HorizontalAlignment = HorizontalAlignment.Stretch;
        foreach (var item in (FrameworkElement[])[name, path, .. commands])
        {
            Grid.SetColumn(item, _row.ColumnDefinitions.Count);
            _row.ColumnDefinitions.Add(new ColumnDefinition { Width = item == path ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            item.VerticalAlignment = VerticalAlignment.Center;
            _row.Children.Add(item);
        }
        Visibility = Visibility.Visible;
    }
}
