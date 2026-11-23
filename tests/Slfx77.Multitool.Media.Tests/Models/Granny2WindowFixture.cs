// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Provides an animated source skin, its GLB destination and the exact correspondence for window tests.</summary>
internal sealed record Granny2WindowFixture(ModelDocument Source, ModelGlbPlan Plan, ModelDocument Written,
    ModelGltfAnimationMap Map)
{
    private static readonly float[] Times = [0, 1];
    private static readonly float[] PointTime = [0];
    private static readonly float[] ZeroTranslation = [0, 0, 0];
    private static readonly float[] InteriorTimes = [0, .5f, 1];
    internal static readonly int[] PreparedSources = [1, 2];
    private static readonly int[] JointNodes = [1, 2, 3, 4];
    private static readonly int[] Slots = [0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3];
    internal static readonly byte[] WeightBytes = [128, 64, 32, 31, 128, 64, 32, 31, 128, 64, 32, 31];

    /// <summary>Builds the actual native-sample, factor, helper-channel and coordinate-root path with retained source maps.</summary>
    internal static Granny2WindowFixture Prepare(CancellationToken token)
    {
        return Prepare(WeightBytes, 1, token);
    }

    /// <summary>Varies only original raw weights or motion magnitude while retaining the complete existing fixture pipeline.</summary>
    internal static Granny2WindowFixture Prepare(byte[] weights, float distance, CancellationToken token)
    {
        return Prepare(weights, distance, false, token);
    }

    /// <summary>Prepares singleton or varying native controls through the same complete fixture pipeline.</summary>
    /// <remarks>An optional writer issues the plan environment, such as one with the internal diagnostic seam set.</remarks>
    internal static Granny2WindowFixture Prepare(byte[] weights, float distance, bool invariantMotion, CancellationToken token,
        ModelGlbWriter? writer = null)
    {
        var source = CreateSource(weights, distance, invariantMotion, token);
        SceneValidation.ValidateStructure(source, token);
        var options = new ModelConvertOptions();
        var coordinates = ModelGltfCoordinates.Plan(source, options, token);
        var layers = ModelGltfLayers.Plan(source, options.Layers, token);
        var draw = ModelGltfDrawSelection.Plan(source, layers, token);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var recipes = new Dictionary<int, ModelGltfAffineNode>
            { [0] = new(source.Nodes.Count, identity, identity, 0, 0) };
        var tracks = new List<ModelGltfGrannySrtTrack>();
        foreach (var clipIndex in PreparedSources)
        {
            var clip = source.Animations[clipIndex];
            var track = clip.MatrixTracks[0];
            var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
            tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, 0, track,
                ModelGltfAnimatedAffineConversion.Lower(input, token)));
        }

        var factors = new ModelGltfGrannySrtPlan(recipes, tracks, [], [0], source);
        var nodes = source.Nodes.Select(node => new SceneNode(node.Name, node.LocalTransform,
            node.Children, node.MeshIndex, skinIndex: node.SkinIndex)).ToArray();
        var meshes = source.Meshes.Select(mesh => new SceneMesh(mesh.Name, mesh.Primitives.Select(primitive =>
            new ScenePrimitive(primitive.Name, primitive.Vertices.Select(vertex =>
                    new SceneVertex(vertex.Position, ModelGltfDirectionStorage.Normal(vertex.Normal), vertex.Color,
                        vertex.TexCoord)),
                primitive.Indices, skinInfluences: primitive.SkinInfluences is { } skin
                    ? new SceneSkinInfluences(skin.InfluencesPerVertex, skin.JointIndices, skin.Weights)
                    : null)))).ToArray();
        var animations = PreparedSources.Select(index => new SceneAnimation("same name", [], transformTracks:
            ModelGltfGrannySrtAnimation.Channels(source, index, factors, [], token), durationSeconds: 1)).ToArray();
        var candidate = Copy(source, nodes, meshes, animations);
        var plan = new ModelGlbPlan(source, new ModelGlbEnvironment(writer ?? new ModelGlbWriter(), 1_048_576), options,
                coordinates, layers, draw, new Dictionary<int, ModelGltfMaterialPlan>(),
                new Dictionary<int, ModelGltfImagePlan>(), recipes, new ModelFidelityReport([], token), [], token)
            { Granny2StaticDestination = candidate, GrannySrt = factors };
        var written = ModelGltfCoordinates.Apply(ModelGltfAffineLowering.Apply(candidate, recipes, token), coordinates,
            token);
        SceneValidation.ValidateStructure(written, token);
        return new Granny2WindowFixture(source, plan, written,
            ModelGltfAnimationMap.Create(source.Animations.Count, PreparedSources, [], token));
    }

    /// <summary>Provides opposed native motion shared by a raw palette and an ordinary drawn descendant.</summary>
    private static ModelDocument CreateSource(byte[] weights, float distance, bool invariantMotion,
        CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc53);
        var vertices = new SceneVertex[]
        {
            new(Vector3.Zero, Vector3.UnitZ * 2, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ * 2, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ * 2, Vector4.One, Vector2.UnitY)
        };
        var skinned = new ScenePrimitive("raw skin", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(Slots, weights));
        var unskinned = new ScenePrimitive("descendant", vertices.Select(static vertex =>
            new SceneVertex(vertex.Position, Vector3.UnitZ, vertex.Color, vertex.TexCoord)), [0, 1, 2]);
        return new ModelDocument("granny2", "animated geometry", [new SceneDefinition("scene", [0, 6])],
            [
                new SceneNode("animated root", frame, [1, 2, 3, 4, 5]),
                new SceneNode("joint", frame), new SceneNode("joint", frame),
                new SceneNode("joint", frame), new SceneNode("joint", frame),
                new SceneNode("descendant", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("skinned", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("skin", [skinned]), new SceneMesh("rigid", [unskinned])], animations:
            [
                new SceneAnimation("same name", [], durationSeconds: 1,
                    events: [new SceneAnimationEvent(0, "metadata-only source")]),
                RawClip(distance, invariantMotion, token), RawClip(-distance, invariantMotion, token)
            ],
            skins: [new SceneSkin("skin", JointNodes, Enumerable.Repeat(Matrix4x4.Identity, 4), 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Retains native translation controls rather than a preconverted ordinary animation.</summary>
    private static SceneAnimation RawClip(float distance, bool invariantMotion, CancellationToken token)
    {
        return new SceneAnimation("same name", [], matrixTracks:
        [
            new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                invariantMotion
                    ? new SceneGrannyCurve(0, 3, PointTime, ZeroTranslation)
                    : new SceneGrannyCurve(1, 3, Times, [0, 0, 0, distance, 0, 0]), null, null,
                SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))
        ], durationSeconds: 1);
    }

    /// <summary>Edits the actual prepared helper translation while leaving the original source and its factor plan intact.</summary>
    internal static ModelDocument ChangeWrittenTranslation(ModelDocument written, float offset,
        bool interiorOnly = false,
        int interiorIntervals = 2)
    {
        var animations = written.Animations.ToArray();
        var original = animations[0];
        var channels = original.TransformTracks.Select(track =>
        {
            if (track.Property != SceneTransformProperty.Translation)
            {
                return track;
            }

            var times = track.Times;
            var values = track.Values.ToArray();
            if (interiorOnly)
            {
                times = interiorIntervals == 2
                    ? InteriorTimes
                    : Enumerable.Range(0, interiorIntervals + 1).Select(index => index / (float)interiorIntervals)
                        .ToArray();
                values = new float[3 * times.Count];
                for (var key = 0; key < times.Count; key++)
                {
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var first = track.Values[axis];
                        var last = track.Values[track.Values.Count - 3 + axis];
                        values[key * 3 + axis] = first + (last - first) * times[key];
                    }

                    if (key > 0 && key < times.Count - 1)
                    {
                        values[key * 3] += offset;
                    }
                }
            }
            else
            {
                for (var key = 0; key < track.Times.Count; key++)
                {
                    values[key * 3] += offset;
                }
            }

            return new SceneTransformTrack(track.NodeIndex, track.Property, times, values, track.Interpolation);
        });
        animations[0] = new SceneAnimation(original.Name, [], transformTracks: channels,
            durationSeconds: original.DurationSeconds);
        return Copy(written, animations: animations);
    }

    /// <summary>Creates finite written channels whose singular normal map cannot yield completed direction evidence.</summary>
    internal static ModelDocument ChangeWrittenScaleToZero(ModelDocument written)
    {
        var animations = written.Animations.ToArray();
        var original = animations[0];
        var channels = original.TransformTracks.Select(track => track.Property == SceneTransformProperty.Scale
            ? new SceneTransformTrack(track.NodeIndex, track.Property, track.Times,
                new float[track.Values.Count], track.Interpolation)
            : track);
        animations[0] = new SceneAnimation(original.Name, [], transformTracks: channels,
            durationSeconds: original.DurationSeconds);
        return Copy(written, animations: animations);
    }

    /// <summary>Changes only explicitly provided immutable fixture domains and keeps coordinate declarations available.</summary>
    internal static ModelDocument Copy(ModelDocument source, IEnumerable<SceneNode>? nodes = null,
        IEnumerable<SceneMesh>? meshes = null, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes ?? source.Nodes,
            meshes ?? source.Meshes,
            animations: animations ?? source.Animations, skins: source.Skins, units: source.Units,
            sourceBasis: source.SourceBasis);
    }

    /// <summary>Reads actual GLB joint indices, weights, inverse binds and animated worlds independently of window evidence.</summary>
    internal static Vector3 ReadSkinPosition(Skin skin, MeshPrimitive primitive, Animation animation, int vertex,
        float seconds)
    {
        var position = primitive.GetVertexAccessor("POSITION").AsVector3Array()[vertex];
        var joints = primitive.GetVertexAccessor("JOINTS_0").AsVector4Array()[vertex];
        var weights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[vertex];
        var result = Vector3.Zero;
        for (var lane = 0; lane < 4; lane++)
        {
            var joint = (int)joints[lane];
            var map = skin.InverseBindMatrices[joint] * skin.Joints[joint].GetWorldMatrix(animation, seconds);
            result += Vector3.Transform(position, map) * weights[lane];
        }

        return result;
    }
}
