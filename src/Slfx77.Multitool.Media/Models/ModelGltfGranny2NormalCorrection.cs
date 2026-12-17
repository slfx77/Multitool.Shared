// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns destination-only normal morphs for common single-joint native skin palettes.</summary>
/// <remarks>
///     Candidate samples are not fidelity evidence. The unchanged source must still pass the complete rest
///     geometry certificate against the actual emitted morph arithmetic; the GLB writer no longer certifies clip
///     normals: clip positions and normal directions are measured in the saved file. A clip's weights are sampled at
///     its transform key times and ends, then at the times <see cref="ModelGltfGranny2NormalRefinement" /> adds where
///     LINEAR weights leave the corrected normal beyond its allowance inside a span. Other skin profiles retain their
///     existing destination and admission; this owner never drops a placement or source clip.
/// </remarks>
internal sealed class ModelGltfGranny2NormalCorrection
{
    private readonly long _baseBytes;
    private readonly Action<int> _chargeWork;
    private readonly Dictionary<int, int> _joints = [];
    private readonly Matrix4x4 _outputNormal;
    private readonly ModelGlbPlan _plan;
    private readonly CancellationToken _token;
    private readonly Dictionary<(int Clip, int Node), ModelGltfNormalCorrectionTrack> _tracks = [];
    private readonly Dictionary<int, IReadOnlyList<SceneClockInterval>> _windowWeights = [];
    private ModelDocument? _document;
    private ScenePoseEvaluator? _source;
    private ScenePoseWorkspace? _sourcePose;
    private (int? Clip, float First, float Last)? _window;

    /// <summary>Retains source ownership and charges correction preparation to the conversion's existing work budget.</summary>
    internal ModelGltfGranny2NormalCorrection(ModelGlbPlan plan, Action<int> chargeWork, CancellationToken token)
    {
        _plan = plan;
        _chargeWork = chargeWork;
        _token = token;
        _baseBytes = ModelGltfGrannySrtAnimation.BaseBytes(plan.Document, token);
        foreach (var track in plan.GrannySrt.Tracks)
        {
            token.ThrowIfCancellationRequested();
            _baseBytes = checked(_baseBytes + ModelGltfGrannySrtAnimation.FactorBytes(track.Factors));
        }

        if (!Matrix4x4.Invert(plan.Coordinates.RootTransform, out var inverse))
        {
            throw new NotSupportedException("The normal correction output transform is singular.");
        }

        _outputNormal = Matrix4x4.Transpose(inverse);
    }

    /// <summary>Conservative additional storage, including construction copies and abandoned candidate buffers.</summary>
    internal long RetainedBytes { get; private set; }

