// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The portable plan of a palette light route: what it declares, refuses and maps, before any native work.</summary>
/// <remarks>
///     <para>
///         Every primitive whose material carries a palette light program is declared, with its bound Vertex streams;
///         every other primitive stays on the stock path. A document without programs plans no primitive. Face and
///         PlacementFace streams are never bound (Shared refuses Face bindings); the arena carries them.
///     </para>
///     <para>
///         Refusals name the material: an environment id that does not resolve, programs naming more than one
///         environment, the per-primitive rules of <see cref="ScenePaletteLightValidation.CheckBindings" />, a program on
///         a
///         sky node, a Vertex or Pixel row or a Pixel post on a billboard node (Shared corrects their projection), and a
///         PlacementFace input whose drawn instance has no placement record with the stream. A drawn instance maps to its
///         placement through the nearest ancestor named by <see cref="WorldScenePlacementName" />, by its full
///         occurrence identity (instance id and ordinal).
///     </para>
/// </remarks>
internal sealed class ScenePaletteLightRoutePlan
{
    /// <summary>The most pipeline state objects one route creates (four input layout signatures).</summary>
    internal const int MaximumPipelines = 128;

    /// <summary>Starts a plan.</summary>
    /// <param name="document">The exact document.</param>
    private ScenePaletteLightRoutePlan(ModelDocument document)
    {
        Document = document;
    }

    /// <summary>The exact document.</summary>
    internal ModelDocument Document { get; }

    /// <summary>The environment, or null for a document without programs.</summary>
    internal ScenePaletteLightEnvironment? Environment { get; private set; }

