// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains completed geometry maxima for one original-to-prepared clip window, without accepting a complete clip.</summary>
/// <param name="SourceAnimationIndex">Original source clip identity.</param>
/// <param name="PreparedAnimationIndex">Actual prepared geometry clip, before pointer-channel insertion.</param>
/// <param name="StartSeconds">Inclusive stored-Float32 output start.</param>
/// <param name="StopSeconds">Inclusive stored-Float32 output end.</param>
/// <param name="MaximumPositionError">Complete output-coordinate position displacement bound for this window.</param>
/// <param name="MaximumNormalErrorDegrees">Complete authored-normal direction error bound for this window.</param>
/// <param name="MaximumRawNormalLengthChange">Original raw forward document-space normal length-to-unit change.</param>
/// <remarks>
///     Only completed attempts produce this record. Independent synchronized windows may have overlapping
///     enclosures; their maxima must cover every retained clip before publication. This record owns no scene payload.
/// </remarks>
internal sealed record ModelGltfGranny2GeometryWindow(
    int SourceAnimationIndex,
    int PreparedAnimationIndex,
    float StartSeconds,
    float StopSeconds,
    double MaximumPositionError,
    double MaximumNormalErrorDegrees,
    double MaximumRawNormalLengthChange);
