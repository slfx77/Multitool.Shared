using System.Diagnostics;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Occlusion LogicalTexture[{_LogicalTextureIndex}] x {Strength}")]
internal sealed partial class MaterialOcclusionTextureInfo
{
    #region lifecycle

    #endregion

    #region properties

    public static float StrengthDefault => (float)_strengthDefault;

    public float Strength
    {
        get => (float)_strength.AsValue(_strengthDefault);
        set => _strength = ((double)value).AsNullable(_strengthDefault, _strengthMinimum, _strengthMaximum);
    }

    #endregion
}
