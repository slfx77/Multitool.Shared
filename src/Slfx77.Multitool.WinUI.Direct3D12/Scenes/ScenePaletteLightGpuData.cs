// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Builds the palette light route's immutable arena: every table, image, palette, light and record it reads.</summary>
/// <remarks>
///     <para>
///         The arena is one little-endian byte image read by ScenePaletteLight.hlsl as a ByteAddressBuffer; every offset
///         is a byte offset, every record a sequence of 32-bit words. Header words: 0 magic, 1 states, 2 scalar slots,
///         3 table slots, 4 light-set slots, 5 palette slots, 6 scalar table, 7 table slots, 8 light-set slots, 9 palette
///         slots, 10 the sRGB-to-linear table (256 float32), 11 the engine scale (float32), 12 the offset of the
///         environment's depth scale or 0 for none, 13 to 15 reserved (0). A depth scale is its
///         ScenePaletteLightDepthScale.WordCount float32 words (ScenePaletteLightDepthScale.Words), then a flag word,
///         1 when its art map's ScenePaletteLightArtMap.WordCount float32 words follow, else 0; an image's info record
///         is 4 words (its data offset, width, height, and 1 when the art map applies to it, else 0). Per state:
///         scalars (int32 per slot), tables (uint4 offset, rows, columns, layout | column shift &lt;&lt; 4 | code
///         format &lt;&lt; 8), light sets (uint4 light offset or none, count, eye range or -1, 0) and palettes (the
///         offset of 256 RGBA8 words with that state's overrides applied). Lights are 8 words (x, y, z, radius, r^2,
///         intensity, slope as float32, the attachment). Images and tables are stored once per content digest.
///         Material records are
///         <see cref="MaterialWords" /> words (the layout ScenePaletteLight.hlsl names); face tables hold a count, then
///         per stream its data offset and component count, then the int32 tuples.
///     </para>
///     <para>
///         Built on the CPU from prepared data (the decoded index images are the environment's) and uploaded once; the
///         route charges it against its own 64 MiB limit, refused before any allocation.
///     </para>
/// </remarks>
internal sealed class ScenePaletteLightGpuData
{
    /// <summary>The largest arena.</summary>
    internal const long MaximumBytes = 64L * 1024 * 1024;

    /// <summary>The words of one material record.</summary>
    internal const int MaterialWords = 200;

    /// <summary>The words of one term record within a material record.</summary>
    internal const int TermWords = 40;

    /// <summary>The words of one light.</summary>
    internal const int LightWords = 8;

    /// <summary>The arena's magic word, "PLA1".</summary>
    internal const uint Magic = 0x31414C50;

    /// <summary>Value kind: literal.</summary>
    internal const uint ValueLiteral = 0;

    /// <summary>Value kind: scalar slot.</summary>
    internal const uint ValueScalar = 1;

    /// <summary>Value kind: Face input (slot &lt;&lt; 8 | component).</summary>
    internal const uint ValueFace = 2;

    /// <summary>Value kind: PlacementFace input (slot &lt;&lt; 8 | component).</summary>
    internal const uint ValuePlacement = 3;

    /// <summary>Value kind: Int32 Vertex input (stream &lt;&lt; 8 | component).</summary>
    internal const uint ValueVertex = 4;

    /// <summary>Value kind: absent.</summary>
    internal const uint ValueAbsent = 0xFF;

    private readonly Dictionary<string, uint> _contentOffsets = new(StringComparer.Ordinal);

    private readonly List<uint> _words = [];

    /// <summary>Starts an empty arena.</summary>
    private ScenePaletteLightGpuData()
    {
    }

    /// <summary>The arena bytes.</summary>
    internal byte[] Bytes { get; private set; } = [];

    /// <summary>Each programmed material's record offset.</summary>
    internal Dictionary<int, uint> MaterialOffsets { get; } = [];

    /// <summary>Each programmed material's input layout.</summary>
    internal Dictionary<int, ScenePaletteLightInputLayout> Layouts { get; } = [];

    /// <summary>Each programmed primitive's face table offset, by (mesh, primitive).</summary>
    internal Dictionary<(int Mesh, int Primitive), uint> FaceTables { get; } = [];

