using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A directional, point, or spot light.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class PunctualLight : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "light";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "color";
        yield return "intensity";
        yield return "range";
        yield return "spot";
        yield return "type";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "color":
                value = FieldInfo.From("color", this, instance => instance._color ?? Vector3.One);
                return true;
            case "intensity":
                value = FieldInfo.From("intensity", this, instance => instance._intensity ?? 1);
                return true;
            case "range":
                value = FieldInfo.From("range", this, instance => instance._range);
                return true;
            case "spot":
                value = FieldInfo.From("spot", this, instance => instance._spot);
                return true;
            case "type":
                value = FieldInfo.From("type", this, instance => instance._type);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private static readonly Vector3 _colorDefault = Vector3.One;
    private Vector3? _color = _colorDefault;

    private const double _intensityDefault = 1;
    private const double _intensityMinimum = 0;
    private double? _intensity = _intensityDefault;

    private const double _rangeExclusiveMinimum = 0;
    private double? _range;

    private PunctualLightSpot _spot;

    private string _type;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "color", _color, _colorDefault);
        SerializeProperty(writer, "intensity", _intensity, _intensityDefault);
        SerializeProperty(writer, "range", _range);
        SerializePropertyObject(writer, "spot", _spot);
        SerializeProperty(writer, "type", _type);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "color": DeserializePropertyValue(ref reader, this, out _color); break;
            case "intensity": DeserializePropertyValue(ref reader, this, out _intensity); break;
            case "range": DeserializePropertyValue(ref reader, this, out _range); break;
            case "spot": DeserializePropertyValue(ref reader, this, out _spot); break;
            case "type": DeserializePropertyValue(ref reader, this, out _type); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
