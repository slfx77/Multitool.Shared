// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Copies one optional input contraction's fixed-size operands without retaining any scene or matrix.</summary>
/// <remarks>
///     All reference, residual and output coordinates are mesh-local. The input is armature-local;
///     source position is the original emitted mesh position. InputWitness distinguishes the true-rest proof through the
///     modifier input inverse from the shared-coefficient contraction alone. This value fits in the existing 16 KiB
///     query reservation.
/// </remarks>
internal readonly record struct BlendArmatureInputPointDiagnostic
{
    internal Vector3 Position { get; init; }
    internal bool Completed { get; init; }
    internal bool InputWitness { get; init; }
    internal int PositiveGroups { get; init; }
    internal int ReciprocalBranches { get; init; }
    internal B TotalWeight { get; init; }
    internal B NormalizationScale { get; init; }
    internal B InputX { get; init; }
    internal B InputY { get; init; }
    internal B InputZ { get; init; }
    internal B ReferenceX { get; init; }
    internal B ReferenceY { get; init; }
    internal B ReferenceZ { get; init; }
    internal B ResidualX { get; init; }
    internal B ResidualY { get; init; }
    internal B ResidualZ { get; init; }
    internal B BeforeX { get; init; }
    internal B BeforeY { get; init; }
    internal B BeforeZ { get; init; }
    internal B AfterX { get; init; }
    internal B AfterY { get; init; }
    internal B AfterZ { get; init; }

    /// <summary>Reports the exact original point, all input lanes and the separate reference/runtime-loss enclosures.</summary>
    internal string Describe()
    {
        return string.Create(CultureInfo.InvariantCulture,
            $" Input-transform contraction: completed {Completed}; input witness {InputWitness}; positive groups {PositiveGroups}; complete reciprocal branches {ReciprocalBranches}; stored total [{TotalWeight.Low:R}, {TotalWeight.High:R}]; stored normalization scale [{NormalizationScale.Low:R}, {NormalizationScale.High:R}]; emitted point ({Position.X:R}, {Position.Y:R}, {Position.Z:R}); armature input XYZ [{InputX.Low:R}, {InputX.High:R}], [{InputY.Low:R}, {InputY.High:R}], [{InputZ.Low:R}, {InputZ.High:R}]; mesh-local reference XYZ [{ReferenceX.Low:R}, {ReferenceX.High:R}], [{ReferenceY.Low:R}, {ReferenceY.High:R}], [{ReferenceZ.Low:R}, {ReferenceZ.High:R}]; runtime residual XYZ [{ResidualX.Low:R}, {ResidualX.High:R}], [{ResidualY.Low:R}, {ResidualY.High:R}], [{ResidualZ.Low:R}, {ResidualZ.High:R}]; original output XYZ [{BeforeX.Low:R}, {BeforeX.High:R}], [{BeforeY.Low:R}, {BeforeY.High:R}], [{BeforeZ.Low:R}, {BeforeZ.High:R}]; intersected output XYZ [{AfterX.Low:R}, {AfterX.High:R}], [{AfterY.Low:R}, {AfterY.High:R}], [{AfterZ.Low:R}, {AfterZ.High:R}].");
    }
}