    /// <summary>Each placement primitive's face table offset, by (instance id, ordinal, mesh, primitive).</summary>
    internal Dictionary<(ulong Instance, int Ordinal, int Mesh, int Primitive), uint> PlacementFaceTables { get; } = [];

    /// <summary>Each placement's light list offset (a count word, then lights), by (instance id, ordinal).</summary>
    internal Dictionary<(ulong Instance, int Ordinal), uint> PlacementLights { get; } = [];

    /// <summary>The next free byte offset.</summary>
    private uint Offset => checked((uint)(_words.Count * 4));

    /// <summary>Refuses an arena above the limit before any allocation.</summary>
    /// <param name="bytes">The arena's size.</param>
    /// <exception cref="NotSupportedException">The arena exceeds 64 MiB.</exception>
    internal static void CheckBudget(long bytes)
    {
        if (bytes > MaximumBytes)
        {
            throw new NotSupportedException(
                $"The palette light arena needs {bytes} bytes, above the route's {MaximumBytes}-byte limit.");
        }
    }

    /// <summary>Builds the arena.</summary>
    /// <param name="document">The composed document.</param>
    /// <param name="environment">The one environment its programs name.</param>
    /// <param name="materials">The programmed material indices.</param>
    /// <param name="primitives">The programmed (mesh, primitive) pairs.</param>
    /// <param name="placements">The placement records drawn, each with the programmed primitives under it.</param>
    /// <param name="cancellationToken">Cancels between records.</param>
    /// <returns>The arena.</returns>
    /// <exception cref="NotSupportedException">The arena exceeds its limit or a value does not encode.</exception>
    internal static ScenePaletteLightGpuData Build(ModelDocument document, ScenePaletteLightEnvironment environment,
        IReadOnlyList<int> materials, IReadOnlyList<(int Mesh, int Primitive)> primitives,
        IReadOnlyList<(ScenePaletteLightPlacement Placement, IReadOnlyList<(int Mesh, int Primitive)> Primitives)>
            placements, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(environment);
        var data = new ScenePaletteLightGpuData();
        var slots = new Slots();
        foreach (var materialIndex in materials)
        {
            var program = document.Materials[materialIndex].Source!.PaletteLight!;
            slots.Collect(program);
            data.Layouts[materialIndex] = ScenePaletteLightInputLayout.Create(program);
        }

        var words = data._words;
        words.AddRange(new uint[16]);
        var states = environment.States.Count;
        words[0] = Magic;
        words[1] = (uint)states;
        words[2] = (uint)slots.Scalars.Count;
        words[3] = (uint)slots.Tables.Count;
        words[4] = (uint)slots.Sets.Count;
        words[5] = (uint)slots.Palettes.Count;
        words[6] = data.Offset;
        for (var state = 0; state < states; state++)
        {
            foreach (var scalar in slots.Scalars)
            {
                environment.TryGetScalar(scalar, state, out var value);
                words.Add(unchecked((uint)(int)Math.Clamp(value, int.MinValue, int.MaxValue)));
            }
        }

        var tableRecords = new List<int>();
        words[7] = data.Offset;
        for (var state = 0; state < states; state++)
        {
            foreach (var id in slots.Tables)
            {
                tableRecords.Add(words.Count);
                words.AddRange(new uint[4]);
            }
        }

        var setRecords = new List<int>();
        words[8] = data.Offset;
        for (var state = 0; state < states; state++)
        {
            foreach (var id in slots.Sets)
            {
                setRecords.Add(words.Count);
                words.AddRange(new uint[4]);
            }
        }

        var paletteRecords = new List<int>();
        words[9] = data.Offset;
        for (var state = 0; state < states; state++)
        {
            foreach (var id in slots.Palettes)
            {
                paletteRecords.Add(words.Count);
                words.Add(0);
            }
        }

        words[10] = data.Offset;
        for (var value = 0; value < 256; value++)
        {
            words.Add(BitConverter.SingleToUInt32Bits(SrgbToLinear(value)));
        }

        words[11] = BitConverter.SingleToUInt32Bits((float)environment.EngineScale);
        if (environment.DepthScale is { } depthScale)
        {
            // Header word 12: the depth scale's words (ScenePaletteLightDepthScale.Words), 0 for none.
            words[12] = data.Offset;
            foreach (var value in depthScale.Words())
            {
                words.Add(BitConverter.SingleToUInt32Bits(value));
            }

            // The flag word after the scale: 1 when the art map's words follow (ScenePaletteLightArtMap.Words).
            words.Add(depthScale.ArtMap is null ? 0u : 1u);
            if (depthScale.ArtMap is { } artMap)
            {
                foreach (var value in artMap.Words())
                {
                    words.Add(BitConverter.SingleToUInt32Bits(value));
                }
            }
        }

        var record = 0;
        for (var state = 0; state < states; state++)
        {
            foreach (var id in slots.Tables)
            {
                var table = environment.FindTable(id, state) ??
                            throw new NotSupportedException($"The palette light table {id} does not resolve.");
                var at = tableRecords[record++];
                words[at] = data.Content(table.Content.Sha256, table.Content.Content);
                words[at + 1] = (uint)table.Rows;
                words[at + 2] = (uint)table.Columns;
                words[at + 3] = (uint)table.Layout | ((uint)table.ColumnShift << 4) | ((uint)table.CodeFormat << 8);
            }
        }

        record = 0;
        var setOffsets = new Dictionary<string, uint>(StringComparer.Ordinal);
        for (var state = 0; state < states; state++)
        {
            foreach (var id in slots.Sets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                environment.TryGetLightSet(id, state, out var set);
                var at = setRecords[record++];
                if (set is null)
                {
                    words[at] = ScenePaletteLightConstants.None;
                    words[at + 2] = uint.MaxValue;
                    continue;
                }

                if (!setOffsets.TryGetValue(id, out var lights))
                {
                    lights = data.Offset;
                    foreach (var light in set.Lights)
                    {
                        data.AddLight(light);
                    }

                    setOffsets[id] = lights;
                }

                words[at] = lights;
                words[at + 1] = (uint)set.Lights.Count;
                words[at + 2] = set.EyeRange is { } range
                    ? (uint)Math.Min(range, int.MaxValue)
                    : uint.MaxValue;
            }
        }

        record = 0;
        for (var state = 0; state < states; state++)
        {
            foreach (var id in slots.Palettes)
            {
                var palette = environment.FindPalette(id) ??
                              throw new NotSupportedException($"The palette light palette {id} does not resolve.");
                var overrides = environment.PaletteOverrides(palette, state);
                var entries = new byte[1024];
                for (var index = 0; index < 256; index++)
                {
                    var entry = palette.Entry(index, overrides);
                    BinaryPrimitives.WriteUInt32LittleEndian(entries.AsSpan(index * 4),
                        entry.R | ((uint)entry.G << 8) | ((uint)entry.B << 16) | 0xFF000000u);
                }

                words[paletteRecords[record++]] = data.Content($"palette:{id}:{state}", entries);
            }
        }

        foreach (var materialIndex in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            data.MaterialOffsets[materialIndex] = data.AddMaterial(document, environment, materialIndex, slots);
        }

        foreach (var (mesh, primitive) in primitives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Meshes[mesh].Primitives[primitive];
            var layout = data.Layouts[source.MaterialIndex!.Value];
            var tuples = layout.FaceStreams.Select(name =>
            {
                var stream = source.Attributes.First(candidate =>
                    candidate.Domain == SceneAttributeDomain.Face && candidate.Name == name);
                var values = new int[stream.Count * stream.Components];
                for (var tuple = 0; tuple < stream.Count; tuple++)
                {
                    var bytes = stream.GetTupleBytes(tuple);
                    for (var component = 0; component < stream.Components; component++)
                    {
                        values[tuple * stream.Components + component] =
                            BinaryPrimitives.ReadInt32LittleEndian(bytes[(component * 4)..]);
                    }
                }

                return (stream.Components, values);
            }).ToList();
            data.FaceTables[(mesh, primitive)] = data.AddFaceTable(tuples);
        }

        foreach (var (placement, drawn) in placements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var lights = data.Offset;
            data._words.Add((uint)placement.Lights.Count);
            foreach (var light in placement.Lights)
            {
                data.AddLight(light);
            }

            data.PlacementLights[(placement.InstanceId, placement.Ordinal)] = lights;
            foreach (var (mesh, primitive) in drawn)
            {
                var source = document.Meshes[mesh].Primitives[primitive];
                var layout = data.Layouts[source.MaterialIndex!.Value];
                var tuples = layout.PlacementStreams.Select(name =>
                {
                    var stream = placement.FindStream(document.Meshes[mesh].Name, primitive, name) ??
                                 throw new NotSupportedException(
                                     $"Placement {placement.InstanceId:X16}#{placement.Ordinal} has no stream {name} for mesh {document.Meshes[mesh].Name} primitive {primitive}.");
                    return (stream.Components, stream.Values.ToArray());
                }).ToList();
                data.PlacementFaceTables[(placement.InstanceId, placement.Ordinal, mesh, primitive)] =
                    data.AddFaceTable(tuples);
            }
        }

        CheckBudget((long)words.Count * 4);
        var bytes = new byte[words.Count * 4];
        for (var index = 0; index < words.Count; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index * 4), words[index]);
        }

        data.Bytes = bytes;
        return data;
    }

    /// <summary>The sRGB transfer function's inverse, the display byte's linear value.</summary>
    /// <param name="value">The display byte.</param>
    /// <returns>The linear value.</returns>
    internal static float SrgbToLinear(int value)
    {
        var c = value / 255.0;
        return (float)(c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4));
    }

    /// <summary>Appends bytes once per content key, padded to a word.</summary>
    /// <param name="key">The content key.</param>
    /// <param name="content">The bytes.</param>
    /// <returns>Their byte offset.</returns>
    private uint Content(string key, ReadOnlySpan<byte> content)
    {
        if (_contentOffsets.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var offset = Offset;
        CheckBudget((long)_words.Count * 4 + content.Length);
        for (var index = 0; index < content.Length; index += 4)
        {
            uint word = 0;
            for (var lane = 0; lane < 4 && index + lane < content.Length; lane++)
            {
                word |= (uint)content[index + lane] << (lane * 8);
            }

            _words.Add(word);
        }

        _contentOffsets[key] = offset;
        return offset;
    }

    /// <summary>Appends one light.</summary>
    /// <param name="light">The light.</param>
    private void AddLight(ScenePaletteLight light)
    {
        _words.Add(BitConverter.SingleToUInt32Bits(light.Position.X));
        _words.Add(BitConverter.SingleToUInt32Bits(light.Position.Y));
        _words.Add(BitConverter.SingleToUInt32Bits(light.Position.Z));
        _words.Add(unchecked((uint)(int)ScenePaletteLightPoint.FloorBounded(light.Radius)));
        _words.Add(BitConverter.SingleToUInt32Bits((float)light.RadiusSquared));
        _words.Add(BitConverter.SingleToUInt32Bits((float)light.Intensity));
        _words.Add(BitConverter.SingleToUInt32Bits((float)light.Slope));
        _words.Add((uint)light.Attachment);
    }

    /// <summary>Appends a face table.</summary>
    /// <param name="streams">The streams, in slot order.</param>
    /// <returns>The table's byte offset.</returns>
    private uint AddFaceTable(List<(int Components, int[] Values)> streams)
    {
        var offset = Offset;
        _words.Add((uint)streams.Count);
        var header = _words.Count;
        foreach (var _ in streams)
        {
            _words.AddRange([0u, 0u]);
        }

        for (var index = 0; index < streams.Count; index++)
        {
            _words[header + index * 2] = Offset;
            _words[header + index * 2 + 1] = (uint)streams[index].Components;
            CheckBudget((long)(_words.Count + streams[index].Values.Length) * 4);
            foreach (var value in streams[index].Values)
            {
                _words.Add(unchecked((uint)value));
            }
        }

        return offset;
    }

    /// <summary>Appends one material record.</summary>
    /// <param name="document">The document.</param>
    /// <param name="environment">The environment.</param>
    /// <param name="materialIndex">The material index.</param>
    /// <param name="slots">The slot assignments.</param>
    /// <returns>The record's byte offset.</returns>
    private uint AddMaterial(ModelDocument document, ScenePaletteLightEnvironment environment, int materialIndex,
        Slots slots)
    {
        var material = document.Materials[materialIndex];
        var program = material.Source!.PaletteLight!;
        var layout = Layouts[materialIndex];
        var row = program.Row;
        var image = environment.Images[program.BaseImageDigest];
        var imageData = Content("image:" + image.PngSha256, image.Indices);
        var imageInfo = Offset;
        // Image info word 3: 1 when the environment's depth scale carries an art map for this image, else 0.
        var artMapped = string.Equals(environment.DepthScale?.ArtMap?.ImageDigest, program.BaseImageDigest,
            StringComparison.Ordinal);
        _words.AddRange([imageData, (uint)image.Width, (uint)image.Height, artMapped ? 1u : 0u]);
        var sampler = document.Samplers[material.Texture!.Value.SamplerIndex];
        var record = new uint[MaterialWords];
        record[0] = (uint)row.Evaluation | ((uint)row.Interpolation << 2) |
                    (program.TransparentIndex is null ? 0u : 1u << 4) | (row.RawFrom is null ? 0u : 1u << 5) |
                    (program.RowTable is null ? 0u : 1u << 6) | (program.Post is null ? 0u : 1u << 7) |
                    ((uint)(program.Post?.Kind ?? 0) << 8) |
                    (program.Post?.Evaluation == ScenePaletteLightEvaluation.Instance ? 1u << 10 : 0u) |
                    ((uint)program.Output.Kind << 12) | ((uint)(program.Post?.Level.Alignment ?? 0) << 14) |
                    (row.BaseMaximum is null ? 0u : 1u << 16) | (row.Minimum is null ? 0u : 1u << 17) |
                    (row.Maximum is null ? 0u : 1u << 18) | ((uint)sampler.WrapU << 20) | ((uint)sampler.WrapV << 22) |
                    ((uint)row.Base.Count << 24) | ((uint)row.Terms.Count << 26) | (program.LensDoor ? 1u << 29 : 0u);
        record[1] = (uint)(program.TransparentIndex ?? 0);
        record[2] = unchecked((uint)(row.RawFrom ?? 0));
        record[3] = (uint)row.Shift;
        record[4] = imageInfo;
        record[5] = program.RowTable is { } rowTable ? (uint)slots.Tables.IndexOf(rowTable) : 0;
        record[6] = program.Post is { } post ? (uint)slots.Tables.IndexOf(post.Table) : 0;
        record[7] = program.Output.Palette is { } palette ? (uint)slots.Palettes.IndexOf(palette) : 0;
        record[8] = Int(row.BaseMaximum ?? 0);
        record[9] = Int(row.Minimum ?? 0);
        record[10] = Int(row.Maximum ?? 0);
        Value(record, 11, row.Offset, slots, layout);
        for (var index = 0; index < row.Base.Count; index++)
        {
            Value(record, 13 + index * 3, row.Base[index].Value, slots, layout);
            record[15 + index * 3] = (uint)row.Base[index].Shift;
        }

        var level = program.Post?.Level;
        ScenePaletteLightValue?[] levels =
        [
            level?.BaseOffset, level?.BytesPerUnit, level?.Start, level?.Far, level?.Bias, level?.Mask,
            level?.LevelShift, level?.LevelMaximum, level?.Scale
        ];
        for (var index = 0; index < levels.Length; index++)
        {
            Value(record, 22 + index * 2, levels[index], slots, layout);
        }

        for (var index = 0; index < row.Terms.Count; index++)
        {
            Term(record, 40 + index * TermWords, row.Terms[index], slots, layout);
        }

        var offset = Offset;
        _words.AddRange(record);
        return offset;
    }

    /// <summary>Encodes one term record.</summary>
    private static void Term(uint[] record, int at, ScenePaletteLightTerm term, Slots slots,
        ScenePaletteLightInputLayout layout)
    {
        record[at] = (uint)term.Kind;
        record[at + 1] = term.LightSet is { } set ? (uint)slots.Sets.IndexOf(set) : uint.MaxValue;
        record[at + 2] = (uint)term.FirstAxis | ((uint)term.SecondAxis << 2) | ((uint)term.Frame << 4) |
                         (term.RangeTest == SceneCompareFunction.Less ? 1u << 5 : 0u) |
                         ((uint)term.Accumulation << 6) | ((uint)term.DistancePermutation.Count << 8) |
                         ((uint)term.Bonuses.Count << 12);
        ScenePaletteLightValue?[] values =
        [
            term.Threshold, term.Unlit, term.InnerPenalty, term.Initial, term.Cap, term.Scale, term.SkipWhenBaseAtLeast,
            term.Numerator, term.Denominator, term.CellSize
        ];
        for (var index = 0; index < values.Length; index++)
        {
            Value(record, at + 3 + index * 2, values[index], slots, layout);
        }

        record[at + 23] = Reference(term.InnerSide, layout);
        record[at + 24] = Reference(term.Registration, layout);
        record[at + 25] = (uint)(term.Registration?.ComponentCount ?? 0);
        record[at + 26] = Reference(term.Cell, layout);
        for (var index = 0; index < term.DistancePermutation.Count; index++)
        {
            record[at + 27 + index] = (uint)term.DistancePermutation[index];
        }

        for (var index = 0; index < term.Bonuses.Count; index++)
        {
            record[at + 32 + index] = Int(term.Bonuses[index]);
        }
    }

    /// <summary>Encodes a value as (kind, payload) at a record position.</summary>
    private static void Value(uint[] record, int at, ScenePaletteLightValue? value, Slots slots,
        ScenePaletteLightInputLayout layout)
    {
        if (value is null)
        {
            record[at] = ValueAbsent;
            return;
        }

        if (value.Literal is { } literal)
        {
            record[at] = ValueLiteral;
            record[at + 1] = Int(literal);
            return;
        }

        if (value.Scalar is { } scalar)
        {
            record[at] = ValueScalar;
            record[at + 1] = (uint)slots.Scalars.IndexOf(scalar);
            return;
        }

        var reference = Reference(value.Input, layout);
        record[at] = reference >> 24;
        record[at + 1] = reference & 0xFFFFFF;
    }

    /// <summary>Encodes an input reference: kind &lt;&lt; 24 | slot &lt;&lt; 8 | first component, or none.</summary>
    private static uint Reference(ScenePaletteLightInput? input, ScenePaletteLightInputLayout layout)
    {
        if (input is null)
        {
            return uint.MaxValue;
        }

        var (kind, slot) = input.Domain switch
        {
            ScenePaletteLightInputDomain.Face => (ValueFace, layout.FaceStreams.IndexOf(input.Name)),
            ScenePaletteLightInputDomain.PlacementFace => (ValuePlacement, layout.PlacementStreams.IndexOf(input.Name)),
            _ => (ValueVertex, layout.IntegerStreams.IndexOf(input.Name))
        };
        if (slot < 0)
        {
            throw new NotSupportedException($"The palette light input {input.Name} has no slot.");
        }

        return (kind << 24) | ((uint)slot << 8) | (uint)input.FirstComponent;
    }

    /// <summary>A bounded 32-bit word.</summary>
    private static uint Int(long value)
    {
        return unchecked((uint)(int)Math.Clamp(value, int.MinValue, int.MaxValue));
    }

    /// <summary>Slot assignments shared by every material of the arena.</summary>
    private sealed class Slots
    {
        /// <summary>Scalar ids in first-use order.</summary>
        internal List<string> Scalars { get; } = [];

        /// <summary>Table ids in first-use order.</summary>
        internal List<string> Tables { get; } = [];

        /// <summary>Light set ids in first-use order.</summary>
        internal List<string> Sets { get; } = [];

        /// <summary>Palette ids in first-use order.</summary>
        internal List<string> Palettes { get; } = [];

        /// <summary>Collects a program's ids.</summary>
        /// <param name="program">The program.</param>
        internal void Collect(ScenePaletteLightProgram program)
        {
            foreach (var value in program.Values())
            {
                if (value.Scalar is { } scalar && !Scalars.Contains(scalar))
                {
                    Scalars.Add(scalar);
                }
            }

            if (program.RowTable is { } table && !Tables.Contains(table))
            {
                Tables.Add(table);
            }

            if (program.Post is { } post && !Tables.Contains(post.Table))
            {
                Tables.Add(post.Table);
            }

            if (program.Output.Palette is { } palette && !Palettes.Contains(palette))
            {
                Palettes.Add(palette);
            }

            foreach (var term in program.Row.Terms)
            {
                if (term.LightSet is { } set && !Sets.Contains(set))
                {
                    Sets.Add(set);
                }
            }
        }
    }
}
