using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
internal partial class MaterialNormalTextureInfo : TextureInfo
{
    #region reflection

    public new const string SCHEMANAME = "normalTextureInfo";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "scale";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "scale":
                value = FieldInfo.From("scale", this, instance => instance._scale ?? 1);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const double _scaleDefault = 1;
    private double? _scale = _scaleDefault;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "scale", _scale, _scaleDefault);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "scale": DeserializePropertyValue(ref reader, this, out _scale); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
