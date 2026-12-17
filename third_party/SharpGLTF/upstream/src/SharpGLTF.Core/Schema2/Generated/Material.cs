using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     The material appearance of a primitive.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Material : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "material";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "alphaCutoff";
        yield return "alphaMode";
        yield return "doubleSided";
        yield return "emissiveFactor";
        yield return "emissiveTexture";
        yield return "normalTexture";
        yield return "occlusionTexture";
        yield return "pbrMetallicRoughness";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "alphaCutoff":
                value = FieldInfo.From("alphaCutoff", this, instance => instance._alphaCutoff ?? 0.5);
                return true;
            case "alphaMode":
                value = FieldInfo.From("alphaMode", this, instance => instance._alphaMode ?? AlphaMode.OPAQUE);
                return true;
            case "doubleSided":
                value = FieldInfo.From("doubleSided", this, instance => instance._doubleSided ?? false);
                return true;
            case "emissiveFactor":
                value = FieldInfo.From("emissiveFactor", this, instance => instance._emissiveFactor ?? Vector3.Zero);
                return true;
            case "emissiveTexture":
                value = FieldInfo.From("emissiveTexture", this, instance => instance._emissiveTexture);
                return true;
            case "normalTexture":
                value = FieldInfo.From("normalTexture", this, instance => instance._normalTexture);
                return true;
            case "occlusionTexture":
                value = FieldInfo.From("occlusionTexture", this, instance => instance._occlusionTexture);
                return true;
            case "pbrMetallicRoughness":
                value = FieldInfo.From("pbrMetallicRoughness", this, instance => instance._pbrMetallicRoughness);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const double _alphaCutoffDefault = 0.5;
    private const double _alphaCutoffMinimum = 0;
    private double? _alphaCutoff = _alphaCutoffDefault;

    private const AlphaMode _alphaModeDefault = AlphaMode.OPAQUE;
    private AlphaMode? _alphaMode = _alphaModeDefault;

    private static readonly bool _doubleSidedDefault = false;
    private bool? _doubleSided = _doubleSidedDefault;

    private static readonly Vector3 _emissiveFactorDefault = Vector3.Zero;
    private Vector3? _emissiveFactor = _emissiveFactorDefault;

    private TextureInfo _emissiveTexture;

    private MaterialNormalTextureInfo _normalTexture;

    private MaterialOcclusionTextureInfo _occlusionTexture;

    private MaterialPBRMetallicRoughness _pbrMetallicRoughness;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "alphaCutoff", _alphaCutoff, _alphaCutoffDefault);
        SerializePropertyEnumSymbol(writer, "alphaMode", _alphaMode, _alphaModeDefault);
        SerializeProperty(writer, "doubleSided", _doubleSided, _doubleSidedDefault);
        SerializeProperty(writer, "emissiveFactor", _emissiveFactor, _emissiveFactorDefault);
        SerializePropertyObject(writer, "emissiveTexture", _emissiveTexture);
        SerializePropertyObject(writer, "normalTexture", _normalTexture);
        SerializePropertyObject(writer, "occlusionTexture", _occlusionTexture);
        SerializePropertyObject(writer, "pbrMetallicRoughness", _pbrMetallicRoughness);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "alphaCutoff": DeserializePropertyValue(ref reader, this, out _alphaCutoff); break;
            case "alphaMode": _alphaMode = DeserializePropertyValue<AlphaMode>(ref reader); break;
            case "doubleSided": DeserializePropertyValue(ref reader, this, out _doubleSided); break;
            case "emissiveFactor": DeserializePropertyValue(ref reader, this, out _emissiveFactor); break;
            case "emissiveTexture": DeserializePropertyValue(ref reader, this, out _emissiveTexture); break;
            case "normalTexture": DeserializePropertyValue(ref reader, this, out _normalTexture); break;
            case "occlusionTexture": DeserializePropertyValue(ref reader, this, out _occlusionTexture); break;
            case "pbrMetallicRoughness": DeserializePropertyValue(ref reader, this, out _pbrMetallicRoughness); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
