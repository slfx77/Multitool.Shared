// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One output-time interval over which composed clip and track clocks map affinely into source time.</summary>
/// <param name="OutputStart">The inclusive output start, in seconds, before Float32 key rounding.</param>
/// <param name="OutputStop">The output stop; equal to the start only for a zero-length output window.</param>
/// <param name="SourceStart">The source time approached from inside the piece at its start.</param>
/// <param name="SourceStop">The source time approached from inside the piece at its stop.</param>
/// <param name="Slope">Source seconds per output second: positive, negative, or zero for a hold.</param>
/// <remarks>
///     Endpoints reached at a cycle boundary carry the clock's exact start or stop, not an accumulated sum, so
///     adjacent pieces that meet continuously compare equal and a Loop wrap is recognized as a discontinuity.
/// </remarks>
public readonly record struct SceneClockPiece(
    double OutputStart,
    double OutputStop,
    double SourceStart,
    double SourceStop,
    double Slope);
