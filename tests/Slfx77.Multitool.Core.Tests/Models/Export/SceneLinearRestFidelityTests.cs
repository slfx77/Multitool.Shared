// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the writer-side linear-rest measurement against an independent oracle for a synthetic non-orthonormal
///     slot, closed-form polar factors and an independent binary64 position computation. Expected values never come
///     from the code under test, and every control names the reading it rejects.
/// </summary>
/// <remarks>
///     The synthetic slot is the unnormalized rotation formula of a non-unit source quaternion (squared amplitude about
///     0.99932), so it departs from orthonormality by about 1e-3 the way a stored slot built from such a quaternion does.
///     Its oracle numbers were computed once with 80-digit decimal arithmetic: the polar factor by Newton iteration,
///     singular values and spectral norms by symmetric Jacobi eigenvalues, and the quaternion with the System.Numerics
///     branch order rounded once per component. numpy's LAPACK singular values agree within 4e-16.
/// </remarks>
public sealed class SceneLinearRestFidelityTests
{
    /// <summary>The relative tolerance for numbers taken from the independent oracle or recomputed by this test.</summary>
    private const double OracleTolerance = 1e-9;

    /// <summary>The accepted rest-position ratio, 2^-11, restated independently of the production constant.</summary>
    private const double Budget = 1d / 2048;

    private const string AngleDomain =
        "direction change of any local vector or normal where the written rotation stands in for the stored slot";

    private const string RatioDomain = "rest position displacement / rest extent";

    private const string BoundsMessage =
        "Linear-rest positions exceed the 65,536-node, 2,097,152-vertex or 33,554,432-work measurement bound.";

    private static readonly float[] KeyTimes = [0, 1];
    private static readonly float[] UnitRotationKeys = [0, 0, 0, 1, 0, 0, 0, 1];
    private static readonly double[] IdentityEntries = [1, 0, 0, 0, 1, 0, 0, 0, 1];

    /// <summary>The synthetic slot node's stored translation; its tiny negative x must survive writing bit for bit.</summary>
    private static readonly Vector3 SlotTranslation = new(-1.5e-6f, 14.5f, 11.25f);

    /// <summary>
    ///     The synthetic non-unit source quaternion behind the slot: x, y and z are exact binary fractions whose squares
    ///     sum to 0.453125, and w is sqrt(0.99932 - 0.453125) rounded once to Float32 (bits 3f3d3263), so the squared
    ///     amplitude is 0.99932004.
    /// </summary>
    private static readonly Quaternion SourceRotation =
        new(-0.25f, 0.375f, 0.5f, (float)Math.Sqrt(0.99932 - 0.453125));

    /// <summary>
    ///     The synthetic slot's nine stored words, row-major: the fixture check that the slot is the matrix the oracle
    ///     factored. The diagonal is exact (0.21875, 0.375, 0.59375); the other six entries are rounded.
    /// </summary>
    private static readonly uint[] SlotWords =
    [
        0x3e600000, 0x3f0d3263, 0xbf4de5ca,
        0xbf6d3263, 0x3ec00000, 0x3bb36740,
        0x3e9bcb94, 0x3f3e9932, 0x3f180000
    ];

    /// <summary>
    ///     The oracle's written polar quaternion for the synthetic slot, XYZW bits be7ffde9 3ebffe6e 3efffde9 3f3d51ce.
    ///     Each exact component lies at least 0.014 ulp from a Float32 rounding midpoint, far beyond binary64 error.
    /// </summary>
    private static readonly Quaternion WrittenPolar =
        new(FromBits(0xbe7ffde9), FromBits(0x3ebffe6e), FromBits(0x3efffde9), FromBits(0x3f3d51ce));

