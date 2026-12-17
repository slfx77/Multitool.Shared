// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>The thumbnail cache as three rows: what it holds, its limit and its folder.</summary>
/// <remarks><see cref="ThumbnailCacheSection" /> owns the cache, the slider's commits and the storage actions; this is only their look.</remarks>
internal sealed class ThumbnailCacheRows
{
    private const double MeterWidth = 210;
    private const int MegabytesPerStep = (int)(ThumbnailCacheLimit.StepBytes / (1024 * 1024));
    private const int Megabytes = ThumbnailCacheLimit.MaximumSteps * MegabytesPerStep;
    private readonly LocalizationController _localization;
    private readonly TextBlock _amount = new() { FontSize = 13, LineHeight = 18.5, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly Border _used = new() { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2.5) };
    private readonly Border _meter;
    private readonly TextBox _number = new() { Width = 91, Height = WorkspaceMetrics.ControlHeight, MaxLength = 6 };
    private readonly Button _apply = new() { Width = SettingsView.CommandWidth, Height = WorkspaceMetrics.ControlHeight, IsEnabled = false };
    private bool _enabled;
    private int _applied;

    internal ThumbnailCacheRows(LocalizationController localization)
    {
        _localization = localization;
        _used.Paint(Border.BackgroundProperty, "AccentFillColorDefaultBrush");
        _meter = new Border { Width = MeterWidth, Height = 5, CornerRadius = new CornerRadius(2.5), Child = _used }
            .Paint(Border.BackgroundProperty, "CardBorderBrush");
        _number.TextChanged += (_, _) => ShowApply();
        _number.KeyDown += (_, args) =>
        {
            if (args.Key is not (VirtualKey.Enter or VirtualKey.Escape))
            {
                return;
            }
            args.Handled = true;
            if (args.Key == VirtualKey.Enter)
            {
                Enter();
            }
            else
            {
                Write(_applied);
            }
        };
        _number.LostFocus += (_, _) =>
        {
            if (Typed() is null)
            {
                Write(_applied);
            }
        };
        _apply.Click += (_, _) => Enter();
    }

    /// <summary>Raised with the limit in steps that was typed and applied.</summary>
    internal event EventHandler<int>? Entered;

