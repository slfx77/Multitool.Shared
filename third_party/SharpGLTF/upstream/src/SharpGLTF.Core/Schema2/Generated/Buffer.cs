using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A buffer points to binary geometry, animation, or skins.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Buffer : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "buffer";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "byteLength";
        yield return "uri";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "byteLength":
                value = FieldInfo.From("byteLength", this, instance => instance._byteLength);
                return true;
            case "uri":
                value = FieldInfo.From("uri", this, instance => instance._uri);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const int _byteLengthMinimum = 1;
    private int _byteLength;

    private string _uri;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "byteLength", _byteLength);
        SerializeProperty(writer, "uri", _uri);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "byteLength": DeserializePropertyValue(ref reader, this, out _byteLength); break;
            case "uri": DeserializePropertyValue(ref reader, this, out _uri); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
