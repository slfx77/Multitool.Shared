using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Pairs composed derived geometry with separate geometry, color-storage and unresolved shading evidence.</summary>
internal sealed class ModelGltfPrimitiveResult
{
    /// <summary>Retains one immutable derived primitive and the already validated complete fidelity rows.</summary>
    /// <param name="primitive">
    ///     The derived geometry with explicitly interpreted colors and no source-only geometry
    ///     declarations.
    /// </param>
    /// <param name="fidelity">The bounded, uniquely keyed rows from the geometry and primary-color lowerers.</param>
    internal ModelGltfPrimitiveResult(ScenePrimitive primitive, IReadOnlyList<ModelFidelityRow> fidelity)
    {
        Primitive = primitive;
        Fidelity = fidelity;
    }

    /// <summary>The composed primitive for the existing strict scene builder; material and document admission remain separate.</summary>
    internal ScenePrimitive Primitive { get; }

    /// <summary>Geometry and color-storage accounting, including any pending material-dependent shading row.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
