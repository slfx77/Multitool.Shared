// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Pairs a derived primitive with evidence for geometry conversion and omitted source declarations.</summary>
internal sealed class ModelGltfGeometryResult
{
    /// <summary>Retains the immutable derived primitive and already frozen, bounded fidelity rows.</summary>
    /// <param name="primitive">The derived primitive without source-only declarations or arbitrary extras.</param>
    /// <param name="fidelity">The exact indexed evidence produced while lowering this primitive.</param>
    internal ModelGltfGeometryResult(ScenePrimitive primitive, IReadOnlyList<ModelFidelityRow> fidelity)
    {
        Primitive = primitive;
        Fidelity = fidelity;
    }

    /// <summary>The derived geometry; source vertex colors remain subject to the separate color lowerer.</summary>
    internal ScenePrimitive Primitive { get; }

    /// <summary>Measured conversion results and explicit source-only omissions.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
