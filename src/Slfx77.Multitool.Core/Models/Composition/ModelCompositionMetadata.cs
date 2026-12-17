// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Carries original document declarations and source-index scopes without interpreting opaque application JSON.</summary>
internal static class ModelCompositionMetadata
{
    private const long MaximumSourceCharacters = 1024 * 1024;
    private const int MaximumOutputBytes = 16 * 1024 * 1024;

    /// <summary>Bounds exact source text once per document object and every independently retained placement identity.</summary>
    /// <param name="placements">The already bounded placement list.</param>
    /// <exception cref="NotSupportedException">Original metadata exceeds the composition carrier's source-text budget.</exception>
    /// <remarks>
    ///     JSON escaping uses at most six bytes per UTF-16 code unit, so admitted text occupies at most six MiB.
    ///     Excluding that text, a source row and a placement row each occupy less than one KiB: source metadata
    ///     has ten finite numeric components and bounded enum names; a placement has twenty-six bounded integers.
    ///     At most 4,096 rows of each kind add less than eight MiB, and container framing adds less than one KiB.
    ///     Thus combined source/placement metadata fits below sixteen MiB; serialization also checks that cap.
    /// </remarks>
    internal static void Admit(IReadOnlyList<ModelScenePlacement> placements)
    {
        long characters = 0;
        var sources = new HashSet<ModelDocument>(ReferenceEqualityComparer.Instance);
        foreach (var placement in placements)
        {
            var source = placement.Model;
            characters += placement.Identity.Length;
            if (sources.Add(source))
            {
                characters += (long)source.SourceFormat.Length + source.Name.Length +
                              (source.SourceIdentity?.Length ?? 0) + (source.ExtrasJson?.Length ?? 0) +
                              (source.SourceProvenance?.RelativePath.Length ?? 0) +
                              (source.SourceProvenance?.Sha256.Length ?? 0) +
                              (source.Units?.Evidence?.Length ?? 0) + (source.SourceBasis?.Evidence?.Length ?? 0);
            }

            if (characters > MaximumSourceCharacters)
            {
                throw new NotSupportedException("Original composition metadata exceeds one Mi UTF-16 characters.");
            }
        }
    }

