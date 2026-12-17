using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A perspective camera containing properties to create a perspective projection matrix.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class CameraPerspective : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "perspective";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "aspectRatio";
        yield return "yfov";
        yield return "zfar";
        yield return "znear";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "aspectRatio":
                value = FieldInfo.From("aspectRatio", this, instance => instance._aspectRatio);
                return true;
            case "yfov":
                value = FieldInfo.From("yfov", this, instance => instance._yfov);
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

    private const double _aspectRatioExclusiveMinimum = 0;
    private double? _aspectRatio;

    private const double _yfovExclusiveMinimum = 0;
    private double _yfov;

    private const double _zfarExclusiveMinimum = 0;
    private double? _zfar;

    private const double _znearExclusiveMinimum = 0;
    private double _znear;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "aspectRatio", _aspectRatio);
        SerializeProperty(writer, "yfov", _yfov);
        SerializeProperty(writer, "zfar", _zfar);
        SerializeProperty(writer, "znear", _znear);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "aspectRatio": DeserializePropertyValue(ref reader, this, out _aspectRatio); break;
            case "yfov": DeserializePropertyValue(ref reader, this, out _yfov); break;
            case "zfar": DeserializePropertyValue(ref reader, this, out _zfar); break;
            case "znear": DeserializePropertyValue(ref reader, this, out _znear); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
