// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Composition;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Decides which placed instances of a world scene the shared default renderer composes into one
///     <see cref="Models.ModelDocument" />, and which distinct models it must load for them.
/// </summary>
/// <remarks>
///     Instances whose flags intersect the excluded states (by default disabled objects, editor helpers and
///     level-of-detail stand-ins) are left out; the rest are kept in document order, so placement order, drawing order
///     and element order agree. Each distinct model key is listed once, in first-use order, so a model placed a thousand
///     times is loaded once and shared by <see cref="ModelSceneComposer" />. A placement is selectable unless its
///     instance is <see cref="WorldElementStates.Unselectable" /> or an earlier kept instance has the same element
///     identity. A scene with more kept instances than one composition admits, a scene that only streams cells, and a
///     scene with nothing to show are refused, so the caller can say why instead of composing a partial world. This
///     reads only the document's instance array: O(instances), no model is loaded and no geometry is touched.
/// </remarks>
public sealed class WorldSceneCompositionPlan
{
    /// <summary>The default and largest placement count: one <see cref="ModelSceneComposer" /> composition.</summary>
    public const int DefaultMaximumPlacements = ModelSceneComposer.MaximumPlacements;

    /// <summary>The states that refuse a scene.</summary>
    private const WorldSceneCompositionStates RefusingStates = WorldSceneCompositionStates.TooManyPlacements |
                                                               WorldSceneCompositionStates.StreamedContentOnly |
                                                               WorldSceneCompositionStates.Empty;

    private readonly int[] _instances;
    private readonly int[] _models;
    private readonly bool[] _selectable;

    /// <summary>Retains a completed plan.</summary>
    /// <param name="document">The planned document.</param>
    /// <param name="states">The states found.</param>
    /// <param name="candidateCount">The instances that passed the filters.</param>
    /// <param name="excludedCount">The instances the filters left out.</param>
    /// <param name="instances">Kept instance indices, empty when refused.</param>
    /// <param name="models">Model index per kept instance.</param>
    /// <param name="keys">Distinct model keys in first-use order.</param>
    /// <param name="selectable">Selectability per kept instance.</param>
    private WorldSceneCompositionPlan(WorldSceneDocument document, WorldSceneCompositionStates states,
        int candidateCount, int excludedCount, int[] instances, int[] models, string[] keys, bool[] selectable)
    {
        Document = document;
        States = states;
        CandidateCount = candidateCount;
        ExcludedCount = excludedCount;
        _instances = instances;
        _models = models;
        _selectable = selectable;
        ModelKeys = Array.AsReadOnly(keys);
        InstanceIndices = Array.AsReadOnly(instances);
        ModelIndices = Array.AsReadOnly(models);
    }

    /// <summary>Gets the planned scene document.</summary>
    public WorldSceneDocument Document { get; }

    /// <summary>Gets what the plan found; see <see cref="IsRefused" /> for whether the scene can be composed.</summary>
    public WorldSceneCompositionStates States { get; }

    /// <summary>Gets whether the scene is refused: too many placements, streamed cells only, or nothing to show.</summary>
    public bool IsRefused => (States & RefusingStates) != 0;

    /// <summary>Gets the number of instances that passed the filters, whether or not the scene was refused.</summary>
    public int CandidateCount { get; }

    /// <summary>Gets the number of instances the excluded states left out.</summary>
    public int ExcludedCount { get; }

    /// <summary>Gets the number of placements to compose; zero when the scene is refused.</summary>
    public int PlacementCount => _instances.Length;

    /// <summary>Gets each placement's index into <see cref="WorldSceneDocument.Instances" />, in document order.</summary>
    public IReadOnlyList<int> InstanceIndices { get; }

    /// <summary>Gets each placement's index into <see cref="ModelKeys" />.</summary>
    public IReadOnlyList<int> ModelIndices { get; }

    /// <summary>Gets the distinct model keys the placements use, in first-use order.</summary>
    public IReadOnlyList<string> ModelKeys { get; }

