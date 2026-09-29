using System.Diagnostics;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Normal LogicalTexture[{_LogicalTextureIndex}] x {Scale}")]
internal sealed partial class MaterialNormalTextureInfo
{
    #region lifecycle

    #endregion

    #region properties

    public static float ScaleDefault => (float)_scaleDefault;

    public float Scale
    {
        get => (float)_scale.AsValue(_scaleDefault);
        set => _scale = ((double)value).AsNullable(_scaleDefault);
    }

    #endregion
}
