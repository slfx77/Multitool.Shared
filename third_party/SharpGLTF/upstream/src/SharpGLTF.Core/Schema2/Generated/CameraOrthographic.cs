using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     An orthographic camera containing properties to create an orthographic projection matrix.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class CameraOrthographic : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "orthographic";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "xmag";
        yield return "ymag";
        yield return "zfar";
        yield return "znear";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "xmag":
                value = FieldInfo.From("xmag", this, instance => instance._xmag);
                return true;
            case "ymag":
                value = FieldInfo.From("ymag", this, instance => instance._ymag);
                return true;
            case "zfar":
                value = FieldInfo.From("zfar", this, instance => instance._zfar);
                return true;
            case "znear":
                value = FieldInfo.From("znear", this, instance => instance._znear);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private double _xmag;

    private double _ymag;

    private const double _zfarExclusiveMinimum = 0;
    private double _zfar;

    private const double _znearMinimum = 0;
    private double _znear;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "xmag", _xmag);
        SerializeProperty(writer, "ymag", _ymag);
        SerializeProperty(writer, "zfar", _zfar);
        SerializeProperty(writer, "znear", _znear);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "xmag": DeserializePropertyValue(ref reader, this, out _xmag); break;
            case "ymag": DeserializePropertyValue(ref reader, this, out _ymag); break;
            case "zfar": DeserializePropertyValue(ref reader, this, out _zfar); break;
            case "znear": DeserializePropertyValue(ref reader, this, out _znear); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
