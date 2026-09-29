using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     An object pointing to a buffer view containing the indices of deviating accessor values. The number of indices is
///     equal to `accessor.sparse.count`. Indices **MUST** strictly increase.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class AccessorSparseIndices : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "indices";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "bufferView";
        yield return "byteOffset";
        yield return "componentType";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "bufferView":
                value = FieldInfo.From("bufferView", this, instance => instance._bufferView);
                return true;
            case "byteOffset":
                value = FieldInfo.From("byteOffset", this, instance => instance._byteOffset ?? 0);
                return true;
            case "componentType":
                value = FieldInfo.From("componentType", this, instance => instance._componentType);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int _bufferView;

    private const int _byteOffsetDefault = 0;
    private const int _byteOffsetMinimum = 0;
    private int? _byteOffset = _byteOffsetDefault;

    private IndexEncodingType _componentType;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "bufferView", _bufferView);
        SerializeProperty(writer, "byteOffset", _byteOffset, _byteOffsetDefault);
        SerializePropertyEnumValue<IndexEncodingType>(writer, "componentType", _componentType);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "bufferView": DeserializePropertyValue(ref reader, this, out _bufferView); break;
            case "byteOffset": DeserializePropertyValue(ref reader, this, out _byteOffset); break;
            case "componentType": _componentType = DeserializePropertyValue<IndexEncodingType>(ref reader); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
