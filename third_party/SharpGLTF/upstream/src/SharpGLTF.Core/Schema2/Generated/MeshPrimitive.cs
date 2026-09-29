using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Geometry to be rendered with the given material.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class MeshPrimitive : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "primitive";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "attributes";
        yield return "indices";
        yield return "material";
        yield return "mode";
        yield return "targets";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "attributes":
                value = FieldInfo.From("attributes", this, instance => instance._attributes);
                return true;
            case "indices":
                value = FieldInfo.From("indices", this, instance => instance._indices);
                return true;
            case "material":
                value = FieldInfo.From("material", this, instance => instance._material);
                return true;
            case "mode":
                value = FieldInfo.From("mode", this, instance => instance._mode ?? (PrimitiveType)4);
                return true;
            case "targets":
                value = FieldInfo.From("targets", this, instance => instance._targets);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private readonly Dictionary<string, int> _attributes;

    private int? _indices;

    private int? _material;

    private const PrimitiveType _modeDefault = (PrimitiveType)4;
    private PrimitiveType? _mode = _modeDefault;

    private const int _targetsMinItems = 1;
    private readonly List<Dictionary<string, int>> _targets;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "attributes", _attributes);
        SerializeProperty(writer, "indices", _indices);
        SerializeProperty(writer, "material", _material);
        SerializePropertyEnumValue(writer, "mode", _mode, _modeDefault);
        SerializeProperty(writer, "targets", _targets, _targetsMinItems);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "attributes": DeserializePropertyDictionary(ref reader, this, _attributes); break;
            case "indices": DeserializePropertyValue(ref reader, this, out _indices); break;
            case "material": DeserializePropertyValue(ref reader, this, out _material); break;
            case "mode": _mode = DeserializePropertyValue<PrimitiveType>(ref reader); break;
            case "targets": DeserializePropertyList(ref reader, this, _targets); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
