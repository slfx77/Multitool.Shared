// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises analytic helper conversion against source playback and actual standard GLB channel storage.</summary>
public sealed class ModelGltfAnimatedAffineConversionTests
{
    /// <summary>Nearly repeated singular values retain certified complete matrix chords despite opposing helper rotations.</summary>
    /// <param name="angle">The nontrivial initial rotation around an oblique axis.</param>
    [Theory]
    [InlineData(.31f)]
    [InlineData(.73f)]
    [InlineData(1.27f)]
    public void NearlyIsotropicRawRotationKeepsCertifiedMatrixChords(float angle)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, 2, 3));
        var first = Quaternion.CreateFromAxisAngle(axis, angle) * 1.0000001f;
        var last = Quaternion.CreateFromAxisAngle(axis, angle + .0001f) * 1.0000001f;
        float[] controls = [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W];
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 1], controls), null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, source);
        float[] times = [0, .5f, 1];
        var values = new float[times.Length * 16];
        for (var key = 0; key < times.Length; key++)
        {
            var matrix = source.SampleFrame(times[key], token).ComposeWorld(Matrix4x4.Identity, token);
            for (var lane = 0; lane < 16; lane++)
            {
                values[key * 16 + lane] = matrix[lane / 4, lane % 4];
            }
        }

        var input = new ModelGltfAnimatedAffineInput(track, times, values, token);

        var result = ModelGltfAnimatedAffineConversion.Lower(input, token);

        Assert.Same(input, result.Input);
        Assert.Same(track, input.CandidateSource);
        Assert.False(result.Input.HasSourceEvidence);
        Assert.Equal(controls, source.Rotation!.ControlPoints);
        Assert.Equal(values, input.Values);
        Assert.Equal(times, input.Times);
        AssertChordBounds(result, token);
    }

    /// <summary>Singleton factors reconstruct actual shear whose omission would exceed the fixed allowance.</summary>
    [Fact]
    public void SingletonShearRetainsItsCompleteOriginalResidual()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity;
        matrix.M12 = .0001f;
        Assert.True(matrix.M12 > ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError);
        var track = new SceneMatrixTrack(0, [0], [matrix], SceneMatrixInterpolation.LinearClamped);
        var input = new ModelGltfAnimatedAffineInput(track, 0, token);

        var result = ModelGltfAnimatedAffineConversion.Lower(input, token);

        Assert.Equal(matrix, Assert.Single(track.Matrices));
        Assert.Same(input, result.Input);
        Assert.Same(track, input.OrdinaryMatrix);
        AssertChordBounds(result, token);
    }

    /// <summary>A preceding or following large translation cannot relax reconstruction of shear in a tighter span.</summary>
    /// <param name="largeFirst">Whether the large translation precedes the shared knot instead of following the first span.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedMagnitudesRespectEverySourceSegmentAllowance(bool largeFirst)
    {
        var token = TestContext.Current.CancellationToken;
        float[] translations = largeFirst ? [1000, 0, 0, 0, 0, 0, 0, 0, 0] : [0, 0, 0, 0, 0, 0, 1000, 0, 0];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1, 2], translations), null,
            [
                new SceneGrannyCurve(0, 3, [0], [1, .0001f, 0]), new SceneGrannyCurve(0, 3, [0], [0, 1, 0]),
                new SceneGrannyCurve(0, 3, [0], [0, 0, 1])
            ], token);
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 2, token);
        var minimumMagnitude = local.Segments.Min(static segment => segment.ReferenceMagnitude);
        Assert.True(minimumMagnitude < local.Magnitude / 10);
        var shear = source.Sample(0, token).M12;
        Assert.True(shear > ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * minimumMagnitude);
        Assert.True(shear < ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * local.Magnitude);

        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);

        Assert.Same(local, result.Source);
        Assert.Equal(translations, source.Translation!.ControlPoints);
        AssertChordBounds(result, token);
        AssertBounds(result, token);
    }

    /// <summary>
    ///     Real varying reflected shear requires helper refinement and retains original quaternion amplitudes and all
    ///     prior bounds.
    /// </summary>
    [Fact]
    public void AnimatedShearRetainsCompleteSourceAndCertifiedHelperMotion()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ShearSource(token);
        var raw = source.Rotation!.ControlPoints.ToArray();
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);

        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);

        Assert.Same(local, result.Source);
        Assert.Same(source, result.Source.Source);
        Assert.Equal(raw, source.Rotation.ControlPoints);
        Assert.Equal(2f, source.Rotation.ControlPoints[3]);
        Assert.Equal(1.5f, source.Rotation.ControlPoints[7]);
        Assert.True(result.Times.Count > local.Times.Count);
        Assert.Equal(local.Times[0], result.Times[0]);
        Assert.Equal(local.Times[^1], result.Times[^1]);
        Assert.Equal(result.Times.Count - 1, result.Segments.Count);
        Assert.All(result.Parents,
            static factor => Assert.True((double)factor.Scale.X * factor.Scale.Y * factor.Scale.Z < 0));
        AssertChordBounds(result, token);
        AssertBounds(result, token);
    }

    /// <summary>Equivalent factor-axis choices preserve a singular-value order crossing and a true signed rank crossing.</summary>
    /// <param name="reflection">Whether one source scale crosses zero instead of two positive axes exchanging order.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AxisAndSignedRankCrossingsRemainBounded(bool reflection)
    {
        var token = TestContext.Current.CancellationToken;
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 1], reflection ? [1, 0, 0, -1, 0, 0] : [1, 0, 0, 3, 0, 0]),
            new(1, 3, [0, 1], reflection ? [0, 2, 0, 0, 2, 0] : [0, 3, 0, 0, 1, 0]),
            new(1, 3, [0, 1], [0, 0, 4, 0, 0, 4])
        ];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null, rows, token);
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);

        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);

        AssertBounds(result, token);
        Assert.InRange(result.Times.Count, 2, local.Times.Count + 16);
        if (reflection)
        {
            Assert.True(Determinant(result.Parents[0].Scale) > 0);
            Assert.True(Determinant(result.Parents[^1].Scale) < 0);
        }
    }

    /// <summary>Rank completion is a bounded candidate only; static factoring keeps its existing nonsingular policy.</summary>
    /// <param name="small">An exactly zero or unresolved nonzero singular lane retained in the original source.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1e-9f)]
    public void DegenerateEndpointsChargeDiscardedResidualWithoutChangingStaticAdmission(float small)
    {
        var token = TestContext.Current.CancellationToken;
        SceneGrannyCurve[] rows =
        [
            new(0, 3, [0], [small, 0, 0]), new(0, 3, [0], [0, 2, 0]),
            new(0, 3, [0], [0, 0, 3])
        ];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null, rows, token);
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);
        Assert.False(ModelGltfAffineFactorization.TryFactor(Matrix4x4.CreateScale(small, 2, 3), out _, out _, out _));

        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);

        Assert.Equal(small, source.ScaleRows[0].ControlPoints[0]);
        Assert.True(result.FirstPoint.MaximumAbsoluteFactorError >= small);
        AssertBounds(result, token);
    }

    /// <summary>
    ///     Selector spans remain STEP with their complete bridge error, rather than silently becoming smooth quaternion
    ///     playback.
    /// </summary>
    [Fact]
    public void SelectorBridgeRetainsPolicyAndSeparateError()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, 1, 1, 2], [0, 0, 0, 2, 0, 0, 4, 0, 0, 6, 0, 0],
                knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter), null, cancellationToken: token);
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, 1, MathF.BitIncrement(1), token);

        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);

        var original = Assert.Single(local.Segments);
        var segment = Assert.Single(result.Segments);
        Assert.Equal(SceneInterpolation.Step, segment.Interpolation);
        Assert.Equal(original.MaximumAbsoluteBridgeError, segment.MaximumAbsoluteBridgeError);
        Assert.Equal(original.MaximumBoundaryShiftSeconds, segment.MaximumBoundaryShiftSeconds);
        Assert.True(segment.MaximumAbsoluteBridgedComponentError >= segment.MaximumAbsoluteBridgeError);
        AssertBounds(result, token);
    }

    /// <summary>A point window retains an explicit point certificate, and cancellation publishes no partial factor arrays.</summary>
    [Fact]
    public void SingletonAndCancellationKeepInputOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ShearSource(token);
        var local = SceneGranny1SrtComponentConversion.LowerWindow(source, .5f, .5f, token);
        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);
        Assert.Single(result.Times);
        Assert.Empty(result.Segments);
        Assert.Equal(-1, result.FirstPoint.SourceSegmentIndex);
        Assert.Equal(.5f, result.FirstPoint.StartSeconds);
        Assert.Equal(.5f, result.FirstPoint.StopSeconds);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfAnimatedAffineConversion.Lower(local, canceled.Token));
        Assert.Same(source, local.Source);
        Assert.Equal(2f, source.Rotation!.ControlPoints[3]);
    }

    /// <summary>
    ///     The ordinary GLB encoder retains certified factor key values and helper identity without native matrix
    ///     extensions.
    /// </summary>
    [Fact]
    public void ActualStandardGlbChannelsRetainCertifiedStoredFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var local = SceneGranny1SrtComponentConversion.LowerWindow(ShearSource(token), .25f, .75f, token);
        var result = ModelGltfAnimatedAffineConversion.Lower(local, token);
        Assert.All(result.Segments, static segment => Assert.Equal(SceneInterpolation.Linear, segment.Interpolation));
        var tracks = Tracks(result);
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ], [0, 1, 2]);
        var document = new ModelDocument("fixture", "animated affine", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("original", result.Children[0], meshIndex: 0),
                new SceneNode("helper", result.Parents[0], [0])
            ], [new SceneMesh("mesh", [primitive])],
            animations: [new SceneAnimation("motion", [], transformTracks: tracks)]);

        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        var imported = SceneGlbImporter.Read(bytes, "readback", cancellationToken: token);

        Assert.Equal([0], imported.Nodes[1].Children);
        Assert.Equal(0, imported.Nodes[0].MeshIndex);
        var clip = Assert.Single(imported.Animations);
        Assert.Empty(clip.MatrixTracks);
        Assert.Equal(tracks.Length, clip.TransformTracks.Count);
        foreach (var expected in tracks)
        {
            var actual = Assert.Single(clip.TransformTracks, track =>
                track.NodeIndex == expected.NodeIndex && track.Property == expected.Property);
            Assert.Equal(expected.Times, actual.Times);
            Assert.Equal(expected.Values, actual.Values);
            Assert.Equal(SceneInterpolation.Linear, actual.Interpolation);
        }
    }

    /// <summary>Constructs a complete qualified source whose ordinary affine chord contains reflected varying shear.</summary>
    private static SceneGranny1SrtCurve ShearSource(CancellationToken token)
    {
        return new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 2, 3]),
            new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 2, 0, 0, 0, 1.5f]),
            [
                new SceneGrannyCurve(1, 3, [0, 1], [2, .125f, 0, 2, .375f, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 3, 0, 0, 3, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 0, -1, 0, 0, -1])
            ], token);
    }

    /// <summary>Checks every factor segment at endpoints and interior real times against the unchanged original matrix chord.</summary>
    private static void AssertChordBounds(ModelGltfAnimatedAffineResult result, CancellationToken token)
    {
        var input = result.Input;
        Assert.Equal(input.Times[0], result.Times[0]);
        Assert.Equal(input.Times[^1], result.Times[^1]);
        Assert.Equal(result.Times.Count - 1, result.Segments.Count);
        Assert.InRange(result.FirstPoint.MaximumAbsoluteFactorError, 0,
            ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * input.Magnitude);
        var first = Multiply(Ideal(result.Children[0], result.Children[0], 0),
            Ideal(result.Parents[0], result.Parents[0], 0));
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(Math.Abs(first[lane] - input.Values[lane]), 0, result.FirstPoint.MaximumAbsoluteFactorError);
        }

        var original = 0;
        for (var leaf = 0; leaf < result.Segments.Count; leaf++)
        {
            token.ThrowIfCancellationRequested();
            var segment = result.Segments[leaf];
            while (original + 1 < input.Segments.Count && segment.StartSeconds >= input.Times[original + 1])
            {
                original++;
            }

            Assert.InRange(segment.StartSeconds, input.Times[original], input.Times[original + 1]);
            Assert.InRange(segment.StopSeconds, segment.StartSeconds, input.Times[original + 1]);
            Assert.Equal(input.Segments[original].ReferenceMagnitude, segment.ReferenceMagnitude);
            Assert.InRange(segment.MaximumAbsoluteFactorError, 0,
                ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * segment.ReferenceMagnitude);
            for (var step = 0; step <= 8; step++)
            {
                var u = step / 8d;
                var time = (1 - u) * segment.StartSeconds + u * segment.StopSeconds;
                var sourceU = (time - input.Times[original]) /
                              ((double)input.Times[original + 1] - input.Times[original]);
                var child = Ideal(result.Children[leaf], result.Children[leaf + 1], u);
                var parent = Ideal(result.Parents[leaf], result.Parents[leaf + 1], u);
                var actual = Multiply(child, parent);
                for (var lane = 0; lane < 16; lane++)
                {
                    var start = input.Values[original * 16 + lane];
                    var stop = input.Values[(original + 1) * 16 + lane];
                    var expected = (1 - sourceU) * start + sourceU * stop;
                    Assert.InRange(Math.Abs(actual[lane] - expected), 0, segment.MaximumAbsoluteFactorError);
                    Assert.InRange(child[lane], segment.ChildMatrixEnclosure[lane].Low,
                        segment.ChildMatrixEnclosure[lane].High);
                    Assert.InRange(parent[lane], segment.ParentMatrixEnclosure[lane].Low,
                        segment.ParentMatrixEnclosure[lane].High);
                }
            }
        }
    }

    /// <summary>Compares independently evaluated ideal helper interpolation with native samples and both factor envelopes.</summary>
    private static void AssertBounds(ModelGltfAnimatedAffineResult result, CancellationToken token)
    {
        for (var leaf = 0; leaf < result.Segments.Count; leaf++)
        {
            var segment = result.Segments[leaf];
            var source = result.Source.Segments[segment.SourceSegmentIndex];
            Assert.Equal(source.MaximumAbsoluteComponentError, segment.MaximumAbsoluteSourceError);
            Assert.InRange(segment.MaximumAbsoluteFactorError, 0,
                ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * segment.ReferenceMagnitude);
            for (var step = 0; step <= 8; step++)
            {
                var time = (float)(segment.StartSeconds +
                                   ((double)segment.StopSeconds - segment.StartSeconds) * step / 8);
                var u = ((double)time - segment.StartSeconds) / ((double)segment.StopSeconds - segment.StartSeconds);
                if (segment.Interpolation == SceneInterpolation.Step && time < segment.StopSeconds)
                {
                    u = 0;
                }

                var child = Ideal(result.Children[leaf], result.Children[leaf + 1], u);
                var parent = Ideal(result.Parents[leaf], result.Parents[leaf + 1], u);
                var actual = Multiply(child, parent);
                var expected = result.Source.Source.Sample(time, token);
                var bound = segment.MaximumBoundaryShiftSeconds > 0
                    ? segment.MaximumAbsoluteBridgedComponentError
                    : segment.MaximumAbsoluteComponentError;
                for (var lane = 0; lane < 16; lane++)
                {
                    Assert.InRange(Math.Abs(actual[lane] - expected[lane / 4, lane % 4]), 0, bound);
                    Assert.InRange(child[lane], segment.ChildMatrixEnclosure[lane].Low,
                        segment.ChildMatrixEnclosure[lane].High);
                    Assert.InRange(parent[lane], segment.ParentMatrixEnclosure[lane].Low,
                        segment.ParentMatrixEnclosure[lane].High);
                }
            }
        }
    }

    /// <summary>Evaluates independent binary64 shortest-arc normalized quaternion interpolation and affine composition.</summary>
    private static double[] Ideal(SceneTrs first, SceneTrs last, double u)
    {
        var a = Unit(first.Rotation);
        var b = Unit(last.Rotation);
        var dot = a.Zip(b, static (x, y) => x * y).Sum();
        if (dot < 0)
        {
            for (var lane = 0; lane < 4; lane++)
            {
                b[lane] = -b[lane];
            }

            dot = -dot;
        }

        var angle = Math.Acos(Math.Clamp(dot, 0, 1));
        var left = angle < 1e-12 ? 1 - u : Math.Sin((1 - u) * angle) / Math.Sin(angle);
        var right = angle < 1e-12 ? u : Math.Sin(u * angle) / Math.Sin(angle);
        var q = a.Zip(b, (x, y) => left * x + right * y).ToArray();
        var norm = Math.Sqrt(q.Sum(static value => value * value));
        for (var lane = 0; lane < 4; lane++)
        {
            q[lane] /= norm;
        }

        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        double[] matrix =
        [
            1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
            2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0,
            0, 0, 0, 1
        ];
        for (var row = 0; row < 3; row++)
        {
            var scale = (1 - u) * first.Scale[row] + u * last.Scale[row];
            for (var column = 0; column < 3; column++)
            {
                matrix[row * 4 + column] *= scale;
            }

            matrix[12 + row] = (1 - u) * first.Translation[row] + u * last.Translation[row];
        }

        return matrix;
    }

    /// <summary>Normalizes only emitted test factors, never any original Granny quaternion controls.</summary>
    private static double[] Unit(Quaternion value)
    {
        double[] result = [value.X, value.Y, value.Z, value.W];
        var norm = Math.Sqrt(result.Sum(static component => component * component));
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] /= norm;
        }

        return result;
    }

    /// <summary>Multiplies two complete row-vector affine maps independently of production interval code.</summary>
    private static double[] Multiply(double[] first, double[] second)
    {
        var result = new double[16];
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                for (var inner = 0; inner < 4; inner++)
                {
                    result[row * 4 + column] += first[row * 4 + inner] * second[inner * 4 + column];
                }
            }
        }

        return result;
    }

    /// <summary>Builds ordinary channels from exactly the certified stored factors for the serialization boundary check.</summary>
    private static SceneTransformTrack[] Tracks(ModelGltfAnimatedAffineResult result)
    {
        return
        [
            new SceneTransformTrack(0, SceneTransformProperty.Rotation, result.Times,
                result.Children.SelectMany(static value =>
                    new[] { value.Rotation.X, value.Rotation.Y, value.Rotation.Z, value.Rotation.W })),
            new SceneTransformTrack(1, SceneTransformProperty.Rotation, result.Times,
                result.Parents.SelectMany(static value =>
                    new[] { value.Rotation.X, value.Rotation.Y, value.Rotation.Z, value.Rotation.W })),
            new SceneTransformTrack(1, SceneTransformProperty.Scale, result.Times,
                result.Parents.SelectMany(static value =>
                    new[] { value.Scale.X, value.Scale.Y, value.Scale.Z })),
            new SceneTransformTrack(1, SceneTransformProperty.Translation, result.Times,
                result.Parents.SelectMany(static value =>
                    new[] { value.Translation.X, value.Translation.Y, value.Translation.Z }))
        ];
    }

    /// <summary>Reads a stored signed diagonal determinant without quaternion decomposition.</summary>
    private static double Determinant(Vector3 scale)
    {
        return (double)scale.X * scale.Y * scale.Z;
    }
}
