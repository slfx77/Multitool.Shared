using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using JSONCONTENT = System.Text.Json.Nodes.JsonNode;

namespace SharpGLTF.IO;

/// <summary>
///     Represents a node with an unknown type in a glTF Schema.
/// </summary>
/// <remarks>
///     When parsing a glTF json, the json object types are usually known at runtime,
///     So the types are instantiated as the json is being parsed. But it can happen
///     that we can find a json object for which the type is not known at runtime.
///     This usually happens with unknown extensions, which are stored using this
///     object.
/// </remarks>
[DebuggerDisplay("Unknown {Name}")]
internal class UnknownNode : JsonSerializable
{
    #region lifecycle

    public UnknownNode(string name)
    {
        Name = name;
    }

    #endregion

    #region data

#if NET6_0_OR_GREATER
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonArray))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonValue))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonObject))]
#endif
    private readonly Dictionary<string, JSONCONTENT> _Properties = new();

    #endregion

    #region properties

    public string Name { get; }

    public IReadOnlyDictionary<string, JSONCONTENT> Properties => _Properties;

    #endregion

    #region API

#if NET6_0_OR_GREATER
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonArray))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonValue))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonObject))]
#endif
    protected override void DeserializeProperty(string property, ref Utf8JsonReader reader)
    {
        reader.Read();
        _Properties[property] = JSONCONTENT.Parse(ref reader);
    }

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        foreach (var kvp in _Properties)
        {
            SerializeProperty(writer, kvp.Key, kvp.Value);
        }
    }

    #endregion
}
