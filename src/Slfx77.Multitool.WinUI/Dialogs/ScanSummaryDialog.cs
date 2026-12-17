using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Dialogs;

/// <summary>Coordinates the native Continue/Cancel decision for a scan containing unsupported sources.</summary>
public static class ScanSummaryDialog
{
    /// <summary>Shows unsupported scan metadata, or immediately accepts a scan with no unsupported entries.</summary>
    /// <param name="xamlRoot">The retained window root that hosts the native dialog.</param>
    /// <param name="localization">The window's existing localization owner, borrowed without disposal.</param>
    /// <param name="supportedCount">The count of supported entries produced by this scan.</param>
    /// <param name="unsupportedFiles">Immutable source names and application-supplied scan reasons.</param>
    /// <param name="cancellationToken">Dismisses the dialog when its source, scan or window is retired.</param>
    /// <returns>True only when Continue was selected before cancellation, or no unsupported entries exist.</returns>
    /// <remarks>
    ///     Call on the window's UI thread and retain the entry list until completion. The caller still verifies
    ///     source generation before publishing accepted scan results. The dialog does not own or reopen sources.
    /// </remarks>
    /// <exception cref="OperationCanceledException">Cancellation was requested before admission.</exception>
    /// <exception cref="ArgumentNullException">A required root, localization owner or entry list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The supported count is negative.</exception>
    public static async Task<bool> ShowIfNeeded(XamlRoot xamlRoot, LocalizationController localization,
        int supportedCount, IReadOnlyList<ScanSummaryEntry> unsupportedFiles,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xamlRoot);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(unsupportedFiles);
        ArgumentOutOfRangeException.ThrowIfNegative(supportedCount);
        if (unsupportedFiles.Count == 0)
        {
            return true;
        }

        var view = new ScanSummaryView();
        view.Initialize(localization, supportedCount, unsupportedFiles);
        var dialog = new ContentDialog
        {
            Content = view,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot,
            Style = view.DialogStyle
        };
        Localization.Localization.SetContext(dialog, localization);
        AutomationProperties.SetAutomationId(dialog, "Dialog.ScanSummary");
        ScanSummaryView.Bind(dialog, ContentDialog.TitleProperty, localization, "Scan.Summary.Title");
        ScanSummaryView.Bind(dialog, AutomationProperties.NameProperty, localization, "Scan.Summary.Title");
        ScanSummaryView.Bind(dialog, ContentDialog.PrimaryButtonTextProperty, localization, "Scan.Summary.Continue");
        ScanSummaryView.Bind(dialog, ContentDialog.CloseButtonTextProperty, localization, "Scan.Summary.Cancel");
        dialog.Opened += OnDialogOpened;
        var dispatcher = dialog.DispatcherQueue;
        // Use a managed callback around Hide rather than marshaling the projected WinRT method as a delegate.
        using var registration = cancellationToken.Register(() => dispatcher.TryEnqueue(() => dialog.Hide()));
        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            var result = await dialog.ShowAsync();
            return !cancellationToken.IsCancellationRequested && result == ContentDialogResult.Primary;
        }
        finally
        {
            dialog.Opened -= OnDialogOpened;
            dialog.Content = null;
            view.ClearEntries();
        }
    }

    /// <summary>Assigns stable identifiers to the platform's existing command buttons after template creation.</summary>
    /// <param name="dialog">The newly opened native dialog.</param>
    /// <param name="args">The platform's opened notification.</param>
    private static void OnDialogOpened(ContentDialog dialog, ContentDialogOpenedEventArgs args)
    {
        AssignCommandIdentifiers(dialog);
    }

    /// <summary>Names only the standard primary and close template buttons without replacing native controls.</summary>
    /// <param name="parent">A node in this dialog's realized native visual tree.</param>
    private static void AssignCommandIdentifiers(DependencyObject parent)
    {
        if (parent is Button { Name: "PrimaryButton" } primary)
        {
            AutomationProperties.SetAutomationId(primary, "Dialog.ScanSummary.Continue");
        }
        else if (parent is Button { Name: "CloseButton" } close)
        {
            AutomationProperties.SetAutomationId(close, "Dialog.ScanSummary.Cancel");
        }

        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var index = 0; index < count; index++)
        {
            AssignCommandIdentifiers(VisualTreeHelper.GetChild(parent, index));
        }
    }
}