    /// <summary>
    ///     Lists exactly the linear-slot nodes that a driven component, Euler or basis channel targets, ascending and once.
    ///     Controls: node 3 carries only a NotDriven rotation and a matrix channel (rejects "any channel counts"), node 5
    ///     is authored TRS and node 6 matrix-only (rejects "every driven node counts").
    /// </summary>
    [Fact]
    public void TargetsListsDrivenLinearSlotsOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var linear = Linear(Sheared());
        var zero = new SceneCurve(1, [0], [0]);
        SceneNode[] nodes =
        [
            new("root", Identity(), [1, 2, 3, 4, 5, 6]),
            new("euler", linear),
            new("constant scale and translation", linear),
            new("undriven and matrix", linear),
            new("basis", linear),
            new("authored", Identity()),
            new("matrix only", Matrix4x4.CreateTranslation(1, 2, 3))
        ];
        SceneAnimation[] clips =
        [
            new("components", [], transformTracks:
            [
                new SceneTransformTrack(5, SceneTransformProperty.Rotation, KeyTimes, UnitRotationKeys),
                new SceneTransformTrack(2, SceneTransformProperty.Scale, [], [],
                    state: SceneAnimationChannelState.Constant, staticValue: [1, 1, 1]),
                new SceneTransformTrack(3, SceneTransformProperty.Rotation, [], [],
                    state: SceneAnimationChannelState.NotDriven)
            ]),
            new("euler", [],
                transformTracks: [new SceneTransformTrack(2, SceneTransformProperty.Translation, [0], [0, 0, 0])],
                eulerRotationTracks: [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, zero, zero, zero)]),
            new("matrix and basis", [], matrixTracks:
                [
                    new SceneMatrixTrack(3, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey),
                    new SceneMatrixTrack(6, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)
                ],
                transformBases: [new SceneTransformBasis(4, Matrix4x4.CreateTranslation(0, 1, 0))])
        ];
        var document = new ModelDocument("fixture", "targets", [new SceneDefinition("scene", [0])], nodes, [],
            animations: clips);
        SceneValidation.ValidateStructure(document, token);

        var targets = SceneLinearRestFidelity.Targets(document, token);

        int[] expected = [1, 2, 4];
        Assert.Equal(expected, targets);
        Assert.IsType<int[]>(targets);
        Assert.NotSame(targets, SceneLinearRestFidelity.Targets(document, token));
        Assert.Empty(SceneLinearRestFidelity.Targets(ScenePoseTestScenes.Single(), token));
    }

    /// <summary>
    ///     A channel or basis naming a node outside the document is refused even when it drives nothing. Control: the
    ///     same node index inside the document is accepted by the other tests.
    /// </summary>
    /// <param name="channel">The declaration that names the missing node.</param>
    [Theory]
    [InlineData("transform")]
    [InlineData("euler")]
    [InlineData("basis")]
    public void TargetsRejectsChannelsOutsideTheDocument(string channel)
    {
        var zero = new SceneCurve(1, [0], [0]);
        var clip = channel switch
        {
            "transform" => new SceneAnimation("outside", [], transformTracks:
            [
                new SceneTransformTrack(2, SceneTransformProperty.Rotation, [], [],
                    state: SceneAnimationChannelState.NotDriven)
            ]),
            "euler" => new SceneAnimation("outside", [], eulerRotationTracks:
                [new SceneEulerRotationTrack(2, SceneEulerOrder.Xyz, zero, zero, zero)]),
            _ => new SceneAnimation("outside", [], transformBases: [new SceneTransformBasis(-1, Matrix4x4.Identity)])
        };
        var document = new ModelDocument("fixture", "outside", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("linear", Linear(Sheared())), new SceneNode("authored", Identity())], [],
            animations: [clip]);

        var error = Assert.Throws<InvalidDataException>(() =>
            SceneLinearRestFidelity.Targets(document, TestContext.Current.CancellationToken));

        Assert.Equal("Linear-rest targets require validated node indices.", error.Message);
    }

    /// <summary>Null arguments and a canceled token are refused by every public entry point.</summary>
    [Fact]
    public void EntryPointsRejectNullAndCanceledArguments()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => SceneLinearRestFidelity.Targets(null!, token));
        Assert.Throws<ArgumentNullException>(() => SceneLinearRestFidelity.Measure(null!, token));
        Assert.Throws<ArgumentNullException>(() => SceneLinearRestFidelity.CreateRows(null!, null, token));
        var document = SkeletonDocument();
        var measurement = SceneLinearRestFidelity.Measure(document, token);
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.Throws<OperationCanceledException>(() => SceneLinearRestFidelity.Targets(document, source.Token));
        Assert.Throws<OperationCanceledException>(() => SceneLinearRestFidelity.Measure(document, source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneLinearRestFidelity.CreateRows(measurement, null, source.Token));
    }

    /// <summary>
    ///     The synthetic slot is written with the oracle's polar quaternion bits and the stored translation and scale bits.
    ///     The algorithm-independent characterization holds: slot * written^T is symmetric positive definite. Control: the
    ///     normalized source rotation lies within 7e-4 of the slot but breaks that symmetry by about 1.0e-3, rejecting
    ///     "any nearby rotation, such as the normalized source quaternion, is the written rotation".
    /// </summary>
    [Fact]
    public void WrittenComponentsReproduceTheSyntheticPolarOracle()
    {
        var slot = SyntheticSlot();

        var written = SceneLinearRestFidelity.WrittenComponents(new SceneLinearTrs(SlotTranslation, slot, Vector3.One));

        Assert.Equal(SlotWords, Words(slot));
        AssertBits(WrittenPolar, written.Rotation);
        AssertBits(SlotTranslation, written.Translation);
        AssertBits(Vector3.One, written.Scale);
        var product = Multiply(Upper(slot), Transpose(RotationMatrix(written.Rotation)));
        Assert.InRange(Asymmetry(product), 0, 1e-6);
        Assert.True(IsPositiveDefinite(product));
        var control = Multiply(Upper(slot), Transpose(RotationMatrix(NormalizedStatic())));
        Assert.InRange(Asymmetry(control), 7e-4, 1.4e-3);
    }

    /// <summary>
    ///     Slots with known polar factors are written with those factors: a diagonal slot keeps the identity, an axis
    ///     permutation keeps its exact 90 degree turn, a reflected slot writes the proper factor of the negated slot with
    ///     every scale component negated, and the singular slot diag(1, 0, 1) is completed to the identity without a
    ///     negated scale. Controls: a reading that reports every det(U) * det(V) &lt; 0 as a reflection would negate the
    ///     singular slot's scale; a transposed reading would write the permutation's inverse turn (z = -sqrt(1/2)).
    /// </summary>
    /// <param name="kind">The slot family.</param>
    [Theory]
    [InlineData("diagonal")]
    [InlineData("permuted")]
    [InlineData("reflected")]
    [InlineData("singular")]
    [InlineData("sheared")]
    public void WrittenComponentsFollowClosedFormPolarFactors(string kind)
    {
        var slot = kind switch
        {
            "diagonal" => Diagonal(1.001f, 1, 0.999f),
            "permuted" => new Matrix4x4(0, 1.25f, 0, 0, -0.5f, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 1),
            "reflected" => Diagonal(-1.002f, 0.999f, 1.001f),
            "singular" => Diagonal(1, 0, 1),
            _ => Sheared()
        };
        var translation = new Vector3(1.25f, -4, 8);
        var scale = new Vector3(1.5f, -2, 0.75f);
        var reflected = kind == "reflected";

        var written = SceneLinearRestFidelity.WrittenComponents(new SceneLinearTrs(translation, slot, scale));

        AssertBits(translation, written.Translation);
        AssertBits(reflected ? -scale : scale, written.Scale);
        var half = (float)Math.Sqrt(0.5);
        Quaternion? expected = kind switch
        {
            "diagonal" or "singular" => Quaternion.Identity,
            "permuted" => new Quaternion(0, 0, half, half),
            "reflected" => new Quaternion(1, 0, 0, 0),
            _ => null
        };
        if (expected is { } rotation)
        {
            AssertValue(rotation, written.Rotation);
        }

        var stored = Upper(slot);
        if (reflected)
        {
            for (var index = 0; index < 9; index++)
            {
                stored[index] = -stored[index];
            }
        }

        var rotationMatrix = RotationMatrix(written.Rotation);
        var product = Multiply(stored, Transpose(rotationMatrix));
        Assert.InRange(Asymmetry(product), 0, 1e-6);
        Assert.True(IsPositiveSemidefinite(product));
        if (kind != "singular")
        {
            Assert.True(IsPositiveDefinite(product));
        }

        Assert.InRange(Determinant(rotationMatrix), 1 - 1e-6, 1 + 1e-6);
    }

    /// <summary>The default value is refused with the shared component message, naming the parameter.</summary>
    [Fact]
    public void WrittenComponentsRejectInvalidComponents()
    {
        var error = Assert.Throws<ArgumentException>(() => SceneLinearRestFidelity.WrittenComponents(default));

        Assert.Equal("components", error.ParamName);
        Assert.StartsWith(
            "Linear-slot components require a finite translation and scale and a finite rotation slot whose translation row is zero and whose fourth column is (0, 0, 0, 1).",
            error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A reflected slot is written with the proper factor of its negated slot and every scale component negated, so
    ///     the rest of diag(-1, 1, 1) under scale (1.5, 2, 0.75) is written exactly: no element error, angle 0 and no
    ///     displacement. A clip that replaces the slot poses the sampled rotation with the stored, positive scale; here the
    ///     source poses diag(1.5, 2, 0.75) at the stored translation. Only clip 1 is listed as replacing, since clip 0
    ///     moves the translation and keeps the slot, and the node row states the condition under which a replacing clip
    ///     is exact (the source's own scale) and that a reflected slot needs the stored scale keyed where such a clip
    ///     leaves scale undriven. Control: composing the same sample with the written scale gives diag(-1.5, -2, -0.75),
    ///     the point mirror of every linear element, which rejects "a replacing clip is exact with the written
    ///     components"; the exact rest shows that only a replacing clip exposes the mirror.
    /// </summary>
    [Fact]
    public void ReflectedSlotReplacingClipsRequireTheStoredScale()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(1.25f, -4, 8);
        var scale = new Vector3(1.5f, 2, 0.75f);
        var linear = new SceneLinearTrs(translation, Diagonal(-1, 1, 1), scale);
        var document = new ModelDocument("fixture", "reflected", [new SceneDefinition("scene", [0])],
            [new SceneNode("reflected", linear, [1]), new SceneNode("child", At(0, 5, 0))], [],
            animations: [TranslationClip(0), RotationClip(0)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);

        var written = SceneLinearRestFidelity.WrittenComponents(linear);
        var measurement = SceneLinearRestFidelity.Measure(document, token);
        var rows = SceneLinearRestFidelity.CreateRows(measurement, null, token).ToArray();
        evaluator.EvaluateClip(pose, 1, 0.5f, token);

        AssertBits(translation, written.Translation);
        AssertBits(-scale, written.Scale);
        AssertValue(new Quaternion(1, 0, 0, 0), written.Rotation);
        var node = Assert.Single(measurement.Nodes);
        int[] replacing = [1];
        Assert.Equal(replacing, node.SlotReplacingClips);
        Assert.Equal(0d, node.MaximumElementError);
        Assert.Equal(0d, node.AngleBoundDegrees);
        Assert.Equal(0d, measurement.MaximumDisplacement);
        Assert.True(measurement.IsWithinLimits);
        Assert.Contains("exact for this node when the writer composes the sampled rotation with the source's own scale",
            rows[0].Description, StringComparison.Ordinal);
        Assert.Contains("keying the stored scale where such a clip leaves scale undriven", rows[0].Description,
            StringComparison.Ordinal);
        double[] rest = [-1.5, 0, 0, 0, 2, 0, 0, 0, 0.75];
        Assert.Equal(rest, Upper(document.Nodes[0].LocalTransform));
        var source = pose.LocalMatrices.Span[0];
        double[] expected = [1.5, 0, 0, 0, 2, 0, 0, 0, 0.75];
        Assert.Equal(expected, Upper(source));
        AssertBits(translation, source.Translation);
        var mirrored = Matrix4x4.CreateScale(written.Scale);
        Assert.Equal(expected.Select(static value => -value), Upper(mirrored));
    }

    /// <summary>
    ///     The binary64 factorization returns descending singular values equal to the shear's closed form, orthonormal
    ///     factors that reconstruct the slot, the identity completion for a zero slot and the proper completion for a
    ///     singular slot. Controls: an unsorted factorization would put 1 first for the shear; a factorization that
    ///     reported diag(1, 0, 1) as reflected would return true; diag(-2, 1, 1) must report its reflection.
    /// </summary>
    [Fact]
    public void SlotFactorizationIsOrderedOrthonormalAndComplete()
    {
        double[] sheared = [1, 0.5, 0, 0, 1, 0, 0, 0, 1];
        var u = new double[9];
        var singularValues = new double[3];
        var v = new double[9];

        SceneLinearSlotPolar.Decompose(sheared, u, singularValues, v);

        var root = Math.Sqrt(1.0625);
        AssertRelative(root + 0.25, singularValues[0], 1e-14);
        AssertRelative(1, singularValues[1], 1e-14);
        AssertRelative(root - 0.25, singularValues[2], 1e-14);
        AssertOrthonormal(u);
        AssertOrthonormal(v);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var value = 0d;
                for (var rank = 0; rank < 3; rank++)
                {
                    value += u[3 * row + rank] * singularValues[rank] * v[3 * column + rank];
                }

                Assert.InRange(Math.Abs(value - sheared[3 * row + column]), 0, 1e-14);
            }
        }

        SceneLinearSlotPolar.Decompose(new double[9], u, singularValues, v);
        Assert.Equal(new double[3], singularValues);
        Assert.Equal(IdentityEntries, u);
        Assert.Equal(IdentityEntries, v);
        var rotation = new double[9];
        Assert.False(SceneLinearSlotPolar.ProperPolar([1, 0, 0, 0, 0, 0, 0, 0, 1], rotation, singularValues));
        Assert.Equal(IdentityEntries, rotation);
        double[] expectedSingular = [1, 1, 0];
        Assert.Equal(expectedSingular, singularValues);
        Assert.True(SceneLinearSlotPolar.ProperPolar([-2, 0, 0, 0, 1, 0, 0, 0, 1], rotation, singularValues));
        double[] expectedReflected = [1, 0, 0, 0, -1, 0, 0, 0, -1];
        Assert.Equal(expectedReflected, rotation);
        Assert.Equal(3d, SceneLinearSlotPolar.SpectralNorm([-3, 0, 0, 0, 2, 0, 0, 0, 1]));
        var error = Assert.Throws<ArgumentException>(() => SceneLinearSlotPolar.SpectralNorm(new double[8]));
        Assert.StartsWith("A linear-slot factorization requires nine finite row-major entries.", error.Message,
            StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() =>
            SceneLinearSlotPolar.SpectralNorm([double.NaN, 0, 0, 0, 1, 0, 0, 0, 1]));
    }

    /// <summary>
    ///     The synthetic target's measurement reproduces the independent 80-digit oracle within 1e-9 relative: singular
    ///     values, largest element error, angle bound and exact polar direction. Clips 0 (quaternion) and 2 (Euler) replace
    ///     the slot; clip 1 drives translation only, which keeps the stored slot, clip 3's rotation is NotDriven and clip 4
    ///     is a basis. Controls: the second and third singular values differ by 1.7e-8 relative, so swapped order fails; a
    ///     translation-only clip listed as replacing would add clip 1.
    /// </summary>
    [Fact]
    public void MeasureReproducesTheSyntheticNodeOracle()
    {
        var token = TestContext.Current.CancellationToken;
        var document = SkeletonDocument();
        SceneValidation.ValidateStructure(document, token);

        var measurement = SceneLinearRestFidelity.Measure(document, token);

        int[] targets = [1];
        Assert.Equal(targets, SceneLinearRestFidelity.Targets(document, token));
        var node = Assert.Single(measurement.Nodes);
        Assert.Equal(1, node.NodeIndex);
        AssertBits(WrittenPolar, node.WrittenComponents.Rotation);
        AssertBits(SlotTranslation, node.WrittenComponents.Translation);
        AssertBits(Vector3.One, node.WrittenComponents.Scale);
        Assert.Equal(3, node.SingularValues.Count);
        AssertRelative(1.0000000123325625, node.SingularValues[0], OracleTolerance);
        AssertRelative(0.9993835975899559, node.SingularValues[1], OracleTolerance);
        AssertRelative(0.9993835810196143, node.SingularValues[2], OracleTolerance);
        AssertRelative(4.677868496063553e-4, node.MaximumElementError, OracleTolerance);
        AssertRelative(0.035337500511875244, node.AngleBoundDegrees, OracleTolerance);
        AssertRelative(0.017664900956781634, node.PolarDirectionDegrees, OracleTolerance);
        int[] replacing = [0, 2];
        Assert.Equal(replacing, node.SlotReplacingClips);
    }

    /// <summary>
    ///     Rest origins match an independent 4x4 binary64 recomputation: the thigh (node 3) moves furthest and the ratio
    ///     3.49e-4 is within 2^-11. Controls: writing the normalized source rotation instead moves the thigh 49 percent
    ///     further and exceeds 2^-11 (5.18e-4), so the bound distinguishes the polar choice; writing the transposed slot's
    ///     polar rotation moves it tens of units, rejecting a transposed reader.
    /// </summary>
    [Fact]
    public void MeasureMatchesAnIndependentOriginComputation()
    {
        var token = TestContext.Current.CancellationToken;
        var document = SkeletonDocument();

        var measurement = SceneLinearRestFidelity.Measure(document, token);

        var expected = Positions(document, WrittenPolar);
        Assert.Null(measurement.Limitation);
        Assert.Equal(3, expected.Worst);
        Assert.Equal(expected.Worst, measurement.WorstNode);
        AssertRelative(expected.Maximum, measurement.MaximumDisplacement, OracleTolerance);
        AssertRelative(expected.Extent, measurement.RestExtent, OracleTolerance);
        var ratio = Assert.NotNull(measurement.ExtentRatio);
        AssertRelative(expected.Maximum / expected.Extent, ratio, OracleTolerance);
        Assert.True(ratio <= Budget);
        Assert.True(measurement.IsWithinLimits);
        var normalizedStatic = Positions(document, NormalizedStatic());
        Assert.True(normalizedStatic.Maximum > 1.4 * measurement.MaximumDisplacement);
        Assert.True(normalizedStatic.Maximum / normalizedStatic.Extent > Budget);
        Assert.InRange(Positions(document, Quaternion.Conjugate(WrittenPolar)).Maximum, 10, 200);

        var rows = SceneLinearRestFidelity.CreateRows(measurement, null, token).ToArray();

        Assert.Equal(2, rows.Length);
        AssertRow(rows[0], new SceneElementRef(SceneElementKind.Node, 1), "transform/linear-rest",
            ModelFidelityOutcome.Approximated, "transform.linear-rest-polar", AngleDomain, "degrees", 0.1,
            measurement.Nodes[0].AngleBoundDegrees);
        AssertRow(rows[1], new SceneElementRef(SceneElementKind.Document), "transform/linear-rest-positions",
            ModelFidelityOutcome.Approximated, "transform.linear-rest-positions-measured", RatioDomain, "ratio", Budget,
            ratio);
    }

    /// <summary>
    ///     Drawn positions are measured exactly as specified: a rigid instance at its mesh's default morph weight, an
    ///     inverse-bind skin through its stored inverse binds and a node weight override, and a joint-local skin with
    ///     unnormalized stored weights; each instance holds the worst displacement. Controls (each recomputed and shown to
    ///     differ): ignoring the morph default, ignoring the inverse binds, normalizing the weights; and the origins alone
    ///     would report the thigh's smaller displacement.
    /// </summary>
    /// <param name="mesh">The instance kind under test.</param>
    [Theory]
    [InlineData("rigid")]
    [InlineData("inverse-bind")]
    [InlineData("joint-local")]
    public void MeasureFollowsRigidAndSkinnedMeshPositions(string mesh)
    {
        var token = TestContext.Current.CancellationToken;
        var document = SkeletonDocument(mesh);
        SceneValidation.ValidateStructure(document, token);

        var measurement = SceneLinearRestFidelity.Measure(document, token);

        var expected = Positions(document, WrittenPolar);
        Assert.Null(measurement.Limitation);
        Assert.Equal(mesh == "rigid" ? 3 : 5, expected.Worst);
        Assert.Equal(expected.Worst, measurement.WorstNode);
        AssertRelative(expected.Maximum, measurement.MaximumDisplacement, OracleTolerance);
        AssertRelative(expected.Extent, measurement.RestExtent, OracleTolerance);
        Assert.True(measurement.MaximumDisplacement > 1.05 * Positions(SkeletonDocument(), WrittenPolar).Maximum);
        var variation = mesh switch
        {
            "rigid" => "no-morph",
            "inverse-bind" => "no-inverse-bind",
            _ => "normalized-weights"
        };
        var control = Positions(document, WrittenPolar, variation);
        Assert.True(
            Math.Abs(control.Maximum - measurement.MaximumDisplacement) > 1e-3 * measurement.MaximumDisplacement);
    }

    /// <summary>
    ///     Each source whose rest arithmetic is not standard composition returns its limitation and no partial number,
    ///     while the node rows remain. With every condition present the Granny 2 limitation wins although its node has
    ///     the highest index (rejects "first node in order"). Control: the same conditions on unreachable nodes are
    ///     ignored and positions are measured.
    /// </summary>
    /// <param name="kind">The reachable condition.</param>
    /// <param name="expected">The expected limitation, or null when positions are measured.</param>
    [Theory]
    [InlineData("granny2", "Linear-rest positions are not measured for Granny 2 frames.")]
    [InlineData("rigid", "Linear-rest positions are not measured for rigid palette bindings.")]
    [InlineData("composition", "Linear-rest positions are not measured for non-standard world composition.")]
    [InlineData("absolute", "Linear-rest positions are not measured for absolute morph targets.")]
    [InlineData("all", "Linear-rest positions are not measured for Granny 2 frames.")]
    [InlineData("unreachable", null)]
    public void MeasureReportsTheFirstApplicableLimitation(string kind, string? expected)
    {
        var token = TestContext.Current.CancellationToken;

        var measurement = SceneLinearRestFidelity.Measure(LimitationDocument(kind), token);

        Assert.Equal(expected, measurement.Limitation);
        Assert.Equal(1, Assert.Single(measurement.Nodes).NodeIndex);
        var rows = SceneLinearRestFidelity.CreateRows(measurement, null, token).ToArray();
        Assert.Equal(2, rows.Length);
        if (expected is null)
        {
            Assert.Equal(0d, measurement.ExtentRatio);
            Assert.Equal("transform.linear-rest-positions-measured", rows[1].ReasonCode);
            return;
        }

        Assert.Equal(0d, measurement.MaximumDisplacement);
        Assert.Null(measurement.WorstNode);
        Assert.Equal(0d, measurement.RestExtent);
        Assert.Null(measurement.ExtentRatio);
        Assert.False(measurement.IsWithinLimits);
        AssertRow(rows[1], new SceneElementRef(SceneElementKind.Document), "transform/linear-rest-positions",
            ModelFidelityOutcome.Degraded, "transform.linear-rest-positions-unmeasured", null, null, 0, null);
        Assert.Contains(expected, rows[1].Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The node and vertex bounds are inclusive: 65,536 nodes and 31 instances of a 65,537-vertex primitive
    ///     (2,031,647 vertices) are measured; 65,537 nodes and 32 instances (2,097,184 vertices) return the bound.
    /// </summary>
    [Fact]
    public void MeasureBoundsNodesAndVertices()
    {
        var token = TestContext.Current.CancellationToken;

        Assert.Null(SceneLinearRestFidelity.Measure(ManyNodes(65_536), token).Limitation);
        var limited = SceneLinearRestFidelity.Measure(ManyNodes(65_537), token);
        Assert.Equal(BoundsMessage, limited.Limitation);
        Assert.Single(limited.Nodes);
        Assert.Null(SceneLinearRestFidelity.Measure(ManyVertices(31), token).Limitation);
        Assert.Equal(BoundsMessage, SceneLinearRestFidelity.Measure(ManyVertices(32), token).Limitation);
    }

    /// <summary>
    ///     A hierarchy that is not a single-parent forest is refused rather than measured. Control: the valid hierarchy of
    ///     the "root" case with an in-range root is measured by the other tests.
    /// </summary>
    /// <param name="defect">The structural defect.</param>
    [Theory]
    [InlineData("child")]
    [InlineData("repeated")]
    [InlineData("parents")]
    [InlineData("cycle")]
    [InlineData("self")]
    [InlineData("root")]
    public void MeasureRejectsAnInvalidForest(string defect)
    {
        var linear = Linear(Diagonal(1.001f, 1, 0.999f));
        SceneNode[] nodes = defect switch
        {
            "child" =>
            [
                new SceneNode("linear", linear, [3]), new SceneNode("a", Identity()), new SceneNode("b", Identity())
            ],
            "repeated" =>
            [
                new SceneNode("linear", linear, [1, 1]), new SceneNode("a", Identity()), new SceneNode("b", Identity())
            ],
            "parents" =>
            [
                new SceneNode("linear", linear, [2]), new SceneNode("a", Identity(), [2]),
                new SceneNode("b", Identity())
            ],
            "cycle" =>
            [
                new SceneNode("linear", linear), new SceneNode("a", Identity(), [2]),
                new SceneNode("b", Identity(), [1])
            ],
            "self" =>
            [
                new SceneNode("linear", linear), new SceneNode("a", Identity(), [1]), new SceneNode("b", Identity())
            ],
            _ => [new SceneNode("linear", linear), new SceneNode("a", Identity()), new SceneNode("b", Identity())]
        };
        int[] roots = defect == "root" ? [0, 3] : [0];
        var document = new ModelDocument("fixture", "forest", [new SceneDefinition("scene", roots)], nodes, [],
            animations: [RotationClip(0)]);

        var error = Assert.Throws<InvalidDataException>(() =>
            SceneLinearRestFidelity.Measure(document, TestContext.Current.CancellationToken));

        Assert.Equal("Linear-rest measurement requires a validated single-parent forest.", error.Message);
    }

    /// <summary>
    ///     Without targets the measurement is empty and no geometry is read, even past an invalid mesh index, and no rows
    ///     are written. Control: once a clip drives the slot, the same document's geometry is read and the invalid mesh
    ///     index is refused, so the empty result came from skipping geometry rather than from tolerating it.
    /// </summary>
    [Fact]
    public void MeasureWithoutTargetsTouchesNoGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        SceneNode[] nodes =
        [
            new("linear", Linear(Diagonal(1.001f, 1, 0.999f)), [1]),
            new("broken mesh", Matrix4x4.Identity, meshIndex: 7)
        ];
        var undriven = new ModelDocument("fixture", "undriven", [new SceneDefinition("scene", [0])], nodes, []);

        var empty = SceneLinearRestFidelity.Measure(undriven, token);

        Assert.Empty(empty.Nodes);
        Assert.Equal(0d, empty.MaximumDisplacement);
        Assert.Null(empty.WorstNode);
        Assert.Equal(0d, empty.RestExtent);
        Assert.Null(empty.Limitation);
        Assert.Equal(0d, empty.ExtentRatio);
        Assert.True(empty.IsWithinLimits);
        Assert.Empty(SceneLinearRestFidelity.CreateRows(empty, 1, token));
        var driven = new ModelDocument("fixture", "driven", undriven.Scenes, undriven.Nodes, [],
            animations: [RotationClip(0)]);
        var error = Assert.Throws<InvalidDataException>(() => SceneLinearRestFidelity.Measure(driven, token));
        Assert.Equal("Linear-rest measurement requires validated mesh, skin and morph domains.", error.Message);
    }

    /// <summary>
    ///     Slots with closed-form bounds are classified from those bounds. diag(1.01, 1, 0.99) is written as the identity
    ///     and bounded by asin(1 / 0.99 - 1) = 0.579 degrees: Degraded, still written. The zero slot has zero singular
    ///     values, an unbounded angle and, because its exact child collapses onto it, a zero extent with a nonzero
    ///     displacement: both rows Degraded with no observed number. An identity slot with uniform scale is written
    ///     exactly: angle 0 and ratio 0. Controls: "&lt;" instead of "&lt;=" would not change these, so the boundaries are
    ///     pinned separately; a ratio of zero extent read as infinity would throw in the bounds constructor.
    /// </summary>
    /// <param name="kind">The slot family.</param>
    [Theory]
    [InlineData("degraded")]
    [InlineData("unbounded")]
    [InlineData("exact")]
    public void MeasureClassifiesSlotsByTheirClosedFormBounds(string kind)
    {
        var token = TestContext.Current.CancellationToken;
        var document = kind switch
        {
            "degraded" => SlotDocument(new SceneLinearTrs(Vector3.Zero, Diagonal(1.01f, 1, 0.99f), Vector3.One),
                new Vector3(0, 5, 0)),
            "unbounded" => SlotDocument(new SceneLinearTrs(Vector3.Zero, Diagonal(0, 0, 0), Vector3.One),
                new Vector3(1, 0, 0)),
            _ => SlotDocument(new SceneLinearTrs(new Vector3(1, 2, 3), Matrix4x4.Identity, new Vector3(2, 2, 2)),
                new Vector3(0, 5, 0))
        };
        SceneValidation.ValidateStructure(document, token);

        var measurement = SceneLinearRestFidelity.Measure(document, token);
        var rows = SceneLinearRestFidelity.CreateRows(measurement, null, token).ToArray();

        var node = Assert.Single(measurement.Nodes);
        AssertValue(Quaternion.Identity, node.WrittenComponents.Rotation);
        var nodeTarget = new SceneElementRef(SceneElementKind.Node, 0);
        var documentTarget = new SceneElementRef(SceneElementKind.Document);
        Assert.Equal(2, rows.Length);
        if (kind == "degraded")
        {
            double a = 1.01f, c = 0.99f;
            double[] expectedSingular = [a, 1, c];
            Assert.Equal(expectedSingular, node.SingularValues);
            Assert.Equal(Math.Max(Math.Abs(a - 1), Math.Abs(c - 1)), node.MaximumElementError);
            var epsilon = Math.Max(Math.Max(Math.Abs(a - 1), Math.Abs(c - 1)),
                Math.Max(Math.Abs(1 / a - 1), Math.Abs(1 / c - 1)));
            AssertRelative(Math.Asin(epsilon) * 180 / Math.PI, node.AngleBoundDegrees, 1e-12);
            AssertRelative(Math.Asin((a - c) / (a + c)) * 180 / Math.PI, node.PolarDirectionDegrees, 1e-12);
            AssertRow(rows[0], nodeTarget, "transform/linear-rest", ModelFidelityOutcome.Degraded,
                "transform.linear-rest-polar", AngleDomain, "degrees", 0.1, node.AngleBoundDegrees);
            AssertRow(rows[1], documentTarget, "transform/linear-rest-positions", ModelFidelityOutcome.Approximated,
                "transform.linear-rest-positions-measured", RatioDomain, "ratio", Budget, 0);
        }
        else if (kind == "unbounded")
        {
            Assert.Equal(new double[3], node.SingularValues);
            Assert.True(double.IsPositiveInfinity(node.AngleBoundDegrees));
            Assert.Equal(90d, node.PolarDirectionDegrees);
            Assert.Equal(1d, node.MaximumElementError);
            Assert.Equal(1d, measurement.MaximumDisplacement);
            Assert.Equal(1, measurement.WorstNode);
            Assert.Equal(0d, measurement.RestExtent);
            Assert.Null(measurement.ExtentRatio);
            Assert.False(measurement.IsWithinLimits);
            AssertRow(rows[0], nodeTarget, "transform/linear-rest", ModelFidelityOutcome.Degraded,
                "transform.linear-rest-unbounded", AngleDomain, "degrees", 0.1, null);
            AssertRow(rows[1], documentTarget, "transform/linear-rest-positions", ModelFidelityOutcome.Degraded,
                "transform.linear-rest-positions-exceeded", RatioDomain, "ratio", Budget, null);
        }
        else
        {
            Assert.Equal(0d, node.MaximumElementError);
            Assert.Equal(0d, node.AngleBoundDegrees);
            Assert.Equal(0d, measurement.MaximumDisplacement);
            Assert.Equal(0, measurement.WorstNode);
            Assert.Equal(10d, measurement.RestExtent);
            Assert.True(measurement.IsWithinLimits);
            AssertRow(rows[0], nodeTarget, "transform/linear-rest", ModelFidelityOutcome.Approximated,
                "transform.linear-rest-polar", AngleDomain, "degrees", 0.1, 0);
            AssertRow(rows[1], documentTarget, "transform/linear-rest-positions", ModelFidelityOutcome.Approximated,
                "transform.linear-rest-positions-measured", RatioDomain, "ratio", Budget, 0);
        }
    }

    /// <summary>
    ///     Node angles are Approximated up to and including 0.1 degrees and Degraded above it; an infinite bound is
    ///     Degraded with its own code and no observed number. Controls: the exact boundary rejects "&lt;" and the next
    ///     double above it rejects a rounded comparison.
    /// </summary>
    /// <param name="angle">The node's angle bound.</param>
    /// <param name="outcome">The expected classification.</param>
    /// <param name="reason">The expected reason code.</param>
    [Theory]
    [InlineData(0.05, ModelFidelityOutcome.Approximated, "transform.linear-rest-polar")]
    [InlineData(0.1, ModelFidelityOutcome.Approximated, "transform.linear-rest-polar")]
    [InlineData(0.10000000000000002, ModelFidelityOutcome.Degraded, "transform.linear-rest-polar")]
    [InlineData(180d, ModelFidelityOutcome.Degraded, "transform.linear-rest-polar")]
    [InlineData(double.PositiveInfinity, ModelFidelityOutcome.Degraded, "transform.linear-rest-unbounded")]
    public void CreateRowsClassifiesNodeAngles(double angle, ModelFidelityOutcome outcome, string reason)
    {
        var measurement = new SceneLinearRestMeasurement([NodeEntry(3, angle)], 0.01, 3, 100, null);

        var rows = SceneLinearRestFidelity.CreateRows(measurement, null, TestContext.Current.CancellationToken)
            .ToArray();

        Assert.Equal(2, rows.Length);
        AssertRow(rows[0], new SceneElementRef(SceneElementKind.Node, 3), "transform/linear-rest", outcome, reason,
            AngleDomain, "degrees", 0.1, double.IsFinite(angle) ? angle : null);
    }

    /// <summary>
    ///     The document row is Approximated up to and including 2^-11 of the rest extent and Degraded above it, Degraded
    ///     with no observed number when a zero extent meets a displacement, Approximated at zero for zero displacement even
    ///     at zero extent, and Degraded without bounds when unmeasured. Controls: 1/2048 exactly rejects "&lt;" and 1/2047
    ///     rejects a looser budget.
    /// </summary>
    /// <param name="kind">The document case.</param>
    [Theory]
    [InlineData("within")]
    [InlineData("boundary")]
    [InlineData("exceeded")]
    [InlineData("zero-extent")]
    [InlineData("zero-displacement")]
    [InlineData("unmeasured")]
    public void CreateRowsClassifiesDocumentRatios(string kind)
    {
        const string limitation = "Linear-rest positions are not measured for Granny 2 frames.";
        var measurement = kind switch
        {
            "within" => new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 0.04, 0, 100, null),
            "boundary" => new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 1, 0, 2048, null),
            "exceeded" => new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 1, 0, 2047, null),
            "zero-extent" => new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 1, 0, 0, null),
            "zero-displacement" => new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 0, 0, 0, null),
            _ => new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 0, null, 0, limitation)
        };

        var row = SceneLinearRestFidelity.CreateRows(measurement, null, TestContext.Current.CancellationToken)
            .ToArray()[1];

        var target = new SceneElementRef(SceneElementKind.Document);
        const string feature = "transform/linear-rest-positions";
        switch (kind)
        {
            case "within":
                AssertRow(row, target, feature, ModelFidelityOutcome.Approximated,
                    "transform.linear-rest-positions-measured", RatioDomain, "ratio", Budget, 0.04 / 100);
                break;
            case "boundary":
                AssertRow(row, target, feature, ModelFidelityOutcome.Approximated,
                    "transform.linear-rest-positions-measured", RatioDomain, "ratio", Budget, Budget);
                break;
            case "exceeded":
                AssertRow(row, target, feature, ModelFidelityOutcome.Degraded,
                    "transform.linear-rest-positions-exceeded", RatioDomain, "ratio", Budget, 1d / 2047);
                break;
            case "zero-extent":
                AssertRow(row, target, feature, ModelFidelityOutcome.Degraded,
                    "transform.linear-rest-positions-exceeded", RatioDomain, "ratio", Budget, null);
                break;
            case "zero-displacement":
                AssertRow(row, target, feature, ModelFidelityOutcome.Approximated,
                    "transform.linear-rest-positions-measured", RatioDomain, "ratio", Budget, 0);
                break;
            default:
                AssertRow(row, target, feature, ModelFidelityOutcome.Degraded,
                    "transform.linear-rest-positions-unmeasured", null, null, 0, null);
                Assert.Contains(limitation, row.Description, StringComparison.Ordinal);
                break;
        }
    }

    /// <summary>
    ///     Arguments are checked when CreateRows is called, not when its rows are enumerated, rows follow ascending node
    ///     index whatever the measurement order, the meter text multiplies by the declared factor, and the rows form a
    ///     valid report. Controls: a lazy iterator would not throw inside Assert.Throws; a measurement-order reading would
    ///     put node 5 first; an empty measurement writes no rows even with a limitation.
    /// </summary>
    [Fact]
    public void CreateRowsChecksArgumentsEagerlyAndOrdersNodes()
    {
        var token = TestContext.Current.CancellationToken;
        var measurement = new SceneLinearRestMeasurement([NodeEntry(5, 0.05), NodeEntry(2, 0.05)], 0.25, 5, 1000, null);

        foreach (var factor in new[] { 0d, -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneLinearRestFidelity.CreateRows(measurement, factor, token));
        }

        Assert.Throws<ArgumentException>(() => SceneLinearRestFidelity.CreateRows(
            new SceneLinearRestMeasurement([null!], 0, null, 0, null), null, token));
        Assert.Empty(SceneLinearRestFidelity.CreateRows(
            new SceneLinearRestMeasurement([], 0, null, 0, "limited"), null, token));

        var rows = SceneLinearRestFidelity.CreateRows(measurement, 0.5, token).ToArray();

        Assert.Equal(3, rows.Length);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 2), rows[0].Target);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 5), rows[1].Target);
        Assert.Equal(new SceneElementRef(SceneElementKind.Document), rows[2].Target);
        Assert.Contains("(0.125 m)", rows[2].Description, StringComparison.Ordinal);
        var unitless = SceneLinearRestFidelity.CreateRows(measurement, null, token).ToArray();
        Assert.DoesNotContain(" m)", unitless[2].Description, StringComparison.Ordinal);
        var report = new ModelFidelityReport(rows, token);
        Assert.Equal(3, report.Count(ModelFidelityOutcome.Approximated));
    }

    /// <summary>
    ///     A node row lists at most 32 slot-replacing clips and counts the rest, so a node that 5,000 clips replace still
    ///     gets its row, and a single clip reads in the singular. Control: the full list alone spells 28,888 characters
    ///     (18,890 digits and 4,999 separators), beyond the fidelity row's 8,192-character description limit, so a row that
    ///     listed every clip would be refused by the row constructor.
    /// </summary>
    [Fact]
    public void CreateRowsBoundsTheListedSlotReplacingClips()
    {
        var clips = Enumerable.Range(0, 5_000).ToArray();
        var unit = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var many = new SceneLinearRestNode(4, unit, [1d, 1d, 1d], 0, 0.05, 0, clips);
        var single = new SceneLinearRestNode(6, unit, [1d, 1d, 1d], 0, 0.05, 0, [7]);

        var rows = SceneLinearRestFidelity.CreateRows(new SceneLinearRestMeasurement([many, single], 0, 4, 10, null),
            null, TestContext.Current.CancellationToken).ToArray();

        Assert.Equal(3, rows.Length);
        Assert.Equal(28_888, string.Join(", ", clips).Length);
        Assert.InRange(rows[0].Description.Length, 1, 8_192);
        Assert.Contains("Clips 0, 1, 2, 3, ", rows[0].Description, StringComparison.Ordinal);
        Assert.Contains(", 30, 31 and 4968 more replace the slot", rows[0].Description, StringComparison.Ordinal);
        Assert.DoesNotContain("31, 32", rows[0].Description, StringComparison.Ordinal);
        Assert.Contains("Clip 7 replaces the slot", rows[1].Description, StringComparison.Ordinal);
        Assert.Equal(clips, many.SlotReplacingClips);
    }

    /// <summary>
    ///     The measurement record's ratio and limit properties follow the frozen rules, both boundaries inclusive.
    ///     Controls: 0.1 + 1 ulp and an extent of 2047 each fail the limits; a limitation always does.
    /// </summary>
    [Fact]
    public void MeasurementRatioAndLimitSemantics()
    {
        Assert.Null(new SceneLinearRestMeasurement([], 0, null, 0, "limited").ExtentRatio);
        Assert.Equal(0d, new SceneLinearRestMeasurement([], 0, 0, 0, null).ExtentRatio);
        Assert.Null(new SceneLinearRestMeasurement([], 1, 0, 0, null).ExtentRatio);
        Assert.Equal(0.25, new SceneLinearRestMeasurement([], 1, 0, 4, null).ExtentRatio);
        Assert.True(new SceneLinearRestMeasurement([NodeEntry(0, 0.1)], 1, 0, 2048, null).IsWithinLimits);
        Assert.False(new SceneLinearRestMeasurement([NodeEntry(0, 0.10000000000000002)], 1, 0, 2048, null)
            .IsWithinLimits);
        Assert.False(new SceneLinearRestMeasurement([NodeEntry(0, 0.1)], 1, 0, 2047, null).IsWithinLimits);
        Assert.False(new SceneLinearRestMeasurement([NodeEntry(0, double.PositiveInfinity)], 0, 0, 0, null)
            .IsWithinLimits);
        Assert.False(new SceneLinearRestMeasurement([NodeEntry(0, 0.05)], 0, null, 0, "limited").IsWithinLimits);
    }

    /// <summary>
    ///     Builds the synthetic skeleton: a root, the linear slot at its stored translation, a tail 14.7 units and a thigh
    ///     52 units under it, a far node that sets the rest extent near 76 units, and a sixth node that is a skinned
    ///     instance in the skinned cases. Clips: 0 quaternion, 1 translation, 2 Euler, 3 NotDriven slot rotation, 4 basis.
    /// </summary>
    /// <param name="mesh">Null, "rigid", "inverse-bind" or "joint-local".</param>
    /// <returns>A structurally valid source document.</returns>
    private static ModelDocument SkeletonDocument(string? mesh = null)
    {
        var zero = new SceneCurve(1, [0], [0]);
        var skinned = mesh switch
        {
            "inverse-bind" => new SceneNode("skinned", Identity(), meshIndex: 1, skinIndex: 0, morphWeights: [1]),
            "joint-local" => new SceneNode("skinned", Identity(), meshIndex: 1, skinIndex: 1),
            _ => new SceneNode("skinned", Identity())
        };
        SceneNode[] nodes =
        [
            new("root", Identity(), [1, 4, 5]),
            new("slot", new SceneLinearTrs(SlotTranslation, SyntheticSlot(), Vector3.One), [2, 3]),
            new("tail", At(0, 0, -14.7f)),
            new("thigh", At(0, 52, 0), meshIndex: mesh == "rigid" ? 0 : null),
            new("far", At(0, 0, 48.5f)),
            skinned
        ];
        SceneAnimation[] clips =
        [
            RotationClip(1),
            new("translation", [], transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [0, 1, 2])]),
            new("euler", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, zero, zero, zero)]),
            new("undriven", [], transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Rotation, [], [],
                    state: SceneAnimationChannelState.NotDriven),
                new SceneTransformTrack(2, SceneTransformProperty.Translation, [0], [0, 0, -14.7f])
            ]),
            new("basis", [], transformBases: [new SceneTransformBasis(1, Matrix4x4.CreateTranslation(0, 1, 0))])
        ];
        SceneMesh[] meshes =
            [FarTriangle(null), FarTriangle(ScenePoseTestScenes.Influences([0, 1], [0.25f, 0.875f]))];
        SceneSkin[] skins =
        [
            new("inverse bind", [2, 3], [Matrix4x4.CreateTranslation(0, 0, 5), Matrix4x4.CreateTranslation(0, 10, 0)]),
            new("joint local", [3, 2], []) { BindMode = SceneSkinBindMode.JointLocalIdentity }
        ];
        return new ModelDocument("fixture", "linear rest", [new SceneDefinition("scene", [0])], nodes, meshes,
            animations: clips, skins: skins);
    }

    /// <summary>Builds a triangle 40 units out with one relative target lifting every vertex 4 units, default weight 0.5.</summary>
    /// <param name="influences">Optional skin influences.</param>
    /// <returns>A reusable mesh.</returns>
    private static SceneMesh FarTriangle(SceneSkinInfluences? influences)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(0, 40, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 40, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 41, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var lift = new SceneMorphTarget("lift", [new Vector3(0, 4, 0), new Vector3(0, 4, 0), new Vector3(0, 4, 0)]);
        return new SceneMesh("far triangle",
            [new ScenePrimitive("far triangle", vertices, [0, 1, 2], morphTargets: [lift], skinInfluences: influences)],
            morphWeights: [0.5f]);
    }

    /// <summary>Builds a root, the synthetic slot target and one node per limitation, reachable as the case requires.</summary>
    /// <param name="kind">The limitation case.</param>
    /// <returns>A source document with a driven slot.</returns>
    private static ModelDocument LimitationDocument(string kind)
    {
        int[] children = kind switch
        {
            "granny2" => [1, 5],
            "rigid" => [1, 4],
            "composition" => [1, 3],
            "absolute" => [1, 2],
            "all" => [1, 2, 3, 4, 5],
            _ => [1]
        };
        SceneNode[] nodes =
        [
            new("root", Identity(), children),
            new("slot", new SceneLinearTrs(SlotTranslation, SyntheticSlot(), Vector3.One)),
            new("absolute", Matrix4x4.Identity, meshIndex: 1),
            new("native", Matrix4x4.Identity) { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("attachment", Matrix4x4.Identity, meshIndex: 0) { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) },
            new("frame", new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
                SceneGranny2Precision.Pc24))
        ];
        var absolute = new SceneMorphTarget("absolute", [],
            absolutePositions: [Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);
        SceneMesh[] meshes =
        [
            ScenePoseTestScenes.Triangle(),
            new("absolute",
                [new ScenePrimitive("absolute", ScenePoseTestScenes.Vertices(), [0, 1, 2], morphTargets: [absolute])])
        ];
        return new ModelDocument("fixture", "limitations", [new SceneDefinition("scene", [0])], nodes, meshes,
            animations: [RotationClip(1)]);
    }

    /// <summary>Builds one driven linear-slot root with one authored child at the given offset.</summary>
    /// <param name="linear">The root's components.</param>
    /// <param name="child">The child's authored translation.</param>
    /// <returns>A source document whose root is translated by a clip.</returns>
    private static ModelDocument SlotDocument(SceneLinearTrs linear, Vector3 child)
    {
        return new ModelDocument("fixture", "slot", [new SceneDefinition("scene", [0])],
            [new SceneNode("slot", linear, [1]), new SceneNode("child", At(child.X, child.Y, child.Z))],
            [], animations: [TranslationClip(0)]);
    }

    /// <summary>Builds a driven linear target plus authored roots, all in one scene.</summary>
    /// <param name="count">The total node count.</param>
    /// <returns>A source document of the requested size.</returns>
    private static ModelDocument ManyNodes(int count)
    {
        var nodes = new SceneNode[count];
        nodes[0] = new SceneNode("linear", Linear(Diagonal(1.001f, 1, 0.999f)));
        for (var index = 1; index < count; index++)
        {
            nodes[index] = new SceneNode("node", Matrix4x4.Identity);
        }

        return new ModelDocument("fixture", "many nodes", [new SceneDefinition("scene", Enumerable.Range(0, count))],
            nodes, [], animations: [RotationClip(0)]);
    }

    /// <summary>Builds a driven linear target plus instances of one 65,537-vertex primitive.</summary>
    /// <param name="instances">The number of mesh instances.</param>
    /// <returns>A source document with the requested measured vertex count.</returns>
    private static ModelDocument ManyVertices(int instances)
    {
        var vertex = new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero);
        var mesh = new SceneMesh("many", [new ScenePrimitive("many", Enumerable.Repeat(vertex, 65_537), [0, 1, 2])]);
        var nodes = new SceneNode[instances + 1];
        nodes[0] = new SceneNode("linear", Linear(Diagonal(1.001f, 1, 0.999f)));
        for (var index = 1; index <= instances; index++)
        {
            nodes[index] = new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0);
        }

        return new ModelDocument("fixture", "many vertices",
            [new SceneDefinition("scene", Enumerable.Range(0, instances + 1))], nodes, [mesh],
            animations: [RotationClip(0)]);
    }

    /// <summary>A clip driving one node's rotation with two identity keys.</summary>
    /// <param name="node">The target node.</param>
    /// <returns>The clip.</returns>
    private static SceneAnimation RotationClip(int node)
    {
        return new SceneAnimation("rotation", [], transformTracks:
            [new SceneTransformTrack(node, SceneTransformProperty.Rotation, KeyTimes, UnitRotationKeys)]);
    }

    /// <summary>A clip driving one node's translation with one key.</summary>
    /// <param name="node">The target node.</param>
    /// <returns>The clip.</returns>
    private static SceneAnimation TranslationClip(int node)
    {
        return new SceneAnimation("translation", [], transformTracks:
            [new SceneTransformTrack(node, SceneTransformProperty.Translation, [0], [0, 0, 0])]);
    }

    /// <summary>A node measurement with a chosen angle bound and neutral other values.</summary>
    /// <param name="index">The node index.</param>
    /// <param name="angle">The angle bound in degrees.</param>
    /// <returns>The entry.</returns>
    private static SceneLinearRestNode NodeEntry(int index, double angle)
    {
        return new SceneLinearRestNode(index, new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
            [1d, 1d, 1d], 0, angle, 0, []);
    }

    /// <summary>Recomputes every measured rest position independently with 4x4 binary64 matrices.</summary>
    /// <param name="document">The source document; its only linear-slot node is the written target.</param>
    /// <param name="written">The rotation written in place of the stored slot.</param>
    /// <param name="variation">Null for the specified rule, or one deliberately wrong reading used as a control.</param>
    /// <returns>The largest displacement, its first owner (origin before mesh positions) and the exact rest extent.</returns>
    private static (double Maximum, int? Worst, double Extent) Positions(ModelDocument document, Quaternion written,
        string? variation = null)
    {
        var count = document.Nodes.Count;
        var parents = new int[count];
        Array.Fill(parents, -1);
        for (var index = 0; index < count; index++)
        {
            foreach (var child in document.Nodes[index].Children)
            {
                parents[child] = index;
            }
        }

        var reachable = new bool[count];
        var pending = new Stack<int>(document.Scenes.SelectMany(static scene => scene.RootNodeIndices));
        while (pending.TryPop(out var next))
        {
            if (reachable[next])
            {
                continue;
            }

            reachable[next] = true;
            foreach (var child in document.Nodes[next].Children)
            {
                pending.Push(child);
            }
        }

        var exactWorlds = new double[count][,];
        var writtenWorlds = new double[count][,];
        for (var index = 0; index < count; index++)
        {
            exactWorlds[index] = World(document, parents, index, null);
            writtenWorlds[index] = World(document, parents, index, written);
        }

        double[] state =
        [
            0, -1, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity,
            double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity
        ];
        for (var index = 0; index < count; index++)
        {
            if (!reachable[index])
            {
                continue;
            }

            Record(state, index, Apply([0, 0, 0], exactWorlds[index]), Apply([0, 0, 0], writtenWorlds[index]));
            var node = document.Nodes[index];
            if (node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var mesh = document.Meshes[meshIndex];
            var primitive = mesh.Primitives[0];
            var weights = variation == "no-morph" ? null : node.MorphWeights ?? mesh.MorphWeights;
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                var position = Morph(primitive, weights, vertex);
                if (node.SkinIndex is { } skinIndex)
                {
                    var (first, second) = Skin(document.Skins[skinIndex], primitive.SkinInfluences!, vertex, position,
                        exactWorlds, writtenWorlds, variation);
                    Record(state, index, first, second);
                }
                else
                {
                    Record(state, index, Apply(position, exactWorlds[index]), Apply(position, writtenWorlds[index]));
                }
            }
        }

        var extent = Math.Sqrt((state[5] - state[2]) * (state[5] - state[2]) +
                               (state[6] - state[3]) * (state[6] - state[3]) +
                               (state[7] - state[4]) * (state[7] - state[4]));
        int? worst = state[1] < 0 ? null : (int)state[1];
        return (state[0], worst, extent);
    }

    /// <summary>Adds one exact and written position to the independent running maximum and exact bounding box.</summary>
    /// <param name="state">Maximum, owner (-1 before the first), box minimum and box maximum.</param>
    /// <param name="owner">The owning node.</param>
    /// <param name="exact">The exact position.</param>
    /// <param name="written">The written position.</param>
    private static void Record(double[] state, int owner, double[] exact, double[] written)
    {
        var distance = Math.Sqrt((written[0] - exact[0]) * (written[0] - exact[0]) +
                                 (written[1] - exact[1]) * (written[1] - exact[1]) +
                                 (written[2] - exact[2]) * (written[2] - exact[2]));
        if (state[1] < 0 || distance > state[0])
        {
            state[0] = distance;
            state[1] = owner;
        }

        for (var axis = 0; axis < 3; axis++)
        {
            state[2 + axis] = Math.Min(state[2 + axis], exact[axis]);
            state[5 + axis] = Math.Max(state[5 + axis], exact[axis]);
        }
    }

    /// <summary>Weights one vertex through each influence's joint, exactly and written.</summary>
    /// <param name="skin">The skin palette.</param>
    /// <param name="influences">The primitive's influences.</param>
    /// <param name="vertex">The vertex.</param>
    /// <param name="position">The default-morphed position.</param>
    /// <param name="exactWorlds">Exact node worlds.</param>
    /// <param name="writtenWorlds">Written node worlds.</param>
    /// <param name="variation">Null, or a control reading that ignores inverse binds or normalizes weights.</param>
    /// <returns>The exact and written skinned positions.</returns>
    private static (double[] Exact, double[] Written) Skin(SceneSkin skin, SceneSkinInfluences influences, int vertex,
        double[] position, double[][,] exactWorlds, double[][,] writtenWorlds, string? variation)
    {
        var exact = new double[3];
        var written = new double[3];
        var stride = influences.InfluencesPerVertex;
        var total = 0d;
        for (var lane = 0; lane < stride; lane++)
        {
            total += influences.Weights[vertex * stride + lane];
        }

        for (var lane = 0; lane < stride; lane++)
        {
            var offset = vertex * stride + lane;
            var palette = influences.JointIndices[offset];
            var joint = skin.JointNodeIndices[palette];
            double weight = influences.Weights[offset];
            if (variation == "normalized-weights")
            {
                weight /= total;
            }

            var bound = skin.BindMode == SceneSkinBindMode.InverseBind && variation != "no-inverse-bind"
                ? Apply(position, Matrix(skin.InverseBindMatrices[palette]))
                : position;
            var first = Apply(bound, exactWorlds[joint]);
            var second = Apply(bound, writtenWorlds[joint]);
            for (var axis = 0; axis < 3; axis++)
            {
                exact[axis] += weight * first[axis];
                written[axis] += weight * second[axis];
            }
        }

        return (exact, written);
    }

    /// <summary>Applies the default relative morph weights to one vertex in binary64.</summary>
    /// <param name="primitive">The primitive.</param>
    /// <param name="weights">The default weights, or null for zero weights.</param>
    /// <param name="vertex">The vertex.</param>
    /// <returns>The morphed position.</returns>
    private static double[] Morph(ScenePrimitive primitive, IReadOnlyList<float>? weights, int vertex)
    {
        var position = primitive.Vertices[vertex].Position;
        double[] result = [position.X, position.Y, position.Z];
        if (weights is null)
        {
            return result;
        }

        for (var target = 0; target < weights.Count; target++)
        {
            var delta = primitive.MorphTargets[target].PositionDeltas[vertex];
            result[0] += delta.X * (double)weights[target];
            result[1] += delta.Y * (double)weights[target];
            result[2] += delta.Z * (double)weights[target];
        }

        return result;
    }

    /// <summary>Composes a node's world from its parents with 4x4 binary64 products, row vectors.</summary>
    /// <param name="document">The document.</param>
    /// <param name="parents">The parent of each node, or -1.</param>
    /// <param name="index">The node.</param>
    /// <param name="written">Null for the exact rest, else the rotation written for the linear-slot node.</param>
    /// <returns>The node's world matrix.</returns>
    private static double[,] World(ModelDocument document, int[] parents, int index, Quaternion? written)
    {
        var node = document.Nodes[index];
        var local = written is { } rotation && node.LocalLinearTrs is { } linear
            ? new SceneTrs(linear.Translation, rotation, linear.Scale).ToMatrix()
            : node.LocalTransform;
        var matrix = Matrix(local);
        return parents[index] < 0 ? matrix : Multiply(matrix, World(document, parents, parents[index], written));
    }

    /// <summary>Copies a Float32 matrix into binary64.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>Its sixteen entries.</returns>
    private static double[,] Matrix(Matrix4x4 matrix)
    {
        return new double[,]
        {
            { matrix.M11, matrix.M12, matrix.M13, matrix.M14 },
            { matrix.M21, matrix.M22, matrix.M23, matrix.M24 },
            { matrix.M31, matrix.M32, matrix.M33, matrix.M34 },
            { matrix.M41, matrix.M42, matrix.M43, matrix.M44 }
        };
    }

    /// <summary>Multiplies two 4x4 binary64 matrices.</summary>
    /// <param name="left">The left factor.</param>
    /// <param name="right">The right factor.</param>
    /// <returns>left * right.</returns>
    private static double[,] Multiply(double[,] left, double[,] right)
    {
        var result = new double[4, 4];
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                for (var inner = 0; inner < 4; inner++)
                {
                    result[row, column] += left[row, inner] * right[inner, column];
                }
            }
        }

        return result;
    }

    /// <summary>Multiplies two row-major 3x3 binary64 matrices.</summary>
    /// <param name="left">The left factor.</param>
    /// <param name="right">The right factor.</param>
    /// <returns>left * right.</returns>
    private static double[] Multiply(double[] left, double[] right)
    {
        var result = new double[9];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                for (var inner = 0; inner < 3; inner++)
                {
                    result[3 * row + column] += left[3 * row + inner] * right[3 * inner + column];
                }
            }
        }

        return result;
    }

    /// <summary>Transforms a row-vector point (w = 1) by a 4x4 binary64 matrix.</summary>
    /// <param name="point">The point.</param>
    /// <param name="matrix">The matrix.</param>
    /// <returns>The transformed point.</returns>
    private static double[] Apply(double[] point, double[,] matrix)
    {
        var result = new double[3];
        for (var column = 0; column < 3; column++)
        {
            result[column] = point[0] * matrix[0, column] + point[1] * matrix[1, column] +
                             point[2] * matrix[2, column] + matrix[3, column];
        }

        return result;
    }

    /// <summary>Copies the upper 3x3 of a matrix, row-major, into binary64.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>Nine entries.</returns>
    private static double[] Upper(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23, matrix.M31, matrix.M32, matrix.M33
        ];
    }

    /// <summary>Returns the IEEE single bits of the upper 3x3 of a matrix, row-major.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>Nine words.</returns>
    private static uint[] Words(Matrix4x4 matrix)
    {
        return Upper(matrix).Select(static value => unchecked((uint)BitConverter.SingleToInt32Bits((float)value)))
            .ToArray();
    }

    /// <summary>Evaluates the System.Numerics row-vector quaternion matrix in binary64.</summary>
    /// <param name="rotation">The quaternion.</param>
    /// <returns>Nine row-major entries.</returns>
    private static double[] RotationMatrix(Quaternion rotation)
    {
        double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        return
        [
            1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w),
            2 * (x * y - z * w), 1 - 2 * (z * z + x * x), 2 * (y * z + x * w),
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (y * y + x * x)
        ];
    }

    /// <summary>Transposes a row-major 3x3 matrix.</summary>
    /// <param name="matrix">The matrix.</param>
    /// <returns>Its transpose.</returns>
    private static double[] Transpose(double[] matrix)
    {
        return [matrix[0], matrix[3], matrix[6], matrix[1], matrix[4], matrix[7], matrix[2], matrix[5], matrix[8]];
    }

    /// <summary>Returns the largest difference between mirrored off-diagonal entries.</summary>
    /// <param name="matrix">A row-major 3x3 matrix.</param>
    /// <returns>The asymmetry.</returns>
    private static double Asymmetry(double[] matrix)
    {
        return Math.Max(Math.Abs(matrix[1] - matrix[3]),
            Math.Max(Math.Abs(matrix[2] - matrix[6]), Math.Abs(matrix[5] - matrix[7])));
    }

    /// <summary>Checks the symmetric part's leading principal minors (Sylvester's criterion).</summary>
    /// <param name="matrix">A row-major 3x3 matrix.</param>
    /// <returns>Whether the symmetric part is positive definite.</returns>
    private static bool IsPositiveDefinite(double[] matrix)
    {
        var symmetric = Symmetric(matrix);
        return symmetric[0] > 0 && symmetric[0] * symmetric[4] - symmetric[1] * symmetric[3] > 0 &&
               Determinant(symmetric) > 0;
    }

    /// <summary>Checks that every principal minor of the symmetric part is nonnegative within 1e-12.</summary>
    /// <param name="matrix">A row-major 3x3 matrix.</param>
    /// <returns>Whether the symmetric part is positive semidefinite.</returns>
    private static bool IsPositiveSemidefinite(double[] matrix)
    {
        var s = Symmetric(matrix);
        const double tolerance = -1e-12;
        return s[0] >= tolerance && s[4] >= tolerance && s[8] >= tolerance &&
               s[0] * s[4] - s[1] * s[3] >= tolerance && s[0] * s[8] - s[2] * s[6] >= tolerance &&
               s[4] * s[8] - s[5] * s[7] >= tolerance && Determinant(s) >= tolerance;
    }

    /// <summary>Returns (M + M^T) / 2.</summary>
    /// <param name="matrix">A row-major 3x3 matrix.</param>
    /// <returns>Its symmetric part.</returns>
    private static double[] Symmetric(double[] matrix)
    {
        var result = new double[9];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                result[3 * row + column] = (matrix[3 * row + column] + matrix[3 * column + row]) / 2;
            }
        }

        return result;
    }

    /// <summary>Returns a row-major 3x3 determinant.</summary>
    /// <param name="m">The matrix.</param>
    /// <returns>The determinant.</returns>
    private static double Determinant(double[] m)
    {
        return m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) +
               m[2] * (m[3] * m[7] - m[4] * m[6]);
    }

    /// <summary>Checks that the columns of a row-major 3x3 matrix are orthonormal within 1e-14.</summary>
    /// <param name="matrix">The matrix.</param>
    private static void AssertOrthonormal(double[] matrix)
    {
        for (var left = 0; left < 3; left++)
        {
            for (var right = 0; right < 3; right++)
            {
                var dot = matrix[left] * matrix[right] + matrix[3 + left] * matrix[3 + right] +
                          matrix[6 + left] * matrix[6 + right];
                Assert.InRange(Math.Abs(dot - (left == right ? 1 : 0)), 0, 1e-14);
            }
        }
    }

    /// <summary>Normalizes the synthetic source quaternion in binary64 and rounds each component once to Float32.</summary>
    /// <returns>The normalized source rotation, the control a reader that discards the amplitude would write.</returns>
    private static Quaternion NormalizedStatic()
    {
        double x = SourceRotation.X, y = SourceRotation.Y, z = SourceRotation.Z, w = SourceRotation.W;
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        return new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
    }

    /// <summary>
    ///     The synthetic stored slot in row-vector form: the unnormalized System.Numerics rotation formula of
    ///     <see cref="SourceRotation" /> in binary64, each element rounded once to Float32. That is (1 - k^2) I + k^2 Q(u)
    ///     for the unit rotation u (84.7 degrees) and k^2 = 0.99932004, so the slot is not orthonormal.
    /// </summary>
    /// <returns>The slot: maximum |L L^T - I| 1.06e-3, singular values 1.0000000123, 0.99938360 and 0.99938358.</returns>
    private static Matrix4x4 SyntheticSlot()
    {
        var m = RotationMatrix(SourceRotation);
        return new Matrix4x4((float)m[0], (float)m[1], (float)m[2], 0, (float)m[3], (float)m[4], (float)m[5], 0,
            (float)m[6], (float)m[7], (float)m[8], 0, 0, 0, 0, 1);
    }

    /// <summary>A sheared slot whose singular values have a closed form.</summary>
    /// <returns>Rows (1, 0.5, 0), (0, 1, 0), (0, 0, 1).</returns>
    private static Matrix4x4 Sheared()
    {
        return new Matrix4x4(1, 0.5f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
    }

    /// <summary>A diagonal slot.</summary>
    /// <param name="x">The first diagonal entry.</param>
    /// <param name="y">The second diagonal entry.</param>
    /// <param name="z">The third diagonal entry.</param>
    /// <returns>diag(x, y, z) with the affine border.</returns>
    private static Matrix4x4 Diagonal(float x, float y, float z)
    {
        return new Matrix4x4(x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1);
    }

    /// <summary>Linear-slot components at the origin with unit scale.</summary>
    /// <param name="slot">The stored slot.</param>
    /// <returns>The components.</returns>
    private static SceneLinearTrs Linear(Matrix4x4 slot)
    {
        return new SceneLinearTrs(Vector3.Zero, slot, Vector3.One);
    }

    /// <summary>Authored identity components.</summary>
    /// <returns>The identity TRS.</returns>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Authored components translated by (x, y, z).</summary>
    /// <param name="x">The X translation.</param>
    /// <param name="y">The Y translation.</param>
    /// <param name="z">The Z translation.</param>
    /// <returns>The TRS.</returns>
    private static SceneTrs At(float x, float y, float z)
    {
        return new SceneTrs(new Vector3(x, y, z), Quaternion.Identity, Vector3.One);
    }

    /// <summary>Reinterprets IEEE single bits.</summary>
    /// <param name="bits">The bits.</param>
    /// <returns>The value.</returns>
    private static float FromBits(uint bits)
    {
        return BitConverter.Int32BitsToSingle(unchecked((int)bits));
    }

    /// <summary>Compares quaternion components bit for bit.</summary>
    /// <param name="expected">The expected value.</param>
    /// <param name="actual">The actual value.</param>
    private static void AssertBits(Quaternion expected, Quaternion actual)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.X), BitConverter.SingleToInt32Bits(actual.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Y), BitConverter.SingleToInt32Bits(actual.Y));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Z), BitConverter.SingleToInt32Bits(actual.Z));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.W), BitConverter.SingleToInt32Bits(actual.W));
    }

    /// <summary>Compares vector components bit for bit.</summary>
    /// <param name="expected">The expected value.</param>
    /// <param name="actual">The actual value.</param>
    private static void AssertBits(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.X), BitConverter.SingleToInt32Bits(actual.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Y), BitConverter.SingleToInt32Bits(actual.Y));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Z), BitConverter.SingleToInt32Bits(actual.Z));
    }

    /// <summary>Compares quaternion components by value, so a signed zero equals zero.</summary>
    /// <param name="expected">The expected value.</param>
    /// <param name="actual">The actual value.</param>
    private static void AssertValue(Quaternion expected, Quaternion actual)
    {
        Assert.Equal(expected.X, actual.X);
        Assert.Equal(expected.Y, actual.Y);
        Assert.Equal(expected.Z, actual.Z);
        Assert.Equal(expected.W, actual.W);
    }

    /// <summary>Checks a relative difference.</summary>
    /// <param name="expected">The independently derived value.</param>
    /// <param name="actual">The measured value.</param>
    /// <param name="tolerance">The relative tolerance.</param>
    private static void AssertRelative(double expected, double actual, double tolerance)
    {
        Assert.True(Math.Abs(actual - expected) <= tolerance * Math.Abs(expected),
            string.Create(CultureInfo.InvariantCulture,
                $"Expected {expected:R} within {tolerance:R} relative, actual {actual:R}."));
    }

    /// <summary>Checks a row's identity, classification and bounds; never its free text.</summary>
    /// <param name="row">The row.</param>
    /// <param name="target">The expected element.</param>
    /// <param name="feature">The expected feature.</param>
    /// <param name="outcome">The expected outcome.</param>
    /// <param name="reason">The expected reason code.</param>
    /// <param name="domain">The expected bound domain, or null for no bounds.</param>
    /// <param name="unit">The expected bound unit.</param>
    /// <param name="maximum">The expected budget.</param>
    /// <param name="observed">The expected observed value.</param>
    private static void AssertRow(ModelFidelityRow row, SceneElementRef target, string feature,
        ModelFidelityOutcome outcome, string reason, string? domain, string? unit, double maximum, double? observed)
    {
        Assert.Equal(target, row.Target);
        Assert.Equal(feature, row.FeatureId);
        Assert.Equal(outcome, row.Outcome);
        Assert.Equal(reason, row.ReasonCode);
        if (domain is null)
        {
            Assert.Null(row.Bounds);
            return;
        }

        var bounds = Assert.IsType<ModelFidelityBounds>(row.Bounds);
        Assert.Equal(domain, bounds.Domain);
        Assert.Equal(unit, bounds.Unit);
        Assert.Equal(maximum, bounds.MaximumError);
        Assert.Equal(observed, bounds.ObservedError);
    }
}
