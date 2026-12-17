using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Image data used to create a texture. Image **MAY** be referenced by an URI (or IRI) or a buffer view index.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Image : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "image";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "bufferView";
        yield return "mimeType";
        yield return "uri";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "bufferView":
                value = FieldInfo.From("bufferView", this, instance => instance._bufferView);
                return true;
            case "mimeType":
                value = FieldInfo.From("mimeType", this, instance => instance._mimeType);
                return true;
            case "uri":
                value = FieldInfo.From("uri", this, instance => instance._uri);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int? _bufferView;

    private string _mimeType;

    private string _uri;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "bufferView", _bufferView);
        SerializeProperty(writer, "mimeType", _mimeType);
        SerializeProperty(writer, "uri", _uri);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "bufferView": DeserializePropertyValue(ref reader, this, out _bufferView); break;
            case "mimeType": DeserializePropertyValue(ref reader, this, out _mimeType); break;
            case "uri": DeserializePropertyValue(ref reader, this, out _uri); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
