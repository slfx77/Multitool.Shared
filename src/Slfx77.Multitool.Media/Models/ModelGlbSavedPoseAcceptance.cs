// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models.Import;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Measures a staged GLB of an animated model by reading the saved file back and sampling its vertices densely
///     against the source document, before the writer publishes the file.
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
///         Each clip is sampled at the times of a <see cref="SceneDenseSampleSchedule" /> built from the union of the
///         source clip's key times and the saved clip's own key times. A saved key inside a source span is then a span
///         end, so the steps fall between saved keys rather than on them; for a clip whose saved keys are the source
///         knots the union adds no time. When the union would exceed the schedule's bound, the clip is sampled at its
///         source key times alone and the measured row says so.
///         <see cref="ModelGlbSavedPoseSelection" /> selects the sampled clips and names every written clip
///         it does not sample; admission calls it too, so the saved-pose row is planned, measured or stated unmeasured
///         for exactly the clips this check samples. Rigid, skinned and native Granny 2 clips are sampled alike: a
///         rigid vertex moves with its node's world matrix, a skinned one with its palette.
///     </para>
///     <para>
///         Source positions come from the source-space evaluator of <see cref="ModelGlbSavedPoseComparison" />, which
///         keeps the source's indices, positions, skins and clips, in source coordinates, and are moved into output
///         coordinates by the planned coordinate-parent matrix (units, export scale and basis). Source and saved
///         draws are paired by their unchanged node index and by the primitive's position among the primitives the
///         writer kept; every pair must have the same vertex count (the mesh index may differ: a reflected placement
///         draws a winding variant of its mesh), and every emitted source draw must have a saved counterpart. Draws
///         the writer did not emit, such as the own mesh of a node whose role suppresses it, are not compared. Only the
///         default scene is compared. The limit is 0.5 mm times the export scale, in output-coordinate units.
///     </para>
///     <para>
///         At the same times and for the same pairs, the vertex normals are compared by
///         <see cref="ModelGlbSavedPoseNormals" /> and reported in their own row
///         (<see cref="ModelGlbSavedNormalFidelity" />), against 0.1 degree: Approximated within, Degraded beyond, and
///         Metadata when no emitted draw has a defined vertex normal. A normal miss is published like a position miss.
///     </para>
///     <para>
///         When the hierarchy proof leaves a node unproved at rest (<see cref="ModelGltfHierarchyProof.IsRestProved" />),
///         the rest pose is compared first, by <see cref="ModelGlbSavedRestPose" /> with the same pairs and limits, and
///         reported in its own two rows (<see cref="ModelGlbSavedRestFidelity" />); a miss there is published too.
///     </para>
///     <para>
///         The reread limits are sized to the staged file and the writer's image budget, not to the importer's
///         defaults, so a correct large export is not refused by the reread itself.
///     </para>
///     <para>
///         Memory: one clip is scheduled and sampled at a time, one pose workspace per side is reused across all times
///         and clips, one scratch array holds the converted source positions of the largest draw, the normal transport
///         keeps one map per palette joint of each sampled skin for the current time, and only the scans' running
///         worst cases are carried from one clip to the next. A miss does not stop the sampling, so the reported
///         worst case covers every checked clip; a non-finite position stops it at the end of its clip.
///     </para>
/// </remarks>
internal sealed class ModelGlbSavedPoseAcceptance
{
    /// <summary>The largest accepted distance from a saved vertex to its source, in metres before scale.</summary>
    internal const double LimitMetres = .0005;

    // Upper allowance for the importer's decoded copies of geometry, JSON and image bytes per staged input byte.
    private const long DecodedBytesPerInputByte = 16;

    private readonly int[] _clips;
    private readonly long _imageWorkingBytes;
    private readonly ModelGltfAnimationMap _map;
    private readonly ModelGlbPlan _plan;
    private readonly bool _rest;
    private readonly ScenePoseEvaluator _source;
    private readonly string? _unsampled;

    /// <summary>Retains the plan, its clip correspondence, the image budget, the source pose and the clips.</summary>
    /// <param name="plan">The exact source-bound plan the writer is publishing.</param>
    /// <param name="map">The original-to-output clip correspondence of the prepared graph.</param>
    /// <param name="imageWorkingBytes">The writer's aggregate image working budget.</param>
    /// <param name="selection">The selection, with at least one sampled clip and its source evaluator.</param>
    private ModelGlbSavedPoseAcceptance(ModelGlbPlan plan, ModelGltfAnimationMap map, long imageWorkingBytes,
        ModelGlbSavedPoseSelection selection)
    {
        _plan = plan;
        _map = map;
        _imageWorkingBytes = imageWorkingBytes;
        _clips = selection.SampledClips.ToArray();
        _source = selection.Source!;
        _unsampled = selection.Unsampled;
        // Admission plans the rest rows by this same test, so the rows and the measurement agree.
        _rest = plan.HierarchyProof is { IsRestProved: false };
    }

