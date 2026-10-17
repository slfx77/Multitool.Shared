// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Binds one exact source-attribute ordinal to an additional native vertex-input slot.</summary>
public sealed class NativeSceneVertexAttributeBinding
{
    /// <summary>The greatest additional input slot; slot zero remains the host's posed vertex stream.</summary>
    public const int MaximumInputSlot = 31;

    /// <summary>Retains source identity and native slot without inferring semantics or converting scalar values.</summary>
    /// <param name="attributeIndex">Nonnegative ordinal in the source primitive's attribute list.</param>
    /// <param name="inputSlot">Additional native vertex-input slot in the inclusive range one through 31.</param>
    /// <exception cref="ArgumentOutOfRangeException">The source ordinal is negative or the input slot is outside its range.</exception>
    public NativeSceneVertexAttributeBinding(int attributeIndex, int inputSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(attributeIndex);
        ArgumentOutOfRangeException.ThrowIfLessThan(inputSlot, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(inputSlot, MaximumInputSlot);
        AttributeIndex = attributeIndex;
        InputSlot = inputSlot;
    }

    /// <summary>Gets the exact source-attribute ordinal, independent of its name or semantic label.</summary>
    public int AttributeIndex { get; }

    /// <summary>Gets the additional native input slot; the route's input layout defines its interpretation.</summary>
    public int InputSlot { get; }
}
