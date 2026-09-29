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
internal partial class MaterialOcclusionTextureInfo : TextureInfo
{
    #region reflection

    public new const string SCHEMANAME = "occlusionTextureInfo";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "strength";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "strength":
                value = FieldInfo.From("strength", this, instance => instance._strength ?? 1);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const double _strengthDefault = 1;
    private const double _strengthMinimum = 0;
    private const double _strengthMaximum = 1;
    private double? _strength = _strengthDefault;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "strength", _strength, _strengthDefault);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "strength": DeserializePropertyValue(ref reader, this, out _strength); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