    /// <summary>The declared primitives with their bindings.</summary>
    internal IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; private set; } = [];

    /// <summary>The programmed material indices.</summary>
    internal IReadOnlyList<int> Materials { get; private set; } = [];

    /// <summary>Each node's placement identity, or null.</summary>
    internal IReadOnlyList<(ulong Instance, int Ordinal)?> NodePlacements { get; private set; } = [];

    /// <summary>The placement records drawn, each with the programmed primitives under it.</summary>
    internal IReadOnlyList<(ScenePaletteLightPlacement Placement, IReadOnlyList<(int Mesh, int Primitive)> Primitives)>
        Placements { get; private set; } = [];

    /// <summary>The input layout signatures the declared primitives use.</summary>
    internal IReadOnlySet<int> Signatures { get; private set; } = new HashSet<int>();

    /// <summary>Whether the plan declares nothing.</summary>
    internal bool IsEmpty => Primitives.Count == 0;

    /// <summary>Plans a route for a document.</summary>
    /// <param name="document">The exact document.</param>
    /// <param name="resolve">Resolves environment ids.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="NotSupportedException">A refusal; the message names the material and the reason.</exception>
    internal static ScenePaletteLightRoutePlan Create(ModelDocument document,
        Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(resolve);
        var plan = new ScenePaletteLightRoutePlan(document);
        var materials = new List<int>();
        string? environmentId = null;
        for (var index = 0; index < document.Materials.Count; index++)
        {
            if (document.Materials[index].Source?.PaletteLight is not { } program)
            {
                continue;
            }

            materials.Add(index);
            if (environmentId is null)
            {
                environmentId = program.Environment;
            }
            else if (environmentId != program.Environment)
            {
                throw new NotSupportedException(
                    $"Palette light material {index} ({document.Materials[index].Name}) names the environment {program.Environment}; one document draws one environment ({environmentId}).");
            }
        }

        if (materials.Count == 0)
        {
            return plan;
        }

        var environment = resolve(environmentId!);
        if (environment is null)
        {
            var first = document.Materials[materials[0]];
            throw new NotSupportedException(
                $"Palette light material {materials[0]} ({first.Name}) names the environment {environmentId}, which does not resolve.");
        }

        var problems = ScenePaletteLightValidation.CheckBindings(document, resolve);
        if (problems.Count != 0)
        {
            throw new NotSupportedException(string.Join(" ", problems));
        }

        var parents = Enumerable.Repeat(-1, document.Nodes.Count).ToArray();
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            foreach (var child in document.Nodes[node].Children)
            {
                parents[child] = node;
            }
        }

        var placementsByNode = new (ulong, int)?[document.Nodes.Count];
        var presentation = new (bool Sky, bool Billboard)[document.Nodes.Count];
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            for (var current = node; current >= 0; current = parents[current])
            {
                var source = document.Nodes[current];
                presentation[node].Sky |= source.Presentation?.IsSky == true;
                presentation[node].Billboard |= source.Billboard is not null ||
                                                (source.Presentation?.Billboard is { } mode &&
                                                 mode != SceneBillboardMode.None);
                if (placementsByNode[node] is null &&
                    WorldScenePlacementName.TryParse(source.Name, out var id, out var ordinal))
                {
                    placementsByNode[node] = (id, ordinal);
                }
            }
        }

        var declared = new SortedSet<(int, int)>();
        var drawn = new Dictionary<(ulong, int), SortedSet<(int, int)>>();
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            if (document.Nodes[node].MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                var primitive = mesh.Primitives[primitiveIndex];
                if (primitive.MaterialIndex is not { } materialIndex ||
                    document.Materials[materialIndex].Source?.PaletteLight is not { } program)
                {
                    continue;
                }

                var label = $"Palette light material {materialIndex} ({document.Materials[materialIndex].Name})";
                if (presentation[node].Sky)
                {
                    throw new NotSupportedException(
                        $"{label} is drawn on a sky node; programs on sky nodes are refused.");
                }

                if (presentation[node].Billboard &&
                    (program.Row.Evaluation is ScenePaletteLightEvaluation.Vertex
                         or ScenePaletteLightEvaluation.Pixel ||
                     program.Post?.Evaluation == ScenePaletteLightEvaluation.Pixel))
                {
                    throw new NotSupportedException(
                        $"{label} is drawn on a billboard node; billboards take Constant or Instance rows and Instance posts.");
                }

                declared.Add((meshIndex, primitiveIndex));
                var placementInputs = program.Inputs()
                    .Where(static input => input.Domain == ScenePaletteLightInputDomain.PlacementFace).ToArray();
                var frame = program.Row.Terms.Any(static term => term.Frame == ScenePaletteLightFrame.Placement);
                if (placementInputs.Length == 0 && !frame)
                {
                    continue;
                }

                if (placementsByNode[node] is not { } identity ||
                    environment.FindPlacement(identity.Item1, identity.Item2) is not { } placement)
                {
                    throw new NotSupportedException(
                        $"{label} reads placement inputs, but node {document.Nodes[node].Name} has no placement record.");
                }

                foreach (var input in placementInputs)
                {
                    if (placement.FindStream(mesh.Name, primitiveIndex, input.Name) is not { } stream ||
                        stream.TriangleCount != primitive.Indices.Count / 3 ||
                        stream.Components < input.FirstComponent + input.ComponentCount)
                    {
                        throw new NotSupportedException(
                            $"{label}: placement {identity.Item1:X16}#{identity.Item2} has no stream {input.Name} with one tuple per triangle of mesh {mesh.Name} primitive {primitiveIndex}.");
                    }
                }

                if (!drawn.TryGetValue(identity, out var list))
                {
                    drawn[identity] = list = [];
                }

                list.Add((meshIndex, primitiveIndex));
            }
        }

        var routes = new List<NativeScenePrimitiveDrawRoute>();
        var signatures = new HashSet<int>();
        foreach (var (meshIndex, primitiveIndex) in declared)
        {
            var primitive = document.Meshes[meshIndex].Primitives[primitiveIndex];
            var program = document.Materials[primitive.MaterialIndex!.Value].Source!.PaletteLight!;
            var layout = ScenePaletteLightInputLayout.Create(program);
            signatures.Add(layout.Signature);
            routes.Add(new NativeScenePrimitiveDrawRoute(meshIndex, primitiveIndex, Bindings(primitive, layout)));
        }

        plan.Environment = environment;
        plan.Materials = materials.AsReadOnly();
        plan.Primitives = routes.AsReadOnly();
        plan.NodePlacements = Array.AsReadOnly(placementsByNode);
        plan.Signatures = signatures;
        plan.Placements = drawn.Select(pair => (environment.FindPlacement(pair.Key.Item1, pair.Key.Item2)!,
            (IReadOnlyList<(int Mesh, int Primitive)>)pair.Value.ToArray())).ToArray();
        if (PipelineCount(signatures.Count) > MaximumPipelines)
        {
            throw new NotSupportedException(
                $"The palette light route would need more than {MaximumPipelines} pipeline states.");
        }

        return plan;
    }

    /// <summary>The bound Vertex streams of one primitive: Int32 streams at slots 1 and 2, the position at slot 3.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="layout">The program's layout.</param>
    /// <returns>The bindings.</returns>
    internal static NativeSceneVertexAttributeBinding[] Bindings(ScenePrimitive primitive,
        ScenePaletteLightInputLayout layout)
    {
        var bindings = new List<NativeSceneVertexAttributeBinding>();
        for (var index = 0; index < layout.IntegerStreams.Count; index++)
        {
            bindings.Add(new NativeSceneVertexAttributeBinding(Ordinal(primitive, layout.IntegerStreams[index]),
                ScenePaletteLightInputLayout.IntegerSlot + index));
        }

        if (layout.PositionStream is { } position)
        {
            bindings.Add(new NativeSceneVertexAttributeBinding(Ordinal(primitive, position),
                ScenePaletteLightInputLayout.PositionSlot));
        }

        return [.. bindings];
    }

    /// <summary>
    ///     The pipelines a route creates for its signatures: two passes, two windings, sidedness and wireframe, for each
    ///     of the two depth formats.
    /// </summary>
    /// <param name="signatures">The distinct input layout signatures.</param>
    /// <returns>The pipeline count.</returns>
    internal static int PipelineCount(int signatures)
    {
        return signatures * ScenePaletteLightPipelines.VariantsPerSignature * 2;
    }

    /// <summary>Finds the one Vertex-domain stream of a name.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="name">The stream name.</param>
    /// <returns>Its attribute ordinal.</returns>
    /// <exception cref="NotSupportedException">The stream is missing.</exception>
    private static int Ordinal(ScenePrimitive primitive, string name)
    {
        for (var index = 0; index < primitive.Attributes.Count; index++)
        {
            var stream = primitive.Attributes[index];
            if (stream.Domain == SceneAttributeDomain.Vertex && stream.Name == name)
            {
                return index;
            }
        }

        throw new NotSupportedException($"The palette light Vertex stream {name} is missing.");
    }
}
