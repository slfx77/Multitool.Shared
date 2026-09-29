using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A camera's projection.
///     A node **MAY** reference a camera to apply a transform to place the camera in the scene.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Camera : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "camera";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "orthographic";
        yield return "perspective";
        yield return "type";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "orthographic":
                value = FieldInfo.From("orthographic", this, instance => instance._orthographic);
                return true;
            case "perspective":
                value = FieldInfo.From("perspective", this, instance => instance._perspective);
                return true;
            case "type":
                value = FieldInfo.From("type", this, instance => instance._type);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private CameraOrthographic _orthographic;

    private CameraPerspective _perspective;

    private CameraType _type;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializePropertyObject(writer, "orthographic", _orthographic);
        SerializePropertyObject(writer, "perspective", _perspective);
        SerializePropertyEnumSymbol<CameraType>(writer, "type", _type);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "orthographic": DeserializePropertyValue(ref reader, this, out _orthographic); break;
            case "perspective": DeserializePropertyValue(ref reader, this, out _perspective); break;
            case "type": _type = DeserializePropertyValue<CameraType>(ref reader); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
