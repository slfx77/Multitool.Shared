// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The portable plan of a PS1 GPU route: what it declares, refuses and uploads, before any native work.</summary>
/// <remarks>
///     <para>
///         A document without PS1 GPU programs plans no primitive, so every primitive stays on the stock path. A document
///         with programs is checked by <see cref="ScenePs1GpuValidation.Check" /> (its messages pass through unchanged),
///         then: every material is Opaque or Mask (the texel classes decide coverage and the rate blends, so Shared never
///         splits a routed draw), and the image of every textured material with a blend rate decodes to alphas that
///         <see cref="ScenePs1GpuProgram.ClassifyTexel" /> classes. Every primitive is declared with its packet colour
///         stream at slot 1 and its primitive flag stream at slot 2, found by semantic, and Shared's stock submission
///         (an Opaque or Mask draw is never split, so the route receives the ordinary colour pass).
///     </para>
///     <para>
///         A rate primitive draws its solid texels and then blends its STP texels, without writing depth, so it must
///         draw after every solid surface it covers, as the console paints the ordering table back to front. Shared
///         draws the opaque pass by ascending draw order priority, so a material with a blend rate that a world node
///         places needs a <see cref="SceneRenderState.DrawOrder" /> priority above that of every material without a
///         rate a world node places (no draw order is priority 0; NeversoftMultitool's packet blend materials declare
///         priority 1, back to front).
///     </para>
///     <para>
///         Sky placements carry no draw order: the host draws them before the world, in instance order (node, then
///         primitive). An unordered document's sky draws without depth, a painter in that order, which is the writer's
///         paint order (NeversoftMultitool emits one sky node per layer, in the console's order), so it needs no check.
///         An ordered document's sky keys read no camera: each is the entry of
///         <see cref="ScenePs1OrderingRule.BackgroundDepth" /> and the triangle's bias, then its rank. Only the
///         console's last entry, whose sky key is <see cref="ScenePs1OrderingRule.BackgroundEntry" />, lies behind
///         every world key, so a rate sky triangle must sit there; and walking the sky in instance order, a triangle
///         without a rate must not carry a larger key than a rate triangle drawn before it, whose STP texels, written
///         without depth, it would cover.
///     </para>
///     <para>
///         A node is a sky node when it or an ancestor is presented as sky. An ordered document's records are built
///         here (<see cref="ScenePs1GpuOrderingRecords" />). Refusals throw <see cref="NotSupportedException" /> naming the
///         material, primitive or node and the reason.
///     </para>
///     <para>
///         A document whose programs are of the <see cref="ScenePs1GpuSurfaceKind.Display" /> kind (<see cref="Kind" />)
///         declares its primitives with no bound stream, as the display program reads COLOR_0 from Shared's vertex, and
///         draws on Shared's sRGB target. It has no blend rate and no ordering, so the blend order and sky order rules
///         find nothing to refuse. The v6 sky is not read from the game yet (NeversoftMultitool's revision-6 route has no
///         sky layer), so a node presented as sky that places a mesh is refused by name, a named gap. The inspection fill is refused for it by name.
///     </para>
/// </remarks>
internal sealed class ScenePs1GpuRoutePlan
{
    /// <summary>The largest image edge the texel class check decodes.</summary>
    private const int MaximumEdge = 16384;

    /// <summary>Starts a plan.</summary>
    /// <param name="document">The exact document.</param>
    private ScenePs1GpuRoutePlan(ModelDocument document)
    {
        Document = document;
        SkyNodes = new bool[document.Nodes.Count];
    }

    /// <summary>The exact document.</summary>
    internal ModelDocument Document { get; }

