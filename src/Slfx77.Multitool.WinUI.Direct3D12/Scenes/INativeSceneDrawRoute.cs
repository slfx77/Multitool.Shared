// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one application's draw policy for exact primitives in an unchanged source document.</summary>
/// <remarks>
///     Factories create a fresh, uninitialized owner without native allocations. Shared retains that owner before
///     initializing its backend and releases it only after GPU retirement. Implementations must retain failed releases
///     for an explicit retry. The declarations do not establish material, deformation, collision or renderer support.
/// </remarks>
public interface INativeSceneDrawRoute : IDisposable
{
    /// <summary>Gets the exact document supplied to the scene input, compared by reference rather than labels.</summary>
    ModelDocument Document { get; }

    /// <summary>Gets immutable primitive identities and requested source-attribute bindings in this document.</summary>
    /// <remarks>Each mesh/primitive pair occurs once; Shared snapshots and validates the selected draw domain.</remarks>
    IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; }
}
