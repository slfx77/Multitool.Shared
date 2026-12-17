using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A set of parameter values that are used to define the metallic-roughness material model from Physically-Based
///     Rendering (PBR) methodology.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
internal partial class MaterialPBRMetallicRoughness : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "pbrMetallicRoughness";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "baseColorFactor";
        yield return "baseColorTexture";
        yield return "metallicFactor";
        yield return "metallicRoughnessTexture";
        yield return "roughnessFactor";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "baseColorFactor":
                value = FieldInfo.From("baseColorFactor", this, instance => instance._baseColorFactor ?? Vector4.One);
                return true;
            case "baseColorTexture":
                value = FieldInfo.From("baseColorTexture", this, instance => instance._baseColorTexture);
                return true;
            case "metallicFactor":
                value = FieldInfo.From("metallicFactor", this, instance => instance._metallicFactor ?? 1);
                return true;
            case "metallicRoughnessTexture":
                value = FieldInfo.From("metallicRoughnessTexture", this,
                    instance => instance._metallicRoughnessTexture);
                return true;
            case "roughnessFactor":
                value = FieldInfo.From("roughnessFactor", this, instance => instance._roughnessFactor ?? 1);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private static readonly Vector4 _baseColorFactorDefault = Vector4.One;
    private Vector4? _baseColorFactor = _baseColorFactorDefault;

    private TextureInfo _baseColorTexture;

    private const double _metallicFactorDefault = 1;
    private const double _metallicFactorMinimum = 0;
    private const double _metallicFactorMaximum = 1;
    private double? _metallicFactor = _metallicFactorDefault;

    private TextureInfo _metallicRoughnessTexture;

    private const double _roughnessFactorDefault = 1;
    private const double _roughnessFactorMinimum = 0;
    private const double _roughnessFactorMaximum = 1;
    private double? _roughnessFactor = _roughnessFactorDefault;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "baseColorFactor", _baseColorFactor, _baseColorFactorDefault);
        SerializePropertyObject(writer, "baseColorTexture", _baseColorTexture);
        SerializeProperty(writer, "metallicFactor", _metallicFactor, _metallicFactorDefault);
        SerializePropertyObject(writer, "metallicRoughnessTexture", _metallicRoughnessTexture);
        SerializeProperty(writer, "roughnessFactor", _roughnessFactor, _roughnessFactorDefault);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "baseColorFactor": DeserializePropertyValue(ref reader, this, out _baseColorFactor); break;
            case "baseColorTexture": DeserializePropertyValue(ref reader, this, out _baseColorTexture); break;
            case "metallicFactor": DeserializePropertyValue(ref reader, this, out _metallicFactor); break;
            case "metallicRoughnessTexture":
                DeserializePropertyValue(ref reader, this, out _metallicRoughnessTexture); break;
            case "roughnessFactor": DeserializePropertyValue(ref reader, this, out _roughnessFactor); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
