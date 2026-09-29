using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using XMPJSONLD = System.Text.Json.Nodes.JsonNode;

namespace SharpGLTF.Schema2;

public partial class XmpPackets
{
    internal XmpPackets(ModelRoot root)
    {
        _packets = new List<XMPJSONLD>();
    }


    public IReadOnlyList<XMPJSONLD> JsonPackets => _packets;

#if NET6_0_OR_GREATER
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonArray))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonValue))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(JsonObject))]
#endif
    public int AddPacket(XMPJSONLD packet)
    {
        if (_packets.Contains(packet)) throw new ArgumentException("Already exists", nameof(packet));
        _packets.Add(packet);
        return _packets.Count - 1;
    }
}
