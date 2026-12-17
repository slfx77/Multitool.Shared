// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Requested and finalized pose-bone rests in original palette order, in source-space row-vector coordinates.</summary>
internal sealed record BlendDirectRigRest(
    IReadOnlyList<int?> Parents,
    IReadOnlyList<float> Lengths,
    IReadOnlyList<Matrix4x4> Requested,
    IReadOnlyList<Matrix4x4> Stored,
    Matrix4x4 EvaluatedRoot)
{
    /// <summary>Optional exact native parenting operands, absent from older version-three measurements.</summary>
    internal BlendDirectRigNativeRest? NativeParenting { get; init; }

    /// <summary>Checks native construction identity, palette order and exact float storage before exposing the measured rests.</summary>
    /// <remarks>Any Blender at or above the declared 5.0 minimum may measure the rests; no build is pinned.</remarks>
    internal static IReadOnlyList<BlendDirectRigRest> Read(ModelDocument source, string hash, ReadOnlyMemory<byte> bytes,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
        var response = json.RootElement;
        if (response.GetProperty("version").GetInt32() != 3 || response.GetProperty("requestHash").GetString() != hash ||
            !BlendRuntimeIdentity.TryReadVersion(response.GetProperty("blenderVersion"), out var measured) ||
            !BlendRuntimeIdentity.IsSupported(measured))
        {
            throw new InvalidDataException("The direct bone rests belong to a different request or Blender runtime.");
        }
        var skins = response.GetProperty("skins");
        if (skins.GetArrayLength() != source.Skins.Count)
        {
            throw new InvalidDataException("Blender returned an incomplete direct bone palette.");
        }
        var result = new List<BlendDirectRigRest>(source.Skins.Count);
        foreach (var skin in skins.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            var palette = source.Skins[result.Count].JointNodeIndices;
            if (skin.GetProperty("skinIndex").GetInt32() != result.Count ||
                !skin.GetProperty("joints").EnumerateArray().Select(static joint => joint.GetInt32()).SequenceEqual(palette))
            {
                throw new InvalidDataException("Blender changed the order of a direct bone palette.");
            }
            var parents = new int?[palette.Count];
            var lengths = new float[palette.Count];
            var requested = new Matrix4x4[palette.Count];
            var stored = new Matrix4x4[palette.Count];
            var parentRows = Column(skin, "parents", palette.Count);
            var lengthRows = Column(skin, "lengths", palette.Count);
            var requestedRows = Column(skin, "requested", palette.Count);
            var storedRows = Column(skin, "stored", palette.Count);
            for (var joint = 0; joint < palette.Count; joint++)
            {
                token.ThrowIfCancellationRequested();
                parentRows.MoveNext();
                lengthRows.MoveNext();
                requestedRows.MoveNext();
                storedRows.MoveNext();
                if (parentRows.Current.ValueKind != JsonValueKind.Null)
                {
                    var parent = parentRows.Current.GetInt32();
                    if ((uint)parent >= (uint)palette.Count || parent == joint)
                    {
                        throw new InvalidDataException("Invalid direct bone parent.");
                    }
                    parents[joint] = parent;
                }
                lengths[joint] = ReadSingle(lengthRows.Current);
                if (lengths[joint] <= 0)
                {
                    throw new InvalidDataException("Invalid direct bone length.");
                }
                requested[joint] = ReadMatrix(requestedRows.Current);
                stored[joint] = ReadMatrix(storedRows.Current);
            }
            result.Add(new BlendDirectRigRest(Array.AsReadOnly(parents), Array.AsReadOnly(lengths),
                Array.AsReadOnly(requested), Array.AsReadOnly(stored), ReadMatrix(skin.GetProperty("evaluatedRoot")))
            {
                NativeParenting = BlendDirectRigNativeRest.Read(skin, palette.Count, token)
            });
        }
        return result.AsReadOnly();
    }

    /// <summary>Checks one parallel palette column and returns its forward-only iterator to keep parsing linear.</summary>
    private static JsonElement.ArrayEnumerator Column(JsonElement skin, string name, int length)
    {
        var values = skin.GetProperty(name);
        if (values.GetArrayLength() != length)
        {
            throw new InvalidDataException($"The direct bone {name} column is incomplete.");
        }
        return values.EnumerateArray();
    }

    /// <summary>Reads an affine row-vector native matrix including the stored translation.</summary>
    internal static Matrix4x4 ReadMatrix(JsonElement values)
    {
        if (values.GetArrayLength() != 16)
        {
            throw new InvalidDataException("A direct bone matrix requires sixteen components.");
        }
        var result = new Matrix4x4();
        var index = 0;
        foreach (var value in values.EnumerateArray())
        {
            result[index / 4, index % 4] = ReadSingle(value);
            index++;
        }
        if (result.M14 != 0 || result.M24 != 0 || result.M34 != 0 || result.M44 != 1)
        {
            throw new InvalidDataException("Blender returned a non-affine direct bone matrix.");
        }
        return result;
    }

    /// <summary>Accepts only finite values exactly representable in the native float storage.</summary>
    internal static float ReadSingle(JsonElement value)
    {
        var number = value.GetDouble();
        var stored = (float)number;
        if (!float.IsFinite(stored) || stored != number)
        {
            throw new InvalidDataException("Blender returned a direct bone value outside exact Float32 storage.");
        }
        return stored;
    }
}
