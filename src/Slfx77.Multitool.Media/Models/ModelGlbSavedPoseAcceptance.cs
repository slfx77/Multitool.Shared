// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models.Import;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Measures a staged GLB of a skinned or native Granny 2 animated model by reading the saved file back and
///     sampling its vertices densely against the source document, before the writer publishes the file.
/// </summary>
/// <remarks>
///     <para>
///         A file whose worst vertex is farther than the limit is still published: the measured saved-pose row is then
///         Degraded and names that vertex, its clip and time. The check refuses the file only when it cannot measure
///         it: the reread fails, the draws do not correspond, no vertex is compared, or a position is not finite in
///         the source or in the saved file. A non-finite saved position is refused rather than reported, because it
///         is not a distance that a row could state, and a file whose skin reaches NaN or infinity is unusable rather
///         than imprecise.
///     </para>
///     <para>
///         The saved side is read with <see cref="SceneGlbImporter" /> in its standard-channels form, so it is
///         evaluated from what any glTF reader uses: the animation channels, the node hierarchy, the inverse bind
///         matrices and JOINTS/WEIGHTS. The Multitool native animation and node carriers are ignored even when
///         present, because a reread through them would replay the source and measure nothing. The pose sampler
///         scales CUBICSPLINE tangents by the key interval as glTF requires, which SharpGLTF's own sampler omits.
///     </para>
///     <para>
///         Each clip is sampled at the times of a <see cref="SceneDenseSampleSchedule" /> built from the source clip's
///         key times. The source evaluator maps clip time through a clip clock and then a track clock, and a clock can
///         loop, so its key times are not clip times in general; a clip or track clock is therefore refused with a
///         clear message rather than sampled at the wrong instants.
///     </para>
///     <para>
///         <see cref="CheckedClips" /> selects the clips, and admission calls it too, so the saved-pose row is planned
///         for exactly the documents this check measures. A document is checked when it has a skin or a native
///         Granny 2 destination; a clip is checked when it has standard playback after the exclusive-layer selection,
///         which is exactly when <see cref="ModelGltfLowering" /> writes it as a standard animation. A metadata-only
///         clip, an omitted exclusive alternative and a clip with only pointer channels are not sampled.
///     </para>
///     <para>
///         Source positions come from <see cref="ScenePoseEvaluator.CreateSourceSpace" /> in source coordinates and are
///         moved into output coordinates by the planned coordinate-parent matrix (units, export scale and basis).
///         Source and saved draws are paired by their unchanged node index and by the primitive's position among the
///         primitives the writer kept; every pair must have the same vertex count (the mesh index may differ: a
///         reflected placement draws a winding variant of its mesh), and every emitted source draw must have a saved
///         counterpart. Draws the writer did not emit are not compared. The limit is 0.5 mm times the
///         export scale, in output-coordinate units.
///     </para>
///     <para>
///         The reread limits are sized to the staged file and the writer's image budget, not to the importer's
///         defaults, so a correct large export is not refused by the reread itself.
///     </para>
///     <para>
///         Memory: one clip is scheduled and sampled at a time, one pose workspace per side is reused across all times
///         and clips, one scratch array holds the converted source positions of the largest draw, and only the scan's
///         running worst case is carried from one clip to the next. A miss does not stop the sampling, so the reported
///         worst case covers every checked clip; a non-finite position stops it at the end of its clip.
///     </para>
/// </remarks>
internal sealed class ModelGlbSavedPoseAcceptance
{
    /// <summary>The largest accepted distance from a saved vertex to its source, in metres before scale.</summary>
    internal const double LimitMetres = .0005;

    private const int MaximumNameLength = 256;

    // Upper allowance for the importer's decoded copies of geometry, JSON and image bytes per staged input byte.
    private const long DecodedBytesPerInputByte = 16;

    private readonly int[] _clips;
    private readonly long _imageWorkingBytes;
    private readonly ModelGltfAnimationMap _map;
    private readonly ModelGlbPlan _plan;