    /// <summary>Decides whether a plan needs the saved-pose check.</summary>
    /// <param name="plan">The exact source-bound plan the writer is publishing.</param>
    /// <param name="map">The original-to-output clip correspondence of the prepared graph.</param>
    /// <param name="cancellationToken">Cancels the clip traversal and the source pose admission.</param>
    /// <returns>
    ///     The check to run on the staged file, or null when <see cref="ModelGlbSavedPoseSelection" /> samples no clip,
    ///     so a static model costs nothing. Admission plans the saved-pose row by the same selection: a measured row
    ///     when a clip is sampled, an unmeasured row naming the reason when clips are written and none is sampled.
    /// </returns>
    /// <exception cref="ArgumentNullException">The plan or map is null.</exception>
    /// <exception cref="ArgumentException">The plan does not carry this writer's environment.</exception>
    /// <exception cref="InvalidDataException">A sampled clip has no output animation in the prepared graph.</exception>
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
        var selection = ModelGlbSavedPoseSelection.Select(plan.Document, plan.Layers, plan.Draw, cancellationToken);
        if (selection.SampledClips.Count == 0)
        {
            return null;
        }

        foreach (var clip in selection.SampledClips)
        {
            // Lowering writes every clip this selection names, so a missing output means planning and writing differ.
            if (map.OutputIndex(clip) is null)
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "Clip {0} has standard playback but no output animation, so its saved poses cannot be compared.",
                    clip));
            }
        }

        return new ModelGlbSavedPoseAcceptance(plan, map, environment.MaximumImageWorkingBytes, selection);
    }

    /// <summary>
    ///     Measures the staged file and returns the report with the saved-pose position and normal rows, and the two
    ///     rest rows when the rest pose is measured, replaced by their measured worst cases: Approximated within their
    ///     limits, Degraded beyond them. It runs before the move, so a refusal here publishes nothing.
    /// </summary>
    /// <param name="stagedPath">The complete, closed staged GLB.</param>
    /// <param name="planned">The report the writer will return, holding every planned saved-pose row.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>
    ///     The same rows in the same order with only the saved-pose rows measured, and each miss stated as one
    ///     sentence for the write result's reason (clip positions first), or null when all are within their limits.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Nothing was compared, or a position is not finite in the source or the saved file.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     The file cannot be read back, its draws do not correspond, or the report lacks a planned saved-pose row.
    /// </exception>
    internal (ModelFidelityReport Fidelity, string? Degradation) Report(string stagedPath,
        ModelFidelityReport planned, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagedPath);
        ArgumentNullException.ThrowIfNull(planned);
        cancellationToken.ThrowIfCancellationRequested();
        var measurement = Measure(File.ReadAllBytes(stagedPath), cancellationToken);
        var (position, normal) = Rows(measurement);
        string? degradation = null;
        if (measurement.Scan.ExceedsLimit)
        {
            degradation = measurement.Scan.ExceedanceMessage(ClipName) +
                          ". The file is published with a Degraded saved-pose row.";
        }

        if (measurement.Normals.ExceedsLimit)
        {
            var sentence = measurement.Normals.ExceedanceMessage(ClipName) +
                           ". The file is published with a Degraded saved-pose normal row.";
            degradation = degradation is null ? sentence : degradation + " " + sentence;
        }

        var fidelity = ModelGlbSavedPoseFidelity.Replace(planned, position, cancellationToken);
        fidelity = ModelGlbSavedNormalFidelity.Replace(fidelity, normal, cancellationToken);
        if (measurement.Rest is { } rest)
        {
            fidelity = ModelGlbSavedRestFidelity.Replace(fidelity, rest.PositionRow, rest.NormalRow,
                cancellationToken);
            if (rest.Degradation is { } sentence)
            {
                degradation = degradation is null ? sentence : degradation + " " + sentence;
            }
        }

        return (fidelity, degradation);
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

    /// <summary>Reads saved GLB bytes and returns the normal scan of the same samples as the position scan.</summary>
    /// <param name="saved">The complete saved GLB, borrowed for this call.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>The measured normal scan, within the limit or not.</returns>
    /// <exception cref="InvalidOperationException">A position is not finite, or no vertex was compared.</exception>
    /// <exception cref="InvalidDataException">The file cannot be read back or its draws do not correspond.</exception>
    internal ModelGlbSavedNormalScan SampleNormals(ReadOnlyMemory<byte> saved, CancellationToken cancellationToken)
    {
        return Measure(saved, cancellationToken).Normals;
    }

    /// <summary>Builds the times at which one clip of a saved file is compared with its source.</summary>
    /// <param name="source">The comparison source's clip.</param>
    /// <param name="saved">The saved file's clip, read through its standard channels.</param>
    /// <param name="clip">The source clip index, for the statement.</param>
    /// <returns>
    ///     The schedule of the union of both clips' key times, or of the source key times alone with a statement when
    ///     the union exceeds the schedule's bound.
    /// </returns>
    internal (SceneDenseSampleSchedule Schedule, string? Note) Schedule(SceneAnimation source, SceneAnimation saved,
        int clip)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(saved);
        var keys = ModelGlbSavedPoseSelection.KeyTimes(source);
        var sourceChannels = keys.Count;
        keys.AddRange(ModelGlbSavedPoseSelection.KeyTimes(saved));
        try
        {
            return (new SceneDenseSampleSchedule(keys, source.DurationSeconds), null);
        }
        catch (NotSupportedException)
        {
            // The selection admitted the source key times alone, so their schedule is within the bound.
            keys.RemoveRange(sourceChannels, keys.Count - sourceChannels);
            return (new SceneDenseSampleSchedule(keys, source.DurationSeconds), string.Format(
                CultureInfo.InvariantCulture,
                "Clip {0} '{1}' is sampled at its source key times and the steps between them only: with the saved " +
                "file's own key times its schedule would exceed the dense-sampling bound of {2}, so saved keys that " +
                "lie inside source spans are not all span ends.", clip, ClipName(clip),
                SceneDenseSampleSchedule.MaximumTimes));
        }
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
        return Rows(Measure(saved, cancellationToken)).Position;
    }

    /// <summary>Reads saved GLB bytes and returns both saved-pose rows the writer would report for them.</summary>
    /// <param name="saved">The complete saved GLB, borrowed for this call.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>The measured position row and the measured normal row.</returns>
    /// <exception cref="InvalidOperationException">A position is not finite, or no vertex was compared.</exception>
    /// <exception cref="InvalidDataException">The file cannot be read back or its draws do not correspond.</exception>
    internal (ModelFidelityRow Position, ModelFidelityRow Normal) MeasuredRows(ReadOnlyMemory<byte> saved,
        CancellationToken cancellationToken)
    {
        return Rows(Measure(saved, cancellationToken));
    }

    /// <summary>Builds the measured saved-pose position and normal rows of a measurement of the file.</summary>
    /// <param name="measurement">The measurement, whose position scan measured the file.</param>
    /// <returns>Both rows, each naming any written clip that was not sampled.</returns>
    private (ModelFidelityRow Position, ModelFidelityRow Normal) Rows(Measurement measurement)
    {
        var statement = _unsampled;
        if (measurement.Note is not null)
        {
            statement = statement is null ? measurement.Note : statement + " " + measurement.Note;
        }

        var scan = measurement.Scan;
        var position = ModelGlbSavedPoseFidelity.Measured(scan, measurement.Worst, _clips.Length,
            ClipName(scan.WorstClipIndex), _plan.Options.Scale, statement);
        var normal = ModelGlbSavedNormalFidelity.Measured(measurement.Normals, measurement.WorstNormal,
            _clips.Length, ClipName, statement);
        return (position, normal);
    }

    /// <summary>Names a source clip for a message or row, bounded in length.</summary>
    /// <param name="clip">The source clip index.</param>
    /// <returns>The clip's display name, cut to a fixed length.</returns>
    private string ClipName(int clip)
    {
        return ModelGlbSavedPoseSelection.Shorten(_plan.Document.Animations[clip].Name);
    }

    /// <summary>Reads saved GLB bytes through their glTF channels, compares vertices and locates the worst.</summary>
    /// <param name="saved">The complete saved GLB, borrowed for this call.</param>
    /// <param name="cancellationToken">Cancels reading and sampling.</param>
    /// <returns>
    ///     The measured position scan, within the limit or not, the source draw (node, mesh and primitive) of its worst
    ///     vertex, the normal scan of the same samples with the source draw of its worst vertex, and the statement
    ///     naming the clips sampled at their source key times alone, or null.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     A sampled position is not finite, naming its side, clip, time, instance and vertex; or no vertex was
    ///     compared.
    /// </exception>
    /// <exception cref="InvalidDataException">The file cannot be read back or its draws do not correspond.</exception>
    private Measurement Measure(ReadOnlyMemory<byte> saved, CancellationToken cancellationToken)
    {
        // The comparison keeps the source's node, mesh, primitive and clip indices, so its draws and clips are the
        // source's own.
        var source = _source.Document;
        var document = SceneGlbImporter.Read(saved, "saved-pose acceptance", null,
            Limits(saved.Length, _imageWorkingBytes), true, cancellationToken);
        RequireStandard(document, cancellationToken);
        _map.RequireCounts(source.Animations.Count, _map.PreparedCount, document.Animations.Count);
        // The standard reread carries no node roles, layer sets or billboards, and positions and normals are compared
        // from its stored vertices, so the saved side is evaluated with its geometry retained rather than through the
        // legacy interpretation.
        var savedEvaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(document, true, cancellationToken);
        var sourcePose = _source.CreateWorkspace(source.DefaultSceneIndex, cancellationToken);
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
        // The comparison keeps the original's node, mesh and primitive indices, so the authored normals, raw byte
        // weights and morph normal deltas are read from the original document.
        var normals = new ModelGlbSavedPoseNormals(_plan.Document, root, pairs);
        var normalScan = new ModelGlbSavedNormalScan(ModelGlbSavedNormalFidelity.LimitDegrees);
        // The rest pose is compared before the clips, which pose both workspaces again.
        var rest = _rest
            ? ModelGlbSavedRestPose.Measure(_source, sourcePose, savedEvaluator, savedPose, pairs, root, normals,
                scale, converted, cancellationToken)
            : null;
        string? note = null;
        foreach (var clip in _clips)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var output = _map.OutputIndex(clip)!.Value;
            var (schedule, clipNote) = Schedule(source.Animations[clip], document.Animations[output], clip);
            if (clipNote is not null)
            {
                note = note is null ? clipNote : note + " " + clipNote;
            }

            var times = schedule.Times;
            for (var sample = 0; sample < times.Length; sample++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var seconds = times[sample];
                _source.EvaluateClip(sourcePose, clip, seconds, cancellationToken);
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

                normals.Observe(normalScan, clip, seconds, sourcePose, savedPose, cancellationToken);
            }

            // A non-finite position is a failure to measure: refuse at the end of its clip. A miss is a measurement,
            // so sampling continues and only the running worst case is carried to the next clip.
            if (scan.HasNonFinite)
            {
                scan.ThrowIfUnmeasured(ClipName);
            }
        }

        scan.ThrowIfUnmeasured(ClipName);
        // A measured scan compared at least one finite pair, so its worst instance is a valid source instance. A normal
        // scan that compared nothing has no worst instance; its row is then unmeasured and ignores this one.
        var worstNormal = normalScan.HasWorst
            ? sourcePose.Instances[normalScan.WorstInstanceIndex]
            : sourcePose.Instances[scan.WorstInstanceIndex];
        return new Measurement(scan, sourcePose.Instances[scan.WorstInstanceIndex], normalScan, worstNormal, note,
            rest);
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
    /// <param name="sourcePose">The source workspace of the comparison's default scene.</param>
    /// <param name="savedPose">The saved workspace of the saved default scene.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <returns>Pairs of source and saved instance indices, in source instance order.</returns>
    /// <exception cref="InvalidDataException">
    ///     An emitted source draw has no saved draw, or a paired draw has another vertex count than its source.
    /// </exception>
    private (int Source, int Saved)[] Pair(ScenePoseWorkspace sourcePose, ScenePoseWorkspace savedPose,
        CancellationToken cancellationToken)
    {
        var source = _source.Document;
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
            // A node whose role suppresses its own mesh is posed by the comparison but not emitted, so it is skipped.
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

    /// <summary>One measurement of the saved file: both scans, their worst draws and the schedule statement.</summary>
    /// <param name="Scan">The position scan, which measured the file.</param>
    /// <param name="Worst">The source draw of the worst position.</param>
    /// <param name="Normals">The normal scan of the same samples.</param>
    /// <param name="WorstNormal">The source draw of the worst normal, else of the worst position.</param>
    /// <param name="Note">The statement naming the clips sampled at their source key times alone, or null.</param>
    /// <param name="Rest">The measured rest pose, or null when the hierarchy proof bounds it.</param>
    private sealed record Measurement(
        SceneVertexDeviationScan Scan,
        ScenePoseInstance Worst,
        ModelGlbSavedNormalScan Normals,
        ScenePoseInstance WorstNormal,
        string? Note,
        ModelGlbSavedRestPose? Rest);
}
