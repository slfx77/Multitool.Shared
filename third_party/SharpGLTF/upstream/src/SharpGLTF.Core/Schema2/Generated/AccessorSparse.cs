using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     Sparse storage of accessor values that deviate from their initialization value.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class AccessorSparse : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "sparse";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "count";
        yield return "indices";
        yield return "values";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "count":
                value = FieldInfo.From("count", this, instance => instance._count);
                return true;
            case "indices":
                value = FieldInfo.From("indices", this, instance => instance._indices);
                return true;
            case "values":
                value = FieldInfo.From("values", this, instance => instance._values);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const int _countMinimum = 1;
    private int _count;

    private AccessorSparseIndices _indices;

    private AccessorSparseValues _values;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "count", _count);
        SerializePropertyObject(writer, "indices", _indices);
        SerializePropertyObject(writer, "values", _values);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "count": DeserializePropertyValue(ref reader, this, out _count); break;
            case "indices": DeserializePropertyValue(ref reader, this, out _indices); break;
            case "values": DeserializePropertyValue(ref reader, this, out _values); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
