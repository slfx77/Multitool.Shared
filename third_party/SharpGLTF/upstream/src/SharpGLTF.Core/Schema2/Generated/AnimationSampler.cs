using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     An animation sampler combines timestamps with a sequence of output values and defines an interpolation algorithm.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
internal partial class AnimationSampler : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "sampler";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "input";
        yield return "interpolation";
        yield return "output";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "input":
                value = FieldInfo.From("input", this, instance => instance._input);
                return true;
            case "interpolation":
                value = FieldInfo.From("interpolation", this,
                    instance => instance._interpolation ?? AnimationInterpolationMode.LINEAR);
                return true;
            case "output":
                value = FieldInfo.From("output", this, instance => instance._output);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private int _input;

    private const AnimationInterpolationMode _interpolationDefault = AnimationInterpolationMode.LINEAR;
    private AnimationInterpolationMode? _interpolation = _interpolationDefault;

    private int _output;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializeProperty(writer, "input", _input);
        SerializePropertyEnumSymbol(writer, "interpolation", _interpolation, _interpolationDefault);
        SerializeProperty(writer, "output", _output);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "input": DeserializePropertyValue(ref reader, this, out _input); break;
            case "interpolation":
                _interpolation = DeserializePropertyValue<AnimationInterpolationMode>(ref reader); break;
            case "output": DeserializePropertyValue(ref reader, this, out _output); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
