namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Supplies one complete, application-resolved availability snapshot for registered Explore workflows.</summary>
/// <param name="UnavailableViews">Parents to hide; all other registered parents remain available.</param>
/// <param name="UnavailableRoutes">Routes to hide without forgetting the user's remembered child choices.</param>
/// <param name="ViewOverrides">
///     Optional parent-to-presentation overrides, such as one archive pane serving Data and
///     Assets.
/// </param>
/// <remarks>
///     The shell validates and copies these collections before publishing them. No codec or operation capability is
///     inferred.
/// </remarks>
public sealed record ExploreAvailability(
    IReadOnlyCollection<string> UnavailableViews,
    IReadOnlyCollection<string> UnavailableRoutes,
    IReadOnlyDictionary<string, ExplorePresentation> ViewOverrides);
