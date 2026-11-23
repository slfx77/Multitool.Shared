// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the independent point model of stored direct actions, without claiming native Blender qualification.</summary>
public sealed class BlendDirectRigEvaluatorTests
{
    private static readonly BlendDirectRigPose IdentityPose = new([0, 0, 0], [1, 0, 0, 0], [1, 1, 1]);
    private static readonly Matrix4x4[] IdentityRest = [Matrix4x4.Identity];

    /// <summary>Shortened playback and switching to a missing-property clip retain the true rest seed without previous-frame state.</summary>
    [Fact]
    public void LinearShortClipAndMissingPropertyUseCopiedControlsAndTrueRest()
    {
        float[] values = [0, 0, 0, 10, 0, 0];
        var channel = Channel(0, "location", [0, .5f], values, ["LINEAR"]);
        var candidate = Candidate(IdentityRest, [-1], [new BlendDirectRigPose([3, 0, 0], [1, 0, 0, 0], [1, 1, 1])],
            [new(0, "same", .5f, [], [channel]), new(1, "same", .5f, [], [])]);
        var evaluator = new BlendDirectRigEvaluator(candidate, TestContext.Current.CancellationToken);
        values[3] = 900;
        var palette = new Matrix4x4[1];
        evaluator.Evaluate(0, .25f, palette, TestContext.Current.CancellationToken);
        Assert.Equal(5f, palette[0].M41);
        evaluator.Evaluate(0, .5f, palette, TestContext.Current.CancellationToken);
        Assert.Equal(10f, palette[0].M41);
        evaluator.Evaluate(1, .5f, palette, TestContext.Current.CancellationToken);
        Assert.Equal(3f, palette[0].M41);
        Assert.Same(candidate, evaluator.Candidate);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.Evaluate(0, .75f, palette, TestContext.Current.CancellationToken));
        Assert.Equal(3f, palette[0].M41);
    }

    /// <summary>Nonuniform time handles require inversion rather than using seconds as the cubic parameter.</summary>
    [Fact]
    public void BezierTimeHandlesAreInvertedBeforeValueEvaluation()
    {
        var channel = Channel(0, "location", [0, 1], [0, 0, 0, 1, 0, 0], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, .25f],
            HandleRightTimes = [.125f, 1],
            HandleLeftValues = [0, 0, 0, 1, 0, 0],
            HandleRightValues = [0, 0, 0, 1, 0, 0]
        };
        var evaluator = Single(channel);
        var palette = new Matrix4x4[1];
        evaluator.Evaluate(0, .265625f, palette, TestContext.Current.CancellationToken);
        Assert.InRange(palette[0].M41, .499999f, .500001f);
    }

    /// <summary>Native free-handle update changes a zero-length time handle even though its value stays unchanged.</summary>
    [Fact]
    public void FreeHandleMinimumMatchesMeasuredNativeCurve()
    {
        var channel = Channel(0, "location", [0, .5f], [0, 0, 0, .7f, .2f, -.4f], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, 0],
            HandleRightTimes = [0, .5f],
            HandleLeftValues = [0, 0, 0, 1, -.2f, 0],
            HandleRightValues = [0, 0, .3f, .7f, .2f, -.4f]
        };
        var palette = new Matrix4x4[1];
        Single(channel).Evaluate(0, .03125f, palette, TestContext.Current.CancellationToken);
        // Blender 5.1.1 b70da489d7f4, FREE handles, curve.update(), frame 1. The stored
        // first right handle is 0.0010000001639127731 frames rather than the supplied zero.
        Assert.InRange(Math.Abs(palette[0].M41 - .328646183013916f), 0, .000001f);
        Assert.InRange(Math.Abs(palette[0].M42 + .04448844864964485f), 0, .000001f);
        Assert.InRange(Math.Abs(palette[0].M43 - .10494976490736008f), 0, .000001f);
    }

    /// <summary>A minimum handle longer than its whole segment is clipped along its tangent, including its value.</summary>
    [Fact]
    public void ShortBezierSpanClipsAdjustedHandlesAlongTheirTangents()
    {
        const float duration = .0005f / 32;
        var channel = Channel(0, "location", [0, duration], [0, 0, 0, 1, 0, 0], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, duration * (2f / 3)],
            HandleRightTimes = [duration / 3, duration],
            HandleLeftValues = [0, 0, 0, -1, 0, 0],
            HandleRightValues = [2, 0, 0, 1, 0, 0]
        };
        var palette = new Matrix4x4[1];
        Single(channel).Evaluate(0, duration * .4f, palette, TestContext.Current.CancellationToken);
        // The expanded tangent lengths are twice the segment. Clipping therefore brings
        // the value handles near 1 and 0: value and time have the same cubic coordinates.
        Assert.InRange(palette[0].M41, .399999f, .400001f);
    }

    /// <summary>The native fuzzy key lookup snaps near a held transition but leaves earlier points on the previous key.</summary>
    [Fact]
    public void ConstantInterpolationKeepsBlenderFuzzyKeyOwnership()
    {
        var evaluator = Single(Channel(0, "location", [0, 1], [0, 0, 0, 10, 0, 0], ["CONSTANT"]));
        var palette = new Matrix4x4[1];
        evaluator.Evaluate(0, (32 - .00005f) / 32, palette, TestContext.Current.CancellationToken);
        Assert.Equal(10f, palette[0].M41);
        evaluator.Evaluate(0, (32 - .0002f) / 32, palette, TestContext.Current.CancellationToken);
        Assert.Equal(0f, palette[0].M41);
    }

    /// <summary>Raw nonunit quaternion controls normalize only at evaluation; negative scale remains an independent pose property.</summary>
    [Fact]
    public void QuaternionAmplitudeAndSignedScaleComposeSeparately()
    {
        var rotation = Channel(0, "rotation_quaternion", [0], [MathF.Sqrt(2), 0, 0, MathF.Sqrt(2)], []);
        var scale = Channel(0, "scale", [0], [-2, 3, 1], []);
        var evaluator = new BlendDirectRigEvaluator(Candidate(IdentityRest, [-1], [IdentityPose],
            [new(0, "rotate", 1, [], [rotation, scale])]), TestContext.Current.CancellationToken);
        var palette = new Matrix4x4[1];
        evaluator.Evaluate(0, .5f, palette, TestContext.Current.CancellationToken);
        Assert.InRange(palette[0].M12, -2.000001f, -1.999999f);
        Assert.InRange(palette[0].M21, -3.000001f, -2.999999f);
        Assert.InRange(Math.Abs(palette[0].M11), 0, .000001f);
    }

    /// <summary>A zero interpolated quaternion follows Blender's X-half-turn fallback, not an invented identity rotation.</summary>
    [Fact]
    public void ZeroQuaternionUsesNativeNormalizationFallback()
    {
        var evaluator = Single(Channel(0, "rotation_quaternion", [0], [0, 0, 0, 0], []));
        var palette = new Matrix4x4[1];
        evaluator.Evaluate(0, .5f, palette, TestContext.Current.CancellationToken);
        Assert.Equal(1f, palette[0].M11);
        Assert.Equal(-1f, palette[0].M22);
        Assert.Equal(-1f, palette[0].M33);
    }

    /// <summary>Parent-first evaluation still returns skin order and caller cancellation leaves an existing palette untouched.</summary>
    [Fact]
    public void FullInheritanceSupportsChildBeforeParentPaletteOrder()
    {
        var actual = new[] { Matrix4x4.CreateRotationY(.4f) * Matrix4x4.CreateTranslation(0, 2, 0), Matrix4x4.Identity };
        var rotation = Channel(1, "rotation_quaternion", [0], [MathF.Sqrt(.5f), 0, 0, MathF.Sqrt(.5f)], []);
        var evaluator = new BlendDirectRigEvaluator(Candidate(actual, [1, -1], [IdentityPose, IdentityPose],
            [new(0, "parent", 1, [], [rotation])]), TestContext.Current.CancellationToken);
        var palette = new Matrix4x4[2];
        evaluator.Evaluate(0, .5f, palette, TestContext.Current.CancellationToken);
        foreach (var matrix in palette)
        {
            Assert.InRange(matrix.M12, .999999f, 1.000001f);
            Assert.InRange(matrix.M21, -1.000001f, -.999999f);
            Assert.InRange(Math.Abs(matrix.M41) + Math.Abs(matrix.M42) + Math.Abs(matrix.M43), 0, .000002f);
        }
        var retained = palette.ToArray();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => evaluator.Evaluate(0, .5f, palette, cancelled.Token));
        Assert.Equal(cancelled.Token, error.CancellationToken);
        Assert.Equal(retained, palette);
    }

    /// <summary>A measured rigid rest remains affine even when general matrix inversion rounds its homogeneous diagonal.</summary>
    [Fact]
    public void RotatedMeasuredRestRetainsAffineStructureDuringInversion()
    {
        var actual = new Matrix4x4(
            .939372718334198f, .3428977429866791f, 7.450580596923828e-9f, 0,
            -.33606261014938354f, .9206479787826538f, -.1986694037914276f, 0,
            -.06812329590320587f, .18662461638450623f, .9800665378570557f, 0,
            .4000000059604645f, -.20000000298023224f, .30000001192092896f, 1);
        var evaluator = new BlendDirectRigEvaluator(Candidate([actual], [-1], [IdentityPose],
            [new(0, "rest", 1, [], [])]), TestContext.Current.CancellationToken);
        var palette = new Matrix4x4[1];
        evaluator.Evaluate(0, .5f, palette, TestContext.Current.CancellationToken);
        var transformed = Vector3.Transform(new Vector3(.4f, -.8f, 1.3f), palette[0]);
        Assert.InRange(Vector3.Distance(transformed, new Vector3(.4f, -.8f, 1.3f)), 0, .000001f);
        Assert.Equal(0, palette[0].M14);
        Assert.Equal(0, palette[0].M24);
        Assert.Equal(0, palette[0].M34);
        Assert.Equal(1, palette[0].M44);
    }

    /// <summary>Creates a one-bone, one-clip point evaluator without native process or scene output.</summary>
    private static BlendDirectRigEvaluator Single(BlendDirectRigChannel channel) =>
        new(Candidate(IdentityRest, [-1], [IdentityPose], [new(0, "clip", 1, [], [channel])]), TestContext.Current.CancellationToken);

    /// <summary>Creates complete serialized control shapes; free handles can be replaced independently by a Bezier case.</summary>
    private static BlendDirectRigChannel Channel(int joint, string property, float[] times, float[] values, string[] modes) =>
        new(joint, property, property == "rotation_quaternion" ? 4 : 3, times, values, modes, times, times, values, values);

    /// <summary>Retains an original source palette independently of the evaluator's traversal order.</summary>
    private static BlendDirectRigActions Candidate(Matrix4x4[] actual, IReadOnlyList<int> parents,
        IReadOnlyList<BlendDirectRigPose> rests, IReadOnlyList<BlendDirectRigAction> clips)
    {
        var nodes = Enumerable.Range(0, actual.Length).Select(index => new SceneNode("bone" + index, actual[index])).ToArray();
        var source = new ModelDocument("fixture", "direct", [new SceneDefinition("scene", Enumerable.Range(0, actual.Length).ToArray())],
            nodes, [], skins: [new SceneSkin("skin", Enumerable.Range(0, actual.Length).ToArray(),
                Enumerable.Repeat(Matrix4x4.Identity, actual.Length).ToArray(), 0)]);
        return new BlendDirectRigActions(source, 0, actual, actual, parents, rests, clips, 0, 0, 0);
    }
}
