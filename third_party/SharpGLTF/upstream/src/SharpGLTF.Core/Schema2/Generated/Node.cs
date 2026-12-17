using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A node in the node hierarchy.
///     When the node contains `skin`, all `mesh.primitives` **MUST** contain `JOINTS_0` and `WEIGHTS_0` attributes.
///     A node **MAY** have either a `matrix` or any combination of `translation`/`rotation`/`scale` (TRS) properties. TRS
///     properties are converted to matrices and postmultiplied in the `T * R * S` order to compose the transformation
///     matrix; first the scale is applied to the vertices, then the rotation, and then the translation. If none are
///     provided, the transform is the identity. When a node is targeted for animation (referenced by an
///     animation.channel.target), `matrix` **MUST NOT** be present.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Node : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "node";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "camera";
        yield return "children";
        yield return "matrix";
        yield return "mesh";
        yield return "rotation";
        yield return "scale";
        yield return "skin";
        yield return "translation";
        yield return "weights";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "camera":
                value = FieldInfo.From("camera", this, instance => instance._camera);
                return true;
            case "children":
                value = FieldInfo.From("children", this, instance => instance._children);
                return true;
            case "matrix":
                value = FieldInfo.From("matrix", this, instance => instance._matrix ?? Matrix4x4.Identity);
                return true;
            case "mesh":
                value = FieldInfo.From("mesh", this, instance => instance._mesh);
                return true;
            case "rotation":
                value = FieldInfo.From("rotation", this, instance => instance._rotation ?? Quaternion.Identity);
                return true;
            case "scale":
                value = FieldInfo.From("scale", this, instance => instance._scale ?? Vector3.One);
                return true;
            case "skin":
                value = FieldInfo.From("skin", this, instance => instance._skin);
                return true;
            case "translation":
                value = FieldInfo.From("translation", this, instance => instance._translation ?? Vector3.Zero);
                return true;
            case "weights":
                value = FieldInfo.From("weights", this, instance => instance._weights);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int? _camera;

    private const int _childrenMinItems = 1;
    private readonly List<int> _children;

    private static readonly Matrix4x4 _matrixDefault = Matrix4x4.Identity;
    private Matrix4x4? _matrix = _matrixDefault;

    private int? _mesh;

    private static readonly Quaternion _rotationDefault = Quaternion.Identity;
    private Quaternion? _rotation = _rotationDefault;

    private static readonly Vector3 _scaleDefault = Vector3.One;
    private Vector3? _scale = _scaleDefault;

    private int? _skin;

    private static readonly Vector3 _translationDefault = Vector3.Zero;
    private Vector3? _translation = _translationDefault;

    private const int _weightsMinItems = 1;
    private readonly List<double> _weights;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "camera", _camera);
        SerializeProperty(writer, "children", _children, _childrenMinItems);
        SerializeProperty(writer, "matrix", _matrix, _matrixDefault);
        SerializeProperty(writer, "mesh", _mesh);
        SerializeProperty(writer, "rotation", _rotation, _rotationDefault);
        SerializeProperty(writer, "scale", _scale, _scaleDefault);
        SerializeProperty(writer, "skin", _skin);
        SerializeProperty(writer, "translation", _translation, _translationDefault);
        SerializeProperty(writer, "weights", _weights, _weightsMinItems);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "camera": DeserializePropertyValue(ref reader, this, out _camera); break;
            case "children": DeserializePropertyList(ref reader, this, _children); break;
            case "matrix": DeserializePropertyValue(ref reader, this, out _matrix); break;
            case "mesh": DeserializePropertyValue(ref reader, this, out _mesh); break;
            case "rotation": DeserializePropertyValue(ref reader, this, out _rotation); break;
            case "scale": DeserializePropertyValue(ref reader, this, out _scale); break;
            case "skin": DeserializePropertyValue(ref reader, this, out _skin); break;
            case "translation": DeserializePropertyValue(ref reader, this, out _translation); break;
            case "weights": DeserializePropertyList(ref reader, this, _weights); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