    /// <summary>Attaches fixed nine-target geometry and independent rest/clip weights to eligible exact placements.</summary>
    /// <param name="derived">Final helper and coordinate topology before normal correction.</param>
    /// <param name="map">Exact original-to-written clip correspondence.</param>
    /// <param name="token">Cancels traversal, source sampling and immutable copies.</param>
    /// <returns>The original destination when no profile is eligible, otherwise a destination-only candidate.</returns>
    internal ModelDocument Prepare(ModelDocument derived, ModelGltfAnimationMap map, CancellationToken token)
    {
        var nodes = derived.Nodes.ToArray();
        var meshes = derived.Meshes.ToList();
        var sourceJoints = new Dictionary<int, int?>();
        for (var node = 0; node < _plan.Document.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            _chargeWork(1);
            if (_plan.Draw.NodeMeshIndices[node] is null || _plan.Document.Nodes[node].SkinIndex is null)
            {
                continue;
            }

            var sourceMesh = _plan.Document.Nodes[node].MeshIndex!.Value;
            if (!sourceJoints.TryGetValue(sourceMesh, out var joint))
            {
                joint = CommonJoint(_plan.Document.Meshes[sourceMesh], token);
                sourceJoints.Add(sourceMesh, joint);
            }

            if (joint is { } selected)
            {
                _joints.Add(node, selected);
            }
        }

        var uncorrectedMeshes = new HashSet<int>();
        for (var node = 0; node < derived.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            _chargeWork(1);
            if (!_joints.ContainsKey(node) && derived.Nodes[node].MeshIndex is { } mesh)
            {
                uncorrectedMeshes.Add(mesh);
            }
        }

        var preparedMeshes = new Dictionary<int, int>();
        for (var node = 0; node < _plan.Document.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (!_joints.ContainsKey(node) || nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            if (preparedMeshes.TryGetValue(mesh, out var existing))
            {
                nodes[node] = WithMorphs(nodes[node], existing, new float[9]);
                continue;
            }

            var original = derived.Meshes[mesh];
            if (original.Primitives.Any(static primitive => primitive.MorphTargets.Count != 0))
            {
                throw new NotSupportedException("Generated native normal correction cannot replace authored morphs.");
            }

            var primitives = new ScenePrimitive[original.Primitives.Count];
            for (var index = 0; index < primitives.Length; index++)
            {
                var primitive = original.Primitives[index];
                _chargeWork(checked(primitive.Vertices.Count * 9));
                ChargeBytes(checked(64L * primitive.Vertices.Count + 8L * primitive.Indices.Count +
                                    8L * (primitive.Attributes.Count + primitive.AdditionalTextureCoordinates.Count) +
                                    8L * (primitive.ExtrasJson?.Length ?? 0) + 4096));
                primitives[index] = WithTargets(primitive,
                    ModelGltfNormalCorrectionBasis.BuildTargets(primitive, ChargeBytes, token));
            }

            var sharedWithUncorrected = uncorrectedMeshes.Contains(mesh);
            var preparedMesh = sharedWithUncorrected ? meshes.Count : mesh;
            var prepared = new SceneMesh(original.Name, primitives, original.ExtrasJson);
            if (sharedWithUncorrected)
            {
                meshes.Add(prepared);
            }
            else
            {
                meshes[mesh] = prepared;
            }

            preparedMeshes.Add(mesh, preparedMesh);
            nodes[node] = WithMorphs(nodes[node], preparedMesh, new float[ModelGltfNormalCorrectionBasis.TargetCount]);
        }

        if (_joints.Count == 0)
        {
            _document = derived;
            return derived;
        }

        var source = SamplingDocument(_plan.Document);
        _source = ScenePoseEvaluator.CreateSourceSpace(source, token);
        _sourcePose = Workspace(_source, token);
        _chargeWork(SamplingWork(source, token));
        _source.EvaluateRest(_sourcePose, token);
        var target = ScenePoseEvaluator.CreateSourceSpace(SamplingDocument(derived), token);
        var pose = Workspace(target, token);
        _chargeWork(SamplingWork(derived, token));
        target.EvaluateRest(pose, token);
        foreach (var (node, joint) in _joints)
        {
            nodes[node] = WithMorphs(nodes[node], nodes[node].MeshIndex!.Value, Weights(derived, pose, node, joint));
        }

        derived = Copy(derived, nodes, meshes, derived.Animations);
        _document = derived;
        for (var clip = 0; clip < _plan.Document.Animations.Count; clip++)
        {
            token.ThrowIfCancellationRequested();
            if (map.PreparedIndex(clip) is not null)
            {
                derived = WithClip(derived, map, clip, [], token);
            }
        }

        return derived;
    }

    /// <summary>
    ///     Samples one clip's correction weights at its key times and clip ends, refines them by sampled angular
    ///     deviation, and keeps other clips.
    /// </summary>
    internal ModelDocument WithClip(ModelDocument derived, ModelGltfAnimationMap map, int clip,
        IReadOnlyList<float> additional, CancellationToken token)
    {
        if (_joints.Count == 0)
        {
            _document = derived;
            return derived;
        }

        var index = map.PreparedIndex(clip) ??
                    throw new NotSupportedException("Normal correction lost its original clip.");
        var animation = derived.Animations[index];
        var times = new SortedSet<float>();
        var stop = (float)ModelGltfGrannySrtInput.Window(_plan.Document.Animations[clip], token).Seconds;
        AddTime(times, stop, 0, token);
        AddTime(times, stop, stop, token);
        foreach (var track in animation.TransformTracks)
        foreach (var time in track.Times)
        {
            AddTime(times, stop, time, token);
        }

        foreach (var node in _joints.Keys)
        {
            if (_tracks.TryGetValue((index, node), out var prior))
            {
                foreach (var time in prior.Track.Times)
                {
                    AddTime(times, stop, time, token);
                }
            }
        }

        foreach (var time in additional)
        {
            AddTime(times, stop, time, token);
        }

        var target = ScenePoseEvaluator.CreateSourceSpace(SamplingDocument(derived), token);
        var pose = Workspace(target, token);
        var samplingWork = checked(SamplingWork(_plan.Document, token) + SamplingWork(derived, token));
        var keys = times.ToArray();
        var values = Sample(derived, (clip, index), keys, (target, pose), samplingWork, token);
        var refinement = new ModelGltfGranny2NormalRefinement(_outputNormal, _chargeWork, ChargeBytes);
        (keys, values) = refinement.Refine(keys, values,
            added => Sample(derived, (clip, index), added, (target, pose), samplingWork, token),
            seconds => Palettes(derived, (clip, index), seconds, (target, pose), samplingWork, token), token);
        var tracks = animation.MorphTracks.Where(track => !_joints.ContainsKey(track.NodeIndex)).ToList();
        foreach (var node in _joints.Keys)
        {
            token.ThrowIfCancellationRequested();
            var track = new SceneMorphTrack(node, 9, keys, values[node]);
            ChargeBytes(64);
            _tracks[(index, node)] = new ModelGltfNormalCorrectionTrack(track, token);
            tracks.Add(track);
        }

        var animations = derived.Animations.ToArray();
        animations[index] = new SceneAnimation(animation.Name, tracks, animation.ExtrasJson,
            animation.TransformTracks, animation.MatrixTracks, animation.DurationSeconds,
            animation.TransformBases, animation.Clock, animation.Timing, animation.Events, animation.SourcePolicy,
            animation.EulerRotationTracks, animation.PropertyTracks, animation.MorphTargetTracks);
        _document = Copy(derived, derived.Nodes, derived.Meshes, animations);
        _window = null;
        _windowWeights.Clear();
        return _document;
    }

    /// <summary>Samples the nine correction weights of every corrected node at the given times.</summary>
    /// <param name="derived">The destination whose palettes the weights correct.</param>
    /// <param name="clips">The original clip index and its prepared index.</param>
    /// <param name="keys">Strictly increasing times within the clip.</param>
    /// <param name="destination">The destination evaluator and its workspace.</param>
    /// <param name="samplingWork">The work charged per sampled time.</param>
    /// <param name="token">Cancels sampling.</param>
    /// <returns>Nine weights per time for every corrected node.</returns>
    private Dictionary<int, float[]> Sample(ModelDocument derived, (int Original, int Prepared) clips,
        IReadOnlyList<float> keys, (ScenePoseEvaluator Evaluator, ScenePoseWorkspace Pose) destination,
        int samplingWork, CancellationToken token)
    {
        ChargeBytes(checked((long)_joints.Count * keys.Count * 9 * sizeof(float) * 3));
        var values = _joints.Keys.ToDictionary(static node => node, _ => new float[keys.Count * 9]);
        for (var key = 0; key < keys.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            _chargeWork(samplingWork);
            _source!.EvaluateClip(_sourcePose!, clips.Original, keys[key], token);
            destination.Evaluator.EvaluateClip(destination.Pose, clips.Prepared, keys[key], token);
            foreach (var (node, joint) in _joints)
            {
                Weights(derived, destination.Pose, node, joint).CopyTo(values[node], key * 9);
            }
        }

        return values;
    }

    /// <summary>Evaluates the source forward and written destination joint matrix of every corrected node.</summary>
    /// <param name="derived">The destination whose palettes the weights correct.</param>
    /// <param name="clips">The original clip index and its prepared index.</param>
    /// <param name="seconds">One probe time within the clip.</param>
    /// <param name="destination">The destination evaluator and its workspace.</param>
    /// <param name="samplingWork">The work charged for the evaluation.</param>
    /// <param name="token">Cancels the evaluation.</param>
    /// <returns>The two matrices per corrected node, copied out of the borrowed palettes.</returns>
    private Dictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)> Palettes(ModelDocument derived,
        (int Original, int Prepared) clips, float seconds,
        (ScenePoseEvaluator Evaluator, ScenePoseWorkspace Pose) destination, int samplingWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _chargeWork(samplingWork);
        _source!.EvaluateClip(_sourcePose!, clips.Original, seconds, token);
        destination.Evaluator.EvaluateClip(destination.Pose, clips.Prepared, seconds, token);
        var result = new Dictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)>(_joints.Count);
        foreach (var (node, joint) in _joints)
        {
            result.Add(node, (_sourcePose!.GetSkinMatrices(_plan.Document.Nodes[node].SkinIndex!.Value).Span[joint],
                destination.Pose.GetSkinMatrices(derived.Nodes[node].SkinIndex!.Value).Span[joint]));
        }

