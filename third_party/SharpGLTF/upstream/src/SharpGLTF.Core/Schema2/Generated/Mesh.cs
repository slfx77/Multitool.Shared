using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Collections;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A set of primitives to be rendered.
///     Its global transform is defined by a node that references it.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Mesh : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "mesh";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "primitives";
        yield return "weights";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "primitives":
                value = FieldInfo.From("primitives", this, instance => instance._primitives);
                return true;
            case "weights":
                value = FieldInfo.From("weights", this, instance => instance._weights);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const int _primitivesMinItems = 1;
    private readonly ChildrenList<MeshPrimitive, Mesh> _primitives;

    private const int _weightsMinItems = 1;
    private readonly List<double> _weights;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "primitives", _primitives, _primitivesMinItems);
        SerializeProperty(writer, "weights", _weights, _weightsMinItems);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "primitives": DeserializePropertyList(ref reader, this, _primitives); break;
            case "weights": DeserializePropertyList(ref reader, this, _weights); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
