// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Selects one exact reusable source primitive and immutable additional vertex-input bindings.</summary>
public sealed class NativeScenePrimitiveDrawRoute
{
    /// <summary>Snapshots a bounded binding list without merging repeated attribute identities.</summary>
    /// <param name="meshIndex">Nonnegative mesh ordinal in the retained document.</param>
    /// <param name="primitiveIndex">Nonnegative primitive ordinal within that mesh.</param>
    /// <param name="attributes">Zero through 31 non-null bindings with distinct additional input slots.</param>
    /// <exception cref="ArgumentNullException">The binding list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An identity is negative or more than 31 bindings are supplied.</exception>
    /// <exception cref="ArgumentException">A binding is null or an input slot occurs more than once.</exception>
    /// <remarks>The same source attribute may intentionally feed several distinct input slots.</remarks>
    public NativeScenePrimitiveDrawRoute(int meshIndex, int primitiveIndex,
        IReadOnlyList<NativeSceneVertexAttributeBinding> attributes)
        : this(meshIndex, primitiveIndex, attributes, NativeSceneNormalPolicy.Material)
    {
    }

    /// <summary>Snapshots source bindings and an explicit normal-consumption policy for one primitive.</summary>
    /// <param name="meshIndex">Nonnegative mesh ordinal in the retained document.</param>
    /// <param name="primitiveIndex">Nonnegative primitive ordinal within that mesh.</param>
    /// <param name="attributes">Zero through 31 non-null bindings with distinct additional input slots.</param>
    /// <param name="normalPolicy">Whether source normals are evaluated independently of material Unlit.</param>
    /// <exception cref="ArgumentNullException">The binding list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An identity, binding count or normal policy is invalid.</exception>
    /// <exception cref="ArgumentException">A binding is null or an input slot occurs more than once.</exception>
    /// <remarks>
    ///     Source evaluation preserves the ordinary normal arithmetic and diagnostics; it does not imply
    ///     that authored directions exist or establish a game's lighting equation.
    /// </remarks>
    public NativeScenePrimitiveDrawRoute(int meshIndex, int primitiveIndex,
        IReadOnlyList<NativeSceneVertexAttributeBinding> attributes, NativeSceneNormalPolicy normalPolicy)
        : this(meshIndex, primitiveIndex, attributes, normalPolicy, NativeSceneBlendSubmission.StockSplit)
    {
    }

    /// <summary>Snapshots source bindings, normal policy and explicit complete transparent submission.</summary>
    /// <param name="meshIndex">Nonnegative exact source mesh ordinal.</param>
    /// <param name="primitiveIndex">Nonnegative exact primitive ordinal.</param>
    /// <param name="attributes">Bounded additional source-input declarations.</param>
    /// <param name="normalPolicy">Source-normal evaluation policy.</param>
    /// <param name="blendSubmission">Stock splitting, or one complete Color submission under an admitted schedule.</param>
    /// <exception cref="ArgumentNullException">The binding list is absent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An identity, count or policy is invalid.</exception>
    /// <exception cref="ArgumentException">A binding is null or an input slot is duplicated.</exception>
    public NativeScenePrimitiveDrawRoute(int meshIndex, int primitiveIndex,
        IReadOnlyList<NativeSceneVertexAttributeBinding> attributes, NativeSceneNormalPolicy normalPolicy,
        NativeSceneBlendSubmission blendSubmission)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(meshIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(primitiveIndex);
        ArgumentNullException.ThrowIfNull(attributes);
        if (normalPolicy is not (NativeSceneNormalPolicy.Material or NativeSceneNormalPolicy.Source))
        {
            throw new ArgumentOutOfRangeException(nameof(normalPolicy));
        }

        if (!Enum.IsDefined(blendSubmission))
        {
            throw new ArgumentOutOfRangeException(nameof(blendSubmission));
        }

        if (attributes.Count > NativeSceneVertexAttributeBinding.MaximumInputSlot)
        {
            throw new ArgumentOutOfRangeException(nameof(attributes),
                "A primitive cannot exceed the additional input-slot count.");
        }

        var snapshot = new NativeSceneVertexAttributeBinding[attributes.Count];
        var slots = new HashSet<int>();
        for (var index = 0; index < snapshot.Length; index++)
        {
            var binding = attributes[index] ??
                          throw new ArgumentException("A draw binding cannot be null.", nameof(attributes));
            if (!slots.Add(binding.InputSlot))
            {
                throw new ArgumentException("A draw route cannot bind an input slot more than once.",
                    nameof(attributes));
            }

            snapshot[index] = binding;
        }

        MeshIndex = meshIndex;
        PrimitiveIndex = primitiveIndex;
        Attributes = Array.AsReadOnly(snapshot);
        NormalPolicy = normalPolicy;
        BlendSubmission = blendSubmission;
    }

    /// <summary>Gets the exact source mesh ordinal, independent of display names.</summary>
    public int MeshIndex { get; }

    /// <summary>Gets the exact primitive ordinal within the selected source mesh.</summary>
    public int PrimitiveIndex { get; }

    /// <summary>Gets the immutable binding snapshot retaining each supplied binding by identity.</summary>
    public IReadOnlyList<NativeSceneVertexAttributeBinding> Attributes { get; }

    /// <summary>Gets the normal-consumption policy retained without modifying source material declarations.</summary>
    public NativeSceneNormalPolicy NormalPolicy { get; }

    /// <summary>Gets complete transparent submission without changing the original material's alpha mode.</summary>
    public NativeSceneBlendSubmission BlendSubmission { get; }
}
