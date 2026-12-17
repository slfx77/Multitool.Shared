// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Lowers a world model's source layer sets with the world view's policy before the document reaches the shared
///     native scene stack. That stack can draw layer sets itself (<see cref="SceneLayerVisibility" />), but from the
///     source defaults, which hide a default-off set; a world view draws a different selection.
/// </summary>
/// <remarks>
///     <para>
///         The policy is explicit and the same for every world: a world view draws every member of every layer set,
///         default-on and default-off alike (a default-off terrain set holds the ground a world cannot do without), except
///         that an exclusive group resolves to its default-on alternative. A group with several default-on alternatives
///         draws them all (<see cref="MultipleDefaultGroups" />); a group with none draws none of them
///         (<see cref="UndecidedGroups" />). A member of a hidden alternative, and every node under it, keeps its node
///         index, name, transform form and children, is made invisible (<see cref="SceneNode.Visible" />) and loses its
///         geometry (mesh, skin, morph weights and rigid binding), so every placement's node range is unchanged and the
///         picker's domain is exactly what is drawn. The geometry is removed, not left to rest visibility, because not
///         every consumer of the lowered document reads rest visibility: the native walk collision, for one, tests every
///         posed triangle its node policy admits. A member of a drawn set keeps its source node: nothing is hidden
///         by a set, and nothing a reader hid is revealed. The lowered document declares no layer set; it is the same
///         instance as the source when the source declares none.
///     </para>
///     <para>
///         A viewer may also turn sets off by identity (the world presenter's Layers settings, for example a dungeon's
///         ceilings): a set it names is hidden like a non-default alternative, whatever the policy would decide, and is
///         recorded as <see cref="WorldSceneLoweredLayerSet.IsViewerHidden" />. Turning off a group's default-on
///         alternative leaves that group with nothing drawn; no other alternative is chosen instead.
///     </para>
///     <para>
///         This is interim: the shared default presenter is replaced by the consumer's own renderer later, and the GLB
///         writers keep their own selection policy (<c>ModelLayerSelection</c>), which exports the defaults or one scene
///         per alternative and is not what a world view wants. The lowering is O(nodes + members), shares every mesh,
///         material and image, and loads nothing.
///     </para>
/// </remarks>
public sealed class WorldSceneLayerLowering
{
    /// <summary>Retains a completed lowering.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="document">The lowered document.</param>
    /// <param name="modelKey">The world content key, or null.</param>
    /// <param name="sets">The recorded sets, in declaration order.</param>
    /// <param name="drawnSetCount">The sets whose members are drawn.</param>
    /// <param name="hiddenNodeCount">The nodes the lowering suppressed.</param>
    /// <param name="multipleDefaultGroups">The groups with several default-on alternatives.</param>
    /// <param name="undecidedGroups">The groups without a default-on alternative.</param>
    /// <param name="viewerHiddenSetCount">The sets hidden because the viewer turned them off.</param>
    private WorldSceneLayerLowering(ModelDocument source, ModelDocument document, string? modelKey,
        WorldSceneLoweredLayerSet[] sets, int drawnSetCount, int hiddenNodeCount, string[] multipleDefaultGroups,
        string[] undecidedGroups, int viewerHiddenSetCount)
    {
        Source = source;
        Document = document;
        ModelKey = modelKey;
        Sets = Array.AsReadOnly(sets);
        DrawnSetCount = drawnSetCount;
        HiddenNodeCount = hiddenNodeCount;
        MultipleDefaultGroups = Array.AsReadOnly(multipleDefaultGroups);
        UndecidedGroups = Array.AsReadOnly(undecidedGroups);
        ViewerHiddenSetCount = viewerHiddenSetCount;
    }

    /// <summary>Gets the source document, with its layer sets.</summary>
    public ModelDocument Source { get; }

    /// <summary>Gets the lowered document, which declares no layer set; <see cref="Source" /> itself when it declared none.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the world content key the source was loaded by, or null when the caller gave none.</summary>
    public string? ModelKey { get; }

    /// <summary>Gets every source layer set with the policy's decision, in declaration order.</summary>
    public IReadOnlyList<WorldSceneLoweredLayerSet> Sets { get; }

