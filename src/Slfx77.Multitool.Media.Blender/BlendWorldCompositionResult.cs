// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains either complete native hierarchy evidence or indexed reasons that prevent its package execution.</summary>
/// <param name="Proof">The all-node, all-phase proof; null for ordinary scenes or an unsupported native hierarchy.</param>
/// <param name="Limitations">Immutable original-node limitations, empty when the required hierarchy is supported.</param>
internal sealed record BlendWorldCompositionResult(
    BlendGrannyHierarchyProof? Proof,
    IReadOnlyDictionary<int, string> Limitations);
