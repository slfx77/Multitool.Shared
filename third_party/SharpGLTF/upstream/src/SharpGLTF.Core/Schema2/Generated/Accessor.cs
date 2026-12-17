using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A typed view into a buffer view that contains raw binary data.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Accessor : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "accessor";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "bufferView";
        yield return "byteOffset";
        yield return "componentType";
        yield return "count";
        yield return "max";
        yield return "min";
        yield return "normalized";
        yield return "sparse";
        yield return "type";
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
                value = FieldInfo.From("componentType", this, instance => instance.Encoding);
                return true;
            case "count":
                value = FieldInfo.From("count", this, instance => instance._count);
                return true;
            case "max":
                value = FieldInfo.From("max", this, instance => instance._max);
                return true;
            case "min":
                value = FieldInfo.From("min", this, instance => instance._min);
                return true;
            case "normalized":
                value = FieldInfo.From("normalized", this, instance => instance._normalized ?? false);
                return true;
            case "sparse":
                value = FieldInfo.From("sparse", this, instance => instance._sparse);
                return true;
            case "type":
                value = FieldInfo.From("type", this, instance => instance._type);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int? _bufferView;

    private const int _byteOffsetDefault = 0;
    private const int _byteOffsetMinimum = 0;
    private int? _byteOffset = _byteOffsetDefault;

    private const int _countMinimum = 1;
    private int _count;

    private const int _maxMinItems = 1;
    private const int _maxMaxItems = 16;
    private readonly List<double> _max;

    private const int _minMinItems = 1;
    private const int _minMaxItems = 16;
    private readonly List<double> _min;

    private static readonly bool _normalizedDefault = false;
    private bool? _normalized = _normalizedDefault;

    private AccessorSparse _sparse;

    private string _type;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "bufferView", _bufferView);
        SerializeProperty(writer, "byteOffset", _byteOffset, _byteOffsetDefault);
        SerializePropertyEnumValue<EncodingType>(writer, "componentType", Encoding);
        SerializeProperty(writer, "count", _count);
        SerializeProperty(writer, "max", _max, _maxMinItems);
        SerializeProperty(writer, "min", _min, _minMinItems);
        SerializeProperty(writer, "normalized", _normalized, _normalizedDefault);
        SerializePropertyObject(writer, "sparse", _sparse);
        SerializeProperty(writer, "type", _type);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "bufferView": DeserializePropertyValue(ref reader, this, out _bufferView); break;
            case "byteOffset": DeserializePropertyValue(ref reader, this, out _byteOffset); break;
            case "componentType": Encoding = DeserializePropertyValue<EncodingType>(ref reader); break;
            case "count": DeserializePropertyValue(ref reader, this, out _count); break;
            case "max": DeserializePropertyList(ref reader, this, _max); break;
            case "min": DeserializePropertyList(ref reader, this, _min); break;
            case "normalized": DeserializePropertyValue(ref reader, this, out _normalized); break;
            case "sparse": DeserializePropertyValue(ref reader, this, out _sparse); break;
            case "type": DeserializePropertyValue(ref reader, this, out _type); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