    /// <summary>Gets the number of source layer sets; zero when nothing was lowered.</summary>
    public int SetCount => Sets.Count;

    /// <summary>Gets the number of sets whose members the world view draws.</summary>
    public int DrawnSetCount { get; }

    /// <summary>
    ///     Gets the number of sets whose members the world view hides: the alternatives of a group that are not its
    ///     default, and the sets the viewer turned off.
    /// </summary>
    public int HiddenSetCount => Sets.Count - DrawnSetCount;

    /// <summary>Gets the number of sets hidden because the viewer turned them off; part of <see cref="HiddenSetCount" />.</summary>
    public int ViewerHiddenSetCount { get; }

    /// <summary>
    ///     Gets the number of nodes the lowering suppressed: members of hidden sets that no drawn set names, and every
    ///     node under them.
    /// </summary>
    public int HiddenNodeCount { get; }

    /// <summary>
    ///     Gets the exclusive groups with several default-on alternatives, all of which are drawn, in first-declaration
    ///     order.
    /// </summary>
    public IReadOnlyList<string> MultipleDefaultGroups { get; }

    /// <summary>
    ///     Gets the exclusive groups without a default-on alternative, none of which is drawn, in first-declaration
    ///     order.
    /// </summary>
    public IReadOnlyList<string> UndecidedGroups { get; }

    /// <summary>Gets whether the source declared at least one layer set, so <see cref="Document" /> is a lowered copy.</summary>
    public bool IsLowered => Sets.Count > 0;

    /// <summary>Lowers a model's layer sets with the world view's policy.</summary>
    /// <param name="document">The model, as a world's content provider returned it.</param>
    /// <param name="modelKey">The world content key the model was loaded by, kept for the record; null when unknown.</param>
    /// <param name="cancellationToken">Checked while walking sets, members and nodes.</param>
    /// <returns>The lowering, whose <see cref="Document" /> declares no layer set.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">A layer-set member is outside the model's node domain.</exception>
    /// <exception cref="OperationCanceledException">The lowering was canceled.</exception>
    public static WorldSceneLayerLowering Lower(ModelDocument document, string? modelKey = null,
        CancellationToken cancellationToken = default)
    {
        return Lower(document, modelKey, null, cancellationToken);
    }

    /// <summary>Lowers a model's layer sets with the world view's policy, also hiding the sets the viewer turned off.</summary>
    /// <param name="document">The model, as a world's content provider returned it.</param>
    /// <param name="modelKey">The world content key the model was loaded by, kept for the record; null when unknown.</param>
    /// <param name="hiddenSetIds">
    ///     The identities of the sets the viewer turned off, matched by the set's own comparer; null or empty for the
    ///     policy alone. An identity the model does not declare is ignored.
    /// </param>
    /// <param name="cancellationToken">Checked while walking sets, members and nodes.</param>
    /// <returns>The lowering, whose <see cref="Document" /> declares no layer set.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">A layer-set member is outside the model's node domain.</exception>
    /// <exception cref="OperationCanceledException">The lowering was canceled.</exception>
    public static WorldSceneLayerLowering Lower(ModelDocument document, string? modelKey,
        IReadOnlySet<string>? hiddenSetIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var sets = document.LayerSets;
        if (sets.Count == 0)
        {
            return new WorldSceneLayerLowering(document, document, modelKey, [], 0, 0, [], [], 0);
        }

        var groups = new List<string>();
        var defaultsByGroup = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var set in sets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (set.ExclusiveGroup is not { } group)
            {
                continue;
            }

            if (!defaultsByGroup.TryGetValue(group, out var defaults))
            {
                groups.Add(group);
                defaults = 0;
            }

            defaultsByGroup[group] = defaults + (set.DefaultOn ? 1 : 0);
        }

        var nodeCount = document.Nodes.Count;
        var declared = new bool[nodeCount];
        var drawn = new bool[nodeCount];
        var rows = new WorldSceneLoweredLayerSet[sets.Count];
        var drawnSets = 0;
        var viewerHidden = 0;
        for (var index = 0; index < sets.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var set = sets[index];
            var turnedOff = hiddenSetIds?.Contains(set.Id) == true;
            var isDrawn = !turnedOff && (set.ExclusiveGroup is null || set.DefaultOn);
            rows[index] = new WorldSceneLoweredLayerSet(set.Id, set.Label, set.SourceKind, set.Members.Count,
                set.DefaultOn, set.ExclusiveGroup, isDrawn, turnedOff);
            if (isDrawn)
            {
                drawnSets++;
            }

            if (turnedOff)
            {
                viewerHidden++;
            }

            foreach (var member in set.Members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)member >= (uint)nodeCount)
                {
                    throw new InvalidDataException("A layer-set member is outside the model's node domain.");
                }

