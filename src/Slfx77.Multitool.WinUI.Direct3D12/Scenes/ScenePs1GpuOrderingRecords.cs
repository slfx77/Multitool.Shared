// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The ordering records of an ordered PS1 GPU document, one per triangle, as the pixel stage reads them.</summary>
/// <remarks>
///     A record is <see cref="WordsPerFace" /> words, as NeversoftMultitool's OrderFace: the face's four corners in its
///     primitive's vertex space, each in x, y, z, with the bias in the first corner's w and the rank in the second's;
///     the third and fourth w words are zero (the sky flag is the placing node's, a draw constant). The records of each
///     primitive follow one another in triangle order, primitives in mesh and primitive order, so a draw's record is its
///     primitive's first record plus SV_PrimitiveID. The words are built on the CPU when the route is created and
///     uploaded once, into one committed UPLOAD-heap buffer whose whole allocation is checked against
///     <see cref="MaximumBytes" />.
/// </remarks>
internal sealed class ScenePs1GpuOrderingRecords
{
    /// <summary>The words of one record.</summary>
    internal const int WordsPerFace = 16;

    /// <summary>The largest allocation of the record buffer.</summary>
    internal const long MaximumBytes = 64L * 1024 * 1024;

    private readonly Dictionary<(int Mesh, int Primitive), uint> _first;

    /// <summary>Retains built records.</summary>
    /// <param name="rule">The document's rule.</param>
    /// <param name="words">The record words.</param>
    /// <param name="first">Each primitive's first record.</param>
    private ScenePs1GpuOrderingRecords(ScenePs1OrderingRule rule, uint[] words,
        Dictionary<(int Mesh, int Primitive), uint> first)
    {
        Rule = rule;
        Words = words;
        _first = first;
    }

    /// <summary>The document's rule.</summary>
    internal ScenePs1OrderingRule Rule { get; }

    /// <summary>The record words.</summary>
    internal uint[] Words { get; }

    /// <summary>The byte size of the record buffer (at least one record).</summary>
    internal long ByteLength => Math.Max((long)Words.Length * sizeof(uint), WordsPerFace * sizeof(uint));

    /// <summary>Builds the records of the primitives that carry ordering.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="primitives">The declared primitives, in route order.</param>
    /// <returns>The records, or null when no primitive carries ordering.</returns>
    /// <exception cref="NotSupportedException">The records exceed <see cref="MaximumBytes" />.</exception>
    internal static ScenePs1GpuOrderingRecords? Build(ModelDocument document,
        IEnumerable<(int Mesh, int Primitive)> primitives)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(primitives);
        ScenePs1OrderingRule? rule = null;
        var first = new Dictionary<(int Mesh, int Primitive), uint>();
        var ordered = new List<ScenePs1Ordering>();
        long faces = 0;
        foreach (var (mesh, primitive) in primitives)
        {
            if (document.Meshes[mesh].Primitives[primitive].Ps1Ordering is not { } ordering)
            {
                continue;
            }

            rule ??= ordering.Rule;
            first[(mesh, primitive)] = checked((uint)faces);
            ordered.Add(ordering);
            faces += ordering.TriangleCount;
            if (faces * WordsPerFace * sizeof(uint) > MaximumBytes)
            {
                throw new NotSupportedException(
                    $"The PS1 ordering records exceed the {MaximumBytes / (1024 * 1024)} MiB record budget.");
            }
        }

        if (rule is null)
        {
            return null;
        }

        var words = new uint[checked((int)(faces * WordsPerFace))];
        var at = 0;
        foreach (var ordering in ordered)
        {
            for (var triangle = 0; triangle < ordering.TriangleCount; triangle++)
            {
                var corners = ordering.GetCorners(triangle);
                for (var corner = 0; corner < 4; corner++)
                {
                    words[at + corner * 4] = BitConverter.SingleToUInt32Bits(corners[corner * 3]);
                    words[at + corner * 4 + 1] = BitConverter.SingleToUInt32Bits(corners[corner * 3 + 1]);
                    words[at + corner * 4 + 2] = BitConverter.SingleToUInt32Bits(corners[corner * 3 + 2]);
                }

                words[at + 3] = unchecked((uint)ordering.Biases[triangle]);
                words[at + 7] = (uint)ordering.Ranks[triangle];
                at += WordsPerFace;
            }
        }

        return new ScenePs1GpuOrderingRecords(rule, words, first);
    }

    /// <summary>The first record of a primitive.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="primitive">The primitive.</param>
    /// <returns>The record index, or null for a primitive without ordering.</returns>
    internal uint? FirstRecord(int mesh, int primitive)
    {
        return _first.TryGetValue((mesh, primitive), out var first) ? first : null;
    }

    /// <summary>Uploads the records into a new committed UPLOAD-heap buffer.</summary>
    /// <param name="device">The device.</param>
    /// <returns>The buffer, owned by the caller and immutable afterwards.</returns>
    /// <exception cref="NotSupportedException">The whole allocation exceeds <see cref="MaximumBytes" />.</exception>
    internal ID3D12Resource Upload(ID3D12Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        var description = ResourceDescription.Buffer((ulong)ByteLength);
        var allocation = (long)device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation > MaximumBytes)
        {
            throw new NotSupportedException(
                $"The PS1 ordering records need {allocation} bytes, over the {MaximumBytes} byte record budget.");
        }

        var buffer = device.CreateCommittedResource<ID3D12Resource>(HeapProperties.UploadHeapProperties,
            HeapFlags.None, description, ResourceStates.GenericRead);
        try
        {
            var mapped = buffer.Map<uint>(0, (int)(ByteLength / sizeof(uint)));
            try
            {
                mapped.Clear();
                Words.CopyTo(mapped);
            }
            finally
            {
                buffer.Unmap(0);
            }
        }
        catch
        {
            buffer.Dispose();
            throw;
        }

        return buffer;
    }
}
