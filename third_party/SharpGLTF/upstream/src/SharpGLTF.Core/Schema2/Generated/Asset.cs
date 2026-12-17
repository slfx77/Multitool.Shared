using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Metadata about the glTF asset.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Asset : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "asset";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "copyright";
        yield return "generator";
        yield return "minVersion";
        yield return "version";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "copyright":
                value = FieldInfo.From("copyright", this, instance => instance._copyright);
                return true;
            case "generator":
                value = FieldInfo.From("generator", this, instance => instance._generator);
                return true;
            case "minVersion":
                value = FieldInfo.From("minVersion", this, instance => instance._minVersion);
                return true;
            case "version":
                value = FieldInfo.From("version", this, instance => instance._version);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private string _copyright;

    private string _generator;

    private string _minVersion;

    private string _version;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "copyright", _copyright);
        SerializeProperty(writer, "generator", _generator);
        SerializeProperty(writer, "minVersion", _minVersion);
        SerializeProperty(writer, "version", _version);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "copyright": DeserializePropertyValue(ref reader, this, out _copyright); break;
            case "generator": DeserializePropertyValue(ref reader, this, out _generator); break;
            case "minVersion": DeserializePropertyValue(ref reader, this, out _minVersion); break;
            case "version": DeserializePropertyValue(ref reader, this, out _version); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