    /// <summary>Writes distinct original sources and per-placement references/ranges without rewriting source payloads.</summary>
    /// <param name="maps">The completed per-placement ranges and original immutable source declarations.</param>
    /// <param name="token">Cancellation checked for each source/placement visit and before returning.</param>
    /// <returns>Object-shaped JSON retaining exact original extras and source provenance.</returns>
    /// <exception cref="NotSupportedException">The complete carrier exceeds sixteen MiB; nothing is truncated.</exception>
    internal static string Create(IReadOnlyList<ModelCompositionMap> maps, CancellationToken token)
    {
        var sources = new Dictionary<ModelDocument, int>(ReferenceEqualityComparer.Instance);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("multitoolComposition");
            writer.WriteNumber("version", 2);
            writer.WriteStartArray("sources");
            foreach (var map in maps)
            {
                token.ThrowIfCancellationRequested();
                var source = map.Placement.Model;
                if (!sources.TryAdd(source, sources.Count))
                {
                    continue;
                }

                Source(writer, source);
                writer.Flush();
                if (buffer.Length > MaximumOutputBytes)
                {
                    throw new NotSupportedException("Composition source metadata exceeds sixteen MiB.");
                }
            }

            writer.WriteEndArray();
            writer.WriteStartArray("placements");
            foreach (var map in maps)
            {
                token.ThrowIfCancellationRequested();
                Placement(writer, map, sources[map.Placement.Model]);
                writer.Flush();
                if (buffer.Length > MaximumOutputBytes)
                {
                    throw new NotSupportedException("Composition source metadata exceeds sixteen MiB.");
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.Flush();
        }

        if (buffer.Length > MaximumOutputBytes)
        {
            throw new NotSupportedException("Composition source metadata exceeds sixteen MiB.");
        }

        token.ThrowIfCancellationRequested();
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
    }

    /// <summary>Retains an exact source declaration once, in first-placement order by document object reference.</summary>
    private static void Source(Utf8JsonWriter writer, ModelDocument source)
    {
        writer.WriteStartObject();
        writer.WriteString("sourceFormat", source.SourceFormat);
        writer.WriteString("sourceName", source.Name);
        writer.WriteString("sourceIdentity", source.SourceIdentity);
        // Keep a source's already valid nesting depth and exact text independent of this carrier's depth.
        writer.WriteString("sourceExtrasJson", source.ExtrasJson);
        writer.WritePropertyName("sourceProvenance");
        if (source.SourceProvenance is { } provenance)
        {
            writer.WriteStartObject();
            writer.WriteString("relativePath", provenance.RelativePath);
            writer.WriteString("sha256", provenance.Sha256);
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteNullValue();
        }

        Units(writer, source.Units);
        Basis(writer, source.SourceBasis);
        writer.WriteEndObject();
    }

    /// <summary>Retains one occurrence's source identity, selected scene and every mapped indexed range.</summary>
    private static void Placement(Utf8JsonWriter writer, ModelCompositionMap map, int sourceIndex)
    {
        var source = map.Placement.Model;
        writer.WriteStartObject();
        writer.WriteString("identity", map.Placement.Identity);
        writer.WriteNumber("source", sourceIndex);
        writer.WriteNumber("selectedScene", map.Placement.SceneIndex);
        writer.WriteStartObject("ranges");
        Range(writer, "nodes", map.NodeOffset, source.Nodes.Count);
        Range(writer, "meshes", map.MeshOffset, source.Meshes.Count);
        Range(writer, "materials", map.MaterialOffset, source.Materials.Count);
        Range(writer, "images", map.ImageOffset, source.Images.Count);
        Range(writer, "palettes", map.PaletteOffset, source.Palettes.Count);
        Range(writer, "cameras", map.CameraOffset, source.Cameras.Count);
        Range(writer, "samplers", map.SamplerOffset, source.Samplers.Count);
        Range(writer, "skins", map.SkinOffset, source.Skins.Count);
        Range(writer, "animations", map.AnimationOffset, source.Animations.Count);
        Range(writer, "scenes", map.SceneOffset, source.Scenes.Count);
        Range(writer, "nativeStates", map.NativeStateOffset, source.NativeStates.Count);
        Range(writer, "diagnostics", map.DiagnosticOffset, source.Diagnostics.Count);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    /// <summary>Stores an indexed range without rewriting any opaque references inside source metadata.</summary>
    private static void Range(Utf8JsonWriter writer, string name, int offset, int count)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(offset);
        writer.WriteNumberValue(count);
        writer.WriteEndArray();
    }

    /// <summary>Retains source unit evidence independently from the adapter's declared output coordinate system.</summary>
    private static void Units(Utf8JsonWriter writer, SceneUnits? units)
    {
        writer.WritePropertyName("sourceUnits");
        if (units is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        writer.WriteNumber("metersPerUnit", units.MetersPerUnit);
        writer.WriteString("provenance", units.Provenance.ToString());
        writer.WriteString("evidence", units.Evidence);
        writer.WriteEndObject();
    }

    /// <summary>Retains complete source basis declarations, including unknown and nonorthogonal directions.</summary>
    private static void Basis(Utf8JsonWriter writer, SceneSourceBasis? basis)
    {
        writer.WritePropertyName("sourceBasis");
        if (basis is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        Vector(writer, "up", basis.Up);
        Vector(writer, "forward", basis.Forward);
        Vector(writer, "right", basis.Right);
        writer.WriteString("handedness", basis.Handedness.ToString());
        writer.WriteBoolean("normalizedByReader", basis.NormalizedByReader);
        writer.WriteString("provenance", basis.Provenance.ToString());
        writer.WriteString("evidence", basis.Evidence);
        writer.WriteEndObject();
    }

    /// <summary>Writes exact finite source vector components without deriving absent directions.</summary>
    private static void Vector(Utf8JsonWriter writer, string name, Vector3? value)
    {
        writer.WritePropertyName(name);
        if (value is not { } vector)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        writer.WriteNumberValue(vector.X);
        writer.WriteNumberValue(vector.Y);
        writer.WriteNumberValue(vector.Z);
        writer.WriteEndArray();
    }
}
