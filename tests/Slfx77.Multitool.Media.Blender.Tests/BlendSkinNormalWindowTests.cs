// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Connects complete source phases to the saved normal graph through the existing prepared armature owner.</summary>
/// <remarks>Static identity factors are explicit synthetic conditions, not native storage measurement evidence.</remarks>
public sealed class BlendSkinNormalWindowTests
{
    private static readonly int[] Joint = [1];
    private static readonly int[] Mesh = [2];
    private static readonly int[] Roots = [0, 2];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] Bytes = [64, 64, 64, 63, 255, 0, 0, 0, 100, 100, 0, 0];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Scales = [1, 1, 1, 2, 1, 1];
    private static readonly Matrix4x4[] Binds = [Matrix4x4.Identity];

    private static readonly SceneAffineMatrixEnvelope[] Identity =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    private static readonly int?[] Phases = [null, 0, 1];

    /// <summary>Varying scale forces subdivision while both nonunit source amplitude and zero-normal behavior remain explicit.</summary>
    [Fact]
    public void CompletePhasesCompareOriginalNormalsWithoutPositionGroups()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var layout = BlendNativeHierarchyLayout.Create(source, Mesh, token);
        var coordinator = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, new BlendGrannySrtPreparation(), 1, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = Assert.Single(coordinator.PrepareArmatures([factors], token));
        var accepted = new List<int?>();
        var rejected = 0;
        var result = coordinator.Analyze((phase, first, last, window) =>
        {
            var palette = binding.Enclose(window, token);
            var before = coordinator.WorkItems;
            var comparison = binding.EncloseNormal(window, palette, 2, 0, 0, token);
            Assert.Equal(before + 1, coordinator.WorkItems);
            Assert.False(comparison.BothZero);
            Assert.True(comparison.SourceDocumentLength.Low > 1);
            Assert.InRange(1d, comparison.DestinationObjectLength.Low, comparison.DestinationObjectLength.High);
            var zero = binding.EncloseNormal(window, palette, 2, 0, 1, token);
            Assert.True(zero.BothZero);
            Assert.Equal(0, zero.SourceDocumentLength.High);
            Assert.Equal(0, zero.DestinationObjectLength.High);
            if (comparison.MaximumErrorDegrees > 4)
            {
                Assert.Equal(0, phase);
                Assert.True(first < last);
                rejected++;
                return false;
            }

            accepted.Add(phase);
            return true;
        }, token);
        Assert.Equal(3, result.PhaseCount);
        Assert.Equal(Phases, accepted.Distinct());
        Assert.Equal(accepted.Count, result.AcceptedWindowCount);
        Assert.True(rejected > 0);
        Assert.Equal(Bytes, source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
        Assert.Equal(Slots, source.Meshes[0].Primitives[0].SkinInfluences!.JointIndices);
        Assert.Equal(new Vector3(2, 1, .5f), source.Meshes[0].Primitives[0].Vertices[0].Normal);
    }

    /// <summary>Foreign bindings, stale windows, invalid placements and cancellation cannot reuse a current palette.</summary>
    [Fact]
    public void NormalComparisonRequiresExactWindowAndPlacementOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var layout = BlendNativeHierarchyLayout.Create(source, Mesh, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var other = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var phase = BlendNativeHierarchyPhase.Prepare(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, 0, new BlendGrannySrtPreparation(), 1, token);
        var first = phase.Enclose(0, 0, token);
        var second = phase.Enclose(1, 1, token);
        var palette = binding.Enclose(first, token);
        var foreign = other.Enclose(first, token);
        Assert.Throws<ArgumentException>(() => binding.EncloseNormal(second, palette, 2, 0, 0, token));
        Assert.Throws<ArgumentException>(() => binding.EncloseNormal(first, foreign, 2, 0, 0, token));
        Assert.Throws<ArgumentException>(() => binding.EncloseNormal(first, palette, 0, 0, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => binding.EncloseNormal(first, palette, 2, 1, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => binding.EncloseNormal(first, palette, 2, 0, 3, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            binding.EncloseNormal(first, palette, 2, 0, 0, canceled)).CancellationToken);
        Assert.InRange(binding.EncloseNormal(first, palette, 2, 0, 0, token).MaximumErrorDegrees, 0, .01);
    }

    /// <summary>
    ///     Complete primitive comparison includes a later partial-weight point and preserves raw normal amplitudes and
    ///     zeros.
    /// </summary>
    [Fact]
    public void GeometryWindowIncludesEveryOriginalPositionAndNormal()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var layout = BlendNativeHierarchyLayout.Create(source, Mesh, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var primitive = source.Meshes[0].Primitives[0];
        var raw = primitive.SkinInfluences!;
        var lanes = new BlendSkinPrimitiveLanes(raw, raw, [], [], 0, 0, 0, null);
        var geometry = BlendNativeSkinGeometry.Prepare(binding, 2, 0, lanes, token);
        var phase = BlendNativeHierarchyPhase.Prepare(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, null, new BlendGrannySrtPreparation(), 1, token);
        var window = phase.Enclose(0, 0, token);
        var palette = binding.Enclose(window, token);

        var comparison = geometry.Enclose(window, palette, token);

        Assert.Equal(3, comparison.VertexCount);
        Assert.Equal(Vector3.Zero, primitive.Vertices[0].Position);
        // The last point keeps its original byte sum of 200; Blender's group division moves it to unit Y.
        Assert.InRange(comparison.MaximumPositionError, .215, .22);
        Assert.InRange(comparison.MaximumNormalErrorDegrees, 0, .01);
        Assert.InRange(comparison.MaximumRawNormalLengthChange, 1.29, 1.30);
        Assert.Equal(1, comparison.UndefinedZeroNormalCount);
        Assert.Equal(Bytes, raw.Granny2FourWeightBytes);
        Assert.Equal(new Vector3(2, 1, .5f), primitive.Vertices[0].Normal);

        var accepted = Assert.IsType<BlendNativeSkinGeometryWindow>(geometry.EncloseWithinBounds(window, palette,
            comparison.MaximumPositionError, comparison.MaximumNormalErrorDegrees, token));
        Assert.Equal(comparison.VertexCount, accepted.VertexCount);
        Assert.Equal(comparison.MaximumPositionError, accepted.MaximumPositionError);
        Assert.Equal(comparison.MaximumNormalErrorDegrees, accepted.MaximumNormalErrorDegrees);
        Assert.Equal(comparison.MaximumRawNormalLengthChange, accepted.MaximumRawNormalLengthChange);
        Assert.Equal(comparison.UndefinedZeroNormalCount, accepted.UndefinedZeroNormalCount);
        Assert.Equal(comparison.PositionDiagnostic?.Vertex, accepted.PositionDiagnostic?.Vertex);
    }

    /// <summary>An excessive first position or normal rejects without visiting the tail or returning partial evidence.</summary>
    /// <param name="rejectNormal">Rejects the original nonunit normal instead of the first partial-weight position.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeometryAdmissionStopsBeforeTailAfterFirstExcessiveBound(bool rejectNormal)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(!rejectNormal);
        var layout = BlendNativeHierarchyLayout.Create(source, Mesh, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var raw = source.Meshes[0].Primitives[0].SkinInfluences!;
        var lanes = new BlendSkinPrimitiveLanes(raw, raw, [], [], 0, 0, 0, null);
        var charged = 0;
        var rejectTail = false;
        var tailFailure = new InvalidDataException("A rejected query visited the primitive tail.");
        var geometry = BlendNativeSkinGeometry.Prepare(binding, 2, 0, lanes, token, count =>
        {
            charged += count;
            if (rejectTail && charged > 1)
            {
                throw tailFailure;
            }
        });
        var phase = BlendNativeHierarchyPhase.Prepare(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, null, new BlendGrannySrtPreparation(), 1, token);
        var window = phase.Enclose(0, 0, token);
        var palette = binding.Enclose(window, token);
        var normal = binding.EncloseNormal(window, palette, 2, 0, 0, token);
        var angleLimit = rejectNormal ? normal.MaximumErrorDegrees / 2 : 180;
        if (rejectNormal)
        {
            Assert.True(normal.MaximumErrorDegrees > 0);
        }

        charged = 0;
        rejectTail = true;

        Assert.Null(geometry.EncloseWithinBounds(window, palette, rejectNormal ? double.MaxValue : .1, angleLimit,
            out var rejection, token));
        Assert.Equal(1, charged);
        var refused = Assert.IsType<BlendNativeGeometryRejection>(rejection);
        Assert.Equal(rejectNormal, refused.IsNormal);
        Assert.Equal(0, refused.Position.Vertex);
        Assert.True(double.IsFinite(refused.Bound) && refused.Bound > refused.Limit);
        charged = 0;
        Assert.Same(tailFailure, Record.Exception(() => geometry.Enclose(window, palette, token)));
        rejectTail = false;
        charged = 0;
        var complete = geometry.Enclose(window, palette, token);
        Assert.Equal(3, charged);
        Assert.Equal(3, complete.VertexCount);
        Assert.Equal(1, complete.UndefinedZeroNormalCount);
        Assert.InRange(complete.MaximumPositionError, .215, .22);
    }

    /// <summary>A repeated late rejection recomputes the same operands after visiting only its remembered vertex.</summary>
    [Fact]
    public void RepeatedLateRejectionRetainsEvidenceAndReducesVertexVisits()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (geometry, binding, phase) = PrepareHintGeometry(count => charged += count);
        var window = phase.Enclose(0, 0, token);
        var palette = binding.Enclose(window, token);
        charged = 0;

        Assert.Null(geometry.EncloseWithinBounds(window, palette, .1, 180, out var first, token));
        Assert.Equal(3, charged);
        var refusal = Assert.IsType<BlendNativeGeometryRejection>(first);
        Assert.False(refusal.IsNormal);
        Assert.Equal(2, refusal.Position.Vertex);
        Assert.InRange(refusal.Bound, .215, .22);

        charged = 0;
        Assert.Null(geometry.EncloseWithinBounds(window, palette, .1, 180, out var repeated, token));
        Assert.Equal(1, charged);
        Assert.Equal(first, repeated);
    }

    /// <summary>An admitted query after a refusal still covers every original position and normal exactly once.</summary>
    [Fact]
    public void PassingHintRetainsCompleteMaximaAndZeroNormals()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (geometry, binding, phase) = PrepareHintGeometry(count => charged += count);
        var window = phase.Enclose(0, 0, token);
        var palette = binding.Enclose(window, token);
        var expected =
            Assert.IsType<BlendNativeSkinGeometryWindow>(geometry.EncloseWithinBounds(window, palette, .3, 180, token));
        Assert.Null(geometry.EncloseWithinBounds(window, palette, .1, 180, token));

        charged = 0;
        var accepted = Assert.IsType<BlendNativeSkinGeometryWindow>(geometry.EncloseWithinBounds(window, palette,
            .3, 180, out var rejection, token));
        Assert.Equal(3, charged);
        Assert.Null(rejection);
        Assert.Equal(expected, accepted);
        Assert.Equal(3, accepted.VertexCount);
        Assert.Equal(1, accepted.UndefinedZeroNormalCount);
        Assert.InRange(accepted.MaximumRawNormalLengthChange, 1.29, 1.30);
        Assert.Equal(2, accepted.PositionDiagnostic?.Vertex);
    }

    /// <summary>A hint from another window cannot retain its earlier normal measurements or palette results.</summary>
    [Fact]
    public void StaleHintRecomputesChangedWindowAndPalette()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (geometry, binding, phase) = PrepareHintGeometry(count => charged += count);
        var first = phase.Enclose(0, 0, token);
        var second = phase.Enclose(1, 1, token);
        var firstPalette = binding.Enclose(first, token);
        var secondPalette = binding.Enclose(second, token);
        var original = geometry.EncloseForAdmission(first, firstPalette, .3, token);
        var expected = geometry.EncloseForAdmission(second, secondPalette, .3, token);
        Assert.NotEqual(original.MaximumRawNormalLengthChange, expected.MaximumRawNormalLengthChange);
        Assert.Null(geometry.EncloseWithinBounds(first, firstPalette, .1, 180, token));

        charged = 0;
        var accepted = Assert.IsType<BlendNativeSkinGeometryWindow>(geometry.EncloseWithinBounds(second,
            secondPalette, .3, 180, token));
        Assert.Equal(3, charged);
        Assert.Equal(expected, accepted);
    }

    /// <summary>A seeded hint never bypasses cancellation or exact window and binding ownership before vertex work.</summary>
    [Fact]
    public void SeededHintPreservesCancellationAndOwnershipAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (geometry, binding, phase) = PrepareHintGeometry(count => charged += count);
        var first = phase.Enclose(0, 0, token);
        var second = phase.Enclose(1, 1, token);
        var palette = binding.Enclose(first, token);
        var other = BlendArmatureSceneBinding.Prepare(binding.Layout, binding.StaticBounds, token);
        var foreign = other.Enclose(first, token);
        Assert.Null(geometry.EncloseWithinBounds(first, palette, .1, 180, token));
        charged = 0;

        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            geometry.EncloseWithinBounds(first, palette, .1, 180, canceled)).CancellationToken);
        Assert.Equal(0, charged);
        Assert.Throws<ArgumentException>(() => geometry.EncloseWithinBounds(second, palette, .1, 180, token));
        Assert.Equal(0, charged);
        Assert.Throws<ArgumentException>(() => geometry.EncloseWithinBounds(first, foreign, .1, 180, token));
        Assert.Equal(0, charged);
        Assert.Null(geometry.EncloseWithinBounds(first, palette, .1, 180, token));
        Assert.Equal(1, charged);
    }

    /// <summary>Invalid scheduling state cannot skip a vertex or escape the immutable primitive's range.</summary>
    /// <param name="hint">An index outside the fixture's three original vertices.</param>
    [Theory]
    [InlineData(-2)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    [SuppressMessage("Sonar", "S3011", Justification =
        "Corrupts only the private scheduling hint to exercise defensive admission without adding a production mutation API.")]
    public void InvalidHintFallsBackToCompleteOriginalOrder(int hint)
    {
        var token = TestContext.Current.CancellationToken;
        var charged = 0;
        var (geometry, binding, phase) = PrepareHintGeometry(count => charged += count);
        var window = phase.Enclose(0, 0, token);
        var palette = binding.Enclose(window, token);
        // Source counts are immutable, so this is corruption defense rather than a reachable source replacement.
        var field = typeof(BlendNativeSkinGeometry).GetField("_rejectedVertex",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(geometry, hint);
        charged = 0;

        Assert.Null(geometry.EncloseWithinBounds(window, palette, .1, 180, out var rejection, token));
        Assert.Equal(3, charged);
        Assert.Equal(2, Assert.IsType<BlendNativeGeometryRejection>(rejection).Position.Vertex);
    }

    /// <summary>Prepares the existing three-vertex fixture with isolated direct-vertex accounting and its animated phase.</summary>
    /// <param name="chargeWork">Counts the geometry owner's visits independently of the binding's normal queries.</param>
    /// <returns>The source-bound geometry, binding, and first clip used to produce current palettes.</returns>
    private static (BlendNativeSkinGeometry Geometry, BlendArmatureSceneBinding Binding, BlendNativeHierarchyPhase Phase
        )
        PrepareHintGeometry(Action<int> chargeWork)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var layout = BlendNativeHierarchyLayout.Create(source, Mesh, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var raw = source.Meshes[0].Primitives[0].SkinInfluences!;
        var lanes = new BlendSkinPrimitiveLanes(raw, raw, [], [], 0, 0, 0, null);
        var geometry = BlendNativeSkinGeometry.Prepare(binding, 2, 0, lanes, token, chargeWork);
        var phase = BlendNativeHierarchyPhase.Prepare(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, 0, new BlendGrannySrtPreparation(), 1, token);
        return (geometry, binding, phase);
    }

    /// <summary>
    ///     Prepared primitive comparisons retain exact source lanes and reject foreign or stale palette ownership and
    ///     cancellation.
    /// </summary>
    [Fact]
    public void GeometryPreparationAndQueriesRequireExactOwners()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var layout = BlendNativeHierarchyLayout.Create(source, Mesh, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, 1, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var other = BlendArmatureSceneBinding.Prepare(layout, factors, token);
        var raw = source.Meshes[0].Primitives[0].SkinInfluences!;
        var lanes = new BlendSkinPrimitiveLanes(raw, raw, [], [], 0, 0, 0, null);
        var foreign = lanes with { Source = Source().Meshes[0].Primitives[0].SkinInfluences! };
        Assert.Throws<ArgumentException>(() => BlendNativeSkinGeometry.Prepare(binding, 2, 0, foreign, token));
        var geometry = BlendNativeSkinGeometry.Prepare(binding, 2, 0, lanes, token);
        var phase = BlendNativeHierarchyPhase.Prepare(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, 0, new BlendGrannySrtPreparation(), 1, token);
        var first = phase.Enclose(0, 0, token);
        var second = phase.Enclose(1, 1, token);
        var palette = binding.Enclose(first, token);
        var foreignPalette = other.Enclose(first, token);

        Assert.Throws<ArgumentException>(() => geometry.Enclose(second, palette, token));
        Assert.Throws<ArgumentException>(() => geometry.Enclose(first, foreignPalette, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendNativeSkinGeometry.Prepare(binding, 2, 0, lanes, canceled)).CancellationToken);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            geometry.Enclose(first, palette, canceled)).CancellationToken);
        Assert.Equal(3, geometry.Enclose(first, palette, token).VertexCount);
    }

    /// <summary>Preserves original raw slots, a nonunit normal, a zero normal and two distinct original clip identities.</summary>
    /// <param name="partialFirst">Moves the partial-weight point first to exercise rejection before the remaining vertices.</param>
    private static ModelDocument Source(bool partialFirst = false)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, new Vector3(2, 1, .5f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.Zero, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        if (partialFirst)
        {
            vertices = [vertices[2], vertices[0], vertices[1]];
        }

        var weights = partialFirst ? [100, 100, 0, 0, 64, 64, 64, 63, 255, 0, 0, 0] : Bytes;
        var primitive = new ScenePrimitive("raw normals", vertices, Triangle,
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(Slots, weights));
        return new ModelDocument("fixture", "normal windows", [new SceneDefinition("scene", Roots)],
            [
                new SceneNode("root", identity, Joint), new SceneNode("joint", identity),
                new SceneNode("mesh", new SceneTrs(new Vector3(100, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0, skinIndex: 0)
            ], [new SceneMesh("mesh", [primitive])],
            skins: [new SceneSkin("skin", Joint, Binds)],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Scale, Times, Scales)], durationSeconds: 1),
                new SceneAnimation("same", [], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
