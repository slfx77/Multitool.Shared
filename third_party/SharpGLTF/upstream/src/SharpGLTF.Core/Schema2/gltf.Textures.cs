using System.Linq;

namespace SharpGLTF.Schema2;

using TEXLERP = TextureInterpolationFilter;
using TEXMIPMAP = TextureMipMapFilter;
using TEXWRAP = TextureWrapMode;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates or reuses a <see cref="TextureSampler" /> instance
    ///     at <see cref="ModelRoot.LogicalTextureSamplers" />.
    /// </summary>
    /// <param name="ws">The <see cref="TEXWRAP" /> in the S axis.</param>
    /// <param name="wt">The <see cref="TEXWRAP" /> in the T axis.</param>
    /// <param name="min">A value of <see cref="TEXMIPMAP" />.</param>
    /// <param name="mag">A value of <see cref="TEXLERP" />.</param>
    /// <returns>A <see cref="TextureSampler" /> instance, or null if all the arguments are default values.</returns>
    public TextureSampler UseTextureSampler(TEXWRAP ws, TEXWRAP wt, TEXMIPMAP min, TEXLERP mag)
    {
        if (TextureSampler.IsDefault(min, mag, ws, wt)) return null;

        foreach (var s in _samplers)
        {
            if (s.IsEqualTo(min, mag, ws, wt)) return s;
        }

        var ss = new TextureSampler(min, mag, ws, wt);

        _samplers.Add(ss);

        return ss;
    }

    /// <summary>
    ///     Creates or reuses a <see cref="Texture" /> instance
    ///     at <see cref="ModelRoot.LogicalTextures" />.
    /// </summary>
    /// <param name="primary">The source <see cref="Image" />.</param>
    /// <param name="sampler">The source <see cref="TextureSampler" />.</param>
    /// <returns>A <see cref="Texture" /> instance.</returns>
    public Texture UseTexture(Image primary, TextureSampler sampler = null)
    {
        // if primary image is null, there's no point in creating a texture.
        if (primary == null) return null;

        return UseTexture(primary, null, sampler);
    }

    /// <summary>
    ///     Creates or reuses a <see cref="Texture" /> instance
    ///     at <see cref="ModelRoot.LogicalTextures" />.
    /// </summary>
    /// <param name="primary">The source <see cref="Image" />.</param>
    /// <param name="fallback">The source <see cref="Image" />.</param>
    /// <param name="sampler">The source <see cref="TextureSampler" />.</param>
    /// <returns>A <see cref="Texture" /> instance.</returns>
    public Texture UseTexture(Image primary, Image fallback, TextureSampler sampler = null)
    {
        // if primary image is null, there's no point in creating a texture.
        if (primary == null)
        {
            Guard.MustBeNull(fallback, nameof(fallback));
            return null;
        }

        Guard.MustShareLogicalParent(this, "this", primary, nameof(primary));
        if (fallback != null) Guard.MustShareLogicalParent(this, "this", fallback, nameof(primary));
        if (sampler != null) Guard.MustShareLogicalParent(this, "this", sampler, nameof(sampler));

        // find if we have an equivalent texture
        var tex = _textures.FirstOrDefault(item => item._IsEqualentTo(primary, fallback, sampler));
        if (tex != null) return tex;

        // create a new texture
        tex = new Texture();
        _textures.Add(tex);

        if (fallback == null) tex.SetImage(primary);
        else tex.SetImages(primary, fallback);

        tex.Sampler = sampler;

        return tex;
    }
}
