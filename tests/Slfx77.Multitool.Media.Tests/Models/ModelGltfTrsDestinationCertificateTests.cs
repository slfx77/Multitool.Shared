// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Animations;
using SharpGLTF.Schema2;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises actual encoded SharpGLTF playback against source-local bounds and independent factor products.</summary>
public sealed class ModelGltfTrsDestinationCertificateTests
{
    /// <summary>
    ///     Equivalent stored signs use the actual weighted branch, retaining a nonzero arithmetic and normalization
    ///     bound.
    /// </summary>
    /// <param name="oppositeSign">Whether the second encoded quaternion uses its equivalent antipodal representation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EncodedEquivalentRotationsUseBoundedWeightedArithmetic(bool oppositeSign)
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new Quaternion(.3f, 0, 0, MathF.Sqrt(1 - .3f * .3f));
        var lastRotation = oppositeSign ? -rotation : rotation;
        var first = new SceneTrs(new Vector3(2, -3, 4), rotation, new Vector3(2, -1, 3));
        var last = first with { Rotation = lastRotation };
        var errors = ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, true,
            ModelGltfTrsDestinationArithmetic.FractionError(2, 3));
        // The old general sine allowance exceeds this useful local budget even though no sine branch executes.
        Assert.InRange(errors.Take(12).Max(), double.Epsilon, .00015);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [2, 3],
        [
            rotation.X, rotation.Y, rotation.Z, rotation.W,
            lastRotation.X, lastRotation.Y, lastRotation.Z, lastRotation.W
        ]);
        var document = new ModelDocument("fixture", "equivalent rotations", [new SceneDefinition("scene", [0])],
            [new SceneNode("factor", first)], [],
            animations: [new SceneAnimation("rotation", [], transformTracks: [track])]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var model = ModelRoot.ReadGLB(stream);
        var node = Assert.Single(model.LogicalNodes);
        var clip = Assert.Single(model.LogicalAnimations);
        var keys = clip.FindRotationChannel(node).GetRotationSampler().GetLinearKeys().ToArray();
        Assert.Equal(rotation, keys[0].Value);
        Assert.Equal(lastRotation, keys[1].Value);
        // Independent real normalized X-axis rotation, rather than another invocation of the native quaternion matrix.
        var angle = 2 * Math.Atan2(rotation.X, rotation.W);
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);
        double[] ideal = [2, 0, 0, 0, 0, -cosine, -sine, 0, 0, -3 * sine, 3 * cosine, 0, 2, -3, 4, 1];
        for (var index = 0; index <= 128; index++)
        {
            var seconds = 2 + index / 128f;
            var actual = node.GetLocalTransform(clip, seconds).Matrix;
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(Math.Abs(actual[lane / 4, lane % 4] - ideal[lane]), 0, errors[lane]);
            }
        }
    }

    /// <summary>Changing stored keys use their proven weighted branch while retaining spherical-reference and timing errors.</summary>
    /// <param name="oppositeSign">Whether the changing second rotation is stored antipodally.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EncodedChangingNearCollinearRotationsRetainSmallCompleteBounds(bool oppositeSign)
    {
        var token = TestContext.Current.CancellationToken;
        var a = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2f);
        var b = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2008f);
        var storedB = oppositeSign ? -b : b;
        var first = new SceneTrs(Vector3.Zero, a, Vector3.One);
        var last = first with { Rotation = storedB };
        var errors = ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, true,
            ModelGltfTrsDestinationArithmetic.FractionError(2, 3));
        Assert.NotEqual(a, b);
        Assert.InRange(errors.Take(12).Max(), double.Epsilon, .000075);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [2, 3],
            [a.X, a.Y, a.Z, a.W, storedB.X, storedB.Y, storedB.Z, storedB.W]);
        var document = new ModelDocument("fixture", "changing weighted rotation", [new SceneDefinition("scene", [0])],
            [new SceneNode("factor", first)], [],
            animations: [new SceneAnimation("rotation", [], transformTracks: [track])]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var model = ModelRoot.ReadGLB(stream);
        var node = Assert.Single(model.LogicalNodes);
        var clip = Assert.Single(model.LogicalAnimations);
        var keys = clip.FindRotationChannel(node).GetRotationSampler().GetLinearKeys().ToArray();
        Assert.Equal(a, keys[0].Value);
        Assert.Equal(storedB, keys[1].Value);
        var angleA = 2 * Math.Atan2(a.Z, a.W);
        var angleB = 2 * Math.Atan2(b.Z, b.W);
        for (var sample = 0; sample <= 128; sample++)
        {
            var seconds = 2 + sample / 128f;
            var angle = angleA + (angleB - angleA) * (seconds - 2d);
            var actual = node.GetLocalTransform(clip, seconds).Matrix;
            Assert.InRange(Math.Abs(actual.M11 - Math.Cos(angle)), 0, errors[0]);
            Assert.InRange(Math.Abs(actual.M12 - Math.Sin(angle)), 0, errors[1]);
            Assert.InRange(Math.Abs(actual.M21 + Math.Sin(angle)), 0, errors[4]);
            Assert.InRange(Math.Abs(actual.M22 - Math.Cos(angle)), 0, errors[5]);
        }

        Assert.NotEqual(node.GetLocalTransform(clip, 2).Matrix, node.GetLocalTransform(clip, 3).Matrix);
    }

    /// <summary>A possible rounded-dot threshold crossing retains the general proof instead of asserting a weighted branch.</summary>
    [Fact]
    public void ChangingEndpointsWithUncertainRoundedDotRetainGeneralBound()
    {
        var first = new SceneTrs(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2f), Vector3.One);
        var last = first with { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2008f) };
        var uncertain = last with
        {
            Rotation = last.Rotation * (1 - 12 * (float)ModelGltfTrsDestinationArithmetic.UnitRoundoff)
        };
        var fraction = ModelGltfTrsDestinationArithmetic.FractionError(0, 1);
        var tight = ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, true, fraction);
        var fallback = ModelGltfTrsDestinationArithmetic.FactorErrors(first, uncertain, true, fraction);
        Assert.True(fallback[0] > tight[0]);
        var angleA = 2 * Math.Atan2(first.Rotation.Z, first.Rotation.W);
        var angleB = 2 * Math.Atan2(uncertain.Rotation.Z, uncertain.Rotation.W);
        for (var sample = 0; sample <= 64; sample++)
        {
            var amount = sample / 64f;
            var actual = new AffineTransform(Vector3.One, Quaternion.Slerp(first.Rotation, uncertain.Rotation, amount),
                Vector3.Zero).Matrix;
            var angle = angleA + (angleB - angleA) * amount;
            Assert.InRange(Math.Abs(actual.M11 - Math.Cos(angle)), 0, fallback[0]);
            Assert.InRange(Math.Abs(actual.M12 - Math.Sin(angle)), 0, fallback[1]);
        }
    }

    /// <summary>
    ///     Equal amplitudes below the exact branch threshold retain the general SLERP proof and its real amplitude
    ///     change.
    /// </summary>
    [Fact]
    public void EquivalentEndpointsBelowLinearThresholdKeepGeneralCertificate()
    {
        var rotation = new Quaternion(.3f, 0, 0, MathF.Sqrt(1 - .3f * .3f));
        var first = new SceneTrs(Vector3.Zero, rotation, Vector3.One);
        var below = first with { Rotation = rotation * .999f };
        Assert.True(Quaternion.Dot(below.Rotation, below.Rotation) <= 1f - 1e-6f);
        var fraction = ModelGltfTrsDestinationArithmetic.FractionError(0, 1);
        var refined = ModelGltfTrsDestinationArithmetic.FactorErrors(first, first, true, fraction);
        var general = ModelGltfTrsDestinationArithmetic.FactorErrors(below, below, true, fraction);
        Assert.True(general[5] > refined[5]);
        var idealCosine = Math.Cos(2 * Math.Atan2(rotation.X, rotation.W));
        for (var index = 0; index <= 64; index++)
        {
            var sample = Quaternion.Slerp(below.Rotation, below.Rotation, index / 64f);
            var actual = new AffineTransform(Vector3.One, sample, Vector3.Zero).Matrix;
            Assert.InRange(Math.Abs(actual.M22 - idealCosine), 0, general[5]);
        }
    }

    /// <summary>
    ///     Full varying rotations, reflected shear and translation survive the actual writer/consumer path within the
    ///     proof.
    /// </summary>
    [Fact]
    public void EncodedVaryingFactorsBoundActualSharpGltfLocalPlayback()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(token);
        var controls = source.Rotation!.ControlPoints.ToArray();
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(local, token);
        var proof = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        var model = Encode(factors, token);
        Assert.Contains(factors.Children.Skip(1), value => value.Rotation != factors.Children[0].Rotation);
        Assert.True(proof.MaximumAbsoluteDestinationError > 0);
        Assert.True(proof.CompleteAbsoluteLocalError >= local.MaximumAbsoluteComponentError);
        Assert.Same(factors, proof.Factors);
        Assert.Equal(controls, source.Rotation.ControlPoints);
        for (var index = 0; index <= 128; index++)
        {
            var seconds = .25f + .5f * index / 128;
            AssertActual(proof, model, seconds, source.Sample(seconds, token));
        }

        // Endpoint holds use the same retained factors; source comparison deliberately stays inside the proven window.
        AssertMatricesEqual(model, -.5f, .25f);
        AssertMatricesEqual(model, .75f, 2);
    }

    /// <summary>The certificate covers SharpGLTF retaining near-unit amplitudes and normalizing larger ones.</summary>
    /// <param name="magnitude">Stored quaternion length selecting opposite sides of the library's 0.00769 tolerance.</param>
    [Theory]
    [InlineData(1.003f)]
    [InlineData(1.02f)]
    public void ConditionalNormalizationBranchesAreBothEnclosed(float magnitude)
    {
        var first = new SceneTrs(new Vector3(2, -3, 4),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f) * magnitude, new Vector3(2, -1, 3));
        var last = first with
        {
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .7f) * magnitude,
            Translation = new Vector3(3, 7, -1), Scale = new Vector3(3, -.5f, 4)
        };
        var error = ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, true,
            ModelGltfTrsDestinationArithmetic.FractionError(2, 3));
        for (var index = 0; index <= 64; index++)
        {
            var amount = index / 64f;
            var sampled = Quaternion.Slerp(first.Rotation, last.Rotation, amount);
            var actual = new AffineTransform(Vector3.Lerp(first.Scale, last.Scale, amount), sampled,
                Vector3.Lerp(first.Translation, last.Translation, amount));
            if (magnitude < 1.01f)
            {
                Assert.Equal(sampled, actual.Rotation);
            }
            else
            {
                Assert.NotEqual(sampled, actual.Rotation);
            }

            // Same-axis quaternion motion has an independent exact-real sine/cosine reference.
            var angle = .3d + .4d * amount;
            var cosine = Math.Cos(angle);
            var sine = Math.Sin(angle);
            var scaleX = first.Scale.X + (last.Scale.X - (double)first.Scale.X) * amount;
            var scaleY = first.Scale.Y + (last.Scale.Y - (double)first.Scale.Y) * amount;
            var matrix = actual.Matrix;
            Assert.InRange(Math.Abs(matrix.M11 - cosine * scaleX), 0, error[0]);
            Assert.InRange(Math.Abs(matrix.M12 - sine * scaleX), 0, error[1]);
            Assert.InRange(Math.Abs(matrix.M21 + sine * scaleY), 0, error[4]);
            Assert.InRange(Math.Abs(matrix.M22 - cosine * scaleY), 0, error[5]);
        }
    }

    /// <summary>Antipodal representations and short normal time intervals retain varying-rotation admission.</summary>
    [Fact]
    public void AntipodalSignsAndAdjacentNormalTimesRemainBounded()
    {
        var first = new SceneTrs(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitY, .2f), Vector3.One);
        var last = first with { Rotation = -Quaternion.CreateFromAxisAngle(Vector3.UnitY, .25f) };
        var fraction = ModelGltfTrsDestinationArithmetic.FractionError(8192, MathF.BitIncrement(8192));
        var errors = ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, true, fraction);
        Assert.All(errors, static error => Assert.True(double.IsFinite(error) && error >= 0));
        Assert.InRange(fraction, 0, 4 * ModelGltfTrsDestinationArithmetic.UnitRoundoff);
    }

    /// <summary>Explicit point windows and cancellation preserve the already prepared immutable source owner.</summary>
    [Fact]
    public void PointWindowAndCancellationPreserveOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(
            SceneGranny1SrtComponentConversion.LowerWindow(source, .5f, .5f, token), token);
        var proof = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        Assert.Single(proof.Factors.Times);
        Assert.Same(source, proof.Factors.Source.Source);
        AssertActual(proof, Encode(factors, token), .5f, source.Sample(.5f, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfTrsDestinationCertificate.Analyze(factors, canceled.Token));
        Assert.Single(factors.Times);
    }

    /// <summary>Source and output clock domains remain distinct while actual retimed playback receives a complete local bound.</summary>
    [Fact]
    public void NonzeroSourceClockRetainsItsOriginalEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [2, 3], [1, 0, 0, 3, 2, 0]), null, cancellationToken: token);
        var clock = new SceneAnimationClock(1, 2, 2, 3, SceneAnimationCycle.Clamp);
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("clock", [], matrixTracks: [track], clock: clock);
        var input = ModelGltfGrannySrtInput.Prepare(clip, track, token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var proof = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        var model = Encode(factors, token);
        Assert.Equal(2f, proof.Factors.Source.Times[0]);
        Assert.Equal(0f, proof.Factors.Times[0]);
        Assert.Same(input, proof.Factors.Input);
        for (var index = 0; index <= 16; index++)
        {
            var seconds = index / 16f;
            AssertActual(proof, model, seconds, source.Sample(clock.Map(seconds), token));
        }
    }

    /// <summary>Selector amplitudes retain their independent bound when actual output interpolation bridges a discontinuity.</summary>
    [Fact]
    public void SelectorBridgeDoesNotLoseItsValueOrTimingEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, 1, 1, 2], [0, 0, 0, 2, 0, 0, 4, 0, 0, 6, 0, 0],
                knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter), null, cancellationToken: token);
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("jump", [], matrixTracks: [track], durationSeconds: 2);
        var input = ModelGltfGrannySrtInput.Prepare(clip, track, token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
        var proof = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
        Assert.True(proof.MaximumAbsoluteBridgeLocalError > proof.MaximumAbsoluteOrdinaryLocalError);
        Assert.Contains(proof.Factors.Segments, static segment => segment.MaximumBoundaryShiftSeconds > 0);
        var model = Encode(factors, token);
        foreach (var seconds in new[] { MathF.BitDecrement(1), 1, MathF.BitIncrement(1), 1.5f, 2 })
        {
            AssertActual(proof, model, seconds, source.Sample(seconds, token));
        }
    }

    /// <summary>Actual pinned key selection admits adjacent playback times, including signed zero and subnormals.</summary>
    [Fact]
    public void AdjacentFloat32TimesUseExactEndpointSelection()
    {
        foreach (var first in new[]
                     { -float.Epsilon, -0f, 0f, float.Epsilon, 8192f, MathF.BitDecrement(float.MaxValue) })
        {
            var last = MathF.BitIncrement(first);
            (float Key, int Value)[] keys = [(first, 0), (last, 1)];
            Assert.Equal(0d, ModelGltfTrsDestinationArithmetic.FractionError(first, last));
            Assert.Equal((0, 1, 0f), keys.FindRangeContainingOffset(first));
            Assert.Equal((1, 1, 0f), keys.FindRangeContainingOffset(last));
        }
    }

    /// <summary>Subnormal differences with real interior playback times are exact; the final quotient alone rounds.</summary>
    /// <param name="firstUnit">First key in units of the smallest positive binary32 value.</param>
    /// <param name="lastUnit">Last key in the same exact integer domain.</param>
    [Theory]
    [InlineData(-2, 1)]
    [InlineData(0, 3)]
    [InlineData(2, 5)]
    [InlineData(-4, -1)]
    public void SubnormalInteriorFractionsFollowActualPinnedSampler(int firstUnit, int lastUnit)
    {
        var first = firstUnit * float.Epsilon;
        var last = lastUnit * float.Epsilon;
        var bound = ModelGltfTrsDestinationArithmetic.FractionError(first, last);
        (float Key, int Value)[] keys = [(first, 0), (last, 1)];
        Assert.Equal(ModelGltfTrsDestinationArithmetic.UnitRoundoff, bound);
        for (var unit = firstUnit; unit <= lastUnit; unit++)
        {
            var (a, b, amount) = keys.FindRangeContainingOffset(unit * float.Epsilon);
            var expected = (unit - (double)firstUnit) / (lastUnit - firstUnit);
            var actual = a + (b - a) * (double)amount;
            Assert.InRange(Math.Abs(actual - expected), 0, bound);
        }
    }

    /// <summary>Invalid time intervals and potentially overflowing affine operations remain explicit refusals.</summary>
    [Fact]
    public void UnqualifiedArithmeticDoesNotProduceEvidence()
    {
        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationArithmetic.FractionError(0, 0));
        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationArithmetic.FractionError(1, 0));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfTrsDestinationArithmetic.FractionError(0, float.PositiveInfinity));
        var first = new SceneTrs(new Vector3(float.MaxValue), Quaternion.Identity, Vector3.One);
        var last = first with { Translation = new Vector3(-float.MaxValue) };
        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, true,
            ModelGltfTrsDestinationArithmetic.FractionError(0, 1)));
    }

    /// <summary>Creates complete typed source motion with nonzero quaternion vector lanes, signed scale and shear.</summary>
    private static SceneGranny1SrtCurve Source(CancellationToken token)
    {
        return new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 2, 3]),
            new SceneGrannyCurve(1, 4, [0, 1], [.05f, .02f, 0, .95f, .06f, .03f, .01f, .98f]),
            [
                new SceneGrannyCurve(1, 3, [0, 1], [2, .125f, 0, 2, .2f, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 3, 0, 0, 3, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 0, -1, 0, 0, -1])
            ], token);
    }

    /// <summary>Runs ordinary GLB encoding, retaining the parsed SharpGLTF graph used by actual local playback.</summary>
    private static ModelRoot Encode(ModelGltfAnimatedAffineResult factors, CancellationToken token)
    {
        var tracks = new List<SceneTransformTrack>();
        for (var node = 0; node < 2; node++)
        {
            var values = node == 0 ? factors.Children : factors.Parents;
            tracks.Add(new SceneTransformTrack(node, SceneTransformProperty.Rotation, factors.Times,
                values.SelectMany(static value => new[]
                    { value.Rotation.X, value.Rotation.Y, value.Rotation.Z, value.Rotation.W })));
            tracks.Add(new SceneTransformTrack(node, SceneTransformProperty.Scale, factors.Times,
                values.SelectMany(static value => new[] { value.Scale.X, value.Scale.Y, value.Scale.Z })));
            tracks.Add(new SceneTransformTrack(node, SceneTransformProperty.Translation, factors.Times,
                values.SelectMany(static value =>
                    new[] { value.Translation.X, value.Translation.Y, value.Translation.Z })));
        }

        var document = new ModelDocument("fixture", "runtime factors", [new SceneDefinition("scene", [1])],
            [new SceneNode("child", factors.Children[0]), new SceneNode("parent", factors.Parents[0], [0])], [],
            animations: [new SceneAnimation("motion", [], transformTracks: tracks)]);
        var graph = SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token);
        var bytes = GltfExporter.Encode(graph, token);
        using var stream = new MemoryStream(bytes, false);
        return ModelRoot.ReadGLB(stream);
    }

    /// <summary>
    ///     Compares exact products of actual Float32 factor matrices without charging an unproved hierarchy
    ///     multiplication.
    /// </summary>
    private static void AssertActual(ModelGltfTrsDestinationResult proof, ModelRoot model, float seconds,
        Matrix4x4 source)
    {
        var clip = Assert.Single(model.LogicalAnimations);
        var child = model.LogicalNodes[0].GetLocalTransform(clip, seconds).Matrix;
        var parent = model.LogicalNodes[1].GetLocalTransform(clip, seconds).Matrix;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var lane = row * 4 + column;
                var a = proof.ChildRuntimeEnvelope.Components[lane];
                var b = proof.ParentRuntimeEnvelope.Components[lane];
                Assert.InRange(child[row, column], a.Low, a.High);
                Assert.InRange(parent[row, column], b.Low, b.High);
                var original = proof.SourceRuntimeLocalEnvelope.Components[lane];
                Assert.InRange(source[row, column], original.Low, original.High);
                double product = 0;
                for (var inner = 0; inner < 4; inner++)
                {
                    product += (double)child[row, inner] * parent[inner, column];
                }

                Assert.InRange(Math.Abs(product - source[row, column]), 0, proof.CompleteAbsoluteLocalError);
            }
        }
    }

    /// <summary>Verifies the actual pinned sampler's unchanged endpoint-held local transforms.</summary>
    private static void AssertMatricesEqual(ModelRoot model, float first, float last)
    {
        var clip = Assert.Single(model.LogicalAnimations);
        foreach (var node in model.LogicalNodes)
        {
            Assert.Equal(node.GetLocalTransform(clip, first).Matrix, node.GetLocalTransform(clip, last).Matrix);
        }
    }
}
