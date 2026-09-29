using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Reference to a texture.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class TextureInfo : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "textureInfo";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "index";
        yield return "texCoord";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "index":
                value = FieldInfo.From("index", this, instance => instance._index);
                return true;
            case "texCoord":
                value = FieldInfo.From("texCoord", this, instance => instance._texCoord ?? 0);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int _index;

    private const int _texCoordDefault = 0;
    private const int _texCoordMinimum = 0;
    private int? _texCoord = _texCoordDefault;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "index", _index);
        SerializeProperty(writer, "texCoord", _texCoord, _texCoordDefault);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "index": DeserializePropertyValue(ref reader, this, out _index); break;
            case "texCoord": DeserializePropertyValue(ref reader, this, out _texCoord); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
