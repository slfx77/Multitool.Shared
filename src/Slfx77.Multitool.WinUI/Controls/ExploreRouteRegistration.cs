namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Maps an invariant workflow to one retained pane beneath an existing Explore destination.</summary>
/// <param name="Id">The nonblank workflow identity, unique within the shell.</param>
/// <param name="View">The existing data, maps or assets parent identity.</param>
/// <param name="Presentation">The registered pane and optional pane-specific variant.</param>
/// <param name="LabelKey">An application catalog key for a child item, or null for a parent-only route.</param>
/// <param name="AutomationId">The child's stable automation identity; required when LabelKey is supplied.</param>
/// <param name="IsDefault">
///     Whether the parent initially selects this route. Only one explicit default is allowed per
///     parent.
/// </param>
public sealed record ExploreRouteRegistration(
    string Id,
    string View,
    ExplorePresentation Presentation,
    string? LabelKey = null,
    string? AutomationId = null,
    bool IsDefault = false)
{
    /// <summary>
    ///     Whether the route's caption and automation identity go to an in-view selector under the source header
    ///     instead of a child navigation item. Requires <see cref="LabelKey" /> and <see cref="AutomationId" />.
    /// </summary>
    /// <remarks>
    ///     The selector shows while the parent is presented and more than one of its in-view routes is available, as
    ///     when Maps or Assets keep BMT's single navigation entry over several workflows. A parent's captioned routes are
    ///     either all child items or all in-view choices.
    /// </remarks>
    public bool InView { get; init; }
}
