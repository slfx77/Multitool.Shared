// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains original source identities and metadata recipes without decoded pixels or output graphs.</summary>
internal sealed class ModelGlbPlan : ModelWritePlan
{
    /// <summary>Freezes one GLB admission result under the common writer-plan identity checks.</summary>
    /// <param name="document">The exact original document.</param>
    /// <param name="environment">The issuing writer's environment.</param>
    /// <param name="options">The immutable conversion options.</param>
    /// <param name="coordinates">The source-unit and basis decision.</param>
    /// <param name="layers">The exact static layer selection.</param>
    /// <param name="draw">Drawn geometry and sampled-resource selection.</param>
    /// <param name="materials">Metadata plans keyed by original used material index.</param>
    /// <param name="images">Metadata plans keyed by original sampled image index.</param>
    /// <param name="affineNodes">Static affine helper recipes keyed by original node index.</param>
    /// <param name="fidelity">The complete planned feature report.</param>
    /// <param name="limitations">Concrete unsupported application reasons.</param>
    /// <param name="cancellationToken">Cancels common identity validation.</param>
    internal ModelGlbPlan(ModelDocument document, ModelGlbEnvironment environment, ModelConvertOptions options,
        ModelGltfCoordinateResult coordinates, ModelGltfLayerPlan layers, ModelGltfDrawPlan draw,
        IDictionary<int, ModelGltfMaterialPlan> materials, IDictionary<int, ModelGltfImagePlan> images,
        IReadOnlyDictionary<int, ModelGltfAffineNode> affineNodes, ModelFidelityReport fidelity,
        IEnumerable<string> limitations, CancellationToken cancellationToken)
        : base(document, environment, options, fidelity, cancellationToken)
    {
        Coordinates = coordinates;
        Layers = layers;
        Draw = draw;
        Materials = new ReadOnlyDictionary<int, ModelGltfMaterialPlan>(
            new Dictionary<int, ModelGltfMaterialPlan>(materials));
        Images = new ReadOnlyDictionary<int, ModelGltfImagePlan>(new Dictionary<int, ModelGltfImagePlan>(images));
        AffineNodes =
            new ReadOnlyDictionary<int, ModelGltfAffineNode>(new Dictionary<int, ModelGltfAffineNode>(affineNodes));
        Limitations = Array.AsReadOnly(limitations.Distinct(StringComparer.Ordinal).ToArray());
    }

    /// <summary>The exact source-coordinate preparation recipe.</summary>
    internal ModelGltfCoordinateResult Coordinates { get; }

    /// <summary>The source-bound scene and layer choices.</summary>
    internal ModelGltfLayerPlan Layers { get; }

    /// <summary>The original-to-output resource maps and retained primitive indices.</summary>
    internal ModelGltfDrawPlan Draw { get; }

    /// <summary>The source-indexed material recipes, including explicit limitations.</summary>
    internal IReadOnlyDictionary<int, ModelGltfMaterialPlan> Materials { get; }

    /// <summary>The source-indexed sampled image recipes.</summary>
    internal IReadOnlyDictionary<int, ModelGltfImagePlan> Images { get; }

    /// <summary>Static two-TRS recipes retaining original node and skin-palette identities.</summary>
    internal IReadOnlyDictionary<int, ModelGltfAffineNode> AffineNodes { get; }

    /// <summary>Reasons that prevent producing output without an unimplemented conversion.</summary>
    internal IReadOnlyList<string> Limitations { get; }

    /// <summary>Whether every metadata-only prerequisite is supported; pixel failures remain possible.</summary>
    internal bool IsSupported => Limitations.Count == 0;

    /// <summary>
    ///     The measured displacement of each drawn primitive's signed-lane lowering
    ///     (<see cref="ModelGltfSignedLanes.Measure" />), keyed by original mesh and primitive index; measured once at
    ///     admission
    ///     so geometry application reports the same bound as planning.
    /// </summary>
    internal IReadOnlyDictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence> SignedLanes { get; init; } =
        new Dictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence>();

    /// <summary>Complete selected hierarchy and rigid-position evidence; null when unnecessary or unsupported.</summary>
    internal ModelGltfHierarchyProof? HierarchyProof { get; init; }

    /// <summary>The source-bound typed SRT factors and merged original-rest helper topology.</summary>
    internal ModelGltfGrannySrtPlan GrannySrt { get; init; } = new([], [], [], []);

    /// <summary>Same-index ordinary static candidate; the original Document remains the source and identity owner.</summary>
    internal ModelDocument? Granny2StaticDestination { get; init; }

    /// <summary>Original native preparation visits already charged before synchronized geometry refinement.</summary>
    internal int Granny2PreparationWork { get; init; }

    /// <summary>
    ///     Linear-slot nodes that a component, Euler or basis channel targets, ascending
    ///     (<see cref="SceneLinearRestFidelity.Targets" />). Each is written as
    ///     <see cref="SceneLinearRestFidelity.WrittenComponents" />; every other linear-slot node keeps its exact matrix.
    /// </summary>
    internal IReadOnlyList<int> LinearRestTargets { get; init; } = [];

    /// <summary>
    ///     The stored scale of each reflected target, keyed by original clip and node, for a clip that replaces the slot
    ///     and leaves scale undriven. The written scale carries the reflection, so that clip keys the stored scale once at
    ///     time zero and each rotation sample composes with the source's own scale.
    /// </summary>
    internal IReadOnlyDictionary<(int Clip, int Node), Vector3> LinearRestStoredScales { get; init; } =
        new Dictionary<(int Clip, int Node), Vector3>();

    /// <summary>
    ///     Original clip and node pairs whose scale keys are negated: a reflected target whose scale a clip drives while
    ///     keeping the slot, so each sampled scale composes with the written rotation that stands in for the negated slot.
    /// </summary>
    internal IReadOnlySet<(int Clip, int Node)> LinearRestNegatedScales { get; init; } =
        new HashSet<(int Clip, int Node)>();
}