    /// <summary>Retains the plan, its clip correspondence, the image budget and the source clips to sample.</summary>
    /// <param name="plan">The exact source-bound plan the writer is publishing.</param>
    /// <param name="map">The original-to-output clip correspondence of the prepared graph.</param>
    /// <param name="imageWorkingBytes">The writer's aggregate image working budget.</param>
    /// <param name="clips">The original clip indices that <see cref="CheckedClips" /> selected.</param>
    private ModelGlbSavedPoseAcceptance(ModelGlbPlan plan, ModelGltfAnimationMap map, long imageWorkingBytes,
        int[] clips)
    {
        _plan = plan;
        _map = map;
        _imageWorkingBytes = imageWorkingBytes;
        _clips = clips;
    }

    /// <summary>Decides whether a plan needs the saved-pose check and refuses a clock the check cannot map.</summary>
    /// <param name="plan">The exact source-bound plan the writer is publishing.</param>
    /// <param name="map">The original-to-output clip correspondence of the prepared graph.</param>
    /// <param name="cancellationToken">Cancels the clip traversal.</param>
    /// <returns>
    ///     The check to run on the staged file, or null when <see cref="CheckedClips" /> selects no clip, so a static
    ///     model costs nothing. Admission plans the saved-pose row by the same selection.
    /// </returns>
    /// <exception cref="ArgumentNullException">The plan or map is null.</exception>
    /// <exception cref="ArgumentException">The plan does not carry this writer's environment.</exception>
    /// <exception cref="NotSupportedException">A checked clip or one of its tracks has a clock.</exception>
    /// <exception cref="InvalidDataException">A checked clip has no output animation in the prepared graph.</exception>
    internal static ModelGlbSavedPoseAcceptance? Create(ModelGlbPlan plan, ModelGltfAnimationMap map,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(map);
        if (plan.Environment is not ModelGlbEnvironment environment)
        {
            throw new ArgumentException("The plan does not carry the GLB writer's environment.", nameof(plan));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var clips = CheckedClips(plan.Document, plan.Layers, plan.Granny2StaticDestination is not null,
            cancellationToken);
        if (clips.Length == 0)
        {
            return null;
        }

        foreach (var clip in clips)
        {
            // Lowering writes every clip this selection names, so a missing output means planning and writing differ.
            if (map.OutputIndex(clip) is null)
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "Clip {0} has standard playback but no output animation, so its saved poses cannot be compared.",
                    clip));
            }
        }

        return new ModelGlbSavedPoseAcceptance(plan, map, environment.MaximumImageWorkingBytes, clips);
    }

    /// <summary>
    ///     Selects the clips the saved-pose check samples. Admission and <see cref="Create" /> both call this, so the
    ///     planned saved-pose row and the check cannot disagree.
    /// </summary>
    /// <param name="source">The original source document.</param>
    /// <param name="layers">The planned layer selection, which may omit exclusive morph alternatives.</param>
    /// <param name="nativeGranny2">Whether the plan has a native Granny 2 destination.</param>
    /// <param name="cancellationToken">Cancels the clip traversal.</param>
    /// <returns>
    ///     The original indices of the clips with standard playback after the layer selection, in order; empty when the
    ///     document has neither a skin nor a native Granny 2 destination.
    /// </returns>
    /// <exception cref="NotSupportedException">A selected clip or one of its tracks has a clock.</exception>
    /// <remarks>
    ///     A clip is selected by the same test <see cref="ModelGltfLowering" /> uses to write a standard animation, so
    ///     every selected clip has an output animation. A native Granny 2 document is checked even without a skin,
    ///     because its clips are no longer proved by the conversion and the saved file is their only measurement.
    /// </remarks>
    internal static int[] CheckedClips(ModelDocument source, ModelGltfLayerPlan layers, bool nativeGranny2,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (source.Skins.Count == 0 && !nativeGranny2)
        {
            return [];
        }

        // A source whose layer sets, behaviour-bearing node roles or billboards the writer lowers cannot be posed by
        // the shared evaluator without that lowering, so it is not sampled yet (open item of lane C: sample the
        // lowered document). Such a document publishes as it did before the check existed, with no saved-pose row.
        // Vertex normals outside unit length are refused by that evaluator too, though the writer exports them.
        if (RequiresWriterLowering(source) || HasNonUnitVertexNormals(source, cancellationToken))
        {
            return [];
        }

        var clips = new List<int>();
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var animation = source.Animations[clip];
            var selected = ModelGltfExclusiveMorphs.Filter(animation, layers, cancellationToken);
            if (!ModelGltfTransformChannels.HasStandardPlayback(selected, cancellationToken))
            {
                continue;
            }

            if (IsClocked(animation))
            {
                throw new NotSupportedException(string.Format(CultureInfo.InvariantCulture,
                    "Clip {0} '{1}' has a clip or track clock. The saved-pose check cannot map its key times to clip " +
                    "time, so the GLB is not written.", clip, Shorten(animation.Name)));
            }

            clips.Add(clip);
        }

        return clips.ToArray();
    }

    /// <summary>
    ///     Measures the staged file and returns the report with the saved-pose row replaced by the measured worst
    ///     case: Approximated within the limit, Degraded beyond it. It runs before the move, so a refusal here
    ///     publishes nothing.
    /// </summary>
    /// <param name="stagedPath">The complete, closed staged GLB.</param>
    /// <param name="planned">The report the writer will return, holding the planned saved-pose row.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>
    ///     The same rows in the same order with only the saved-pose row measured, and the miss stated as one sentence
    ///     for the write result's reason, or null when every vertex is within the limit.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Nothing was compared, or a position is not finite in the source or the saved file.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     The file cannot be read back, its draws do not correspond, or the report has no planned saved-pose row.
    /// </exception>
    internal (ModelFidelityReport Fidelity, string? Degradation) Report(string stagedPath,
        ModelFidelityReport planned, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagedPath);
        ArgumentNullException.ThrowIfNull(planned);
        cancellationToken.ThrowIfCancellationRequested();
        var (scan, worst) = Measure(File.ReadAllBytes(stagedPath), cancellationToken);
        var row = Row(scan, worst);
        var degradation = scan.ExceedsLimit
            ? scan.ExceedanceMessage(ClipName) + ". The file is published with a Degraded saved-pose row."
            : null;
        return (ModelGlbSavedPoseFidelity.Replace(planned, row, cancellationToken), degradation);
    }

    /// <summary>Reads saved GLB bytes through their glTF channels and compares paired vertices.</summary>
    /// <param name="saved">The complete saved GLB, borrowed for this call.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>The measured scan, holding the worst case and where it occurred, within the limit or not.</returns>
    /// <exception cref="InvalidOperationException">
    ///     A sampled position is not finite, naming its side, clip, time, instance and vertex; or no vertex was
    ///     compared.
    /// </exception>
    /// <exception cref="InvalidDataException">The file cannot be read back or its draws do not correspond.</exception>
    internal SceneVertexDeviationScan Sample(ReadOnlyMemory<byte> saved, CancellationToken cancellationToken)
    {
        return Measure(saved, cancellationToken).Scan;
    }

    /// <summary>Reads saved GLB bytes and returns the saved-pose row the writer would report for them.</summary>
    /// <param name="saved">The complete saved GLB, borrowed for this call.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>The measured row: Approximated within the limit, Degraded beyond it.</returns>
    /// <exception cref="InvalidOperationException">
    ///     A sampled position is not finite, or no vertex was compared.
    /// </exception>
    /// <exception cref="InvalidDataException">The file cannot be read back or its draws do not correspond.</exception>
    internal ModelFidelityRow MeasuredRow(ReadOnlyMemory<byte> saved, CancellationToken cancellationToken)
    {
        var (scan, worst) = Measure(saved, cancellationToken);
        return Row(scan, worst);
    }

    /// <summary>Builds the measured saved-pose row of a scan that measured the file.</summary>
    /// <param name="scan">The measured scan.</param>
    /// <param name="worst">The source draw of its worst vertex.</param>
    /// <returns>The measured row.</returns>
    private ModelFidelityRow Row(SceneVertexDeviationScan scan, ScenePoseInstance worst)
    {
        return ModelGlbSavedPoseFidelity.Measured(scan, worst, _clips.Length, ClipName(scan.WorstClipIndex),
            _plan.Options.Scale);
    }

    /// <summary>Names a source clip for a message or row, bounded in length.</summary>
    /// <param name="clip">The source clip index.</param>
    /// <returns>The clip's display name, cut to a fixed length.</returns>
    private string ClipName(int clip)
    {
        return Shorten(_plan.Document.Animations[clip].Name);
    }

    /// <summary>Reads saved GLB bytes through their glTF channels, compares vertices and locates the worst.</summary>
    /// <param name="saved">The complete saved GLB, borrowed for this call.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>
    ///     The measured scan, within the limit or not, and the source draw (node, mesh and primitive) of its worst
    ///     vertex.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     A sampled position is not finite, naming its side, clip, time, instance and vertex; or no vertex was
    ///     compared.
    /// </exception>
    /// <exception cref="InvalidDataException">The file cannot be read back or its draws do not correspond.</exception>
    private (SceneVertexDeviationScan Scan, ScenePoseInstance Worst) Measure(ReadOnlyMemory<byte> saved,
        CancellationToken cancellationToken)
    {
        var source = _plan.Document;
        var document = SceneGlbImporter.Read(saved, "saved-pose acceptance", null,
            Limits(saved.Length, _imageWorkingBytes), true, cancellationToken);
        RequireStandard(document, cancellationToken);
        _map.RequireCounts(source.Animations.Count, _map.PreparedCount, document.Animations.Count);
        var sourceEvaluator = SourceEvaluator(source, cancellationToken);
        // The reread keeps the file's node roles, layer sets and stored normals; only positions are compared, so the
        // saved side is evaluated with its geometry retained rather than through the legacy interpretation.
        var savedEvaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(document, true, cancellationToken);
        var sourcePose = sourceEvaluator.CreateWorkspace(source.DefaultSceneIndex, cancellationToken);
        var savedPose = savedEvaluator.CreateWorkspace(document.DefaultSceneIndex, cancellationToken);
        var pairs = Pair(sourcePose, savedPose, cancellationToken);
        var largest = 0;
        foreach (var (from, _) in pairs)
        {
            var instance = sourcePose.Instances[from];
            largest = Math.Max(largest,
                source.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Vertices.Count);
        }

        var scale = _plan.Options.Scale;
        var scan = new SceneVertexDeviationScan(LimitMetres * scale, scale);
        var converted = new Vector3[largest];
        var root = _plan.Coordinates.RootTransform;
        foreach (var clip in _clips)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var output = _map.OutputIndex(clip)!.Value;
            var animation = source.Animations[clip];
            var schedule = new SceneDenseSampleSchedule(KeyTimes(animation), animation.DurationSeconds);
            var times = schedule.Times;
            for (var sample = 0; sample < times.Length; sample++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var seconds = times[sample];
                sourceEvaluator.EvaluateClip(sourcePose, clip, seconds, cancellationToken);
                savedEvaluator.EvaluateClip(savedPose, output, seconds, cancellationToken);

                foreach (var (from, to) in pairs)
                {
                    var positions = sourcePose.GetWorldPositions(from).Span;
                    var target = converted.AsSpan(0, positions.Length);
                    for (var vertex = 0; vertex < positions.Length; vertex++)
                    {
                        target[vertex] = Vector3.Transform(positions[vertex], root);
                    }

                    _ = scan.Observe(clip, seconds, from, target, savedPose.GetWorldPositions(to).Span);
                }
            }

            // A non-finite position is a failure to measure: refuse at the end of its clip. A miss is a measurement,
            // so sampling continues and only the running worst case is carried to the next clip.
            if (scan.HasNonFinite)
            {
                scan.ThrowIfUnmeasured(ClipName);
            }
        }

        scan.ThrowIfUnmeasured(ClipName);
        // A measured scan compared at least one finite pair, so its worst instance is a valid source instance.
        return (scan, sourcePose.Instances[scan.WorstInstanceIndex]);
    }

    /// <summary>Sizes the reread's admission limits to the staged file and the writer's image budget.</summary>
    /// <param name="length">The staged file length in bytes.</param>
    /// <param name="imageWorkingBytes">The writer's aggregate image working budget.</param>
    /// <returns>Limits never below the importer defaults.</returns>
    /// <remarks>
    ///     The file was produced by this writer from a source it had already admitted, so the limits only have to
    ///     cover that file: the input and JSON limits are its length, a collection cannot have more entries than the
    ///     file has bytes, an image cannot have more pixels than the writer's image budget holds as RGBA, and the
    ///     decoded budget allows a fixed multiple of the file length plus that image budget.
    /// </remarks>
    private static SceneGlbImportLimits Limits(int length, long imageWorkingBytes)
    {
        var defaults = new SceneGlbImportLimits();
        return new SceneGlbImportLimits
        {
            MaximumInputBytes = Math.Max(defaults.MaximumInputBytes, length),
            MaximumJsonBytes = Math.Max(defaults.MaximumJsonBytes, length),
            MaximumCollectionCount = Math.Max(defaults.MaximumCollectionCount, length),
            MaximumImagePixels = Math.Max(defaults.MaximumImagePixels, imageWorkingBytes / 4),
            MaximumDecodedBytes = Math.Max(defaults.MaximumDecodedBytes,
                checked(DecodedBytesPerInputByte * length + imageWorkingBytes))
        };
    }

    /// <summary>Whether a clip or any of its geometry channels maps clip time through a clock.</summary>
    /// <param name="animation">One source clip.</param>
    /// <returns>True when a clip or track clock is present.</returns>
    private static bool IsClocked(SceneAnimation animation)
    {
        return animation.Clock is not null ||
               animation.TransformTracks.Any(static track => track.Clock is not null) ||
               animation.EulerRotationTracks.Any(static track => track.Clock is not null) ||
               animation.MatrixTracks.Any(static track => track.Clock is not null) ||
               animation.MorphTracks.Any(static track => track.Clock is not null) ||
               animation.MorphTargetTracks.Any(static track => track.Clock is not null);
    }

    /// <summary>Lists the key times of every geometry channel of an unclocked clip, as clip times.</summary>
    /// <param name="animation">One unclocked source clip.</param>
    /// <returns>One key-time list per channel or curve, sharing the source's immutable time lists.</returns>
    /// <remarks>
    ///     A B-spline payload exposes only its start and stop, so its interior knots are reached by the equal steps
    ///     between those times, not sampled exactly.
    /// </remarks>
    private static List<IReadOnlyList<float>> KeyTimes(SceneAnimation animation)
    {
        var keys = new List<IReadOnlyList<float>>();
        foreach (var track in animation.TransformTracks)
        {
            if (track.Spline is { } spline)
            {
                keys.Add([spline.StartSeconds, spline.StopSeconds]);
            }
            else if (track.GrannyCurve is { } curve)
            {
                keys.Add(curve.Times);
            }
            else
            {
                keys.Add(track.Times);
            }
        }

        foreach (var track in animation.EulerRotationTracks)
        {
            keys.Add(Times(track.X));
            keys.Add(Times(track.Y));
            keys.Add(Times(track.Z));
        }

        foreach (var track in animation.MatrixTracks)
        {
            if (track.Granny2Srt is { } granny2)
            {
                AddGranny(keys, granny2.Translation, granny2.Rotation, granny2.ScaleRows);
            }
            else if (track.GrannySrt is { } granny1)
            {
                AddGranny(keys, granny1.Translation, granny1.Rotation, granny1.ScaleRows);
                keys.Add([granny1.StartSeconds, granny1.StopSeconds]);
            }
            else
            {
                keys.Add(track.Times);
            }
        }

        foreach (var track in animation.MorphTracks)
        {
            keys.Add(track.Times);
        }

        foreach (var track in animation.MorphTargetTracks)
        {
            keys.Add(Times(track.Weight));
        }

        return keys;
    }

    /// <summary>Adds the knot times of a Granny transform's present curves.</summary>
    /// <param name="keys">The clip's key-time lists.</param>
    /// <param name="translation">The optional translation curve.</param>
    /// <param name="rotation">The optional rotation curve.</param>
    /// <param name="scaleRows">The scale/shear row curves, possibly empty.</param>
    private static void AddGranny(List<IReadOnlyList<float>> keys, SceneGrannyCurve? translation,
        SceneGrannyCurve? rotation, IReadOnlyList<SceneGrannyCurve> scaleRows)
    {
        if (translation is not null)
        {
            keys.Add(translation.Times);
        }

        if (rotation is not null)
        {
            keys.Add(rotation.Times);
        }

        foreach (var row in scaleRows)
        {
            keys.Add(row.Times);
        }
    }

    /// <summary>Returns a scalar curve's key times, or its start and stop for a B-spline payload.</summary>
    /// <param name="curve">One scalar or vector curve.</param>
    /// <returns>The curve's key times.</returns>
    private static IReadOnlyList<float> Times(SceneCurve curve)
    {
        if (curve.Spline is { } spline)
        {
            return [spline.StartSeconds, spline.StopSeconds];
        }

        return curve.Times;
    }

    /// <summary>Checks that the reread document carries nothing a standard glTF reader would not use.</summary>
    /// <param name="saved">The document read back from the saved file.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <exception cref="InvalidDataException">
    ///     A native frame, matrix clip, transform basis or clock is present.
    /// </exception>
    private static void RequireStandard(ModelDocument saved, CancellationToken cancellationToken)
    {
        foreach (var node in saved.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.Granny2Transform is not null || node.WorldComposition != SceneWorldComposition.Standard)
            {
                throw new InvalidDataException(
                    "The saved file was not read back through standard glTF node transforms.");
            }
        }

        foreach (var animation in saved.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (animation.MatrixTracks.Count != 0 || animation.TransformBases.Count != 0 || animation.Clock is not null)
            {
                throw new InvalidDataException(
                    "The saved file was not read back through standard glTF animation channels.");
            }
        }
    }

    /// <summary>Pairs each emitted source draw with its saved draw by node index and kept-primitive position.</summary>
    /// <param name="sourcePose">The source workspace of the source default scene.</param>
    /// <param name="savedPose">The saved workspace of the saved default scene.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <returns>Pairs of source and saved instance indices, in source instance order.</returns>
    /// <exception cref="InvalidDataException">
    ///     An emitted source draw has no saved draw, or a paired draw has another vertex count than its source.
    /// </exception>
    private (int Source, int Saved)[] Pair(ScenePoseWorkspace sourcePose, ScenePoseWorkspace savedPose,
        CancellationToken cancellationToken)
    {
        var source = _plan.Document;
        var saved = new Dictionary<(int Node, int Primitive), int>();
        for (var index = 0; index < savedPose.Instances.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = savedPose.Instances[index];
            if (instance.NodeIndex < source.Nodes.Count)
            {
                saved[(instance.NodeIndex, instance.PrimitiveIndex)] = index;
            }
        }

        var pairs = new List<(int Source, int Saved)>();
        for (var index = 0; index < sourcePose.Instances.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = sourcePose.Instances[index];
            if (_plan.Draw.NodeMeshIndices[instance.NodeIndex] is null)
            {
                continue;
            }

            var ordinal = Ordinal(_plan.Draw.KeptPrimitiveIndices[instance.MeshIndex], instance.PrimitiveIndex);
            if (ordinal < 0)
            {
                continue;
            }

            // The writer was required to emit this draw, so a missing counterpart is a defect, not a skip.
            if (!saved.TryGetValue((instance.NodeIndex, ordinal), out var match))
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "The saved file has no draw for node {0}, primitive {1} in its default scene, although the " +
                    "writer emitted it, so its vertices cannot be compared.", instance.NodeIndex,
                    instance.PrimitiveIndex));
            }

            var counterpart = savedPose.Instances[match];
            var expected = source.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Vertices.Count;
            var actual = savedPose.Document.Meshes[counterpart.MeshIndex].Primitives[counterpart.PrimitiveIndex]
                .Vertices.Count;
            // The saved mesh index is not compared with the planned one: a reflected placement draws a variant of
            // its mesh with reversed triangle winding (ModelGltfReflectedFaces), which keeps every vertex in place.
            if (actual != expected)
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "The saved draw of node {0}, primitive {1} does not correspond to its source draw, so its " +
                    "vertices cannot be compared.", instance.NodeIndex, instance.PrimitiveIndex));
            }

            pairs.Add((index, match));
        }

        return pairs.ToArray();
    }

    /// <summary>Finds a primitive's position among the kept primitives of its source mesh.</summary>
    /// <param name="kept">The source primitive indices the writer emitted, in output order.</param>
    /// <param name="primitive">One source primitive index.</param>
    /// <returns>The output primitive index, or -1 when the primitive was not emitted.</returns>
    private static int Ordinal(IReadOnlyList<int> kept, int primitive)
    {
        for (var index = 0; index < kept.Count; index++)
        {
            if (kept[index] == primitive)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Bounds a clip name quoted in a message.</summary>
    /// <param name="name">The source clip name.</param>
    /// <returns>The name, cut to a fixed length.</returns>
    private static string Shorten(string name)
    {
        return name.Length <= MaximumNameLength ? name : name[..MaximumNameLength] + "...";
    }

    /// <summary>Creates the evaluator that samples the source document the writer exported.</summary>
    /// <param name="source">The exact source document.</param>
    /// <param name="cancellationToken">Cancels validation and preparation.</param>
    /// <returns>An evaluator in source coordinates.</returns>
    /// <remarks>Source-space evaluation also admits declared joint-local identity binds.</remarks>
    private static ScenePoseEvaluator SourceEvaluator(ModelDocument source, CancellationToken cancellationToken)
    {
        return ScenePoseEvaluator.CreateSourceSpace(source, cancellationToken);
    }

    /// <summary>Whether source-space validation would refuse a vertex normal outside unit length.</summary>
    /// <param name="source">The exact source document.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <returns>True when the legacy pose validation would refuse a normal.</returns>
    private static bool HasNonUnitVertexNormals(ModelDocument source, CancellationToken cancellationToken)
    {
        foreach (var mesh in source.Meshes)
        {
            foreach (var primitive in mesh.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Source-space validation keeps authored normal amplitude for Granny 2 four-weight skins, as here.
                if (primitive.NormalMode != SceneNormalMode.Vertex ||
                    primitive.SkinInfluences?.Granny2FourWeightBytes is not null)
                {
                    continue;
                }

                foreach (var vertex in primitive.Vertices)
                {
                    if (MathF.Abs(vertex.Normal.LengthSquared() - 1) > 0.0001f)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Whether the writer lowers source state the shared pose evaluator cannot interpret by itself.</summary>
    /// <param name="source">The exact source document.</param>
    /// <returns>True for layer sets, a node role other than Transform, or a source billboard.</returns>
    private static bool RequiresWriterLowering(ModelDocument source)
    {
        return source.LayerSets.Count != 0 || source.Nodes.Any(static node =>
            node.Role is not null and not SceneNodeRole.Transform || node.Billboard is not null);
    }
}
