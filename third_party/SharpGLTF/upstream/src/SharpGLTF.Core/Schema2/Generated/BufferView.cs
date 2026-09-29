using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A view into a buffer generally representing a subset of the buffer.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class BufferView : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "bufferView";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "buffer";
        yield return "byteLength";
        yield return "byteOffset";
        yield return "byteStride";
        yield return "target";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "buffer":
                value = FieldInfo.From("buffer", this, instance => instance._buffer);
                return true;
            case "byteLength":
                value = FieldInfo.From("byteLength", this, instance => instance._byteLength);
                return true;
            case "byteOffset":
                value = FieldInfo.From("byteOffset", this, instance => instance._byteOffset ?? 0);
                return true;
            case "byteStride":
                value = FieldInfo.From("byteStride", this, instance => instance._byteStride);
                return true;
            case "target":
                value = FieldInfo.From("target", this, instance => instance._target);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int _buffer;

    private const int _byteLengthMinimum = 1;
    private int _byteLength;

    private const int _byteOffsetDefault = 0;
    private const int _byteOffsetMinimum = 0;
    private int? _byteOffset = _byteOffsetDefault;

    private const int _byteStrideMinimum = 4;
    private const int _byteStrideMaximum = 252;
    private int? _byteStride;

    private BufferMode? _target;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "buffer", _buffer);
        SerializeProperty(writer, "byteLength", _byteLength);
        SerializeProperty(writer, "byteOffset", _byteOffset, _byteOffsetDefault);
        SerializeProperty(writer, "byteStride", _byteStride);
        SerializePropertyEnumValue(writer, "target", _target);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "buffer": DeserializePropertyValue(ref reader, this, out _buffer); break;
            case "byteLength": DeserializePropertyValue(ref reader, this, out _byteLength); break;
            case "byteOffset": DeserializePropertyValue(ref reader, this, out _byteOffset); break;
            case "byteStride": DeserializePropertyValue(ref reader, this, out _byteStride); break;
            case "target": _target = DeserializePropertyValue<BufferMode>(ref reader); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
