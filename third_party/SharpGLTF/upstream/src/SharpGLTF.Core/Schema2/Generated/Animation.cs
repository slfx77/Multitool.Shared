using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Collections;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     A keyframe animation.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class Animation : LogicalChildOfRoot
{
    #region reflection

    public new const string SCHEMANAME = "animation";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "channels";
        yield return "samplers";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "channels":
                value = FieldInfo.From("channels", this, instance => instance._channels);
                return true;
            case "samplers":
                value = FieldInfo.From("samplers", this, instance => instance._samplers);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private const int _channelsMinItems = 1;
    private readonly ChildrenList<AnimationChannel, Animation> _channels;

    private const int _samplersMinItems = 1;
    private readonly ChildrenList<AnimationSampler, Animation> _samplers;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "channels", _channels, _channelsMinItems);
        SerializeProperty(writer, "samplers", _samplers, _samplersMinItems);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "channels": DeserializePropertyList(ref reader, this, _channels); break;
            case "samplers": DeserializePropertyList(ref reader, this, _samplers); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
