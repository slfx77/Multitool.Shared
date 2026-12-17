using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Collections;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <remarks>
///     Derived classes:<br />
///     - <see cref="MaterialNormalTextureInfo" /><br />
///     - <see cref="MaterialOcclusionTextureInfo" />
/// </remarks>
[DebuggerDisplay("LogicalTexture[{_LogicalTextureIndex}]")]
public partial class TextureInfo : IChildOf<Material>
{
    #region API

    public void SetTransform(Vector2 offset, Vector2 scale, float rotation, int? texCoordOverride = null)
    {
        var xform = new TextureTransform(this)
        {
            TextureCoordinateOverride = texCoordOverride,
            Offset = offset,
            Scale = scale,
            Rotation = rotation
        };

        if (xform.IsDefault)
            RemoveExtensions<TextureTransform>(); // TODO: this may no longer be valid because KHR_animation_pointer requires the object to exist.
        else SetExtension(xform);
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        validate.IsNullOrIndex("Index", _index, validate.Root.LogicalTextures);

        base.OnValidateReferences(validate);
    }

    #endregion

    #region lifecycle

    void IChildOf<Material>.SetLogicalParent(Material parent)
    {
        LogicalParent = parent;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Material LogicalParent { get; private set; }

    #endregion

    #region properties

    /// <summary>
    ///     Index into <see cref="ModelRoot.LogicalTextures" />
    /// </summary>
    public int LogicalTextureIndex
    {
        get => _index;
        protected internal set => _index = value;
    }

    /// <summary>
    ///     Gets or sets the index of texture's TEXCOORD_[index] attribute used for texture coordinate mapping.
    /// </summary>
    public int TextureCoordinate
    {
        get => _texCoord.AsValue(_texCoordDefault);
        set => _texCoord = value.AsNullable(_texCoordDefault, _texCoordMinimum, int.MaxValue);
    }

    public TextureTransform Transform => GetExtension<TextureTransform>();

    #endregion
}
