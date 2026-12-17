// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     The row under the source commands on BMT's Explore source bar: a one-line summary of what the opening found and
///     a closable status bar for the opening's message or error. Set it as <see cref="SourceToolbar.ContextContent" />.
/// </summary>
/// <remarks>
///     The summary is hidden while empty; the status bar is closed until a status is shown, and the user can close it.
///     Raw text is shown as given and kept through a language change; a renderer over the window's catalog is shown
///     live in the display language. The application owns the source and decides what to show. Use on the UI thread.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class SourceContextRow : UserControl
{
    private readonly LocalizationController _localization;
    private readonly InfoBar _status = new() { IsClosable = true };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    /// <summary>Creates the hidden summary and the closed status bar.</summary>
    /// <param name="localization">The window's live localization owner, borrowed for the row's lifetime.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    public SourceContextRow(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(_summary, "Explore.SourceSummary");
        AutomationProperties.SetAutomationId(_status, "Explore.SourceStatus");
        Controls.InfoBarEvenPadding.Attach(_status);
        // The owner found the status bar too close to the summary above it (BMT update 141). The row spaces its two
        // parts by 8, and a closed bar is collapsed, so it adds no gap of its own, as BMT's Explore does (7226c4519).
        _status.Visibility = Visibility.Collapsed;
        _status.RegisterPropertyChangedCallback(InfoBar.IsOpenProperty, (_, _) =>
            _status.Visibility = _status.IsOpen ? Visibility.Visible : Visibility.Collapsed);
        var row = new StackPanel { Spacing = 8 };
        row.Children.Add(_summary);
        row.Children.Add(_status);
        Content = row;
    }

    /// <summary>Whether the status bar is open.</summary>
    public bool IsStatusOpen => _status.IsOpen;

    /// <summary>Shows what the opening found as raw text, or hides the summary when the text is empty.</summary>
    /// <param name="text">The summary, such as the opened file's name; null or empty hides it.</param>
    public void SetSummary(string? text)
    {
        _localization.SetRaw(_summary, TextBlock.TextProperty, text ?? string.Empty);
        _summary.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Shows a summary rendered from the window's catalog, refreshed when the display language changes.</summary>
    /// <param name="render">A presentation-only formatter over the current catalog.</param>
    /// <remarks>A separate name from <see cref="SetSummary" /> keeps <c>SetSummary(null)</c> unambiguous.</remarks>
    /// <exception cref="ArgumentNullException">The formatter is null.</exception>
    public void BindSummary(Func<IStringCatalog, string> render)
    {
        ArgumentNullException.ThrowIfNull(render);
        _localization.Bind(_summary, TextBlock.TextProperty, render);
        _summary.Visibility = Visibility.Visible;
    }

    /// <summary>Opens the status bar with raw text, kept as given through a language change.</summary>
    /// <param name="severity">The status severity.</param>
    /// <param name="title">The bold title, or null for none.</param>
    /// <param name="message">The message, such as an exception's message.</param>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    public void ShowStatus(InfoBarSeverity severity, string? title, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _localization.SetRaw(_status, InfoBar.TitleProperty, title ?? string.Empty);
        _localization.SetRaw(_status, InfoBar.MessageProperty, message);
        Open(severity);
    }

    /// <summary>Opens the status bar with a message rendered from the window's catalog, refreshed with the language.</summary>
    /// <param name="severity">The status severity.</param>
    /// <param name="title">The bold title as raw text, or null for none.</param>
    /// <param name="message">A presentation-only formatter over the current catalog.</param>
    /// <exception cref="ArgumentNullException">The formatter is null.</exception>
    public void ShowStatus(InfoBarSeverity severity, string? title, Func<IStringCatalog, string> message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _localization.SetRaw(_status, InfoBar.TitleProperty, title ?? string.Empty);
        _localization.Bind(_status, InfoBar.MessageProperty, message);
        Open(severity);
    }

    /// <summary>Closes the status bar; its text stays until the next status replaces it.</summary>
    public void ClearStatus()
    {
        _status.IsOpen = false;
    }

    /// <summary>Applies the severity and opens the status bar.</summary>
    /// <param name="severity">The status severity.</param>
    private void Open(InfoBarSeverity severity)
    {
        _status.Severity = severity;
        _status.IsOpen = true;
        Controls.InfoBarEvenPadding.Apply(_status);
    }
}
