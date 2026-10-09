using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Dialogs;

/// <summary>Shows scan counts and virtualized unsupported source metadata inside a native dialog.</summary>
[GeneratedWinRTExposedType]
public sealed partial class ScanSummaryView : UserControl
{
    /// <summary>Creates native controls without acquiring a source or creating a localization owner.</summary>
    public ScanSummaryView()
    {
        InitializeComponent();
        UnsupportedList.ContainerContentChanging += OnContainerContentChanging;
    }

    /// <summary>Gets the shared platform dialog style resolved by this view's resource scope.</summary>
    internal Style DialogStyle => (Style)Resources["ScanSummaryDialogStyle"];

    /// <summary>Borrows immutable scan entries and binds counts through the window's existing language owner.</summary>
    /// <param name="localization">The existing window controller, used only on its UI thread.</param>
    /// <param name="supportedCount">The scanner's supported entry count.</param>
    /// <param name="entries">Metadata that remains unchanged until the containing dialog closes.</param>
    internal void Initialize(LocalizationController localization, int supportedCount,
        IReadOnlyList<ScanSummaryEntry> entries)
    {
        Localization.Localization.SetContext(this, localization);
        UnsupportedList.ItemsSource = entries;
        Bind(SupportedSummary, TextBlock.TextProperty, localization, "Scan.Summary.Supported", supportedCount);
        Bind(UnsupportedSummary, TextBlock.TextProperty, localization, "Scan.Summary.Unsupported", entries.Count);
        Bind(UnsupportedList, AutomationProperties.NameProperty, localization, "Scan.Summary.ListName");
    }

    /// <summary>Releases borrowed entry metadata after the native dialog has finished closing.</summary>
    internal void ClearEntries()
    {
        UnsupportedList.ItemsSource = null;
    }

    /// <summary>Publishes complete raw metadata on realized native rows and clears it before container reuse.</summary>
    /// <param name="sender">The dialog's virtualized native list.</param>
    /// <param name="args">The platform's current item and recycled-container notification.</param>
    private static void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        var container = args.ItemContainer;
        if (args.InRecycleQueue || args.Item is not ScanSummaryEntry entry)
        {
            AutomationProperties.SetAutomationId(container, string.Empty);
            AutomationProperties.SetName(container, string.Empty);
            AutomationProperties.SetHelpText(container, string.Empty);
            ToolTipService.SetToolTip(container, null);
            return;
        }

        var metadata = entry.Metadata;
        AutomationProperties.SetAutomationId(container,
            "Dialog.ScanSummary.Entry." + args.ItemIndex.ToString(CultureInfo.InvariantCulture));
        AutomationProperties.SetName(container, metadata);
        AutomationProperties.SetHelpText(container, metadata);
        ToolTipService.SetToolTip(container, metadata);
    }

    /// <summary>Refreshes shared display text in place without changing any scanner-provided metadata.</summary>
    /// <param name="target">The retained native display target.</param>
    /// <param name="property">The display dependency property to update.</param>
    /// <param name="localization">The borrowed window localization owner.</param>
    /// <param name="key">The invariant shared resource key.</param>
    /// <param name="arguments">Immutable counts captured when the dialog is prepared.</param>
    internal static void Bind(DependencyObject target, DependencyProperty property,
        LocalizationController localization, string key, params object?[] arguments)
    {
        localization.Bind(target, property, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).Format(key, arguments));
    }
}