    /// <summary>Plans the composition of a scene's placed instances.</summary>
    /// <param name="document">The scene document.</param>
    /// <param name="excludedStates">Instances with any of these flags are left out.</param>
    /// <param name="maximumPlacements">The most placements composed, from 1 to <see cref="DefaultMaximumPlacements" />.</param>
    /// <param name="cancellationToken">Checked while scanning instances.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The maximum or the excluded states are out of range.</exception>
    /// <exception cref="OperationCanceledException">Planning was canceled.</exception>
    public static WorldSceneCompositionPlan Create(WorldSceneDocument document,
        WorldElementStates excludedStates = WorldElementStates.Disabled | WorldElementStates.Helper |
                                            WorldElementStates.LodStandIn,
        int maximumPlacements = DefaultMaximumPlacements, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        WorldValidation.Flags(excludedStates, nameof(excludedStates));
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumPlacements, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumPlacements, DefaultMaximumPlacements);
        var instances = document.Instances;
        var kept = new List<int>();
        var excluded = 0;
        for (var index = 0; index < instances.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if ((instances[index].Flags & excludedStates) != 0)
            {
                excluded++;
            }
            else
            {
                kept.Add(index);
            }
        }

        var states = Notes(document);
        if (kept.Count > maximumPlacements)
        {
            states |= WorldSceneCompositionStates.TooManyPlacements;
        }

        if (instances.Count == 0 && document.ChunkSource is not null)
        {
            states |= WorldSceneCompositionStates.StreamedContentOnly;
        }
        else if (kept.Count == 0)
        {
            states |= WorldSceneCompositionStates.Empty;
        }

        if ((states & RefusingStates) != 0)
        {
            return new WorldSceneCompositionPlan(document, states, kept.Count, excluded, [], [], [], []);
        }

        var keys = new List<string>();
        var keyIndices = new Dictionary<string, int>(StringComparer.Ordinal);
        var identities = new HashSet<ulong>();
        var models = new int[kept.Count];
        var selectable = new bool[kept.Count];
        for (var placement = 0; placement < kept.Count; placement++)
        {
            var instance = instances[kept[placement]];
            if (!keyIndices.TryGetValue(instance.ModelKey, out var model))
            {
                model = keys.Count;
                keyIndices.Add(instance.ModelKey, model);
                keys.Add(instance.ModelKey);
            }

            models[placement] = model;
            var unique = identities.Add(instance.Id);
            if (!unique)
            {
                states |= WorldSceneCompositionStates.DuplicateElementIds;
            }

            selectable[placement] = unique && (instance.Flags & WorldElementStates.Unselectable) == 0;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new WorldSceneCompositionPlan(document, states, kept.Count, excluded, [.. kept], models, [.. keys],
            selectable);
    }

    /// <summary>Gets a placement's element identity.</summary>
    /// <param name="placement">A placement index.</param>
    /// <returns>The identity of the placed instance.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the plan.</exception>
    public ulong GetElementId(int placement)
    {
        return Document.Instances[_instances[CheckPlacement(placement)]].Id;
    }

    /// <summary>Gets whether a placement can be selected: not unselectable and the first with its identity.</summary>
    /// <param name="placement">A placement index.</param>
    /// <returns>True when the placement can be selected.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the plan.</exception>
    public bool IsSelectable(int placement)
    {
        return _selectable[CheckPlacement(placement)];
    }

    /// <summary>Gets a placement's model key.</summary>
    /// <param name="placement">A placement index.</param>
    /// <returns>The model key of the placed instance.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the plan.</exception>
    public string GetModelKey(int placement)
    {
        return ModelKeys[_models[CheckPlacement(placement)]];
    }

    /// <summary>Collects the notes for content the default view does not draw.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The note states.</returns>
    private static WorldSceneCompositionStates Notes(WorldSceneDocument document)
    {
        var states = WorldSceneCompositionStates.None;
        if (document.ChunkSource is not null && document.Instances.Count > 0)
        {
            states |= WorldSceneCompositionStates.StreamedContentSkipped;
        }

        if (document.Billboards.Count > 0)
        {
            states |= WorldSceneCompositionStates.BillboardsSkipped;
        }

        if (document.Lights.Count > 0)
        {
            states |= WorldSceneCompositionStates.LightsSkipped;
        }

        if (document.WaterPlanes.Count > 0)
        {
            states |= WorldSceneCompositionStates.WaterSkipped;
        }

        return states;
    }

    /// <summary>Rejects a placement index outside the plan.</summary>
    /// <param name="placement">The index.</param>
    /// <returns>The index.</returns>
    private int CheckPlacement(int placement)
    {
        if ((uint)placement >= (uint)_instances.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(placement));
        }

        return placement;
    }
}
