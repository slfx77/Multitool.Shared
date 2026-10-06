// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns ideal inverse-transpose cofactors separately from the rounded destination kernel.</summary>
internal sealed class SceneStoredNormalIdealPreparation
{
    private readonly Scalar[] _cofactors;

    /// <summary>Takes ownership only after the original ideal determinant-domain check completes.</summary>
    /// <param name="cofactors">New private ideal cofactor array, never subsequently mutated.</param>
    /// <param name="reflected">Whether the original invariant determinant is negative.</param>
    internal SceneStoredNormalIdealPreparation(Scalar[] cofactors, bool reflected)
    {
        _cofactors = cofactors;
        Reflected = reflected;
    }

    /// <summary>Borrowed immutable ideal cofactors in the original row-vector order.</summary>
    internal ReadOnlySpan<Scalar> Cofactors => _cofactors;

    /// <summary>Whether ideal transport applies the original post-product sign correction.</summary>
    internal bool Reflected { get; }
}
