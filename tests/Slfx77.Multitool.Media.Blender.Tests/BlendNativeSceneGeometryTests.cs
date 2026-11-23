// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete original-placement geometry obligations on the existing hierarchy and measured binding owner.</summary>
/// <remarks>Identity static factors are explicit synthetic conditions, not importer measurement evidence.</remarks>
public sealed class BlendNativeSceneGeometryTests
{
    private static readonly int[] RootNode = [0];
    private static readonly int[] Roots = [0, 1, 2, 3];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] FullBytes = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
    private static readonly byte[] PartialBytes = [255, 0, 0, 0, 255, 0, 0, 0, 100, 100, 0, 0];
    private static readonly float[] OrdinaryWeights = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
    private static readonly Vector3[] ZeroDeltas = new Vector3[3];
    private static readonly Matrix4x4[] Binds = [Matrix4x4.Identity];

    private static readonly SceneAffineMatrixEnvelope[] Identity =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    private static readonly int?[] PhaseIndices = [null, 0, 1];
    private static readonly float[] NativeTimes = [0, 1];
    private static readonly float[] NativePositions = [0, 0, 0, 1, 0, 0];
    private static readonly float[] AddedNativeKey = [.25f];
    private static readonly float[] OtherFailureTime = [.5f];
    private static readonly float[] ZeroFailureTime = [0];

    /// <summary>
    ///     Rest and duplicate-named original clips include raw skin vertices and both placements of the same unskinned
    ///     mesh.
    /// </summary>
    [Fact]
    public void CompleteGeometryRetainsEveryPhasePlacementAndPreparedLaneOwner()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var (owner, preparation, factors) = Prepare(source);
        Assert.Throws<InvalidOperationException>(() => owner.AnalyzeGeometry(token));
        owner.PrepareArmatures([factors], token);
        var result = owner.AnalyzeGeometry(token);

        Assert.Same(source, result.Hierarchy.Source);
        Assert.Same(owner.Layout, result.Hierarchy.Layout);
        Assert.Equal(PhaseIndices, result.Phases.Select(static phase => phase.AnimationIndex));
        Assert.Equal(3, result.Hierarchy.PhaseCount);
        Assert.All(result.Phases, phase =>
        {
            Assert.Equal(9, phase.VertexCount);
            Assert.InRange(phase.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(phase.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
            Assert.InRange(phase.MaximumRawNormalLengthChange, 1.29, 1.30);
            Assert.Equal(1, phase.UndefinedZeroNormalCount);
        });
        var raw = source.Meshes[0].Primitives[0].SkinInfluences;
        Assert.Same(raw, result.SkinLanes.Primitive(0, 0)!.Source);
        Assert.Same(raw, result.SkinLanes.Emitted(0, 0));
        Assert.Equal(FullBytes, raw!.Granny2FourWeightBytes);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<BlendNativeSceneGeometryPhase>>(result.Phases).Clear());
        result.Hierarchy.RequireCurrentPreparation(preparation);
        var work = owner.WorkItems;
        var repeated = owner.AnalyzeGeometry(token);
        Assert.Same(result.SkinLanes, repeated.SkinLanes);
        Assert.Equal(result.Phases, repeated.Phases);
        Assert.True(owner.WorkItems > work);
    }

    /// <summary>Single-visit grants suspend inside raw skin and rigid vertex checks without changing complete evidence.</summary>
    [Fact]
    public async Task BatchedGeometryMatchesEveryOrdinaryPhaseWithoutReplayingVertices()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var (ordinary, _, ordinaryFactors) = Prepare(source);
        ordinary.PrepareArmatures([ordinaryFactors], token);
        var expected = ordinary.AnalyzeGeometry(token);
        var grants = 0;
        var actual = await BlendNativePreparationBatches.RunAsync(batches =>
        {
            var (owner, preparation, factors) = Prepare(source, batches: batches);
            owner.PrepareArmatures([factors], batches.Token);
            var result = owner.AnalyzeGeometry(batches.Token);
            result.RequireSource(source, result.Hierarchy, preparation);
            Assert.Equal(ordinary.WorkItems, owner.WorkItems);
            return result;
        }, token, 1, (grant, _) =>
        {
            grants++;
            Assert.InRange(grant, 1, SceneSourcePoseBounds.MaximumWorkItems);
            return ValueTask.CompletedTask;
        });

        // A one-visit grant empties after every individual vertex charge; larger reservation blocks
        // receive exactly their own size and are also empty before the following vertex operation.
        Assert.True(grants > 27);
        Assert.Equal(expected.Phases, actual.Phases);
        Assert.Equal(expected.Hierarchy.PhaseCount, actual.Hierarchy.PhaseCount);
        Assert.Equal(expected.Hierarchy.AcceptedWindowCount, actual.Hierarchy.AcceptedWindowCount);
        Assert.Equal(expected.Hierarchy.MaximumAbsoluteComponentErrors,
            actual.Hierarchy.MaximumAbsoluteComponentErrors);
        Assert.Same(source.Meshes[0].Primitives[0].SkinInfluences, actual.SkinLanes.Primitive(0, 0)!.Source);
        Assert.All(actual.Phases, static phase => Assert.Equal(9, phase.VertexCount));
    }

    /// <summary>A later raw vertex exceeding the fixed position allowance refuses even when the first stored point is zero.</summary>
    /// <param name="scale">The exact output scale applied to both measured error and the unchanged position allowance.</param>
    [Theory]
    [InlineData(1d)]
    [InlineData(2d)]
    public void PositionLossCannotReplaceTheFixedAllowanceOrPublishPartialPhases(double scale)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(4);
        var (owner, _, factors) = Prepare(source, scale);
        owner.PrepareArmatures([factors], token);
        var work = owner.WorkItems;
        BlendNativeSceneGeometryResult? published = null;

        var failure = Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeGeometry(token));

        Assert.Null(published);
        Assert.StartsWith("Native Blender rest geometry exceeds its fixed bounds:", failure.Message,
            StringComparison.Ordinal);
        Assert.Contains("Rest has no animation keys to refine.", failure.Message, StringComparison.Ordinal);
        Assert.Contains("node 1, mesh 0, primitive 0, vertex 2, skin 0", failure.Message, StringComparison.Ordinal);
        Assert.Contains("output comparison space (meters), dominant axis Y", failure.Message, StringComparison.Ordinal);
        Assert.Contains("source position interval", failure.Message, StringComparison.Ordinal);
        Assert.Contains("destination position interval", failure.Message, StringComparison.Ordinal);
        Assert.Contains("not measured Blender displacement", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Armature stage context: palette joint", failure.Message, StringComparison.Ordinal);
        Assert.Contains("local residual radii target/world", failure.Message, StringComparison.Ordinal);
        Assert.Contains("maximum factor entry widths", failure.Message, StringComparison.Ordinal);
        Assert.True(owner.WorkItems > work);
        Assert.Equal(Vector3.Zero, source.Meshes[0].Primitives[0].Vertices[0].Position);
        Assert.Equal(PartialBytes, source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>A later unskinned placement can own the scene maximum without being labeled as the earlier raw-skin loss.</summary>
    [Fact]
    public void RestDiagnosticIdentifiesTheActualMaximumAcrossPlacements()
    {
        var token = TestContext.Current.CancellationToken;
        // An exactly representable nonidentity root retains the existing evaluated-root precision allowance.
        // A scale that rounds to identity receives zero allowance and cannot exercise this diagnostic case.
        var (owner, _, factors) = Prepare(Source(5), 2);
        owner.PrepareArmatures([factors], token);
        var expectedNode = -1;
        BlendNativeSkinGeometryWindow? expected = null;
        owner.Analyze((phase, _, _, window) =>
        {
            if (phase is not null)
            {
                return true;
            }

            for (var node = 2; node <= 3; node++)
            {
                var measured = BlendNativePlacementGeometry.Enclose(window, node, 0, owner.ChargeWork, token);
                if (expected is null || measured.MaximumPositionError > expected.MaximumPositionError)
                {
                    expectedNode = node;
                    expected = measured;
                }
            }

            return true;
        }, token);
        var maximum = Assert.IsType<BlendNativeSkinGeometryWindow>(expected);
        Assert.True(maximum.MaximumPositionError > .5,
            $"Expected the large rigid point to dominate the raw skin: {maximum.MaximumPositionError:R} m.");
        var diagnostic = Assert.IsType<BlendNativePositionDiagnostic>(maximum.PositionDiagnostic);
        Assert.Equal(2, diagnostic.Vertex);
        Assert.True(diagnostic.ReferenceRelative);
        Assert.Null(diagnostic.Armature);

        var failure = Assert.Throws<NotSupportedException>(() => owner.AnalyzeGeometry(token));

        Assert.Contains($"position {maximum.MaximumPositionError.ToString("R", CultureInfo.InvariantCulture)} m",
            failure.Message, StringComparison.Ordinal);
        Assert.Contains($"node {expectedNode}, mesh 1, primitive 0, vertex 2, skin none", failure.Message,
            StringComparison.Ordinal);
        Assert.Contains($"dominant axis {(char)('X' + diagnostic.Axis)}", failure.Message, StringComparison.Ordinal);
        Assert.Contains("reference-relative source error interval", failure.Message, StringComparison.Ordinal);
        Assert.Contains("reference-relative destination error interval", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Armature stage context:", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Only an already measured failed singleton matching the terminal phase and exact time can annotate a refusal.</summary>
    /// <param name="mismatch">Zero matches; other cases change the terminal time, phase, queried width or phase attempt.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TerminalGeometryDiagnosticRequiresTheSameFailedSingleton(int mismatch)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, factors) = Prepare(Source(4));
        var binding = BlendArmatureSceneBinding.Prepare(owner.Layout, factors, token, owner.ChargeWork);
        var admission = BlendNativeSceneGeometryAdmission.Measure(owner, token);
        var geometry = BlendNativeSceneGeometry.Prepare(owner, [binding], admission, token);
        var phase = owner.PreparePhase(0, token);
        var first = mismatch == 3 ? 0 : AddedNativeKey[0];
        var last = mismatch == 3 ? 1 : first;
        var window = phase.Enclose(first, last, token);
        NotSupportedException? primary = null;
        var failure = Assert.Throws<NotSupportedException>(() => geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, first, last, window));
            if (mismatch == 4)
            {
                begin(0);
            }

            var terminalPhase = mismatch == 2 ? 1 : 0;
            var terminalTimes = mismatch switch { 1 => OtherFailureTime, 2 => ZeroFailureTime, _ => AddedNativeKey };
            try
            {
                owner.RefineNative(terminalPhase, terminalTimes, phase.RetainedBytes, token);
            }
            catch (NotSupportedException error)
            {
                primary = error;
                throw;
            }

            throw new InvalidOperationException("An absent-track phase cannot add a native sample.");
        }, token));
        Assert.NotNull(primary);
        if (mismatch == 0)
        {
            Assert.Same(primary, failure.InnerException);
            Assert.StartsWith(primary.Message, failure.Message, StringComparison.Ordinal);
            Assert.Contains("original phase 0, singleton 0.25 seconds", failure.Message, StringComparison.Ordinal);
            Assert.Contains("node 1, mesh 0, primitive 0, vertex 2, skin 0", failure.Message, StringComparison.Ordinal);
            Assert.Contains("not measured Blender displacement", failure.Message, StringComparison.Ordinal);
        }
        else
        {
            Assert.Same(primary, failure);
            Assert.DoesNotContain("Maximum position context", failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     A refused interval skips later placements without publishing geometry; the same static scene's
    ///     singleton still traverses every placement for its terminal diagnostic.
    /// </summary>
    [Fact]
    public void RejectedIntervalSkipsRemainingPlacementsWithoutPublishingEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var withoutTail = Measure(false);
        var withTail = Measure(true);

        Assert.Equal(withoutTail.RejectedWork, withTail.RejectedWork);
        Assert.True(withTail.DiagnosticWork > withoutTail.DiagnosticWork,
            $"Complete singleton diagnostics spent {withTail.DiagnosticWork} items with later placements and {withoutTail.DiagnosticWork} without them.");

        // <summary>Measures the same cold interval and subsequent singleton with an unchanged node hierarchy.</summary>
        // <param name="includeRigidPlacements">Whether the later nodes retain their mesh attachments.</param>
        // <returns>The charged interval-refusal and complete singleton work, without publishing geometry.</returns>
        (long RejectedWork, long DiagnosticWork) Measure(bool includeRigidPlacements)
        {
            var (owner, _, factors) = Prepare(Source(4, includeRigidPlacements));
            var binding = BlendArmatureSceneBinding.Prepare(owner.Layout, factors, token, owner.ChargeWork);
            var admission = BlendNativeSceneGeometryAdmission.Measure(owner, token);
            var geometry = BlendNativeSceneGeometry.Prepare(owner, [binding], admission, token);
            var phase = owner.PreparePhase(0, token);
            var interval = phase.Enclose(0, 1, token);
            var singleton = phase.Enclose(.25f, .25f, token);
            var end = new InvalidOperationException("End of rejected-window probe.");
            BlendNativeSceneGeometryResult? published = null;
            long rejectedWork = 0;
            long diagnosticWork = 0;

            var failure = Assert.Throws<InvalidOperationException>(() => published = geometry.Analyze((accept, begin) =>
            {
                begin(0);
                var before = owner.WorkItems;
                Assert.False(accept(0, 0, 1, interval));
                rejectedWork = owner.WorkItems - before;
                before = owner.WorkItems;
                Assert.False(accept(0, .25f, .25f, singleton));
                diagnosticWork = owner.WorkItems - before;
                throw end;
            }, token));

            Assert.Same(end, failure);
            Assert.Null(published);
            Assert.True(rejectedWork > 0);
            Assert.True(diagnosticWork > 0);
            return (rejectedWork, diagnosticWork);
        }
    }

    /// <summary>Ordinary skin execution and morph geometry remain unsupported instead of being omitted.</summary>
    /// <param name="profile">Ordinary skin or a morph target.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void UnsupportedGeometryProfilesRefuseBeforeAnyPhaseCanBePublished(int profile)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, factors) = Prepare(Source(profile));
        owner.PrepareArmatures([factors], token);
        BlendNativeSceneGeometryResult? published = null;
        Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeGeometry(token));
        Assert.Null(published);
    }

    /// <summary>Explicit point geometry fails source validation before a hierarchy owner or geometry result can be published.</summary>
    [Fact]
    public void PointGeometryRequiresLoweringBeforeOwnerPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        BlendNativeHierarchyPreparation? owner = null;
        BlendNativeSceneGeometryResult? published = null;
        var failure = Assert.Throws<InvalidDataException>(() =>
        {
            var prepared = Prepare(Source(3));
            owner = prepared.Owner;
            owner.PrepareArmatures([prepared.Factors], token);
            published = owner.AnalyzeGeometry(token);
        });

        Assert.Equal("Source geometry requires explicit lowering before legacy scene validation or pose evaluation.",
            failure.Message);
        Assert.Null(owner);
        Assert.Null(published);
    }

    /// <summary>
    ///     Canceled and resource-exhausted analyses publish nothing while prepared lane reuse retains the spent-work
    ///     counter.
    /// </summary>
    [Fact]
    public void CancellationAndPersistentBudgetFailureCannotPublishGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, factors) = Prepare(Source());
        owner.PrepareArmatures([factors], token);
        var canceled = new CancellationToken(true);
        BlendNativeSceneGeometryResult? published = null;
        Assert.Equal(canceled,
            Assert.Throws<OperationCanceledException>(() => published = owner.AnalyzeGeometry(canceled))
                .CancellationToken);
        Assert.Null(published);
        var complete = owner.AnalyzeGeometry(token);
        Assert.Equal(3, complete.Phases.Count);
        owner.ChargeWork(checked((int)(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems)));
        var failure = Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeGeometry(token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(published);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, owner.WorkItems);
    }

    /// <summary>
    ///     Equal-sized foreign layouts or poses cannot borrow another window's rigid hierarchy evidence or spend geometry
    ///     work.
    /// </summary>
    [Fact]
    public void RigidGeometryRejectsForeignWindowEvidenceBeforeChargingWork()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, _) = Prepare(Source());
        var (other, _, _) = Prepare(Source());
        BlendNativeHierarchyWindow? captured = null;
        BlendNativeHierarchyWindow? foreign = null;
        owner.Analyze((phase, _, _, window) =>
        {
            if (phase is null)
            {
                captured = window;
            }

            return true;
        }, token);
        other.Analyze((phase, _, _, window) =>
        {
            if (phase is null)
            {
                foreign = window;
            }

            return true;
        }, token);
        var current = Assert.IsType<BlendNativeHierarchyWindow>(captured);
        var different = Assert.IsType<BlendNativeHierarchyWindow>(foreign);
        Assert.Equal(current.Layout.NodeCount, different.Layout.NodeCount);
        Assert.Same(current.SourcePose.WorldMatrices[2], current.Hierarchy[2].SourceDocumentWorld);
        var charged = 0;
        Action<int> charge = count => charged += count;

        Assert.Throws<ArgumentException>(() => BlendNativePlacementGeometry.Enclose(
            current with { Layout = different.Layout }, 2, 0, charge, token));
        Assert.Throws<ArgumentException>(() => BlendNativePlacementGeometry.Enclose(
            current with { SourcePose = different.SourcePose }, 2, 0, charge, token));
        Assert.Throws<ArgumentException>(() => BlendNativePlacementGeometry.Enclose(
            current with { Layout = different.Layout, SourcePose = different.SourcePose }, 2, 0, charge, token));
        Assert.Equal(0, charged);
    }

    /// <summary>
    ///     The completed geometry and exact source lane owner survive plan forwarding and produce actual package skin
    ///     bytes.
    /// </summary>
    [Fact]
    public async Task PackageMappingRetainsCompletedGeometryAndPreparedLaneSource()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var (owner, preparation, factors) = Prepare(source);
        owner.PrepareArmatures([factors], token);
        var result = owner.AnalyzeGeometry(token);
        var plan = GeometryPlan(result, preparation, factors);
        var request = BlenderPackageRequest.FromPlan(plan, []);

        Assert.Same(result, plan.Recipe.NativeGeometryResult);
        Assert.Same(result, request.NativeGeometryResult);
        Assert.Same(result.Hierarchy, request.NativeHierarchyResult);
        Assert.Same(source, request.NativeGeometryResult!.SkinLanes.Source);
        Assert.Same(result.SkinLanes, request.NativeGeometryResult.SkinLanes);
        var entries = new List<BlenderPackageEntry>();
        var meshes = BlenderPackageGeometryMapper.Map(request.Document, entries, out var primitiveCount, token,
            request.StaticArmatureBounds, request.NativeGeometryResult.SkinLanes);
        Assert.Equal(2, primitiveCount);
        var skin = Assert.IsType<BlenderPackageInfluencesManifest>(meshes[0].Primitives[0].Influences);
        var weights = Assert.Single(entries, entry => entry.Path == skin.Weights.Path);
        using var stream = new MemoryStream();
        await weights.Write(stream, token);
        var bytes = stream.ToArray();
        var emitted = result.SkinLanes.Emitted(0, 0)!;
        Assert.Equal(emitted.Weights.Count * sizeof(float), bytes.Length);
        for (var index = 0; index < emitted.Weights.Count; index++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(emitted.Weights[index]),
                BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(index * sizeof(float), sizeof(float))));
        }

        var normals = Assert.IsType<BlenderPackageNormalInfluencesManifest>(meshes[0].Primitives[0].NormalInfluences);
        Assert.NotNull(normals.Granny2FourWeightBytes);

        var untouched = new List<BlenderPackageEntry>();
        Assert.Throws<ArgumentException>(() => BlenderPackageGeometryMapper.Map(Source(), untouched, out _, token,
            preparedSkinLanes: result.SkinLanes));
        Assert.Empty(untouched);
        var incompleteReport =
            Assert.Throws<ArgumentException>(() => BlenderPackageWriter.BuildManifest(request, token));
        Assert.Contains("complete original phase domain", incompleteReport.Message, StringComparison.Ordinal);
    }

    /// <summary>A qualified owner prepares every binding and completed phase under its executable's schedule.</summary>
    [Fact]
    public void QualifiedOwnersCarryTheirScheduleToBindingsAndGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var profile = BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, new string('b', 64));
        var (owner, _, factors) = Prepare(Source(), inverseProfile: profile);
        var (admittedOwner, _, admittedFactors) = Prepare(Source());

        var binding = Assert.Single(owner.PrepareArmatures([factors], token));
        admittedOwner.PrepareArmatures([admittedFactors], token);
        var result = owner.AnalyzeGeometry(token);
        var admitted = admittedOwner.AnalyzeGeometry(token);

        Assert.Same(profile, owner.InverseProfile);
        Assert.Equal(BlendInverseReciprocalSchedule.Division, binding.InverseSchedule);
        Assert.Same(profile, result.InverseProfile);
        Assert.Same(BlendInverseProfile.Admitted, admitted.InverseProfile);
    }

    /// <summary>
    ///     Resolved phase rows state a qualified executable premise, and a report without it cannot accompany that
    ///     geometry.
    /// </summary>
    [Fact]
    public void QualifiedGeometryRowsStateTheirExecutablePremise()
    {
        var token = TestContext.Current.CancellationToken;
        var profile = BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, new string('c', 64));
        var (owner, preparation, factors) = Prepare(Source(6), inverseProfile: profile);
        var (admittedOwner, admittedPreparation, admittedFactors) = Prepare(Source(6));
        owner.PrepareArmatures([factors], token);
        admittedOwner.PrepareArmatures([admittedFactors], token);
        var qualified = owner.AnalyzeGeometry(token);
        var admitted = admittedOwner.AnalyzeGeometry(token);
        Assert.All(qualified.Phases, static phase => Assert.Equal(0, phase.UndefinedZeroNormalCount));

        var scoped = ResolvePhaseRows(qualified, preparation, factors);
        var plain = ResolvePhaseRows(admitted, admittedPreparation, admittedFactors);

        foreach (var feature in new[] { "geometry/native-position", "geometry/native-normal" })
        {
            Assert.All(scoped.Rows.Where(row => row.FeatureId == feature),
                row => Assert.EndsWith(profile.Scope, row.Description, StringComparison.Ordinal));
            Assert.All(plain.Rows.Where(row => row.FeatureId == feature),
                row => Assert.DoesNotContain("SHA-256", row.Description, StringComparison.Ordinal));
        }

        Assert.All(scoped.Rows.Where(static row => row.FeatureId == "geometry/native-zero-normals"),
            row => Assert.DoesNotContain(profile.Scope, row.Description, StringComparison.Ordinal));
        BlendNativeFidelity.RequireComplete(qualified, scoped, 1, token);
        Assert.Throws<ArgumentException>(() => BlendNativeFidelity.RequireComplete(qualified, plain, 1, token));
        Assert.Throws<ArgumentException>(() => BlendNativeFidelity.RequireComplete(admitted, scoped, 1, token));
    }

    /// <summary>
    ///     Same-shaped foreign lanes, independently completed hierarchy evidence and later native revisions cannot be
    ///     substituted.
    /// </summary>
    [Fact]
    public void GeometryPackageOwnersRejectForeignLanesMismatchedHierarchyAndStaleRevision()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, preparation, factors) = Prepare(Source());
        owner.PrepareArmatures([factors], token);
        var result = owner.AnalyzeGeometry(token);
        var plan = GeometryPlan(result, preparation, factors);
        var request = BlenderPackageRequest.FromPlan(plan, []);
        var foreignLanes = BlendSkinLaneLowering.Create(Source(), token);
        Assert.Throws<ArgumentException>(() => new BlendNativeSceneGeometryResult(result.Hierarchy, foreignLanes,
            result.Phases.ToArray()));
        var another = owner.AnalyzeGeometry(token);
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(owner.Source, plan.Options, plan.Fidelity,
            [], null, null, preparation, owner.Layout, [factors], another.Hierarchy, result));
        Assert.Throws<ArgumentException>(() => new BlendRecipe(Matrix4x4.Identity, 1, Vector3.Zero, 0, [], [],
            grannySrtPreparation: preparation, nativeHierarchyLayout: owner.Layout, staticArmatureBounds: [factors],
            nativeHierarchyResult: another.Hierarchy, nativeGeometryResult: result));
        Assert.Throws<ArgumentException>(() =>
            result.RequireSource(owner.Source, result.Hierarchy, new BlendGrannySrtPreparation()));

        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, NativeTimes, NativePositions), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var clip = new SceneAnimation("later", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1);
        preparation.RefineGranny2(Assert.Single(BlendAnimationCurves.Enumerate(clip)), AddedNativeKey, token);
        Assert.Throws<InvalidOperationException>(() => request.RequireCurrentHierarchy(token));
        Assert.Throws<InvalidOperationException>(() => BlenderPackageRequest.FromPlan(plan, []));
        Assert.Throws<InvalidOperationException>(() => GeometryPlan(result, preparation, factors));
    }

    /// <summary>Retains actual completed owners with transform-only rows; this fixture does not open public raw admission.</summary>
    /// <summary>Resolves the four pending native rows of every original phase against completed geometry.</summary>
    private static ModelFidelityReport ResolvePhaseRows(BlendNativeSceneGeometryResult geometry,
        BlendGrannySrtPreparation preparation, BlendArmatureStaticBounds factors)
    {
        var token = TestContext.Current.CancellationToken;
        var hierarchy = geometry.Hierarchy;
        var rows = new List<ModelFidelityRow>();
        for (var phase = 0; phase < geometry.Phases.Count; phase++)
        {
            var target = phase == 0
                ? new SceneElementRef(SceneElementKind.Document)
                : new SceneElementRef(SceneElementKind.Animation, phase - 1);
            foreach (var feature in new[]
                     {
                         "geometry/native-position", "geometry/native-normal",
                         "geometry/native-normal-amplitude", "geometry/native-zero-normals"
                     })
            {
                rows.Add(BlendNativeFidelity.Pending(target, feature, "Pending native phase."));
            }
        }

        var recipe = new BlendRecipe(Matrix4x4.Identity, 1, Vector3.Zero, 0, [], [],
            grannySrtPreparation: preparation, nativeHierarchyLayout: hierarchy.Layout, staticArmatureBounds: [factors],
            nativeHierarchyResult: hierarchy, nativeGeometryResult: geometry);
        var plan = new BlendWritePlan(hierarchy.Source, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestWriter.Options(),
            new ModelFidelityReport(rows, token), recipe, hierarchy.Layout, token);
        return BlendNativeFidelity.Resolve(plan, recipe, token);
    }

    /// <summary>
    ///     Builds a test write plan from existing geometry evidence, adding bounded world-composition rows for its
    ///     hierarchy.
    /// </summary>
    /// <param name="result">Prepared geometry result and its owning hierarchy.</param>
    /// <param name="preparation">Granny preparation retained in the test recipe.</param>
    /// <param name="factors">Static armature bounds retained beside the supplied results.</param>
    private static BlendWritePlan GeometryPlan(BlendNativeSceneGeometryResult result,
        BlendGrannySrtPreparation preparation,
        BlendArmatureStaticBounds factors)
    {
        var hierarchy = result.Hierarchy;
        var report = new ModelFidelityReport(hierarchy.MaximumAbsoluteComponentErrors.Select((error, node) =>
            new ModelFidelityRow(
                new SceneElementRef(SceneElementKind.Node, node), "transform/world-composition",
                ModelFidelityOutcome.Approximated,
                BlendReasonCodes.NodeWorldCompositionBounded, "Completed conditional hierarchy fixture evidence.",
                new ModelFidelityBounds("output world", "matrix-component", 1, error))));
        var recipe = new BlendRecipe(Matrix4x4.Identity, 1, Vector3.Zero, 0, [], [],
            grannySrtPreparation: preparation, nativeHierarchyLayout: hierarchy.Layout, staticArmatureBounds: [factors],
            nativeHierarchyResult: hierarchy, nativeGeometryResult: result);
        return new BlendWritePlan(hierarchy.Source, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestWriter.Options(),
            report, recipe, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates the existing exact hierarchy and source-bound measured static recipe without preparing any geometry.</summary>
    /// <param name="source">The immutable original geometry and phase owner.</param>
    /// <param name="scale">The shared finite output scale.</param>
    /// <param name="inverseProfile">The optional qualified inverse schedule.</param>
    /// <param name="batches">Optional real suspended-stack scheduling for the identical fixture.</param>
    /// <returns>The persistent owner, cache and original skin recipe.</returns>
    private static (BlendNativeHierarchyPreparation Owner, BlendGrannySrtPreparation Preparation,
        BlendArmatureStaticBounds Factors)
        Prepare(ModelDocument source, double scale = 1, BlendInverseProfile? inverseProfile = null,
            BlendNativePreparationBatches? batches = null)
    {
        var token = batches?.Token ?? TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        var preparation = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token), layout,
            preparation, scale, token,
            inverseProfile: inverseProfile, batches: batches);
        return (owner, preparation, BlendArmatureStaticBounds.Create(source, 0, scale, Identity, Identity, token));
    }

    /// <summary>Retains one raw skin placement, two unskinned instances and absent-track/zero-duration original phases.</summary>
    /// <param name="profile">
    ///     Zero is qualified; one through three select unsupported domains; four retains partial raw byte sums;
    ///     five adds a large rigid point whose evaluated-root precision allowance produces a later placement maximum;
    ///     six replaces the stored-zero normal so every original normal direction is defined.
    /// </param>
    /// <param name="includeRigidPlacements">
    ///     Whether both rigid nodes retain their mesh attachments; their transforms and
    ///     hierarchy remain unchanged.
    /// </param>
    /// <returns>A small source-only scene with observably different original normal amplitudes.</returns>
    private static ModelDocument Source(int profile = 0, bool includeRigidPlacements = true)
    {
        SceneVertex[] skinned =
        [
            new(Vector3.Zero, new Vector3(2, 1, .5f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, profile == 6 ? Vector3.UnitY : Vector3.Zero, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        SceneVertex[] plain =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(profile == 5 ? new Vector3(100_000_000, 1, 0) : Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var rawBytes = profile is 4 or 5 ? PartialBytes : FullBytes;
        var influences = profile == 1
            ? new SceneSkinInfluences(4, Slots, OrdinaryWeights)
            : SceneSkinInfluences.FromGranny2FourWeightSse(Slots, rawBytes);
        var primitive = new ScenePrimitive("raw", profile == 1 ? plain : skinned, Triangle, skinInfluences: influences,
            morphTargets: profile == 2 ? [new SceneMorphTarget("morph", ZeroDeltas)] : null)
        {
            PointIndices = profile == 3 ? new ScenePointIndices(3, Triangle) : null
        };
        return new ModelDocument("fixture", "complete native geometry", [new SceneDefinition("scene", Roots)],
            [
                new SceneNode("joint", Matrix4x4.Identity),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0),
                new SceneNode("same", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: includeRigidPlacements ? 1 : null),
                new SceneNode("same", new SceneTrs(new Vector3(-3, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: includeRigidPlacements ? 1 : null)
            ],
            [new SceneMesh("raw", [primitive]), new SceneMesh("plain", [new ScenePrimitive("plain", plain, Triangle)])],
            skins: [new SceneSkin("skin", RootNode, Binds)],
            animations:
            [
                new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")]),
                new SceneAnimation("same", [], durationSeconds: 0,
                    clock: new SceneAnimationClock(0, 1, 0, 1, SceneAnimationCycle.Clamp))
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
