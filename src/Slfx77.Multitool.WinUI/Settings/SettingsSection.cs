using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>One titled card on a <see cref="SettingsView" />, owned by the application that adds it.</summary>
/// <remarks>
///     The application binds the header (and optional description) with its own localization; the view applies the
///     card, the level 2 heading and the order. Application strings stay in application catalogs. The callbacks run on
///     the UI thread with the view's lifetime token and must move storage work to a worker themselves.
/// </remarks>
public sealed class SettingsSection
{
    /// <summary>Creates a titled section.</summary>
    /// <param name="automationId">The stable automation identifier of the section's card.</param>
    /// <param name="header">The application's localized header text.</param>
    /// <param name="content">The section's controls; each interactive control needs an accessible name.</param>
    /// <exception cref="ArgumentException">The automation identifier is blank.</exception>
    /// <exception cref="ArgumentNullException">The header or content is null.</exception>
    public SettingsSection(string automationId, TextBlock header, UIElement content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(content);
        AutomationId = automationId;
        Header = header;
        Content = content;
    }

    /// <summary>Creates the untitled block that keeps <see cref="ThemeLanguageSettings.AdditionalContent" /> working.</summary>
    /// <param name="content">The legacy additional content host.</param>
    internal SettingsSection(UIElement content)
    {
        Content = content;
    }

    /// <summary>The card's stable automation identifier; null for the legacy untitled block.</summary>
    public string? AutomationId { get; }

    /// <summary>The header; null for the legacy untitled block, which is shown without a card.</summary>
    public TextBlock? Header { get; }

    /// <summary>The section's controls.</summary>
    public UIElement Content { get; }

    /// <summary>An optional short description shown under the header.</summary>
    public TextBlock? Description { get; init; }

    /// <summary>Runs once, after the saved preferences load.</summary>
    public Func<CancellationToken, Task>? Initialize { get; init; }

    /// <summary>Runs each time the host shows the settings page again.</summary>
    public Func<CancellationToken, Task>? Refresh { get; init; }

    /// <summary>Drains the section's accepted work when the view is disposed.</summary>
    public Func<ValueTask>? Retire { get; init; }
}
