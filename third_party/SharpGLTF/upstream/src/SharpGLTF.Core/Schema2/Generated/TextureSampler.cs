using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Texture sampler properties for filtering and wrapping modes.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class TextureSampler : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "sampler";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "magFilter";
        yield return "minFilter";
        yield return "wrapS";
        yield return "wrapT";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "magFilter":
                value = FieldInfo.From("magFilter", this, instance => instance._magFilter);
                return true;
            case "minFilter":
                value = FieldInfo.From("minFilter", this, instance => instance._minFilter);
                return true;
            case "wrapS":
                value = FieldInfo.From("wrapS", this, instance => instance._wrapS ?? (TextureWrapMode)10497);
                return true;
            case "wrapT":
                value = FieldInfo.From("wrapT", this, instance => instance._wrapT ?? (TextureWrapMode)10497);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private TextureInterpolationFilter? _magFilter;

    private TextureMipMapFilter? _minFilter;

    private const TextureWrapMode _wrapSDefault = (TextureWrapMode)10497;
    private TextureWrapMode? _wrapS = _wrapSDefault;

    private const TextureWrapMode _wrapTDefault = (TextureWrapMode)10497;
    private TextureWrapMode? _wrapT = _wrapTDefault;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializePropertyEnumValue(writer, "magFilter", _magFilter);
        SerializePropertyEnumValue(writer, "minFilter", _minFilter);
        SerializePropertyEnumValue(writer, "wrapS", _wrapS, _wrapSDefault);
        SerializePropertyEnumValue(writer, "wrapT", _wrapT, _wrapTDefault);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "magFilter": _magFilter = DeserializePropertyValue<TextureInterpolationFilter>(ref reader); break;
            case "minFilter": _minFilter = DeserializePropertyValue<TextureMipMapFilter>(ref reader); break;
            case "wrapS": _wrapS = DeserializePropertyValue<TextureWrapMode>(ref reader); break;
            case "wrapT": _wrapT = DeserializePropertyValue<TextureWrapMode>(ref reader); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
