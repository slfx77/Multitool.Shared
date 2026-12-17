using System;
using System.Text.Json.Nodes;

namespace SharpGLTF.Schema2;

public partial class XmpPacketReference
{
    private readonly ExtraProperties _Owner;

    internal XmpPacketReference(ExtraProperties owner)
    {
        _Owner = owner;
    }

    public int PacketLogicalIndex => _packet;

    public JsonNode JsonPacket => _GetPackets()?.JsonPackets[_packet];

    private ModelRoot _FindRoot()
    {
        if (_Owner is LogicalChildOfRoot logicalChild) return logicalChild.LogicalParent;
        return null;
    }

    private XmpPackets _GetPackets()
    {
        return _FindRoot()?.GetExtension<XmpPackets>();
    }

    public void SetPacket(int logicalIndex)
    {
        if (logicalIndex < 0) throw new ArgumentOutOfRangeException(nameof(logicalIndex));

        var packets = _GetPackets();
        if (packets != null && logicalIndex >= packets.JsonPackets.Count)
            throw new ArgumentOutOfRangeException(nameof(logicalIndex));

        _packet = logicalIndex;
    }
}
