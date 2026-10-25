using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits authored ordering only where the native draw pass can execute its complete meaning.</summary>
internal static class NativeSceneDrawOrderAdmission
{
    /// <summary>Checks selected world priorities and a single sorting rule for each equal-priority group.</summary>
    /// <param name="document">The structurally validated immutable source.</param>
    /// <param name="sceneIndex">The selected scene whose reachable draws will be presented.</param>
    /// <param name="cancellationToken">Cancels traversal before any native resources are allocated.</param>
    /// <exception cref="NotSupportedException">Ordering crosses an unsupported pass or equal-priority rules conflict.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    /// <remarks>
    /// Unspecified opaque/masked ordering means priority zero and authored order. Sky and nonopaque passes retain
    /// their existing policy and cannot declare ordering yet. Time is linear in source materials and reachable
    /// nodes/edges/primitives; auxiliary space is bounded by reachable nodes and distinct selected priorities.
    /// </remarks>
    internal static void Validate(ModelDocument document, int sceneIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!document.Materials.Any(static material => material.RenderState?.DrawOrder is not null ||
                material.RenderState?.ViewDepthOffset is not null))
        {
            return;
        }
        var sorts = new Dictionary<int, SceneDrawSort>();
        var pending = new Stack<(int Node, bool Sky)>();
        foreach (var root in document.Scenes[sceneIndex].RootNodeIndices)
        {
            pending.Push((root, false));
        }
        while (pending.TryPop(out var item))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[item.Node];
            var sky = item.Sky || node.Presentation?.IsSky == true;
            if (node.MeshIndex is { } meshIndex)
            {
                foreach (var primitive in document.Meshes[meshIndex].Primitives)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var material = primitive.MaterialIndex is { } index ? document.Materials[index] : null;
                    var order = material?.RenderState?.DrawOrder;
                    var offset = material?.RenderState?.ViewDepthOffset;
                    if (sky || material?.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive ||
                        material?.TransmissionFactor > 0)
                    {
                        if (order is not null || offset is not null)
                        {
                            throw new NotSupportedException(
                                $"Native node {item.Node} declares ordering or view-depth adjustment outside the opaque/masked world pass.");
                        }
                        continue;
                    }

                    var priority = order?.Priority ?? 0;
                    var sort = order?.Sort ?? SceneDrawSort.Authored;
                    if (sorts.TryGetValue(priority, out var prior) && prior != sort)
                    {
                        throw new NotSupportedException(
                            $"Native world draw priority {priority} has conflicting sorting rules {prior} and {sort}.");
                    }
                    sorts[priority] = sort;
                }
            }

            foreach (var child in node.Children)
            {
                pending.Push((child, sky));
            }
        }
    }

    /// <summary>Validates exact transparent coverage and static sphere authority before native allocation.</summary>
    /// <param name="pose">The exact structurally validated selected placement domain.</param>
    /// <param name="schedule">Optional application declaration; null retains the existing renderer.</param>
    /// <param name="cancellationToken">Cancellation during selected-instance checks.</param>
    /// <exception cref="ArgumentException">The declaration names a different or incomplete placement domain.</exception>
    /// <exception cref="NotSupportedException">The source requires deformation, presentation correction or transmission.</exception>
    internal static void ValidateSchedule(ScenePoseWorkspace pose, NativeSceneDrawSchedule? schedule,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        cancellationToken.ThrowIfCancellationRequested();
        if (schedule is null) return;
        schedule.ValidateBinding(pose.Document, pose.SceneIndex);
        if (pose.Document.Animations.Count != 0 ||
            pose.Document.Nodes.Any(static node => node.Presentation is not null || node.Billboard is not null))
        {
            throw new NotSupportedException("Authored placed spheres require a static scene without presentation corrections.");
        }
        var cursor = 0;
        for (var index = 0; index < pose.Instances.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[index];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var material = primitive.MaterialIndex is { } ordinal ? pose.Document.Materials[ordinal] : null;
            if (instance.SkinIndex is not null || primitive.SkinInfluences is not null ||
                primitive.MorphTargets.Count != 0 || material?.TransmissionFactor > 0 || material?.TransmissionTexture is not null)
            {
                throw new NotSupportedException("Authored sphere scheduling admits rigid nontransmissive placements only.");
            }
            var transparent = material?.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive;
            var hasEntry = cursor < schedule.Entries.Count && schedule.Entries[cursor].InstanceIndex == index;
            if (transparent != hasEntry)
            {
                throw new ArgumentException("The schedule must cover every and only genuine Blend/Additive placement.");
            }
            if (hasEntry)
            {
                if (schedule.Entries[cursor].Instance != instance)
                {
                    throw new ArgumentException("A scheduled placement tuple differs from the original instance.");
                }
                cursor++;
            }
        }
        if (cursor != schedule.Entries.Count)
        {
            throw new ArgumentException("A scheduled placement lies outside the selected instance domain.");
        }
    }

    /// <summary>Requires complete application ownership before any scheduled primitive can bypass stock split blending.</summary>
    /// <param name="pose">The unchanged selected placement domain.</param>
    /// <param name="schedule">Its admitted optional sphere declaration.</param>
    /// <param name="routes">The route owner's immutable declaration snapshot.</param>
    /// <exception cref="NotSupportedException">Coverage, complete submission or source alpha semantics disagree.</exception>
    internal static void ValidateRoutes(ScenePoseWorkspace pose, NativeSceneDrawSchedule? schedule,
        IReadOnlyList<NativeScenePrimitiveDrawRoute> routes)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(routes);
        foreach (var route in routes)
        {
            if (route is null) throw new ArgumentException("A route declaration is null.", nameof(routes));
        }
        if (schedule is null)
        {
            if (routes.Any(static route => route.BlendSubmission == NativeSceneBlendSubmission.Complete))
            {
                throw new NotSupportedException("Complete transparent submission requires an admitted source schedule.");
            }
            return;
        }
        var declared = new Dictionary<(int Mesh, int Primitive), NativeScenePrimitiveDrawRoute>();
        foreach (var route in routes)
        {
            if (route is null || !declared.TryAdd((route.MeshIndex, route.PrimitiveIndex), route))
            {
                throw new ArgumentException("Scheduled route declarations must be nonnull and unique.", nameof(routes));
            }
        }
        foreach (var instance in pose.Instances)
        {
            if (!declared.TryGetValue((instance.MeshIndex, instance.PrimitiveIndex), out var route))
            {
                throw new NotSupportedException("Scheduled scenes cannot fall through to stock draws.");
            }
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var material = primitive.MaterialIndex is { } ordinal ? pose.Document.Materials[ordinal] : null;
            var transparent = material?.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive;
            if (transparent != (route.BlendSubmission == NativeSceneBlendSubmission.Complete))
            {
                throw new NotSupportedException("Complete submission must match genuine Blend/Additive primitives.");
            }
        }
    }

    /// <summary>Preserves stock split blending unless a validated application declaration supplies the complete draw.</summary>
    /// <param name="material">Original material, without changing AlphaMode.</param>
    /// <param name="sky">Whether the primitive is a background draw.</param>
    /// <param name="wireframe">Current wireframe policy.</param>
    /// <param name="route">The exact admitted route, or null for the ordinary shader.</param>
    /// <returns>Whether Shared records the existing opaque and soft fragment passes.</returns>
    internal static bool UsesSplitBlend(SceneMaterial? material, bool sky, bool wireframe,
        NativeScenePrimitiveDrawRoute? route) =>
        route?.BlendSubmission != NativeSceneBlendSubmission.Complete &&
        SceneBlendFragmentPolicy.IsEligible(material, sky, wireframe);

    /// <summary>Preserves opaque complete application color without introducing a wireframe or screen-background fallback.</summary>
    /// <param name="schedule">The admitted optional schedule.</param>
    /// <param name="parameters">The coherent renderer camera and appearance request.</param>
    /// <exception cref="NotSupportedException">A scheduled scene requests an unsupported color policy.</exception>
    internal static void ValidateParameters(NativeSceneDrawSchedule? schedule, SceneRenderParameters parameters)
    {
        if (schedule is not null && (parameters.BackgroundAlpha != 1 || parameters.ScreenBackground is not null ||
                parameters.Wireframe))
        {
            throw new NotSupportedException("Scheduled scenes require opaque complete color without screen backgrounds or wireframe.");
        }
    }
}
