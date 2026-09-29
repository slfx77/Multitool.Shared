// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     One feature-instance fidelity row, stored by the script in <c>mt_fidelity</c> exactly as the plan established
///     it.
/// </summary>
/// <param name="Target">The exact element the row classifies.</param>
/// <param name="FeatureId">The ordinal feature-instance key within the element, such as <c>layers/2/blend</c>.</param>
/// <param name="Pending">True when no outcome has been established yet; a committed package should carry none.</param>
/// <param name="Outcome">The <c>ModelFidelityOutcome</c> member name, or null while pending.</param>
/// <param name="ReasonCode">The invariant reason code.</param>
/// <param name="Description">The concrete handling, assumptions or outstanding work.</param>
/// <param name="BoundsDomain">The bounded quantity, or null without numerical evidence.</param>
/// <param name="BoundsUnit">The unit shared by both error values, or null.</param>
/// <param name="MaximumError">The accepted upper bound, or null.</param>
/// <param name="ObservedError">The established error, or null while unknown.</param>
public sealed record BlenderPackageFidelityManifest(
    BlenderPackageTargetManifest Target,
    string FeatureId,
    bool Pending,
    string? Outcome,
    string ReasonCode,
    string Description,
    string? BoundsDomain,
    string? BoundsUnit,
    double? MaximumError,
    double? ObservedError);
