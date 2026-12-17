using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>Retains one native header button, its invariant caption fallback and the row-property sorting path.</summary>
/// <param name="Button">The existing native sortable header button.</param>
/// <param name="Label">The undecorated English caption used by legacy display-property inference.</param>
/// <param name="Property">The invariant public-property path used for sorting.</param>
/// <param name="Localization">The caption's existing controller, or the table owner's fallback.</param>
/// <param name="Cell">The borrowed top-level schema cell; its current column and logical ownership remain authoritative.</param>
internal sealed record HeaderRegistration(
    Button Button,
    string Label,
    string Property,
    LocalizationController? Localization,
    FrameworkElement Cell);
