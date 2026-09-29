using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Samples actual serialized standard channels against independent geometric expectations.</summary>
public sealed class SceneAnimationFidelityTests
{
    /// <summary>TRS channels compose in the declared order and target exact instances despite duplicate clip labels.</summary>
    [Fact]
    public void LinearRotationAndStepScaleProduceIndependentSampledPoses()
    {
        var source = new ModelDocument("fixture", "trs", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0),
                new SceneNode("same", new SceneTrs(new Vector3(50, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            [TriangleMesh()], animations:
            [
                new SceneAnimation("same", [], transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 4, 0, 0]),
                    new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2], [0, 0, 0, 1, 0, 0, 1, 0]),
                    new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 2], [2, 3, 4, 4, 5, 6],
                        SceneInterpolation.Step)
                ]),
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 4], [50, 0, 0, 54, 0, 0])])
            ]);
        var model = RoundTrip(source);
        Assert.Equal(2, model.LogicalAnimations.Count);
        Assert.Equal("same", model.LogicalAnimations[0].Name);
        Assert.Equal("same", model.LogicalAnimations[1].Name);
        var firstClip = model.LogicalAnimations[0];
        var otherClip = model.LogicalAnimations[1];
        AssertNear(new Vector3(2, 2, 0),
            Vector3.Transform(Vector3.UnitX, model.LogicalNodes[0].GetLocalTransform(firstClip, 1).Matrix));
        AssertNear(new Vector3(-1, 0, 0),
            Vector3.Transform(Vector3.UnitY, model.LogicalNodes[0].GetLocalTransform(firstClip, 1).Matrix));
        AssertNear(new Vector3(50, 0, 0),
            Vector3.Transform(Vector3.Zero, model.LogicalNodes[1].GetLocalTransform(firstClip, 1).Matrix));
        AssertNear(new Vector3(51, 0, 0),
            Vector3.Transform(Vector3.Zero, model.LogicalNodes[1].GetLocalTransform(otherClip, 1).Matrix));
        AssertNear(new Vector3(12, 20, 30),
            Vector3.Transform(Vector3.UnitX, model.LogicalNodes[0].GetLocalTransform(otherClip, 1).Matrix));
        AssertNear(Vector3.Zero,
            Vector3.Transform(Vector3.UnitX, model.LogicalNodes[0].GetLocalTransform(firstClip, 2).Matrix));
        AssertNear(new Vector3(2, 2, 0),
            Vector3.Transform(Vector3.UnitX, model.LogicalNodes[0].GetLocalTransform(firstClip, 1).Matrix));
    }

    /// <summary>Unequal tangents and a two-second interval expose tangent loss, reversal and missing time scaling.</summary>
    [Fact]
    public void CubicTranslationRetainsDerivativesAndSamplesHermitePose()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [1, 3],
        [
            0, 0, 0, 2, 0, 0, 4, 0, 0,
            -2, 0, 0, 6, 0, 0, 0, 0, 0
        ], SceneInterpolation.CubicSpline);
        var model = RoundTrip(TransformScene(track, 9));
        var clip = Assert.Single(model.LogicalAnimations);
        Assert.Equal(9, clip.Extras!["multitoolDurationSeconds"]!.GetValue<float>());
        var keys = clip.FindTranslationChannel(model.LogicalNodes[0]).GetTranslationSampler().GetCubicKeys().ToArray();
        Assert.Equal(new float[] { 1, 3 }, keys.Select(static key => key.Key));
        Assert.Equal(Vector3.Zero, keys[0].Value.Item1);
        Assert.Equal(new Vector3(2, 0, 0), keys[0].Value.Item2);
        Assert.Equal(new Vector3(4, 0, 0), keys[0].Value.Item3);
        Assert.Equal(new Vector3(-2, 0, 0), keys[1].Value.Item1);
        Assert.Equal(new Vector3(6, 0, 0), keys[1].Value.Item2);
        Assert.Equal(Vector3.Zero, keys[1].Value.Item3);
        Assert.Equal(5.5f, Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.X,
            keys[0].Value.Item3.X, keys[1].Value.Item2.X, keys[1].Value.Item1.X, 2));
        Assert.Equal(6.3125f, Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.X,
            keys[0].Value.Item3.X, keys[1].Value.Item2.X, keys[1].Value.Item1.X, 2.5f));
        Assert.Equal(2, Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.X,
            keys[0].Value.Item3.X, keys[1].Value.Item2.X, keys[1].Value.Item1.X, 0));
        Assert.Equal(6, Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.X,
            keys[0].Value.Item3.X, keys[1].Value.Item2.X, keys[1].Value.Item1.X, 8));
        Assert.Equal(4, track.Values[6]);
        Assert.Equal(-2, track.Values[9]);
    }

    /// <summary>Cubic rotation interpolates authored derivatives and normalizes the sampled quaternion only.</summary>
    [Fact]
    public void CubicQuaternionTangentsProduceExpectedRotatedPoint()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [1, 3],
        [
            0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 2, 0,
            0, 0, 0, -1, 0, 0, 1, 0, 0, 0, 0, 0
        ], SceneInterpolation.CubicSpline);
        var model = RoundTrip(TransformScene(track));
        var clip = Assert.Single(model.LogicalAnimations);
        var keys = clip.FindRotationChannel(model.LogicalNodes[0]).GetRotationSampler().GetCubicKeys().ToArray();
        Assert.Equal(new float[] { 1, 3 }, keys.Select(static key => key.Key));
        Assert.Equal(default, keys[0].Value.Item1);
        Assert.Equal(Quaternion.Identity, keys[0].Value.Item2);
        Assert.Equal(new Quaternion(0, 0, 2, 0), keys[0].Value.Item3);
        Assert.Equal(new Quaternion(0, 0, 0, -1), keys[1].Value.Item1);
        Assert.Equal(new Quaternion(0, 0, 1, 0), keys[1].Value.Item2);
        Assert.Equal(default, keys[1].Value.Item3);
        var rotation = Quaternion.Normalize(new Quaternion(
            Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.X, keys[0].Value.Item3.X, keys[1].Value.Item2.X,
                keys[1].Value.Item1.X, 2),
            Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.Y, keys[0].Value.Item3.Y, keys[1].Value.Item2.Y,
                keys[1].Value.Item1.Y, 2),
            Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.Z, keys[0].Value.Item3.Z, keys[1].Value.Item2.Z,
                keys[1].Value.Item1.Z, 2),
            Hermite(keys[0].Key, keys[1].Key, keys[0].Value.Item2.W, keys[0].Value.Item3.W, keys[1].Value.Item2.W,
                keys[1].Value.Item1.W, 2)));
        // Midpoint Hermite quaternion is (0,0,1,.75); normalization gives this exact rotation.
        AssertNear(new Vector3(-.28f, .96f, 0), Vector3.Transform(Vector3.UnitX, rotation));
        Assert.Equal(2, track.Values[10]);
        Assert.Equal(-1, track.Values[15]);
    }

    /// <summary>All twelve morph values and both tangent vectors survive, including target eleven.</summary>
    [Fact]
    public void CubicMorphTangentsBeyondEightTargetsProduceExpectedDeformation()
    {
        var values = new float[72];
        values[12] = .25f;
        values[23] = .5f;
        values[24] = 1;
        values[35] = -.5f;
        values[36] = -.5f;
        values[47] = .25f;
        values[48] = .75f;
        values[59] = .25f;
        var targets = Enumerable.Range(0, 12).Select(index => new SceneMorphTarget("same",
            Enumerable.Repeat(index == 0 ? new Vector3(0, 0, 2) : index == 11 ? new Vector3(4, 0, 0) : Vector3.Zero,
                3))).ToArray();
        var primitive = new ScenePrimitive("same", Vertices(), [0, 1, 2], morphTargets: targets);
        var source = new ModelDocument("fixture", "morph", [new SceneDefinition("same", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("same", [primitive])], animations:
            [new SceneAnimation("same", [new SceneMorphTrack(0, 12, [0, 2], values, SceneInterpolation.CubicSpline)])]);
        var model = RoundTrip(source);
        var sampler = model.LogicalAnimations[0].FindMorphChannel(model.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
        var keys = sampler.GetCubicKeys().ToArray();
        Assert.Equal(new float[] { 0, 2 }, keys.Select(static key => key.Key));
        Assert.Equal(values,
            keys.SelectMany(static key => key.Value.Item1.Concat(key.Value.Item2).Concat(key.Value.Item3)));
        Assert.Equal(1, keys[0].Value.Item3[0]);
        Assert.Equal(-.5f, keys[0].Value.Item3[11]);
        Assert.Equal(-.5f, keys[1].Value.Item1[0]);
        Assert.Equal(.25f, keys[1].Value.Item1[11]);
        Assert.Equal(12, keys[0].Value.Item2.Length);
        Assert.Equal(12, keys[1].Value.Item2.Length);
        var weights = Enumerable.Range(0, 12).Select(index => Hermite(keys[0].Key, keys[1].Key,
            keys[0].Value.Item2[index], keys[0].Value.Item3[index], keys[1].Value.Item2[index],
            keys[1].Value.Item1[index], 1)).ToArray();
        Assert.Equal(12, weights.Length);
        Assert.Equal(.875f, weights[0]);
        Assert.Equal(.1875f, weights[11]);
        Assert.All(weights[1..11], static weight => Assert.Equal(0, weight));
        var output = model.LogicalMeshes[0].Primitives[0];
        var displaced = output.GetVertexAccessor("POSITION").AsVector3Array()[2] +
                        output.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array()[2] * weights[0] +
                        output.GetMorphTargetAccessors(11)["POSITION"].AsVector3Array()[2] * weights[11];
        Assert.Equal(new Vector3(.75f, 1, 1.75f), displaced);
        Assert.Null(model.LogicalAnimations[0].FindMorphChannel(model.LogicalNodes[1]));
    }

    /// <summary>A single explicit TRS node keeps base channels unambiguous.</summary>
    private static ModelDocument TransformScene(SceneTransformTrack track, float? duration = null)
    {
        return new ModelDocument("fixture", "cubic",
            [new SceneDefinition("scene", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [new SceneAnimation("same", [], transformTracks: [track], durationSeconds: duration)]);
    }

    /// <summary>Rigid geometry is shared by two independently targeted instances.</summary>
    private static SceneMesh TriangleMesh()
    {
        return new SceneMesh("same", [new ScenePrimitive("same", Vertices(), [0, 1, 2])]);
    }

    /// <summary>Three nondegenerate vertices give sampled transformations visible spatial meaning.</summary>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Quaternion arithmetic is compared at a geometric tolerance, not by sign-sensitive component equality.</summary>
    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .00001f);
    }

    /// <summary>
    ///     Evaluates parsed derivative keys using glTF Appendix C, independently of the writer and reader curve
    ///     implementation.
    /// </summary>
    /// <remarks>SharpGLTF 1.0.6's convenience cubic sampler omits the interval multiplier; its raw decoded keys remain usable.</remarks>
    private static float Hermite(float firstTime, float lastTime, float firstValue, float outgoing,
        float lastValue, float incoming, float seconds)
    {
        var duration = lastTime - firstTime;
        var t = Math.Clamp((seconds - firstTime) / duration, 0, 1);
        var t2 = t * t;
        var t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * firstValue + (t3 - 2 * t2 + t) * duration * outgoing +
               (-2 * t3 + 3 * t2) * lastValue + (t3 - t2) * duration * incoming;
    }

    /// <summary>Inspects the actual binary output through the independent schema parser.</summary>
    private static ModelRoot RoundTrip(ModelDocument source)
    {
        return ModelRoot.ParseGLB(GltfExporter.Encode(
            SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken));
    }
}
