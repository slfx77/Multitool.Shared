// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks general interpolation component evidence without assuming equal sampler fractions or normalization
///     policies.
/// </summary>
public sealed class ModelGltfHierarchyLinearComponentTests
{
    /// <summary>
    ///     General branches retain small component errors and independently executed schedules outside the
    ///     shared-fraction guard.
    /// </summary>
    /// <param name="weighted">Selects the near-key weighted branch instead of the sine branch.</param>
    /// <param name="smallLanes">Uses small nonzero Y/Z components instead of exact zeros.</param>
    /// <param name="antipodal">Retains the opposite authored sign for the final quaternion.</param>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void GeneralComponentsContainIndependentFractionsAndSchedules(bool weighted, bool smallLanes, bool antipodal)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = smallLanes ? Vector3.Normalize(new Vector3(1, 1e-5f, -1e-7f)) : Vector3.UnitX;
        var first = Quaternion.CreateFromAxisAngle(axis, .2f);
        var last = Quaternion.CreateFromAxisAngle(axis, weighted ? .2001f : .8f);
        if (antipodal)
        {
            last = -last;
        }

        (float First, float Last) keys = (.1f, 1);
        (float First, float Last) window = (.2f, .8f);
        Assert.Equal(weighted, Math.Abs(Quaternion.Dot(first, last)) > 1f - 1e-6f);
        Assert.False(ModelGltfHierarchyWeightedRotation.TryEnclose(keys, window, first, last, out _, out _, out _));
        var amount = Fraction(keys, window);
        var fractionError = A.FractionError(keys.First, keys.Last);
        var original = ModelGltfHierarchyTrsRotation.Linear(first, last, amount, fractionError);
        var actual = ModelGltfHierarchyTrsRotation.Linear(first, last, amount, fractionError,
            out var sourceComponents, out var destinationComponents);
        Assert.Equal(original.Reference, actual.Reference);
        Assert.Equal(original.SourceError, actual.SourceError);
        Assert.Equal(original.DestinationError, actual.DestinationError);
        Assert.Equal(original.ReferenceNorm, actual.ReferenceNorm);
        Assert.Equal(original.SourceImages, actual.SourceImages);
        Assert.Equal(original.DestinationImages, actual.DestinationImages);
        Assert.Equal(4, sourceComponents.Length);
        Assert.Equal(4, destinationComponents.Length);
        Assert.True(sourceComponents[1] < actual.SourceError / 100);
        Assert.True(destinationComponents[1] < actual.DestinationError / 100);
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.InRange(sourceComponents[lane], 0, actual.SourceError);
            Assert.InRange(destinationComponents[lane], 0, actual.DestinationError);
        }

        var rest = new SceneTrs(new Vector3(2, -3, 4), Quaternion.Identity, new Vector3(-1, .5f, 2));
        var track = Track(keys, first, last);
        var values = track.Values.ToArray();
        var local = ModelGltfHierarchyTrsLocals.Enclose(new SceneNode("sine", rest), [track], [track], null,
            window.First, window.Last, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds = (float)(window.First + ((double)window.Last - window.First) * sample / 16);
            var exactAmount = ((double)seconds - keys.First) / ((double)keys.Last - keys.First);
            var sourceAmount = (float)exactAmount;
            var destinationAmount = (seconds - keys.First) / (keys.Last - keys.First);
            var reference = ReferenceAt(first, last, exactAmount);
            // Boundary points use the retained exact held execution. Alternative interpolation
            // schedules belong to the open moving branch, whose images admit those independent stores.
            var schedules = sample is 0 or 16 ? 1 : 2;
            for (var sourceSchedule = 0; sourceSchedule < schedules; sourceSchedule++)
            {
                var sourceRaw = sourceSchedule == 0
                    ? Quaternion.Slerp(first, last, sourceAmount)
                    : Sample(first, last, sourceAmount, true);
                var source = NormalizeSource(sourceRaw);
                CheckComponents(source, reference, sourceComponents);
                var sourceMatrix = new SceneTrs(rest.Translation, source, rest.Scale).ToMatrix();
                for (var destinationSchedule = 0; destinationSchedule < schedules; destinationSchedule++)
                {
                    var raw = destinationSchedule == 0
                        ? Quaternion.Slerp(first, last, destinationAmount)
                        : Sample(first, last, destinationAmount, true);
                    var destination = new AffineTransform(rest.Scale, raw, rest.Translation);
                    CheckComponents(destination.Rotation, reference, destinationComponents);
                    CheckLocal(local, sourceMatrix, destination.Matrix);
                    CheckLocal(local, sourceMatrix, Matrix(destination.Rotation, rest, destinationSchedule != 0));
                }
            }
        }

        Assert.Equal(values, track.Values);
        Assert.Equal(new[] { keys.First, keys.Last }, track.Times);
    }

    /// <summary>
    ///     The general component path retains skipped, applied and unresolved target sanitation without changing scalar
    ///     evidence.
    /// </summary>
    /// <param name="firstAmplitude">First numeric helper amplitude, outside source-document unit validation.</param>
    /// <param name="lastAmplitude">Final helper amplitude.</param>
    /// <param name="expectRaw">Whether actual samples must include skipped normalization.</param>
    /// <param name="expectNormalized">Whether actual samples must include applied normalization.</param>
    [Theory]
    [InlineData(1.00768f, 1.007685f, true, false)]
    [InlineData(1.00770f, 1.007705f, false, true)]
    [InlineData(1.00768f, 1.00770f, true, true)]
    public void GeneralComponentsRetainSanitationOutcomes(float firstAmplitude, float lastAmplitude,
        bool expectRaw, bool expectNormalized)
    {
        var axis = Vector3.Normalize(new Vector3(1, 2, -3));
        var first = Quaternion.CreateFromAxisAngle(axis, .8f) * firstAmplitude;
        var last = Quaternion.CreateFromAxisAngle(axis, .8001f) * lastAmplitude;
        var result = ModelGltfHierarchyTrsRotation.Linear(first, last, B.FromBounds(.1, .9), A.FractionError(0, 1),
            out var sourceComponents, out var destinationComponents);
        Assert.Equal(4, sourceComponents.Length);
        Assert.Equal(4, destinationComponents.Length);
        var rawSeen = false;
        var normalizedSeen = false;
        for (var sample = 0; sample <= 64; sample++)
        {
            var amount = (float)(.1 + .8 * sample / 64);
            var reference = ReferenceAt(first, last, amount);
            var raw = Quaternion.Slerp(first, last, amount);
            var destination = new AffineTransform(Vector3.One, raw, Vector3.Zero).Rotation;
            rawSeen |= raw.Equals(destination);
            normalizedSeen |= !raw.Equals(destination);
            CheckComponents(NormalizeSource(raw), reference, sourceComponents);
            CheckComponents(destination, reference, destinationComponents);
            for (var lane = 0; lane < 4; lane++)
            {
                Assert.InRange(sourceComponents[lane], 0, result.SourceError);
                Assert.InRange(destinationComponents[lane], 0, result.DestinationError);
            }
        }

        Assert.Equal(expectRaw, rawSeen);
        Assert.Equal(expectNormalized, normalizedSeen);
    }

    /// <summary>A moving small lane improves the actual local comparison beyond both original scalar and image candidates.</summary>
    [Fact]
    public void ComponentCandidateReachesLocalComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, 1e-4f, -2e-5f));
        var first = Quaternion.CreateFromAxisAngle(axis, .2f);
        var last = Quaternion.CreateFromAxisAngle(axis, .8f);
        (float First, float Last) keys = (.1f, 1);
        (float First, float Last) window = (.2f, .8f);
        var track = Track(keys, first, last);
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var local = ModelGltfHierarchyTrsLocals.Enclose(new SceneNode("anisotropic sine", rest), [track], [track],
            null, window.First, window.Last, token);
        var interior = (MathF.BitIncrement(window.First), MathF.BitDecrement(window.Last));
        Assert.False(ModelGltfHierarchyWeightedRotation.TryEnclose(keys, interior, first, last, out _, out _, out _));
        var original = ModelGltfHierarchyTrsRotation.Linear(first, last, Fraction(keys, interior),
            A.FractionError(keys.First, keys.Last));
        var sourceError = ModelGltfTrsMatrixArithmetic.RotationErrors(original.Reference, original.SourceError, 1)[1];
        var destinationError =
            ModelGltfTrsMatrixArithmetic.RotationErrors(original.Reference, original.DestinationError, 1)[1];
        var reference = ModelGltfTrsMatrixArithmetic.Matrix(original.Reference)[1] * B.Exact(1);
        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose(keys, interior, first, last, out var sourceQ,
            out var destinationQ));
        B[] zero = [B.Exact(0), B.Exact(0), B.Exact(0)];
        B[] one = [B.Exact(1), B.Exact(1), B.Exact(1)];
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(sourceQ, zero, one, out var sourceImages));
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(destinationQ, zero, one, out var destinationImages));
        var source = Intersect(reference + B.Around(0, sourceError), sourceImages[1]);
        var destination = Intersect(reference + B.Around(0, destinationError), destinationImages[1]);
        var originalInteriorBound = Math.Min(A.Add(sourceError, destinationError), (destination - source).Magnitude());
        // The original whole-window maximum was at least this interior branch's bound. Endpoints still
        // participate in the new whole-window proof; this assertion cannot be satisfied by refining a dead helper.
        Assert.True(local.MaximumLocalComponentErrors[1] < originalInteriorBound,
            $"Component local bound {local.MaximumLocalComponentErrors[1]:R}; original interior {originalInteriorBound:R}.");
        for (var lane = 12; lane < 16; lane++)
        {
            Assert.Equal(0, local.MaximumLocalComponentErrors[lane]);
        }
    }

    /// <summary>A later low-error branch cannot reduce the already retained held-key maximum or either runtime image union.</summary>
    [Fact]
    public void EarlierBranchEvidenceSurvivesLaterRefinements()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.2f) * 1.000025f;
        var last = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .2f);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1, 2],
            [first.X, first.Y, first.Z, first.W, 0, 0, 0, 1, last.X, last.Y, last.Z, last.W]);
        var node = new SceneNode("separate branches", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var boundary = ModelGltfHierarchyTrsLocals.Enclose(node, [track], [track], null, 0, 0, token);
        var complete = ModelGltfHierarchyTrsLocals.Enclose(node, [track], [track], null, 0, 2, token);
        Assert.True(boundary.MaximumLocalComponentError > 0);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(boundary.MaximumLocalComponentErrors[lane], 0, complete.MaximumLocalComponentErrors[lane]);
            Assert.InRange(boundary.SourceLocal.Components[lane].Low,
                complete.SourceLocal.Components[lane].Low, complete.SourceLocal.Components[lane].High);
            Assert.InRange(boundary.SourceLocal.Components[lane].High,
                complete.SourceLocal.Components[lane].Low, complete.SourceLocal.Components[lane].High);
            Assert.InRange(boundary.DestinationFactors[0].Components[lane].Low,
                complete.DestinationFactors[0].Components[lane].Low,
                complete.DestinationFactors[0].Components[lane].High);
            Assert.InRange(boundary.DestinationFactors[0].Components[lane].High,
                complete.DestinationFactors[0].Components[lane].Low,
                complete.DestinationFactors[0].Components[lane].High);
        }
    }

    /// <summary>
    ///     Existing invalid-domain refusals occur before optional evidence, and a held STEP branch retains identical
    ///     evidence.
    /// </summary>
    [Fact]
    public void OriginalAdmissionAndHeldFallbackRemainUnchanged()
    {
        (Quaternion First, Quaternion Last, B Amount, double FractionError)[] invalid =
        [
            (Quaternion.Identity, Quaternion.Identity, B.FromBounds(-.1, .5), 0),
            (Quaternion.Identity, Quaternion.Identity, B.FromBounds(.1, .5), double.NaN),
            (Quaternion.Identity, Quaternion.Identity, B.FromBounds(.1, .5), 1),
            (default, default, B.FromBounds(.1, .5), 0)
        ];
        foreach (var item in invalid)
        {
            double[] source = [1];
            double[] destination = [1];
            Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyTrsRotation.Linear(
                item.First, item.Last, item.Amount, item.FractionError));
            Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyTrsRotation.Linear(
                item.First, item.Last, item.Amount, item.FractionError, out source, out destination));
            Assert.Empty(source);
            Assert.Empty(destination);
        }

        var token = TestContext.Current.CancellationToken;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .3f) * 1.000025f;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [rotation.X, rotation.Y, rotation.Z, rotation.W, rotation.X, rotation.Y, rotation.Z, rotation.W],
            SceneInterpolation.Step);
        var node = new SceneNode("held", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var held = ModelGltfHierarchyTrsLocals.Enclose(node, [track], [track], null, .2f, .2f, token);
        var span = ModelGltfHierarchyTrsLocals.Enclose(node, [track], [track], null, .2f, .8f, token);
        Assert.Equal(held.SourceLocal.Components, span.SourceLocal.Components);
        Assert.Equal(held.DestinationFactors[0].Components, span.DestinationFactors[0].Components);
        Assert.Equal(held.MaximumLocalComponentErrors, span.MaximumLocalComponentErrors);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfHierarchyTrsLocals.Enclose(
            node, [track], [track], null, .2f, .8f, canceled.Token));
    }

    /// <summary>Creates unchanged authored quaternion keys without normalizing or changing their signs.</summary>
    /// <param name="keys">Original stored seconds.</param>
    /// <param name="first">First raw key.</param>
    /// <param name="last">Final raw key.</param>
    /// <returns>The ordinary linear source/destination channel.</returns>
    private static SceneTransformTrack Track((float First, float Last) keys, Quaternion first, Quaternion last)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, [keys.First, keys.Last],
            [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W]);
    }

    /// <summary>Encloses the same exact-time fraction used by the original general interpolation reference.</summary>
    /// <param name="keys">Original stored key seconds.</param>
    /// <param name="window">Closed stored playback domain.</param>
    /// <returns>An outward exact-real fraction interval before either runtime sampler's rounding.</returns>
    private static B Fraction((float First, float Last) keys, (float First, float Last) window)
    {
        return (B.FromBounds(window.First, window.Last) - B.Exact(keys.First)) /
               (B.Exact(keys.Last) - B.Exact(keys.First));
    }

    /// <summary>Evaluates the mathematical same-time reference using the retained runtime trigonometric constants.</summary>
    /// <param name="first">First stored key.</param>
    /// <param name="last">Final stored key before sign alignment.</param>
    /// <param name="amount">Exact-time fraction at the sampled stored second.</param>
    /// <returns>Four normalized binary64 reference components.</returns>
    private static double[] ReferenceAt(Quaternion first, Quaternion last, double amount)
    {
        var cosine = Quaternion.Dot(first, last);
        if (cosine < 0)
        {
            last = -last;
            cosine = -cosine;
        }

        double left = 1 - amount, right = amount;
        if (cosine <= 1f - 1e-6f)
        {
            var omega = MathF.Acos(cosine);
            var inverseSine = 1 / MathF.Sin(omega);
            left = Math.Sin((1 - amount) * omega) * inverseSine;
            right = Math.Sin(amount * omega) * inverseSine;
        }

        double[] raw =
        [
            left * first.X + right * last.X, left * first.Y + right * last.Y,
            left * first.Z + right * last.Z, left * first.W + right * last.W
        ];
        var length = Math.Sqrt(raw[0] * raw[0] + raw[1] * raw[1] + raw[2] * raw[2] + raw[3] * raw[3]);
        for (var lane = 0; lane < 4; lane++)
        {
            raw[lane] /= length;
        }

        return raw;
    }

    /// <summary>Executes independent stored weighted products after the actual branch and trigonometric operations.</summary>
    /// <param name="first">First stored key.</param>
    /// <param name="last">Last stored key.</param>
    /// <param name="amount">This consumer's actual stored fraction.</param>
    /// <param name="fused">Whether one product joins the final addition.</param>
    /// <returns>The mandatory stored raw quaternion before either consumer's normalization.</returns>
    private static Quaternion Sample(Quaternion first, Quaternion last, float amount, bool fused)
    {
        var cosine = Quaternion.Dot(first, last);
        if (cosine < 0)
        {
            last = -last;
            cosine = -cosine;
        }

        var left = 1f - amount;
        var right = amount;
        if (cosine <= 1f - 1e-6f)
        {
            var omega = MathF.Acos(cosine);
            var inverseSine = 1 / MathF.Sin(omega);
            left = MathF.Sin(left * omega) * inverseSine;
            right = MathF.Sin(right * omega) * inverseSine;
        }

        return new Quaternion(Blend(first.X, last.X, left, right, fused), Blend(first.Y, last.Y, left, right, fused),
            Blend(first.Z, last.Z, left, right, fused), Blend(first.W, last.W, left, right, fused));
    }

    /// <summary>Executes two stored weighted products with separately rounded or fused accumulation.</summary>
    /// <param name="first">First component.</param>
    /// <param name="last">Final component.</param>
    /// <param name="left">First stored weight.</param>
    /// <param name="right">Final stored weight.</param>
    /// <param name="fused">Fusion choice.</param>
    /// <returns>The actual stored component.</returns>
    private static float Blend(float first, float last, float left, float right, bool fused)
    {
        return fused ? MathF.FusedMultiplyAdd(first, left, last * right) : first * left + last * right;
    }

    /// <summary>Executes the source's independent binary64 normalization followed by four Float32 stores.</summary>
    /// <param name="raw">Actual stored interpolation result.</param>
    /// <returns>The stored source quaternion.</returns>
    private static Quaternion NormalizeSource(Quaternion raw)
    {
        var length = Math.Sqrt((double)raw.X * raw.X + (double)raw.Y * raw.Y + (double)raw.Z * raw.Z +
                               (double)raw.W * raw.W);
        return new Quaternion((float)(raw.X / length), (float)(raw.Y / length), (float)(raw.Z / length),
            (float)(raw.W / length));
    }

    /// <summary>Constructs an independent product-first or fused quaternion matrix and the same signed diagonal scale.</summary>
    /// <param name="q">Already sanitized actual quaternion.</param>
    /// <param name="rest">Unchanged scale and translation.</param>
    /// <param name="fused">Whether bilinear reductions use FMA.</param>
    /// <returns>The actually rounded affine matrix.</returns>
    private static Matrix4x4 Matrix(Quaternion q, SceneTrs rest, bool fused)
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = 1 - 2 * (q.Y * q.Y + q.Z * q.Z);
        matrix.M22 = 1 - 2 * (q.X * q.X + q.Z * q.Z);
        matrix.M33 = 1 - 2 * (q.X * q.X + q.Y * q.Y);
        matrix.M12 = 2 * Blend(q.X, q.Z, q.Y, q.W, fused);
        matrix.M13 = 2 * Blend(q.X, -q.Y, q.Z, q.W, fused);
        matrix.M21 = 2 * Blend(q.X, -q.Z, q.Y, q.W, fused);
        matrix.M23 = 2 * Blend(q.Y, q.X, q.Z, q.W, fused);
        matrix.M31 = 2 * Blend(q.X, q.Y, q.Z, q.W, fused);
        matrix.M32 = 2 * Blend(q.Y, -q.X, q.Z, q.W, fused);
        matrix = Matrix4x4.CreateScale(rest.Scale) * matrix;
        matrix.Translation = rest.Translation;
        return matrix;
    }

    /// <summary>Checks component deviations from the same-time reference without subtracting broad moving images.</summary>
    /// <param name="actual">One independently executed stored quaternion.</param>
    /// <param name="reference">Same-time normalized reference.</param>
    /// <param name="errors">Four independently certified component bounds.</param>
    private static void CheckComponents(Quaternion actual, double[] reference, double[] errors)
    {
        float[] values = [actual.X, actual.Y, actual.Z, actual.W];
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.InRange(Math.Abs(values[lane] - reference[lane]), 0, errors[lane]);
        }
    }

    /// <summary>Checks separate runtime images and the combined local error for all original affine lanes.</summary>
    /// <param name="local">Complete production local evidence.</param>
    /// <param name="source">Independently executed source matrix.</param>
    /// <param name="destination">Independently executed destination matrix.</param>
    private static void CheckLocal(SceneHierarchyConversionNode local, Matrix4x4 source, Matrix4x4 destination)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            var a = source[lane / 4, lane % 4];
            var b = destination[lane / 4, lane % 4];
            Assert.InRange(a, local.SourceLocal.Components[lane].Low, local.SourceLocal.Components[lane].High);
            Assert.InRange(b, local.DestinationFactors[0].Components[lane].Low,
                local.DestinationFactors[0].Components[lane].High);
            Assert.InRange(Math.Abs((double)a - b), 0, local.MaximumLocalComponentErrors[lane]);
        }
    }

    /// <summary>Reconstructs the original independent-image intersection for the one interior comparison control.</summary>
    /// <param name="original">Already admitted scalar-error image.</param>
    /// <param name="candidate">Independent actual matrix image.</param>
    /// <returns>The original valid overlap, retaining its fallback if optional images disagree.</returns>
    private static B Intersect(B original, B candidate)
    {
        var low = Math.Max(original.Low, candidate.Low);
        var high = Math.Min(original.High, candidate.High);
        return low <= high ? B.FromBounds(low, high) : original;
    }
}