    internal SettingsRow[] Create(ThumbnailCacheParts parts, Func<CancellationToken, Task> initialize,
        Func<CancellationToken, Task> refresh, Func<ValueTask> retire)
    {
        Bind(parts.Clear, ContentControl.ContentProperty, "Settings.ThumbnailCache.ClearShort");
        Bind(_apply, ContentControl.ContentProperty, "Settings.ThumbnailCache.Apply");
        Bind(_number, AutomationProperties.NameProperty, "Settings.ThumbnailCache.LimitBox");
        AutomationProperties.SetAutomationId(_number, "Settings.ThumbnailCache.LimitBox");
        AutomationProperties.SetAutomationId(_apply, "Settings.ThumbnailCache.Apply");
        _apply.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        foreach (var button in (Button[])[parts.Clear, parts.Open])
        {
            (button.Width, button.Height) = (SettingsView.CommandWidth, WorkspaceMetrics.ControlHeight);
        }
        parts.Open.VerticalAlignment = VerticalAlignment.Center;
        parts.Location.Height = WorkspaceMetrics.ControlHeight;
        parts.Location.Margin = parts.Open.Margin = new Thickness(0);
        parts.Limit.TickPlacement = TickPlacement.None;
        var held = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new StackPanel { Spacing = 7, VerticalAlignment = VerticalAlignment.Center, Children = { _amount, _meter } }, parts.Clear
            }
        };
        var unit = SettingsRow.Line();
        unit.FontSize = 14;
        unit.VerticalAlignment = VerticalAlignment.Center;
        Bind(unit, TextBlock.TextProperty, "Settings.ThumbnailCache.Unit");
        foreach (var text in (TextBlock[])[parts.Usage, parts.Status])
        {
            (text.FontSize, text.LineHeight) = (13, 18.5);
        }
        parts.Usage.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        parts.Status.Paint(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
        var first = new SettingsRow(_localization, "Settings.ThumbnailCache", "", Text("Settings.ThumbnailCache.Title"), null, held)
        {
            Initialize = initialize,
            Refresh = refresh,
            Retire = retire
        };
        first.AddLine(parts.Usage);
        first.AddLine(parts.Status);
        return
        [
            first,
            new SettingsRow(_localization, "Settings.ThumbnailCache.LimitRow", "", Text("Settings.ThumbnailCache.Limit"),
                Render(catalog => catalog.Format("Settings.ThumbnailCache.Range", Megabytes.ToString("N0", catalog.Culture))),
                Line(parts.Limit, _number, unit, _apply)) { Stretches = true },
            new SettingsRow(_localization, "Settings.ThumbnailCache.LocationRow", "", Text("Settings.ThumbnailCache.Location"), null,
                Line(parts.Location, parts.Open)) { Stretches = true }
        ];
    }

    /// <summary>Shows the pictures held and the bar against the limit.</summary>
    internal void ShowUsage(TextBlock count, ThumbnailCacheUsage? usage)
    {
        bool limited = usage is { LimitBytes: > 0 };
        _meter.Visibility = limited ? Visibility.Visible : Visibility.Collapsed;
        _used.Width = limited ? MeterWidth * Math.Clamp((double)usage!.PictureBytes / usage.LimitBytes, 0, 1) : 0;
        _localization.Bind(_amount, TextBlock.TextProperty, Render(catalog =>
            usage is null ? string.Empty
            : limited ? catalog.Format("Settings.ThumbnailCache.UsedOf", ThumbnailCachePresentation.FormatSize(usage.PictureBytes, catalog),
                ThumbnailCachePresentation.FormatSize(usage.LimitBytes, catalog))
            : catalog.GetString("Settings.ThumbnailCache.Off")));
        _localization.Bind(count, TextBlock.TextProperty, Render(catalog => usage is null
            ? catalog.GetString("Settings.ThumbnailCache.Measuring")
            : catalog.Format("Settings.ThumbnailCache.Saved", usage.PictureCount.ToString("N0", catalog.Culture))));
    }

    /// <summary>Shows the limit the slider stands at.</summary>
    internal void ShowValue(int steps, int applied)
    {
        _applied = applied;
        Write(steps);
        ShowApply();
    }

    internal void Enable(bool isEnabled)
    {
        _enabled = _number.IsEnabled = isEnabled;
        ShowApply();
    }

    private void Write(int steps) => _number.Text = (steps * MegabytesPerStep).ToString("0", _localization.Language.Culture);

    private int? Typed() => int.TryParse(_number.Text, NumberStyles.Integer | NumberStyles.AllowThousands,
        _localization.Language.Culture, out int megabytes) && megabytes is >= 0 and <= Megabytes
        ? (int)Math.Round((double)megabytes / MegabytesPerStep)
        : null;

    private void ShowApply() => _apply.IsEnabled = _enabled && Typed() is { } steps && steps != _applied;

    private void Enter()
    {
        if (_apply.IsEnabled && Typed() is { } steps)
        {
            Entered?.Invoke(this, steps);
        }
    }

    /// <summary>One line of controls, of which the first takes the rest of the width.</summary>
    private static Grid Line(params FrameworkElement[] items)
    {
        var line = new Grid { ColumnSpacing = 8 };
        for (int i = 0; i < items.Length; i++)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(items[i], i);
            line.Children.Add(items[i]);
        }
        return line;
    }

    private void Bind(DependencyObject target, DependencyProperty property, string key) =>
        SettingsTextBinding.Bind(_localization, target, property, key);

    private Func<IStringCatalog, string> Text(string key) => SettingsTextBinding.Renderer(_localization, key);

    private Func<IStringCatalog, string> Render(Func<IStringCatalog, string> render) => SettingsTextBinding.Renderer(_localization, render);
}

/// <summary>The controls the cache section works with, whatever page they stand on.</summary>
internal sealed record ThumbnailCacheParts(TextBlock Usage, TextBlock Status, Slider Limit, Button Clear, TextBox Location, Button Open);