        return result;
    }

    /// <summary>Charges every visit and reserves a distinct tree node and completed array entry before insertion.</summary>
    private void AddTime(SortedSet<float> times, float stop, float value, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _chargeWork(1);
        if (!float.IsFinite(value) || value < 0 || value > stop)
        {
            throw new NotSupportedException("Normal correction knots must fit the complete original clip.");
        }

        if (times.Contains(value))
        {
            return;
        }

        if (times.Count >= ModelGltfAnimatedAffineConversion.MaximumKeys)
        {
            throw new NotSupportedException("Normal correction exceeds the existing complete-key allowance.");
        }

        ChargeBytes(128);
        times.Add(value);
    }

    /// <summary>Counts complete hierarchy and palette visits even when the sampling scene has no drawn instances.</summary>
    private static int SamplingWork(ModelDocument document, CancellationToken token)
    {
        var count = document.Nodes.Count;
        foreach (var skin in document.Skins)
        {
            token.ThrowIfCancellationRequested();
            count = checked(count + skin.JointNodeIndices.Count);
        }

        return count;
    }

    /// <summary>Checks exact owner/primitive correspondence before admitting generated morphs to geometry evidence.</summary>
    internal bool Owns(ModelDocument document, int node, ScenePrimitive primitive)
    {
        return ReferenceEquals(_document, document) && _joints.ContainsKey(node) &&
               document.Meshes[document.Nodes[node].MeshIndex!.Value].Primitives.Contains(primitive);
    }

    /// <summary>Encloses the actual written local normal, including linear weight and morph accumulation arithmetic.</summary>
    internal IReadOnlyList<SceneClockInterval> Enclose(ModelDocument document, int node, Vector3 normal,
        int? preparedClip, float first, float last, CancellationToken token)
    {
        if (!ReferenceEquals(_document, document) || !_joints.ContainsKey(node))
        {
            throw new ArgumentException("Normal correction evidence requires its current exact destination.",
                nameof(document));
        }

        if (preparedClip is { } index &&
            !document.Animations[index].MorphTracks.Contains(_tracks[(index, node)].Track))
        {
            throw new ArgumentException("Normal correction evidence requires its exact emitted channel.",
                nameof(document));
        }

        var window = (preparedClip, first, last);
        if (_window != window)
        {
            _window = window;
            _windowWeights.Clear();
        }

        if (!_windowWeights.TryGetValue(node, out var weights))
        {
            weights = preparedClip is { } clip
                ? _tracks[(clip, node)].Enclose(first, last, token)
                : document.Nodes[node].MorphWeights!.Select(static value => SceneClockInterval.Exact(value)).ToArray();
            _windowWeights.Add(node, weights);
        }

        return ModelGltfNormalCorrectionBasis.EncloseNormal(normal, weights, token);
    }

    /// <summary>Samples candidate coefficients from original forward and actual prepared destination palette matrices.</summary>
    private float[] Weights(ModelDocument destination, ScenePoseWorkspace pose, int node, int joint)
    {
        var source = _sourcePose!.GetSkinMatrices(_plan.Document.Nodes[node].SkinIndex!.Value).Span[joint];
        var target = pose.GetSkinMatrices(destination.Nodes[node].SkinIndex!.Value).Span[joint];
        return ModelGltfNormalCorrectionBasis.Weights(source, _outputNormal, target, _token);
    }

    /// <summary>Admits only complete primitive domains with one identical positive native byte slot; no vertices are omitted.</summary>
    private int? CommonJoint(SceneMesh mesh, CancellationToken token)
    {
        int? selected = null;
        foreach (var primitive in mesh.Primitives)
        {
            if (primitive.SkinInfluences is not { InfluencesPerVertex: 4, Granny2FourWeightBytes: { } raw } skin)
            {
                return null;
            }

            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                token.ThrowIfCancellationRequested();
                _chargeWork(4);
                int? joint = null;
                for (var slot = 0; slot < 4; slot++)
                {
                    var offset = vertex * 4 + slot;
                    if (raw[offset] == 0)
                    {
                        continue;
                    }

                    if (raw[offset] != 255 || joint is not null)
                    {
                        return null;
                    }

                    joint = skin.JointIndices[offset];
                }

                if (joint is null || (selected is not null && joint != selected))
                {
                    return null;
                }

                selected = joint;
            }
        }

        return selected;
    }

    /// <summary>Reserves additional correction memory beside retained original/final factors under the existing shared limit.</summary>
    private void ChargeBytes(long bytes)
    {
        _token.ThrowIfCancellationRequested();
        RetainedBytes = checked(RetainedBytes + bytes);
        var total = checked(RetainedBytes + _baseBytes);
        if (total > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException(
                "Native normal correction and retained factors exceed the shared working allowance.");
        }
    }

    /// <summary>Allocates a hierarchy-only pose bank and charges its reported storage before retaining it.</summary>
    private ScenePoseWorkspace Workspace(ScenePoseEvaluator evaluator, CancellationToken token)
    {
        var pose = evaluator.CreateWorkspace(evaluator.Document.Scenes.Count - 1,
            Math.Max(0,
                ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - _baseBytes - RetainedBytes),
            token, 1);
        ChargeBytes(pose.BufferByteCount);
        return pose;
    }

    /// <summary>Appends an empty sampling scene so palette evaluation allocates no deformed vertex buffers.</summary>
    private static ModelDocument SamplingDocument(ModelDocument document)
    {
        return new ModelDocument(document.SourceFormat,
            document.Name, document.Scenes.Append(new SceneDefinition("normal-correction-sampling", [])),
            document.Nodes, document.Meshes, document.Materials, document.Images, document.Samplers,
            document.Animations, document.DefaultSceneIndex, document.SourceIdentity, document.ExtrasJson,
            document.Skins, document.Diagnostics, document.Units, document.SourceBasis, document.NativeStates,
            document.LayerSets, document.Palettes, document.Cameras);
    }

    /// <summary>Copies an already ordinary node while preserving its full presentation and authored fields.</summary>
    private static SceneNode WithMorphs(SceneNode node, int mesh, IEnumerable<float> weights)
    {
        return node.LocalTrs is { } trs
            ? new SceneNode(node.Name, trs, node.Children, mesh, node.ExtrasJson, node.SkinIndex,
                node.Presentation, weights, node.CameraIndex)
            {
                Visible = node.Visible, Role = node.Role, RestPoseProvenance = node.RestPoseProvenance,
                Billboard = node.Billboard, WorldComposition = node.WorldComposition,
                RigidSkinBinding = node.RigidSkinBinding
            }
            : new SceneNode(node.Name, node.LocalTransform, node.Children, mesh, node.ExtrasJson, node.SkinIndex,
                node.Presentation, weights, node.CameraIndex)
            {
                Visible = node.Visible, Role = node.Role, RestPoseProvenance = node.RestPoseProvenance,
                Billboard = node.Billboard, WorldComposition = node.WorldComposition,
                RigidSkinBinding = node.RigidSkinBinding
            };
    }

    /// <summary>Preserves every ordinary primitive field while adding only owned normal-delta targets.</summary>
    private static ScenePrimitive WithTargets(ScenePrimitive value, IReadOnlyList<SceneMorphTarget> targets)
    {
        return new ScenePrimitive(value.Name, value.Vertices, value.Indices, value.MaterialIndex, value.ColorEncoding,
            targets,
            value.ExtrasJson, value.SkinInfluences, value.Tangents, value.AdditionalTextureCoordinates,
            value.NormalMode)
        {
            Faces = value.Faces, PointIndices = value.PointIndices, Attributes = value.Attributes,
            PrimaryColorAttributeIndex = value.PrimaryColorAttributeIndex, Purpose = value.Purpose,
            NormalProvenance = value.NormalProvenance
        };
    }

    /// <summary>Publishes an immutable candidate while retaining unrelated document resources and provenance.</summary>
    private static ModelDocument Copy(ModelDocument source, IEnumerable<SceneNode> nodes,
        IEnumerable<SceneMesh> meshes, IEnumerable<SceneAnimation> animations)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes, meshes, source.Materials,
                source.Images,
                source.Samplers, animations, source.DefaultSceneIndex, source.SourceIdentity, source.ExtrasJson,
                source.Skins, source.Diagnostics, source.Units, source.SourceBasis, source.NativeStates,
                source.LayerSets, source.Palettes, source.Cameras)
            { SourceProvenance = source.SourceProvenance, ReflectedFaces = source.ReflectedFaces };
    }
}
