// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Builds bounded original-node details without dumping geometry or changing the picked placement's identity.</summary>
public static class ModelInspectionSourcePresentation
{
    /// <summary>Maximum UTF-16 length parsed from one metadata scope; larger scopes receive an explicit omission row.</summary>
    public const int MaximumMetadataCharacters = 65_536;

    /// <summary>Maximum aggregate UTF-16 metadata characters parsed across all scopes in one detail view.</summary>
    public const int MaximumAggregateMetadataCharacters = 262_144;

    private const string Prefix = "Models.Inspection.Source.";

    /// <summary>Snapshots source-node facts and references while retaining the current picked placement's navigation domain.</summary>
    /// <param name="source">An original node resolved by the current inspection owner.</param>
    /// <param name="domain">The current picked scene's exact domain, including its source generation.</param>
    /// <param name="target">The original picked occurrence, which remains the detail document's target.</param>
    /// <param name="cancellationToken">Cancels metadata parsing and bounded row production before publication.</param>
    /// <returns>Localized captions and invariant source values; no geometry buffers or source leases are copied.</returns>
    /// <exception cref="ArgumentException">A target belongs to another domain.</exception>
    /// <exception cref="InvalidDataException">A displayed node, mesh, skin, joint, child or material reference is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Details exceed the structured document's aggregate row budget.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication.</exception>
    /// <remarks>
    ///     The caller remains responsible for checking the current source lifetime before displaying the result.
    ///     Geometry counts describe stored primitive buffers, not unique vertices across primitives. Metadata shows only
    ///     top-level scalar values and summaries of nested objects/arrays. Work and storage are bounded by the document's
    ///     row budget and aggregate metadata-character budget; vertex and animation buffers are never traversed.
    /// </remarks>
    public static StructuredDocument Create(ModelInspectionSource source, InspectionDomain domain,
        InspectionTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(target);
        if (!ReferenceEquals(target.Domain, domain))
        {
            throw new ArgumentException("The picked target belongs to another inspection domain.", nameof(target));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var model = source.Document;
        var node = Referenced(model.Nodes, source.SourceNodeIndex, "source node");
        var facts = new List<DocumentProperty>
        {
            Row("Model", model.Name), Row("Format", model.SourceFormat), OptionalRow("Identity", model.SourceIdentity),
            Row("OriginalNode", Number(source.SourceNodeIndex)), Row("ComposedNode", Number(source.ComposedNodeIndex)),
            OptionalRow("Placement", source.PlacementIdentity), Row("NodeName", node.Name)
        };
        if (model.SourceProvenance is { } provenance)
        {
            facts.Add(Row("RelativePath", provenance.RelativePath));
            facts.Add(Row("Sha256", provenance.Sha256));
        }

        var result = new StructuredDocument(domain, DocumentText.Raw(node.Name), target,
            DocumentText.Resource(Prefix + "Caption"), facts,
            sections: Sections(model, node, cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Produces source-order groups lazily so the existing aggregate row budget stops excessive details.</summary>
    /// <param name="model">The original source model.</param>
    /// <param name="node">The selected original node.</param>
    /// <param name="token">Cancels row production.</param>
    /// <returns>Transform, references, geometry summaries, scoped metadata and source diagnostics.</returns>
    private static IEnumerable<DocumentSection> Sections(ModelDocument model, SceneNode node, CancellationToken token)
    {
        var metadataRemaining = MaximumAggregateMetadataCharacters;
        token.ThrowIfCancellationRequested();
        yield return new DocumentSection(DocumentText.Resource(Prefix + "Transform"), MatrixRows(node.LocalTransform));
        yield return new DocumentSection(DocumentText.Resource(Prefix + "References"),
            NodeReferences(model, node, token));
        if (node.MeshIndex is { } meshIndex)
        {
            var mesh = Referenced(model.Meshes, meshIndex, "mesh");
            yield return new DocumentSection(DocumentText.Resource(Prefix + "Mesh"),
            [
                Row("Index", Number(meshIndex)), Row("Name", mesh.Name),
                Row("Primitives", Number(mesh.Primitives.Count))
            ]);
            for (var index = 0; index < mesh.Primitives.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[index];
                if (primitive.Indices.Count % 3 != 0)
                {
                    throw new InvalidDataException("The primitive contains an incomplete triangle index triple.");
                }

                var material = primitive.MaterialIndex is { } materialIndex
                    ? Referenced(model.Materials, materialIndex, "material")
                    : null;
                yield return new DocumentSection(DocumentText.Resource(Prefix + "Primitive", Number(index)),
                [
                    Row("Name", primitive.Name), Row("Vertices", Number(primitive.Vertices.Count)),
                    Row("Indices", Number(primitive.Indices.Count)),
                    Row("Triangles", Number(primitive.Indices.Count / 3)),
                    Row("MorphTargets", Number(primitive.MorphTargets.Count)),
                    OptionalRow("MaterialIndex", primitive.MaterialIndex is { } value ? Number(value) : null),
                    OptionalRow("MaterialName", material?.Name)
                ]);
                if (primitive.ExtrasJson is { } primitiveExtras)
                {
                    yield return Metadata(DocumentText.Resource(Prefix + "PrimitiveMetadata", Number(index)),
                        primitiveExtras, ref metadataRemaining, token);
                }
            }

            if (mesh.ExtrasJson is { } meshExtras)
            {
                yield return Metadata(DocumentText.Resource(Prefix + "MeshMetadata"), meshExtras, ref metadataRemaining,
                    token);
            }
        }

        if (node.SkinIndex is { } skinIndex)
        {
            var skin = Referenced(model.Skins, skinIndex, "skin");
            yield return new DocumentSection(DocumentText.Resource(Prefix + "Skin"),
                SkinRows(model, skinIndex, skin, token));
            if (skin.ExtrasJson is { } skinExtras)
            {
                yield return Metadata(DocumentText.Resource(Prefix + "SkinMetadata"), skinExtras, ref metadataRemaining,
                    token);
            }
        }

        if (node.CameraIndex is { } cameraIndex)
        {
            var camera = Referenced(model.Cameras, cameraIndex, "camera");
            yield return new DocumentSection(DocumentText.Resource(Prefix + "Camera"), CameraRows(cameraIndex, camera));
            if (camera.ExtrasJson is { } cameraExtras)
            {
                yield return Metadata(DocumentText.Resource(Prefix + "CameraMetadata"), cameraExtras,
                    ref metadataRemaining, token);
            }

            if ((camera.Perspective?.ExtrasJson ?? camera.Orthographic?.ExtrasJson) is { } lensExtras)
            {
                yield return Metadata(DocumentText.Resource(Prefix + "LensMetadata"), lensExtras, ref metadataRemaining,
                    token);
            }
        }

        if (node.ExtrasJson is { } nodeExtras)
        {
            yield return Metadata(DocumentText.Resource(Prefix + "NodeMetadata"), nodeExtras, ref metadataRemaining,
                token);
        }

        if (model.ExtrasJson is { } modelExtras)
        {
            yield return Metadata(DocumentText.Resource(Prefix + "ModelMetadata"), modelExtras, ref metadataRemaining,
                token);
        }

        if (model.Diagnostics.Count != 0)
        {
            yield return new DocumentSection(DocumentText.Resource(Prefix + "Diagnostics"),
                DiagnosticRows(model, token));
        }
    }

    /// <summary>Validates displayed node references and preserves each child ordinal even when labels repeat.</summary>
    /// <param name="model">The reference domain.</param>
    /// <param name="node">The source node.</param>
    /// <param name="token">Cancels child enumeration.</param>
    /// <returns>Mesh, skin and ordered child references.</returns>
    private static IEnumerable<DocumentProperty> NodeReferences(ModelDocument model, SceneNode node,
        CancellationToken token)
    {
        if (node.MeshIndex is { } mesh)
        {
            _ = Referenced(model.Meshes, mesh, "mesh");
        }

        if (node.SkinIndex is { } skin)
        {
            _ = Referenced(model.Skins, skin, "skin");
        }

        if (node.CameraIndex is { } camera)
        {
            _ = Referenced(model.Cameras, camera, "camera");
        }

        yield return OptionalRow("MeshIndex", node.MeshIndex is { } meshIndex ? Number(meshIndex) : null);
        yield return OptionalRow("SkinIndex", node.SkinIndex is { } skinIndex ? Number(skinIndex) : null);
        if (node.CameraIndex is { } cameraIndex)
        {
            yield return OptionalRow("CameraIndex", Number(cameraIndex));
        }

        for (var ordinal = 0; ordinal < node.Children.Count; ordinal++)
        {
            token.ThrowIfCancellationRequested();
            var child = node.Children[ordinal];
            _ = Referenced(model.Nodes, child, "child node");
            yield return new DocumentProperty(DocumentText.Resource(Prefix + "Child", Number(ordinal)),
                DocumentText.Raw(Number(child)));
        }
    }

    /// <summary>Describes the referenced authored lens without selecting it or substituting interactive camera defaults.</summary>
    /// <param name="index">The original camera table index, independent of duplicate names or other placements.</param>
    /// <param name="camera">The exact lens and source label retained by the selected node.</param>
    /// <returns>Invariant round-trip numeric values with localized projection, absence and source-unit labels.</returns>
    /// <exception cref="InvalidDataException">The camera has no unique declared projection.</exception>
    private static IEnumerable<DocumentProperty> CameraRows(int index, SceneCamera camera)
    {
        if (camera.Perspective is null == camera.Orthographic is null)
        {
            throw new InvalidDataException("An inspected camera requires exactly one declared projection.");
        }

        yield return Row("Index", Number(index));
        yield return Row("Name", camera.Name);
        if (camera.Perspective is { } perspective)
        {
            yield return new DocumentProperty(DocumentText.Resource(Prefix + "Projection"),
                DocumentText.Resource(Prefix + "Perspective"));
            yield return Row("VerticalFieldOfView",
                perspective.VerticalFieldOfViewRadians.ToString("R", CultureInfo.InvariantCulture));
            yield return Row("NearPlane", perspective.NearPlane.ToString("R", CultureInfo.InvariantCulture));
            yield return new DocumentProperty(DocumentText.Resource(Prefix + "FarPlane"),
                perspective.FarPlane is { } far
                    ? DocumentText.Raw(far.ToString("R", CultureInfo.InvariantCulture))
                    : DocumentText.Resource(Prefix + "Infinite"));
            yield return new DocumentProperty(DocumentText.Resource(Prefix + "AspectRatio"),
                perspective.AspectRatio is { } aspect
                    ? DocumentText.Raw(aspect.ToString("R", CultureInfo.InvariantCulture))
                    : DocumentText.Resource(Prefix + "ViewportAspect"));
        }
        else
        {
            var orthographic = camera.Orthographic!;
            yield return new DocumentProperty(DocumentText.Resource(Prefix + "Projection"),
                DocumentText.Resource(Prefix + "Orthographic"));
            yield return Row("XMagnitude", orthographic.XMagnitude.ToString("R", CultureInfo.InvariantCulture));
            yield return Row("YMagnitude", orthographic.YMagnitude.ToString("R", CultureInfo.InvariantCulture));
            yield return Row("NearPlane", orthographic.NearPlane.ToString("R", CultureInfo.InvariantCulture));
            yield return Row("FarPlane", orthographic.FarPlane.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Describes the exact authored skin palette without copying matrices or vertex influences.</summary>
    /// <param name="model">The joint reference domain.</param>
    /// <param name="index">The original skin index.</param>
    /// <param name="skin">The selected skin.</param>
    /// <param name="token">Cancels joint enumeration.</param>
    /// <returns>Skin identity, binding mode and exact ordered joint references.</returns>
    private static IEnumerable<DocumentProperty> SkinRows(ModelDocument model, int index, SceneSkin skin,
        CancellationToken token)
    {
        yield return Row("Index", Number(index));
        yield return Row("Name", skin.Name);
        yield return Row("BindMode", skin.BindMode.ToString());
        if (skin.SkeletonRootNodeIndex is { } root)
        {
            _ = Referenced(model.Nodes, root, "skeleton root");
        }

        yield return OptionalRow("SkeletonRoot",
            skin.SkeletonRootNodeIndex is { } rootIndex ? Number(rootIndex) : null);
        for (var ordinal = 0; ordinal < skin.JointNodeIndices.Count; ordinal++)
        {
            token.ThrowIfCancellationRequested();
            var joint = skin.JointNodeIndices[ordinal];
            _ = Referenced(model.Nodes, joint, "joint node");
            yield return new DocumentProperty(DocumentText.Resource(Prefix + "Joint", Number(ordinal)),
                DocumentText.Raw(Number(joint)));
        }
    }

    /// <summary>Formats four authored matrix rows without culture-dependent decimal separators or decomposition.</summary>
    /// <param name="matrix">The row-vector local matrix.</param>
    /// <returns>Four invariant source rows, including the original translation row.</returns>
    private static IEnumerable<DocumentProperty> MatrixRows(Matrix4x4 matrix)
    {
        yield return MatrixRow(0, matrix.M11, matrix.M12, matrix.M13, matrix.M14);
        yield return MatrixRow(1, matrix.M21, matrix.M22, matrix.M23, matrix.M24);
        yield return MatrixRow(2, matrix.M31, matrix.M32, matrix.M33, matrix.M34);
        yield return MatrixRow(3, matrix.M41, matrix.M42, matrix.M43, matrix.M44);
    }

    /// <summary>Retains round-trip numeric matrix values and rejects nonfinite authored transforms.</summary>
    /// <param name="index">Zero-based matrix row.</param>
    /// <param name="x">First component.</param>
    /// <param name="y">Second component.</param>
    /// <param name="z">Third component.</param>
    /// <param name="w">Fourth component.</param>
    /// <returns>A localized row caption with invariant numeric components.</returns>
    private static DocumentProperty MatrixRow(int index, float x, float y, float z, float w)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) || !float.IsFinite(w))
        {
            throw new InvalidDataException("The source node transform contains a nonfinite component.");
        }

        return new DocumentProperty(DocumentText.Resource(Prefix + "MatrixRow", Number(index)),
            DocumentText.Raw(FormattableString.Invariant($"{x:R}, {y:R}, {z:R}, {w:R}")));
    }

    /// <summary>Builds one bounded metadata section, making omitted oversized payloads explicit.</summary>
    /// <param name="title">The localized metadata scope.</param>
    /// <param name="json">Immutable object-shaped metadata retained by the source contract.</param>
    /// <param name="remainingCharacters">The unconsumed aggregate metadata budget; admitted scopes reduce it.</param>
    /// <param name="token">Cancels parsing and property enumeration.</param>
    /// <returns>Top-level scalar values and nested-value summaries, never a whole source JSON dump.</returns>
    private static DocumentSection Metadata(DocumentText title, string json, ref int remainingCharacters,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var limit = Math.Min(MaximumMetadataCharacters, remainingCharacters);
        if (json.Length > limit)
        {
            return new DocumentSection(title, [
                new DocumentProperty(DocumentText.Resource(Prefix + "MetadataSize"),
                    DocumentText.Resource(Prefix + "MetadataOmitted", Number(json.Length), Number(limit)))
            ]);
        }

        remainingCharacters -= json.Length;
        return new DocumentSection(title, MetadataRows(json, token));
    }

    /// <summary>Reads at most one bounded metadata object and preserves duplicate property rows and raw scalar spelling.</summary>
    /// <param name="json">The source metadata scope.</param>
    /// <param name="token">Cancels enumeration.</param>
    /// <returns>Raw source names and values, or explicit localized scope/type summaries.</returns>
    private static IEnumerable<DocumentProperty> MetadataRows(string json, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var parsed = JsonDocument.Parse(json);
        foreach (var property in parsed.RootElement.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            var value = property.Value.ValueKind switch
            {
                JsonValueKind.String => DocumentText.Raw(property.Value.GetString()!),
                JsonValueKind.Object => DocumentText.Resource(Prefix + "MetadataObject"),
                JsonValueKind.Array => DocumentText.Resource(Prefix + "MetadataArray",
                    Number(property.Value.GetArrayLength())),
                _ => DocumentText.Raw(property.Value.GetRawText())
            };
            yield return new DocumentProperty(DocumentText.Raw(property.Name), value);
        }
    }

    /// <summary>Retains diagnostic codes as source identifiers while preserving each supplied message's localization policy.</summary>
    /// <param name="model">The original source document.</param>
    /// <param name="token">Cancels warning enumeration.</param>
    /// <returns>Source diagnostic rows in their original order.</returns>
    private static IEnumerable<DocumentProperty> DiagnosticRows(ModelDocument model, CancellationToken token)
    {
        foreach (var diagnostic in model.Diagnostics)
        {
            token.ThrowIfCancellationRequested();
            yield return new DocumentProperty(DocumentText.Raw(diagnostic.Code), diagnostic.Message);
        }
    }

    /// <summary>Validates a displayed cross-reference without traversing unrelated scene geometry.</summary>
    /// <typeparam name="T">The immutable indexed source type.</typeparam>
    /// <param name="values">The exact original index domain.</param>
    /// <param name="index">The source reference.</param>
    /// <param name="kind">The diagnostic reference kind.</param>
    /// <returns>The referenced original value.</returns>
    private static T Referenced<T>(IReadOnlyList<T> values, int index, string kind)
    {
        return (uint)index < (uint)values.Count
            ? values[index]
            : throw new InvalidDataException($"Invalid source {kind} reference {index}.");
    }

    /// <summary>Formats an index or count as machine data independent of display culture.</summary>
    /// <param name="value">The exact source index or count.</param>
    /// <returns>Invariant decimal digits.</returns>
    private static string Number(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Pairs a localized shared field caption with unchanged source text.</summary>
    /// <param name="key">The caption suffix.</param>
    /// <param name="value">Exact source text.</param>
    /// <returns>An immutable property row.</returns>
    private static DocumentProperty Row(string key, string value)
    {
        return new DocumentProperty(DocumentText.Resource(Prefix + key), DocumentText.Raw(value));
    }

    /// <summary>Distinguishes absent source data from an explicitly empty authored string.</summary>
    /// <param name="key">The caption suffix.</param>
    /// <param name="value">Source data, or null when absent.</param>
    /// <returns>A raw value or localized absence marker.</returns>
    private static DocumentProperty OptionalRow(string key, string? value)
    {
        return new DocumentProperty(DocumentText.Resource(Prefix + key),
            value is null ? DocumentText.Resource(Prefix + "None") : DocumentText.Raw(value));
    }
}
