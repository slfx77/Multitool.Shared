using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Joints and matrices defining a skin.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Skin : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "skin";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "inverseBindMatrices";
        yield return "joints";
        yield return "skeleton";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "inverseBindMatrices":
                value = FieldInfo.From("inverseBindMatrices", this, instance => instance._inverseBindMatrices);
                return true;
            case "joints":
                value = FieldInfo.From("joints", this, instance => instance._joints);
                return true;
            case "skeleton":
                value = FieldInfo.From("skeleton", this, instance => instance._skeleton);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int? _inverseBindMatrices;

    private const int _jointsMinItems = 1;
    private readonly List<int> _joints;

    private int? _skeleton;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "inverseBindMatrices", _inverseBindMatrices);
        SerializeProperty(writer, "joints", _joints, _jointsMinItems);
        SerializeProperty(writer, "skeleton", _skeleton);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "inverseBindMatrices": DeserializePropertyValue(ref reader, this, out _inverseBindMatrices); break;
            case "joints": DeserializePropertyList(ref reader, this, _joints); break;
            case "skeleton": DeserializePropertyValue(ref reader, this, out _skeleton); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