    /// <summary>The declared primitives with their bindings.</summary>
    internal IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; private set; } = [];

    /// <summary>Whether the plan declares nothing.</summary>
    internal bool IsEmpty => Primitives.Count == 0;

    /// <summary>Whether the programs keep display-encoded output for a UNORM target.</summary>
    internal bool DisplayTarget { get; private set; }

    /// <summary>The programs' arithmetic; <see cref="ScenePs1GpuSurfaceKind.Packet" /> for an empty plan.</summary>
    internal ScenePs1GpuSurfaceKind Kind { get; private set; }

    /// <summary>The colour domain the scene input must declare for this route's target.</summary>
    internal NativeSceneColorDomain ColorDomain => Domain(DisplayTarget);

    /// <summary>The blend rates the programs use.</summary>
    internal IReadOnlySet<ScenePs1GpuBlendRate> BlendRates { get; private set; } =
        new HashSet<ScenePs1GpuBlendRate>();

    /// <summary>Per node, whether it or an ancestor is presented as sky.</summary>
    internal IReadOnlyList<bool> SkyNodes { get; private set; }

    /// <summary>Whether a sky node places a mesh, so the route keeps a sky layer of pipelines.</summary>
    internal bool HasSky { get; private set; }

    /// <summary>The ordering records, or null when depth decides what covers what.</summary>
    internal ScenePs1GpuOrderingRecords? Ordering { get; private set; }

    /// <summary>The corner source, or null when none touches a primitive.</summary>
    internal INativeScenePs1CornerSource? Corners { get; private set; }

    /// <summary>The channels each primitive the corner source touches replaces; empty without one.</summary>
    internal IReadOnlyDictionary<(int Mesh, int Primitive), ScenePs1CornerChannels> CornerTargets { get; private set; } =
        new Dictionary<(int Mesh, int Primitive), ScenePs1CornerChannels>().AsReadOnly();

    /// <summary>Whether the colour pass adds the inspection fill (O8, <see cref="ScenePs1GpuRouteOptions.InspectionFill" />).</summary>
    internal bool InspectionFill { get; private set; }

    /// <summary>The packet viewer's live overrides, if any.</summary>
    internal ScenePs1GpuViewerSettings? ViewerSettings { get; private set; }

    /// <summary>The colour domain a document's scene input declares, read from its programs without planning.</summary>
    /// <param name="document">The document.</param>
    /// <returns>
    ///     <see cref="NativeSceneColorDomain.DisplaySrgbOpaque" /> when its programs are display-encoded, otherwise
    ///     <see cref="NativeSceneColorDomain.LinearLightSrgb" /> (a document without programs included).
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    internal static NativeSceneColorDomain ColorDomainOf(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Domain(document.Materials.Any(static material => material.Source?.Ps1Gpu?.DisplayTarget == true));
    }

    /// <summary>Plans a route for a document whose corners an application's source rewrites each frame.</summary>
    /// <param name="document">The exact document.</param>
    /// <param name="corners">The corner source, or null for none; its targets are read here, once.</param>
    /// <param name="options">The application's choices.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentNullException">The document or the options are null.</exception>
    /// <exception cref="NotSupportedException">
    ///     A refusal; the message names the material, primitive or corner target, or the document for the inspection
    ///     fill, and the reason.
    /// </exception>
    internal static ScenePs1GpuRoutePlan Create(ModelDocument document, INativeScenePs1CornerSource? corners,
        ScenePs1GpuRouteOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var plan = Create(document);
        if (options.InspectionFill && plan.Kind == ScenePs1GpuSurfaceKind.Display)
        {
            throw new NotSupportedException(
                $"The PS1 GPU document '{document.Name}' draws Display surfaces, which have no inspection fill; NeversoftMultitool draws it on revision-4 packets only, so ScenePs1GpuRouteOptions.InspectionFill must stay off.");
        }

        plan.InspectionFill = options.InspectionFill;
        plan.ViewerSettings = plan.Kind == ScenePs1GpuSurfaceKind.Display ? null : options.ViewerSettings;
        if (corners is not null)
        {
            var targets = ScenePs1CornerStreams.ReadTargets(document, corners.Targets, !plan.IsEmpty);
            if (targets.Count != 0)
            {
                plan.Corners = corners;
                plan.CornerTargets = targets;
            }
        }

        return plan;
    }

    /// <summary>Plans a route for a document.</summary>
    /// <param name="document">The exact document.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">
    ///     A refusal; the message names the material, primitive or node and the reason.
    /// </exception>
    internal static ScenePs1GpuRoutePlan Create(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var plan = new ScenePs1GpuRoutePlan(document);
        if (document.Materials.All(static material => material.Source?.Ps1Gpu is null))
        {
            return plan;
        }

        var problems = ScenePs1GpuValidation.Check(document);
        if (problems.Count != 0)
        {
            throw new NotSupportedException(string.Join(" ", problems));
        }

        var rates = new HashSet<ScenePs1GpuBlendRate>();
        var classes = new Dictionary<int, byte[]>();
        for (var index = 0; index < document.Materials.Count; index++)
        {
            var material = document.Materials[index];
            var program = material.Source!.Ps1Gpu!;
            plan.DisplayTarget = program.DisplayTarget;
            plan.Kind = program.Kind;
            if (material.AlphaMode is not (SceneAlphaMode.Opaque or SceneAlphaMode.Mask))
            {
                throw new NotSupportedException(
                    $"PS1 GPU material {index} ({material.Name}) has the alpha mode {material.AlphaMode}; the PS1 GPU route draws Opaque and Mask materials, whose texel classes and blend rate decide coverage and blending.");
            }

            if (program.BlendRate is not { } rate)
            {
                continue;
            }

            rates.Add(rate);
            if (material.Texture is { } texture)
            {
                CheckTexelClasses(document, index, program, texture.ImageIndex, classes);
            }
        }

        var parents = Enumerable.Repeat(-1, document.Nodes.Count).ToArray();
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            foreach (var child in document.Nodes[node].Children)
            {
                parents[child] = node;
            }
        }

        var sky = new bool[document.Nodes.Count];
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            for (var current = node; current >= 0 && !sky[node]; current = parents[current])
            {
                sky[node] = document.Nodes[current].Presentation?.IsSky == true;
            }

            plan.HasSky |= sky[node] && document.Nodes[node].MeshIndex is not null;
            if (plan.Kind == ScenePs1GpuSurfaceKind.Display && sky[node] && document.Nodes[node].MeshIndex is not null)
            {
                throw new NotSupportedException(
                    $"PS1 GPU node {node} ({document.Nodes[node].Name}) is presented as sky in a document of Display surfaces; the v6 sky is not read from the game yet, so a Display document's sky node is not drawn.");
            }
        }

        CheckBlendOrder(document, sky);
        CheckSkyOrder(document, sky);

        var routes = new List<NativeScenePrimitiveDrawRoute>();
        var declared = new List<(int Mesh, int Primitive)>();
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                var primitive = mesh.Primitives[primitiveIndex];
                routes.Add(new NativeScenePrimitiveDrawRoute(meshIndex, primitiveIndex, Bindings(primitive, plan.Kind),
                    NativeSceneNormalPolicy.Material, NativeSceneBlendSubmission.StockSplit));
                declared.Add((meshIndex, primitiveIndex));
            }
        }

        plan.Ordering = ScenePs1GpuOrderingRecords.Build(document, declared);
        plan.BlendRates = rates;
        plan.SkyNodes = Array.AsReadOnly(sky);
        plan.Primitives = routes.AsReadOnly();
        return plan;
    }

    /// <summary>The bound streams of one primitive of a program kind: none for a Display surface, which reads COLOR_0.</summary>
    /// <param name="primitive">A validated primitive.</param>
    /// <param name="kind">Its program's kind.</param>
    /// <returns>No binding, or those of <see cref="Bindings(ScenePrimitive)" />.</returns>
    /// <exception cref="NotSupportedException">A packet stream is missing.</exception>
    internal static NativeSceneVertexAttributeBinding[] Bindings(ScenePrimitive primitive, ScenePs1GpuSurfaceKind kind)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        if (kind == ScenePs1GpuSurfaceKind.Display)
        {
            return [];
        }

        return Bindings(primitive);
    }

    /// <summary>The bound streams of one primitive: packet colour at slot 1, primitive flags at slot 2.</summary>
    /// <param name="primitive">A validated primitive.</param>
    /// <returns>The bindings, each attribute index the stream's position in the primitive's attributes.</returns>
    /// <exception cref="NotSupportedException">A stream is missing.</exception>
    internal static NativeSceneVertexAttributeBinding[] Bindings(ScenePrimitive primitive)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        return
        [
            new NativeSceneVertexAttributeBinding(Ordinal(primitive, ScenePs1GpuProgram.PacketColorSemantic),
                ScenePs1GpuPipelines.PacketColorSlot),
            new NativeSceneVertexAttributeBinding(Ordinal(primitive, ScenePs1GpuProgram.PrimitiveFlagsSemantic),
                ScenePs1GpuPipelines.PrimitiveFlagsSlot)
        ];
    }

    /// <summary>Finds the stream of a semantic.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="semantic">The semantic.</param>
    /// <returns>Its attribute ordinal.</returns>
    /// <exception cref="NotSupportedException">The stream is missing.</exception>
    private static int Ordinal(ScenePrimitive primitive, string semantic)
    {
        for (var index = 0; index < primitive.Attributes.Count; index++)
        {
            if (primitive.Attributes[index].Semantic == semantic)
            {
                return index;
            }
        }

        throw new NotSupportedException($"Primitive {primitive.Name} lacks the PS1 GPU stream {semantic}.");
    }

    /// <summary>Refuses a blended material whose image holds an alpha that is no texel class.</summary>
    /// <param name="document">The document.</param>
    /// <param name="materialIndex">The material.</param>
    /// <param name="program">Its program, with a blend rate.</param>
    /// <param name="imageIndex">Its image.</param>
    /// <param name="alphas">The distinct alphas of each image decoded so far, sorted.</param>
    /// <exception cref="NotSupportedException">The image cannot be decoded here, or an alpha is no texel class.</exception>
    private static void CheckTexelClasses(ModelDocument document, int materialIndex, ScenePs1GpuProgram program,
        int imageIndex, Dictionary<int, byte[]> alphas)
    {
        var material = document.Materials[materialIndex];
        var label = $"PS1 GPU material {materialIndex} ({material.Name}) blends by rate {program.BlendRate}";
        if (!alphas.TryGetValue(imageIndex, out var found))
        {
            var image = (uint)imageIndex < (uint)document.Images.Count
                ? document.Images[imageIndex]
                : throw new NotSupportedException($"{label}, but its image {imageIndex} does not exist.");
            if (image.Source is not null)
            {
                throw new NotSupportedException(
                    $"{label}; its image {imageIndex} ({image.Name}) is a source image, whose texel classes the route cannot read before it is lowered to PNG.");
            }

            using var stream = new MemoryStream(image.CopyContent(), false);
            var decoded = ImageFrameDecoder.Decode(stream, MaximumEdge * MaximumEdge, MaximumEdge);
            var present = new bool[256];
            var pixels = decoded.Pixels.Span;
            for (var alpha = 3; alpha < pixels.Length; alpha += 4)
            {
                present[pixels[alpha]] = true;
            }

            found = [.. Enumerable.Range(0, 256).Where(value => present[value]).Select(static value => (byte)value)];
            alphas[imageIndex] = found;
        }

        foreach (var alpha in found)
        {
            if (program.ClassifyTexel(alpha) is null)
            {
                throw new NotSupportedException(
                    $"{label}; its image {imageIndex} ({document.Images[imageIndex].Name}) holds alpha {alpha}, which is no PS1 texel class (0, 253 or 254).");
            }
        }
    }

    /// <summary>Refuses, by name, a rate material a world node places that the host would draw before a solid one.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="sky">Per node, whether it draws in the sky layer.</param>
    /// <exception cref="NotSupportedException">A rate material draws before a material without a rate.</exception>
    private static void CheckBlendOrder(ModelDocument document, bool[] sky)
    {
        var worldPlaced = new bool[document.Materials.Count];
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            if (sky[node] || document.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                if (primitive.MaterialIndex is { } index)
                {
                    worldPlaced[index] = true;
                }
            }
        }

        int? solid = null;
        for (var index = 0; index < document.Materials.Count; index++)
        {
            if (worldPlaced[index] && RateOf(document.Materials[index]) is null)
            {
                solid = Math.Max(solid ?? int.MinValue, PriorityOf(document.Materials[index]));
            }
        }

        for (var index = 0; index < document.Materials.Count; index++)
        {
            var material = document.Materials[index];
            if (solid is { } highest && worldPlaced[index] && RateOf(material) is { } rate &&
                PriorityOf(material) <= highest)
            {
                throw new NotSupportedException(
                    $"PS1 GPU material {index} ({material.Name}) blends by rate {rate} but does not draw after the solid materials: its draw order priority {PriorityOf(material)} is not above their {highest}; give it a DrawOrder priority above theirs.");
            }
        }
    }

    /// <summary>
    ///     Refuses, by name, an ordered sky triangle whose blend the host's sky-first, instance-order drawing would lose:
    ///     a rate triangle inside the table, or a triangle without a rate keyed behind a rate triangle drawn before it.
    /// </summary>
    /// <param name="document">The validated document; primitives without ordering records are skipped.</param>
    /// <param name="sky">Per node, whether it draws in the sky layer.</param>
    /// <exception cref="NotSupportedException">A sky triangle would cover, or be covered over, an STP blend.</exception>
    private static void CheckSkyOrder(ModelDocument document, bool[] sky)
    {
        (uint Key, int Node, int Primitive, int Triangle)? nearestRate = null;
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            if (!sky[node] || document.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            var primitives = document.Meshes[mesh].Primitives;
            for (var primitiveIndex = 0; primitiveIndex < primitives.Count; primitiveIndex++)
            {
                var primitive = primitives[primitiveIndex];
                if (primitive.MaterialIndex is not { } index || primitive.Ps1Ordering is not { } ordering)
                {
                    continue;
                }

                var rate = RateOf(document.Materials[index]);
                var rule = ordering.Rule;
                for (var triangle = 0; triangle < ordering.TriangleCount; triangle++)
                {
                    // A sky key reads only the bias and the rank, so no camera or world matrix enters it.
                    var key = ordering.Key(triangle, Matrix4x4.Identity, true, Vector3.Zero, Vector3.Zero);
                    if (rate is null)
                    {
                        if (nearestRate is { } over && key > over.Key)
                        {
                            throw new NotSupportedException(
                                $"{SkyTriangle(document, node, primitiveIndex, triangle)} has no blend rate and ordering key {key}, behind key {over.Key} of {SkyTriangle(document, over.Node, over.Primitive, over.Triangle)}, which blends and draws before it; sky triangles draw in instance order, so it would cover STP texels blended in front of it.");
                        }

                        continue;
                    }

                    var bias = ordering.Biases[triangle];
                    var entry = rule.Entry(rule.BackgroundDepth, bias);
                    if (entry != rule.LastEntry)
                    {
                        throw new NotSupportedException(
                            $"{SkyTriangle(document, node, primitiveIndex, triangle)} blends by rate {rate}, but its bias {bias} puts it in ordering entry {entry}, inside the table; the sky draws before the world, so a world face behind it would cover its blend. Only the last entry ({rule.LastEntry}) lies behind every world face.");
                    }

                    if (nearestRate is not { } nearest || key < nearest.Key)
                    {
                        nearestRate = (key, node, primitiveIndex, triangle);
                    }
                }
            }
        }
    }

    /// <summary>Names a sky triangle for a refusal: its material, sky node, primitive and triangle.</summary>
    private static string SkyTriangle(ModelDocument document, int node, int primitiveIndex, int triangle)
    {
        var primitive = document.Meshes[document.Nodes[node].MeshIndex!.Value].Primitives[primitiveIndex];
        var index = primitive.MaterialIndex!.Value;
        return
            $"PS1 GPU material {index} ({document.Materials[index].Name}) in sky node {node} ({document.Nodes[node].Name}) primitive {primitiveIndex} ({primitive.Name}) triangle {triangle}";
    }

    /// <summary>The blend rate of a material's program.</summary>
    private static ScenePs1GpuBlendRate? RateOf(SceneMaterial material)
    {
        return material.Source!.Ps1Gpu!.BlendRate;
    }

    /// <summary>The opaque-pass draw order priority Shared reads; no draw order is 0.</summary>
    private static int PriorityOf(SceneMaterial material)
    {
        return material.RenderState?.DrawOrder?.Priority ?? 0;
    }

    /// <summary>The colour domain of display-encoded or linear programs.</summary>
    /// <param name="displayTarget">Whether the programs keep display-encoded output.</param>
    /// <returns>The domain.</returns>
    private static NativeSceneColorDomain Domain(bool displayTarget)
    {
        return displayTarget ? NativeSceneColorDomain.DisplaySrgbOpaque : NativeSceneColorDomain.LinearLightSrgb;
    }
}
