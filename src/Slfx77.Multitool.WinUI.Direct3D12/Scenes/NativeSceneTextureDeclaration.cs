// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Declares an original image/sampler interpretation used by one application-owned source primitive.</summary>
/// <remarks>This value owns no source or native resource and never changes a portable material slot.</remarks>
public sealed record NativeSceneTextureDeclaration
{
    /// <summary>Retains exact source indices and the shader's requested color interpretation.</summary>
    /// <param name="meshIndex">Original document mesh index.</param>
    /// <param name="primitiveIndex">Original primitive index within that mesh.</param>
    /// <param name="binding">Exact image, sampler and texture-coordinate occurrence.</param>
    /// <param name="linear">True for raw linear/data channels; false for sRGB color sampling.</param>
    /// <exception cref="ArgumentOutOfRangeException">A source index is negative.</exception>
    /// <exception cref="InvalidDataException">The texture transform is invalid.</exception>
    public NativeSceneTextureDeclaration(int meshIndex, int primitiveIndex, SceneTextureBinding binding, bool linear)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(meshIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(primitiveIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(binding.ImageIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(binding.SamplerIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(binding.TextureCoordinateSet);
        _ = binding.Transform?.ToMatrix();
        MeshIndex = meshIndex;
        PrimitiveIndex = primitiveIndex;
        Binding = binding;
        Linear = linear;
    }

    /// <summary>Gets the original mesh index.</summary>
    public int MeshIndex { get; }

    /// <summary>Gets the original primitive index.</summary>
    public int PrimitiveIndex { get; }

    /// <summary>Gets the unchanged source texture occurrence.</summary>
    public SceneTextureBinding Binding { get; }

    /// <summary>Gets whether upload and sampling retain raw data rather than sRGB color interpretation.</summary>
    public bool Linear { get; }
}
