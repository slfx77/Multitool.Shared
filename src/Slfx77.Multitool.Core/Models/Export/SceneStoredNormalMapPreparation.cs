// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns completed map-only arithmetic for the existing scaled binary32 normal kernel.</summary>
internal sealed class SceneStoredNormalMapPreparation
{
    private readonly Scalar[] _cofactors;

    /// <summary>Takes ownership of nine completed cofactors and independently admitted map scalars.</summary>
    /// <param name="cofactors">New private rounded cofactor array, never subsequently mutated.</param>
    /// <param name="normalFloorFactor">The original determinant floor divided by the scaled map norm.</param>
    /// <param name="condition">The completed runtime reciprocal-condition floor.</param>
    /// <param name="sign">The invariant reference determinant sign.</param>
    internal SceneStoredNormalMapPreparation(Scalar[] cofactors, double normalFloorFactor, double condition, int sign)
    {
        _cofactors = cofactors;
        NormalFloorFactor = normalFloorFactor;
        Condition = condition;
        Sign = sign;
    }

    /// <summary>Borrowed immutable rounded cofactors in the original row-vector order.</summary>
    internal ReadOnlySpan<Scalar> Cofactors => _cofactors;

    /// <summary>Map-only factor in the original lower bound for each transported input length.</summary>
    internal double NormalFloorFactor { get; }

    /// <summary>Completed runtime reciprocal-condition floor, including the original division schedule.</summary>
    internal double Condition { get; }

    /// <summary>Invariant reference determinant sign.</summary>
    internal int Sign { get; }
}
