// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Inspects retained source palette facts in a virtualized native swatch grid without recoloring an image.</summary>
[GeneratedWinRTExposedType]
public sealed partial class ImagePalettePreview : UserControl
{
    private ImagePaletteEntryPresentation[] _entries = [];
    private LocalizationController? _localization;
    private bool _observingLanguage;
    private ScenePalette? _palette;

    /// <summary>Creates an empty inspector; source swatches are prepared only when it becomes visible.</summary>
    public ImagePalettePreview()
    {
        InitializeComponent();
        Entries.ContainerContentChanging += OnContainerContentChanging;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        RefreshStrings();
    }

    /// <summary>Retains an immutable palette and discards obsolete rows and selection.</summary>
    /// <param name="palette">Reader-owned source facts copied by ScenePalette, or null to clear the inspector.</param>
    public void SetPalette(ScenePalette? palette)
    {
        _palette = palette;
        _entries = [];
        Entries.ItemsSource = null;
        if (IsLoaded)
        {
            PrepareEntries();
        }

        RefreshStrings();
    }

    /// <summary>Uses the existing window language owner, including when the flyout has never opened.</summary>
    /// <param name="controller">The window's persistent display controller.</param>
    public void SetLocalization(LocalizationController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        StopObservingLanguage();
        _localization = controller;
        if (IsLoaded)
        {
            ObserveLanguage();
        }

        RefreshStrings();
    }

    /// <summary>Materializes at most the existing contract's bounded entry count; native containers remain virtualized.</summary>
    private void PrepareEntries()
    {
        if (_palette is not { } palette || _entries.Length != 0)
        {
            return;
        }

        var strings = GetStrings();
        var transparent = palette.TransparentIndices.ToHashSet();
        _entries = new ImagePaletteEntryPresentation[palette.Entries.Count];
        for (var index = 0; index < _entries.Length; index++)
        {
            _entries[index] =
                new ImagePaletteEntryPresentation(index, palette.Entries[index], transparent.Contains(index), strings);
        }

        Entries.ItemsSource = _entries;
    }

    /// <summary>Resolves the current shared catalog without interpreting source metadata as resource keys.</summary>
    private IStringCatalog GetStrings()
    {
        return _localization is { } owner
            ? SharedStrings.Create(owner.Language.Catalog.Culture, owner.Language.IsPseudoLocalized)
            : SharedStrings.Create();
    }

    /// <summary>Refreshes display text in place, preserving native list focus, selection and scroll position.</summary>
    private void RefreshStrings()
    {
        var strings = GetStrings();
        SummaryText.Text = strings.Format("Image.PaletteSummary", _palette?.Name ?? string.Empty,
            _palette?.Entries.Count ?? 0);
        ExplanationText.Text = Entries.SelectedItem is ImagePaletteEntryPresentation selected
            ? string.Concat(selected.RgbaHex, " · ", selected.Description)
            : strings.GetString("Image.PaletteHelp");
        AutomationProperties.SetName(Entries, strings.GetString("Image.SourcePalette"));
        foreach (var entry in _entries)
        {
            entry.RefreshStrings(strings);
        }

        if (Entries.ItemsPanelRoot is { } panel)
        {
            foreach (var child in panel.Children)
            {
                if (child is GridViewItem { Content: ImagePaletteEntryPresentation entry } container)
                {
                    PublishContainerMetadata(container, entry);
                }
            }
        }
    }

    /// <summary>Publishes metadata directly on each recycled native container without reflection-based item bindings.</summary>
    /// <param name="sender">The virtualized palette list.</param>
    /// <param name="args">The container's current source item and recycling state.</param>
    private static void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue)
        {
            args.ItemContainer.ClearValue(AutomationProperties.NameProperty);
            args.ItemContainer.ClearValue(AutomationProperties.HelpTextProperty);
            args.ItemContainer.ClearValue(ToolTipService.ToolTipProperty);
        }
        else if (args.Item is ImagePaletteEntryPresentation entry)
        {
            PublishContainerMetadata(args.ItemContainer, entry);
        }
    }

    /// <summary>Keeps screen-reader and hover descriptions attached to the same current source entry.</summary>
    /// <param name="container">The realized native row.</param>
    /// <param name="entry">Its current source palette entry.</param>
    private static void PublishContainerMetadata(DependencyObject container, ImagePaletteEntryPresentation entry)
    {
        var description = entry.Description;
        AutomationProperties.SetName(container, description);
        AutomationProperties.SetHelpText(container, description);
        ToolTipService.SetToolTip(container, description);
    }

    /// <summary>Shows the selected swatch's index, RGBA bytes and transparency below the summary.</summary>
    private void OnEntrySelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        RefreshStrings();
    }

    /// <summary>Subscribes only while mounted, so the window cannot retain a retired inspector.</summary>
    private void ObserveLanguage()
    {
        if (_observingLanguage || _localization is null)
        {
            return;
        }

        _localization.Language.Changed += OnLanguageChanged;
        _observingLanguage = true;
    }

    /// <summary>Releases the transient language subscription without changing the retained palette.</summary>
    private void StopObservingLanguage()
    {
        if (_observingLanguage && _localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _observingLanguage = false;
    }

    /// <summary>Prepares source rows and refreshes unopened-menu strings using the current window language.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ObserveLanguage();
        PrepareEntries();
        RefreshStrings();
    }

    /// <summary>Detaches language observation when the inspector leaves the tree.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        StopObservingLanguage();
    }

    /// <summary>Updates only labels and metadata while the native image and source stay active.</summary>
    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshStrings();
    }
}
