using System.Diagnostics;
using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Texture[{LogicalIndex}] {Name}")]
public sealed partial class Texture
{
    #region lifecycle

    internal Texture()
    {
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate
            .IsNullOrIndex("Source", _source, LogicalParent.LogicalImages)
            .IsNullOrIndex("Sampler", _sampler, LogicalParent.LogicalTextureSamplers);
    }

    #endregion

    #region properties

    public TextureSampler Sampler
    {
        get => _sampler.HasValue ? LogicalParent.LogicalTextureSamplers[_sampler.Value] : null;
        set
        {
            if (value != null) Guard.MustShareLogicalParent(this, value, nameof(value));
            _sampler = value?.LogicalIndex;
        }
    }

    public Image PrimaryImage => _GetPrimaryImage();

    public Image FallbackImage => _GetFallbackImage();

    #endregion

    #region API

    private Image _GetPrimaryImage()
    {
        var ddsimg = GetExtension<TextureDDS>()?.Image;
        if (ddsimg != null) return ddsimg;

        var wbpimg = GetExtension<TextureWEBP>()?.Image;
        if (wbpimg != null) return wbpimg;

        var ktximg = GetExtension<TextureKTX2>()?.Image;
        if (ktximg != null) return ktximg;

        return _source.HasValue ? LogicalParent.LogicalImages[_source.Value] : null;
    }

    private Image _GetFallbackImage()
    {
        var img = _source.HasValue ? LogicalParent.LogicalImages[_source.Value] : null;

        // if the default image is provided by _GetPrimaryImage() we don't need to return anything here.
        return _GetPrimaryImage() == img ? null : img;
    }

    public void SetImage(Image primaryImage)
    {
        Guard.NotNull(primaryImage, nameof(primaryImage));
        Guard.MustShareLogicalParent(this, primaryImage, nameof(primaryImage));

        if (primaryImage.Content.IsExtendedFormat)
        {
            var fallback = LogicalParent.UseImage(MemoryImage.DefaultPngImage);
            SetImages(primaryImage, fallback);
        }
        else
        {
            ClearImages();
            _source = primaryImage.LogicalIndex;
        }
    }

    public void SetImages(Image primaryImage, Image fallbackImage)
    {
        Guard.NotNull(primaryImage, nameof(primaryImage));
        Guard.NotNull(fallbackImage, nameof(fallbackImage));
        Guard.MustShareLogicalParent(this, primaryImage, nameof(primaryImage));
        Guard.MustShareLogicalParent(this, fallbackImage, nameof(fallbackImage));
        Guard.IsTrue(primaryImage.Content.IsExtendedFormat, "Primary image must be DDS, WEBP or KTX2");
        Guard.IsTrue(fallbackImage.Content.IsJpg || fallbackImage.Content.IsPng, nameof(fallbackImage),
            "Fallback image must be PNG or JPEG");

        if (primaryImage.Content.IsDds)
        {
            _UseDDSTexture().Image = primaryImage;
        }

        if (primaryImage.Content.IsWebp)
        {
            _UseWEBPTexture().Image = primaryImage;
        }

        if (primaryImage.Content.IsKtx2)
        {
            _UseKTX2Texture().Image = primaryImage;
        }

        _source = fallbackImage.LogicalIndex;
    }

    public void ClearImages()
    {
        _source = null;
        RemoveExtensions<TextureDDS>();
        RemoveExtensions<TextureWEBP>();
        RemoveExtensions<TextureKTX2>();
    }

    private TextureDDS _UseDDSTexture()
    {
        RemoveExtensions<TextureWEBP>();
        RemoveExtensions<TextureKTX2>();
        return UseExtension<TextureDDS>();
    }

    private TextureWEBP _UseWEBPTexture()
    {
        RemoveExtensions<TextureDDS>();
        RemoveExtensions<TextureKTX2>();
        return UseExtension<TextureWEBP>();
    }

    private TextureKTX2 _UseKTX2Texture()
    {
        RemoveExtensions<TextureDDS>();
        RemoveExtensions<TextureWEBP>();
        return UseExtension<TextureKTX2>();
    }

    internal bool _IsEqualentTo(Image primary, Image fallback, TextureSampler sampler)
    {
        if (primary != PrimaryImage) return false;
        if (fallback != FallbackImage) return false;
        if (sampler != Sampler) return false;

        return true;
    }

    #endregion
}
