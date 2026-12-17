// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks analytic helper bounds without removing the original selector's value or time losses.</summary>
public sealed class ModelGltfAnimatedAffineBridgeTests
{
    /// <summary>Equal rotations, including equivalent signs, retain only endpoint precision for a translation chord.</summary>
    /// <param name="oppositeSign">Whether the last quaternion stores the equivalent negative identity.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualRotationBridgeRetainsSmallEndpointBound(bool oppositeSign)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var first = Endpoint(1, identity, identity, 1e-7);
        var rotation = oppositeSign ? -Quaternion.Identity : Quaternion.Identity;
        var child = identity with { Rotation = rotation };
        var parent = new SceneTrs(new Vector3(2, -3, 4), rotation, Vector3.One);
        var last = Endpoint(MathF.BitIncrement(1), child, parent, 3e-7);

        Assert.True(ModelGltfAnimatedAffineCertificate.TryBoundBridge(first, last, out var error,
            out var childBounds, out var parentBounds));

        Assert.InRange(error, 3e-7, 3.000001e-7);
        for (var step = 0; step <= 8; step++)
        {
            var amount = step / 8f;
            var actualChild =
                Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(first.Child.Rotation, child.Rotation, amount));
            var actualParent =
                Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(first.Parent.Rotation, parent.Rotation, amount));
            actualParent.Translation = parent.Translation * amount;
            AssertMatrixInside(actualChild, childBounds);
            AssertMatrixInside(actualParent, parentBounds);
        }
    }

    /// <summary>The broad fallback still encloses both possible orthogonal quaternion arcs when a hemisphere is unproved.</summary>
    [Fact]
    public void OrthogonalArcKeepsConservativeFallback()
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var first = Endpoint(1, identity, identity, 0);
        var last = Endpoint(MathF.BitIncrement(1), identity with { Rotation = new Quaternion(1, 0, 0, 0) }, identity,
            0);
        Assert.False(ModelGltfAnimatedAffineCertificate.TryBound(first, last, false, out _, out _, out _));

        Assert.True(ModelGltfAnimatedAffineCertificate.TryBoundBridge(first, last, out var error,
            out var childBounds, out _));

        Assert.True(double.IsFinite(error));
        foreach (var sign in new[] { -1f, 1f })
        {
            for (var step = 0; step <= 8; step++)
            {
                var rotation = Quaternion.Slerp(Quaternion.Identity, new Quaternion(sign, 0, 0, 0), step / 8f);
                AssertMatrixInside(Matrix4x4.CreateFromQuaternion(rotation), childBounds);
            }
        }
    }

    /// <summary>Actual source lowering preserves a genuine discontinuity's large value loss and adjacent-float time window.</summary>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact authored key identity selects the selector interval; a tolerance could select its adjacent-float neighbor.")]
    [Fact]
    public void LinearizedSelectorRetainsSourceDeltaAndTimeWithTightHelperBound()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new SceneGrannyCurve(0, 3, [0, .5f, .5f, 1],
            [0, 0, 0, 2, 0, 0, 4, 0, 0, 6, 0, 0]);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, translation, null, cancellationToken: token);
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("jump", [], matrixTracks: [track], durationSeconds: 1);
        var input = ModelGltfGrannySrtInput.Prepare(clip, track, token);

        var result = ModelGltfAnimatedAffineConversion.Lower(input, token);

        Assert.Same(source, result.Source.Source);
        var bridge = Assert.Single(result.Segments, static segment => segment.StartSeconds.Equals(.5f));
        var original = input.Segments[bridge.SourceSegmentIndex];
        Assert.True(original.LinearBridge);
        Assert.Equal(SceneInterpolation.Linear, bridge.Interpolation);
        Assert.Equal(MathF.BitIncrement(.5f), bridge.StopSeconds);
        Assert.True(original.MaximumAbsoluteBridgeError >= 2);
        Assert.Equal(original.MaximumAbsoluteBridgeError, bridge.MaximumAbsoluteBridgeError);
        Assert.Equal(original.MaximumBoundaryShiftSeconds, bridge.MaximumBoundaryShiftSeconds);
        Assert.True(bridge.MaximumBoundaryShiftSeconds > 0);
        Assert.InRange(bridge.MaximumAbsoluteFactorError, 0, 1e-6);
        Assert.True(bridge.MaximumAbsoluteBridgedComponentError >= original.MaximumAbsoluteBridgeError);
        Assert.Equal([0f, 0, 0, 2, 0, 0, 4, 0, 0, 6, 0, 0], translation.ControlPoints);
    }

    /// <summary>Creates exact endpoint references independently from the interval certificate.</summary>
    private static ModelGltfAnimatedAffineEndpoint Endpoint(float seconds, SceneTrs child, SceneTrs parent,
        double error)
    {
        var matrix = child.ToMatrix() * parent.ToMatrix();
        var reference = new SceneClockInterval[16];
        for (var lane = 0; lane < reference.Length; lane++)
        {
            reference[lane] = SceneClockInterval.Exact(matrix[lane / 4, lane % 4]);
        }

        return new ModelGltfAnimatedAffineEndpoint(seconds, child, parent, reference, error);
    }

    /// <summary>Requires all independently evaluated matrix components to lie within the published factor envelope.</summary>
    private static void AssertMatrixInside(Matrix4x4 actual, SceneClockInterval[] enclosure)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(actual[lane / 4, lane % 4], enclosure[lane].Low, enclosure[lane].High);
        }
    }
}