                declared[member] = true;
                if (isDrawn)
                {
                    drawn[member] = true;
                }
            }
        }

        // A hidden member suppresses its whole subtree, as rest visibility would be inherited.
        var suppressed = new bool[nodeCount];
        var pending = new Stack<int>();
        for (var node = 0; node < nodeCount; node++)
        {
            if (declared[node] && !drawn[node])
            {
                pending.Push(node);
            }
        }

        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (suppressed[node])
            {
                continue;
            }

            if ((node & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            suppressed[node] = true;
            foreach (var child in document.Nodes[node].Children)
            {
                if ((uint)child >= (uint)nodeCount)
                {
                    throw new InvalidDataException("A node's child is outside the model's node domain.");
                }

                pending.Push(child);
            }
        }

        var nodes = new SceneNode[nodeCount];
        var hidden = 0;
        for (var node = 0; node < nodeCount; node++)
        {
            if ((node & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var source = document.Nodes[node];
            if (suppressed[node])
            {
                nodes[node] = Suppress(source);
                hidden++;
            }
            else
            {
                nodes[node] = source;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var lowered = new ModelDocument(document.SourceFormat, document.Name, document.Scenes, nodes, document.Meshes,
                document.Materials, document.Images, document.Samplers, document.Animations, document.DefaultSceneIndex,
                document.SourceIdentity, document.ExtrasJson, document.Skins, document.Diagnostics, document.Units,
                document.SourceBasis, document.NativeStates, null, document.Palettes, document.Cameras)
            { SourceProvenance = document.SourceProvenance, ReflectedFaces = document.ReflectedFaces };
        var multiple = groups.Where(group => defaultsByGroup[group] > 1).ToArray();
        var undecided = groups.Where(group => defaultsByGroup[group] == 0).ToArray();
        return new WorldSceneLayerLowering(document, lowered, modelKey, rows, drawnSets, hidden, multiple, undecided,
            viewerHidden);
    }

    /// <summary>
    ///     Copies a node invisible and without geometry (mesh, skin, morph weights, rigid binding), keeping its name,
    ///     authored transform form, children, camera, presentation, role, provenance and metadata.
    /// </summary>
    /// <param name="source">The source node.</param>
    /// <returns>The suppressed copy, for the same node index.</returns>
    /// <remarks>
    ///     Each transform form keeps its own constructor, so a Granny 2 frame, a linear slot or quaternion components
    ///     still reach pose evaluation as authored; rebuilding one from its matrix would lose its channels. A rigid
    ///     binding requires a mesh, so it goes with the mesh.
    /// </remarks>
    private static SceneNode Suppress(SceneNode source)
    {
        if (source.Granny2Transform is { } granny2)
        {
            return new SceneNode(source.Name, granny2, source.Children, null, source.ExtrasJson,
                null, source.Presentation, null, source.CameraIndex)
            {
                Visible = false, Role = source.Role, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition
            };
        }

        if (source.LocalLinearTrs is { } linear)
        {
            return new SceneNode(source.Name, linear, source.Children, null, source.ExtrasJson,
                null, source.Presentation, null, source.CameraIndex)
            {
                Visible = false, Role = source.Role, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition
            };
        }

        if (source.LocalTrs is { } trs)
        {
            return new SceneNode(source.Name, trs, source.Children, null, source.ExtrasJson,
                null, source.Presentation, null, source.CameraIndex)
            {
                Visible = false, Role = source.Role, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition
            };
        }

        return new SceneNode(source.Name, source.LocalTransform, source.Children, null, source.ExtrasJson,
            null, source.Presentation, null, source.CameraIndex)
        {
            Visible = false, Role = source.Role, Billboard = source.Billboard,
            RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition
        };
    }
}
