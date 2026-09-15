namespace Slfx77.Multitool.Core.Models;

/// <summary>Binds one exact image and sampler independently of display names.</summary>
/// <param name="ImageIndex">Index in the document image array.</param>
/// <param name="SamplerIndex">Index in the document sampler array.</param>
public readonly record struct SceneTextureBinding(int ImageIndex, int SamplerIndex)
{
    /// <summary>Gets the authored coordinate set: zero uses <see cref="SceneVertex.TexCoord"/>, and positive indices use the primitive's additional sets.</summary>
    public int TextureCoordinateSet { get; init; }
}
