using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Authors small GLB chunks directly, independently of scene exporters and accessor encoders.</summary>
internal sealed class GlbQuantizationFixture
{
    private readonly List<byte> binary = [];

    /// <summary>Creates a declared quantized triangle with mutable JSON for malformed-input cases.</summary>
    internal GlbQuantizationFixture()
    {
        Root = JsonNode.Parse("""
                              {"asset":{"version":"2.0"},"extensionsUsed":["KHR_mesh_quantization"],
                               "extensionsRequired":["KHR_mesh_quantization"],"scene":0,"scenes":[{"nodes":[0]}],
                               "nodes":[{"name":"placement","mesh":0}],
                               "meshes":[{"name":"quantized","primitives":[{"attributes":{},"mode":4}]}],
                               "accessors":[],"bufferViews":[],"buffers":[{"byteLength":0}]}
                              """)!.AsObject();
    }

    /// <summary>The independent glTF JSON document, editable before encoding.</summary>
    internal JsonObject Root { get; }

    /// <summary>The only primitive, whose attribute references identify the independently encoded data.</summary>
    internal JsonObject Primitive => Root["meshes"]![0]!["primitives"]![0]!.AsObject();

    /// <summary>Adds a vertex attribute using exact integer lanes with four-byte element alignment.</summary>
    /// <param name="semantic">The glTF vertex attribute name.</param>
    /// <param name="componentType">The glTF signed or unsigned integer component code.</param>
    /// <param name="components">The vector width.</param>
    /// <param name="values">Vertex-major integer samples, written without normalization.</param>
    /// <param name="normalized">Whether glTF should normalize the stored integer samples.</param>
    /// <returns>The accessor index for later malformed-input edits.</returns>
    internal int Attribute(string semantic, int componentType, int components, int[] values, bool normalized = false)
    {
        var index = Integers(componentType, components, values, normalized, semantic == "POSITION");
        Primitive["attributes"]![semantic] = index;
        return index;
    }

    /// <summary>Adds one integer vector accessor without involving a production schema library.</summary>
    /// <param name="componentType">BYTE, UNSIGNED_BYTE, SHORT, UNSIGNED_SHORT, or UNSIGNED_INT.</param>
    /// <param name="components">The vector width, from two through four.</param>
    /// <param name="values">Complete vectors in source order.</param>
    /// <param name="normalized">The accessor normalization flag.</param>
    /// <param name="bounds">Whether to include raw integer bounds, as required for positions.</param>
    /// <returns>The newly created accessor index.</returns>
    internal int Integers(int componentType, int components, int[] values, bool normalized = false, bool bounds = false)
    {
        var width = componentType switch
        {
            5120 or 5121 => 1,
            5122 or 5123 => 2,
            5125 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(componentType))
        };
        var count = values.Length / components;
        var stride = (components * width + 3) & ~3;
        var bytes = new byte[count * stride];
        for (var vertex = 0; vertex < count; vertex++)
        {
            for (var lane = 0; lane < components; lane++)
            {
                var value = values[vertex * components + lane];
                var destination = bytes.AsSpan(vertex * stride + lane * width);
                if (width == 1)
                {
                    destination[0] = unchecked((byte)value);
                }
                else if (width == 2)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(destination, unchecked((ushort)value));
                }
                else
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(destination, unchecked((uint)value));
                }
            }
        }

        var accessor = new JsonObject
        {
            ["bufferView"] = AddView(bytes, stride), ["componentType"] = componentType,
            ["count"] = count, ["type"] = "VEC" + components, ["normalized"] = normalized
        };
        if (bounds)
        {
            var minimum = new JsonArray();
            var maximum = new JsonArray();
            for (var lane = 0; lane < components; lane++)
            {
                var samples = Enumerable.Range(0, count).Select(vertex => values[vertex * components + lane]);
                minimum.Add(JsonValue.Create(samples.Min()));
                maximum.Add(JsonValue.Create(samples.Max()));
            }

            accessor["min"] = minimum;
            accessor["max"] = maximum;
        }

        var accessors = Root["accessors"]!.AsArray();
        accessors.Add(accessor);
        return accessors.Count - 1;
    }

    /// <summary>Adds a float MAT4 accessor for independently authored skin dequantization matrices.</summary>
    /// <param name="values">Column-major glTF matrices, each containing sixteen floats.</param>
    /// <returns>The accessor index to bind from a skin.</returns>
    internal int Matrices(float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * sizeof(float)), values[index]);
        }

        var accessors = Root["accessors"]!.AsArray();
        accessors.Add(new JsonObject
        {
            ["bufferView"] = AddView(bytes, null), ["componentType"] = 5126,
            ["count"] = values.Length / 16, ["type"] = "MAT4"
        });
        return accessors.Count - 1;
    }

    /// <summary>Writes aligned JSON and BIN chunks around the current source declarations.</summary>
    /// <returns>A complete owned GLB whose integer samples have never passed through a model exporter.</returns>
    internal byte[] Encode()
    {
        Root["buffers"]![0]!["byteLength"] = binary.Count;
        var json = Encoding.UTF8.GetBytes(Root.ToJsonString());
        var jsonLength = (json.Length + 3) & ~3;
        var binaryLength = (binary.Count + 3) & ~3;
        var result = new byte[28 + jsonLength + binaryLength];
        BinaryPrimitives.WriteUInt32LittleEndian(result, 0x46546c67);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8), (uint)result.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(12), (uint)jsonLength);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(16), 0x4e4f534a);
        result.AsSpan(20, jsonLength).Fill(32);
        json.CopyTo(result, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(20 + jsonLength), (uint)binaryLength);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24 + jsonLength), 0x004e4942);
        binary.CopyTo(result, 28 + jsonLength);
        return result;
    }

    /// <summary>Appends a four-byte-aligned view, marking only vertex data with a stride and ARRAY_BUFFER target.</summary>
    /// <param name="bytes">Exact view payload including any per-element padding.</param>
    /// <param name="stride">Vertex stride, or null for tightly packed non-vertex matrices.</param>
    /// <returns>The buffer-view index.</returns>
    private int AddView(byte[] bytes, int? stride)
    {
        while ((binary.Count & 3) != 0)
        {
            binary.Add(0);
        }

        var view = new JsonObject { ["buffer"] = 0, ["byteOffset"] = binary.Count, ["byteLength"] = bytes.Length };
        if (stride is { } value)
        {
            view["byteStride"] = value;
            view["target"] = 34962;
        }

        binary.AddRange(bytes);
        var views = Root["bufferViews"]!.AsArray();
        views.Add(view);
        return views.Count - 1;
    }
}
