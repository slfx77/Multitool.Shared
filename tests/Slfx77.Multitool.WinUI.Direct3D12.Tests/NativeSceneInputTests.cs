using System.Numerics;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using SceneDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins who releases the source, exactly once, and what happens when that release fails.</summary>
/// <remarks>
///     <para>
///         This handle owns a source lease until a preparation claims it, after which the claim owns
///         it instead. Both halves of that are failure modes rather than tidiness: releasing a
///         claimed input would free a source the prepared scene is still rendering from, and never
///         releasing an unclaimed one leaks the lease for the lifetime of the process. Neither shows
///         up as an exception at the point of the mistake.
///     </para>
///     <para>
///         The failure path is equally specific. A source owner that throws is <b>retained</b>, not
///         cleared, so it is never called a second time, and the exception carries the input and the
///         original error for a view to register. All of it is ordinary managed ownership, so none
///         of it needs a device.
///     </para>
/// </remarks>
public sealed class NativeSceneInputTests
{
    /// <summary>Direct acquisition keeps the requested lines local to this presentation.</summary>
    [Fact]
    public async Task CollisionOverlayIsExplicitForEachAcquisition()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var cleanup = new RetainedAsyncDisposal();
        var overlay = new NativeSceneCollisionOverlay([Vector3.Zero, Vector3.UnitX], Vector3.UnitY);
        await using var enabled = await NativeSceneInput.AcquireAsync(document, 0, null, cleanup,
            null, token, collisionOverlay: overlay);
        await using var plain = await NativeSceneInput.AcquireAsync(document, 0, null, cleanup, null, token);

        Assert.Same(overlay, enabled.CollisionOverlay);
        Assert.Null(plain.CollisionOverlay);
    }

    /// <summary>The actual factory retains its exact source until the successful input's claimant releases it.</summary>
    [Fact]
    public async Task AcquisitionTransfersObservedLeaseThroughSourceReplacementAndClaimantRelease()
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = new BrowserSession();
        var source = new AcquisitionSource("original");
        var next = new AcquisitionSource("replacement");
        await session.ReplaceAsync(source, token);
        var snapshot = session.Current!;
        var cleanup = new RetainedAsyncDisposal();
        var events = new List<string>();
        var document = Document(2);
        var overlay = new NativeSceneCollisionOverlay([Vector3.Zero, Vector3.UnitX], Vector3.UnitY);

        var input = await NativeSceneInput.AcquireAsync(document, 1, snapshot, cleanup,
            (name, _) => events.Add(name), token, collisionOverlay: overlay);

        Assert.Same(overlay, input.CollisionOverlay);
        Assert.Same(document, input.Document);
        Assert.Equal(1, input.SceneIndex);
        Assert.False(input.UsesSourceCoordinates);
        Assert.IsType<ObservedBrowserLease>(input.RetainedSourceOwner);
        Assert.Equal(["native-source-acquired"], events);
        Assert.False(cleanup.HasPending);
        await session.ReplaceAsync(next, token);
        Assert.True(snapshot.CancellationToken.IsCancellationRequested);
        Assert.Equal(0, source.Releases);
        input.Claim();
        await input.DisposeAsync();
        Assert.Equal(0, source.Releases);

        await input.ReleaseAsync();
        await input.ReleaseAsync();
        await cleanup.RetryFailedAsync();

        Assert.Equal(1, source.Releases);
        Assert.Equal(1, source.SuccessfulReleases);
        Assert.Equal(0, next.Releases);
        Assert.Equal(["native-source-acquired", "native-source-released"], events);
        Assert.Null(input.RetainedSourceOwner);
        Assert.False(cleanup.HasPending);
    }

    /// <summary>Direct owned arrays acquire no lease from an unrelated open browser source.</summary>
    [Fact]
    public async Task AcquisitionWithoutSnapshotKeepsDirectArraysIndependentOfBrowserSource()
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = new BrowserSession();
        var source = new AcquisitionSource("unrelated");
        await session.ReplaceAsync(source, token);
        var cleanup = new RetainedAsyncDisposal();
        var events = new List<string>();
        var document = Document();

        await using var input = await NativeSceneInput.AcquireAsync(document, 0, null, cleanup,
            (name, _) => events.Add(name), token);
        await session.DisposeAsync();

        Assert.Same(document, input.Document);
        Assert.Equal(0, input.SceneIndex);
        Assert.Null(input.RetainedSourceOwner);
        Assert.Equal(1, source.Releases);
        Assert.Empty(events);
        Assert.False(cleanup.HasPending);
    }

    /// <summary>Cancellation wins before even an already retired snapshot can reject lease acquisition.</summary>
    [Fact]
    public async Task AcquisitionChecksCancellationBeforeAcquiringAnySourceLease()
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = new BrowserSession();
        var source = new AcquisitionSource("retired");
        await session.ReplaceAsync(source, token);
        var snapshot = session.Current!;
        await session.DisposeAsync();
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        await canceled.CancelAsync();
        var cleanup = new RetainedAsyncDisposal();
        var events = new List<string>();

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => NativeSceneInput.AcquireAsync(
            Document(), 0, snapshot, cleanup, (name, _) => events.Add(name), canceled.Token));

        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(1, source.Releases);
        Assert.Empty(events);
        Assert.False(cleanup.HasPending);
    }

    /// <summary>Failed pre-adoption acquisition retains its real source lease and both independent original causes.</summary>
    /// <param name="traceFails">Whether observation construction throws instead of rejecting the scene index.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectedAcquisitionRetainsSourceCleanupWithoutRepeatingAcquisition(bool traceFails)
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = new BrowserSession();
        var cleanupFailure = new IOException("The original acquisition source could not retire.");
        var source = new AcquisitionSource("original", attempt => attempt <= 2
            ? ValueTask.FromException(cleanupFailure)
            : ValueTask.CompletedTask);
        var next = new AcquisitionSource("replacement");
        await session.ReplaceAsync(source, token);
        var snapshot = session.Current!;
        var cleanup = new RetainedAsyncDisposal();
        var traceFailure = new InvalidOperationException("Acquisition observation failed.");
        var events = new List<string>();
        Task? replacement = null;

        var failure = await Assert.ThrowsAsync<AggregateException>(() => NativeSceneInput.AcquireAsync(
            Document(), traceFails ? 0 : 1, snapshot, cleanup, (name, _) =>
            {
                events.Add(name);
                if (name != "native-source-acquired")
                {
                    return;
                }

                // No cancellation callbacks are registered, so retiring the root while this lease is held completes immediately.
                replacement = session.ReplaceAsync(next, token).AsTask();
                Assert.True(replacement.IsCompletedSuccessfully);
                if (traceFails)
                {
                    throw traceFailure;
                }
            }, token));

        Assert.NotNull(replacement);
        await replacement;
        Assert.Equal(2, failure.InnerExceptions.Count);
        if (traceFails)
        {
            Assert.Same(traceFailure, failure.InnerExceptions[0]);
        }
        else
        {
            Assert.Equal("sceneIndex",
                Assert.IsType<ArgumentOutOfRangeException>(failure.InnerExceptions[0]).ParamName);
        }

        Assert.Same(cleanupFailure, failure.InnerExceptions[1]);
        Assert.Equal(1, source.Releases);
        Assert.Equal(0, source.SuccessfulReleases);
        Assert.Equal(0, next.Releases);
        Assert.Same(next, session.Current!.Source);
        Assert.True(snapshot.CancellationToken.IsCancellationRequested);
        Assert.True(cleanup.HasPending);
        Assert.Equal(["native-source-acquired"], events);

        Assert.Same(cleanupFailure, await Assert.ThrowsAsync<IOException>(() => cleanup.RetryFailedAsync()));
        Assert.Equal(2, source.Releases);
        Assert.True(cleanup.HasPending);
        Assert.Equal(["native-source-acquired"], events);
        await cleanup.RetryFailedAsync();
        await cleanup.RetryFailedAsync();

        Assert.Equal(3, source.Releases);
        Assert.Equal(1, source.SuccessfulReleases);
        Assert.Equal(0, next.Releases);
        Assert.False(cleanup.HasPending);
        string[] expectedEvents =
            traceFails ? ["native-source-acquired"] : ["native-source-acquired", "native-source-released"];
        Assert.Equal(expectedEvents, events);
        Assert.Same(cleanupFailure, failure.InnerExceptions[1]);
    }

    /// <summary>
    ///     Successful rejection cleanup releases the source and preserves the original trace exception without wrapping
    ///     it.
    /// </summary>
    [Fact]
    public async Task RejectedAcquisitionWithSuccessfulCleanupPreservesItsOriginalCause()
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = new BrowserSession();
        var source = new AcquisitionSource("original");
        var next = new AcquisitionSource("replacement");
        await session.ReplaceAsync(source, token);
        var cleanup = new RetainedAsyncDisposal();
        var traceFailure = new InvalidOperationException("Acquisition observation failed.");
        var observations = 0;
        Task? replacement = null;

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => NativeSceneInput.AcquireAsync(
            Document(), 0, session.Current!, cleanup, (name, _) =>
            {
                Assert.Equal("native-source-acquired", name);
                observations++;
                replacement = session.ReplaceAsync(next, token).AsTask();
                Assert.True(replacement.IsCompletedSuccessfully);
                throw traceFailure;
            }, token));

        Assert.Same(traceFailure, failure);
        Assert.NotNull(replacement);
        await replacement;
        Assert.Equal(1, observations);
        Assert.Equal(1, source.Releases);
        Assert.Equal(1, source.SuccessfulReleases);
        Assert.Equal(0, next.Releases);
        Assert.False(cleanup.HasPending);
        await cleanup.RetryFailedAsync();
        Assert.Equal(1, source.Releases);
        Assert.Equal(1, observations);
    }

    /// <summary>Obsolete preparation suppresses its factory failure only after draining actual failed acquisition cleanup.</summary>
    [Fact]
    public async Task ObsoletePreparationDrainsFailedAcquisitionAndLeavesSourceForExplicitCleanupRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var deadline = TimeSpan.FromSeconds(10);
        await using var session = new BrowserSession();
        var cleanupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupFailure = new IOException("The obsolete acquisition source could not retire.");
        var source = new AcquisitionSource("original", async attempt =>
        {
            if (attempt != 1)
            {
                return;
            }

            cleanupEntered.TrySetResult();
            await finishCleanup.Task;
            throw cleanupFailure;
        });
        var next = new AcquisitionSource("replacement");
        await session.ReplaceAsync(source, token);
        var snapshot = session.Current!;
        var cleanup = new RetainedAsyncDisposal();
        await using var preparation = new OwnedPreparation<NativeSceneInput>();
        var events = new List<string>();
        Task<NativeSceneInput>? acquisition = null;
        Task? replacement = null;
        var adopted = false;
        var pending = preparation.RunAsync(workToken =>
        {
            acquisition = NativeSceneInput.AcquireAsync(Document(), 1, snapshot, cleanup, (name, _) =>
            {
                events.Add(name);
                if (name != "native-source-acquired")
                {
                    return;
                }

                replacement = session.ReplaceAsync(next, token).AsTask();
                Assert.True(replacement.IsCompletedSuccessfully);
            }, workToken);
            return acquisition;
        }, _ => adopted = true, token);
        Task? shutdown = null;
        try
        {
            await cleanupEntered.Task.WaitAsync(deadline, token);
            preparation.Cancel();
            shutdown = preparation.DisposeAsync().AsTask();
            Assert.False(shutdown.IsCompleted);
            Assert.False(pending.IsCompleted);
            Assert.True(cleanup.HasPending);
            Assert.Equal(1, source.Releases);
            Assert.Equal(0, source.SuccessfulReleases);
        }
        finally
        {
            finishCleanup.TrySetResult();
        }

        Assert.NotNull(shutdown);
        await shutdown.WaitAsync(deadline, token);
        Assert.False(await pending);
        Assert.False(adopted);
        Assert.NotNull(replacement);
        await replacement;
        Assert.NotNull(acquisition);
        var failure = await Assert.ThrowsAsync<AggregateException>(() => acquisition);
        Assert.Equal(2, failure.InnerExceptions.Count);
        Assert.Equal("sceneIndex", Assert.IsType<ArgumentOutOfRangeException>(failure.InnerExceptions[0]).ParamName);
        Assert.Same(cleanupFailure, failure.InnerExceptions[1]);
        Assert.True(cleanup.HasPending);
        Assert.Equal(1, source.Releases);
        Assert.Equal(["native-source-acquired"], events);

        await cleanup.RetryFailedAsync();
        await cleanup.RetryFailedAsync();

        Assert.Equal(2, source.Releases);
        Assert.Equal(1, source.SuccessfulReleases);
        Assert.Equal(0, next.Releases);
        Assert.False(cleanup.HasPending);
        Assert.Equal(["native-source-acquired", "native-source-released"], events);
    }

    /// <summary>Separately admitted ordering reaches coherent samples and presentation without rewriting source data.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdmittedOrderingSurvivesSampleAndPresentationPreparation(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var material = new SceneMaterial("ordered", Vector4.One, unlit: true)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(3))
        };
        var template = sourceCoordinates ? SourceDocument(material: material) : Document();
        var document = new ModelDocument(template.SourceFormat, template.Name, template.Scenes,
            template.Nodes, template.Meshes, [material], units: template.Units, sourceBasis: template.SourceBasis);
        await using var input = sourceCoordinates
            ? NativeSceneInput.CreateInSourceCoordinates(document, 0)
            : new NativeSceneInput(document, 0);
        Assert.Throws<InvalidDataException>(() => input.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
        NativeSceneMaterialAdmission.Validate(document, 0, token);
        var evaluator =
            input.CreateSampleEvaluator(SceneNormalEvaluator.DefaultMinimumReciprocalCondition, true, token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        NativeSceneMaterialAdmission.Validate(sample.Pose, token);
        var presentation = ScenePresentationWorkspace.CreateForPose(sample.Pose, token);

        Assert.Same(document, sample.Pose.Document);
        Assert.Same(material, presentation.Document.Materials[0]);
        Assert.Equal(sourceCoordinates ? new Vector3(11, 20, 30) : Vector3.UnitX,
            sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.NotNull(presentation.MeasurePreviewBounds(sample.Pose, token));
    }

    /// <summary>Only the explicit source route carries unchanged unit and basis declarations through sample preparation.</summary>
    [Fact]
    public async Task SourceCoordinatesRequireExplicitInputAndPreserveOwnedIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var source = SourceDocument();
        await using var ordinary = new NativeSceneInput(source, 0);
        Assert.False(ordinary.UsesSourceCoordinates);
        Assert.Throws<InvalidDataException>(() => ordinary.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
        var owner = new RecordingOwner();
        var input = NativeSceneInput.CreateInSourceCoordinates(source, 0, owner);
        input.Claim();
        var evaluator = input.CreateSampleEvaluator(SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token);
        var sample = evaluator.CreateWorkspace(input.SceneIndex, token);
        evaluator.EvaluateRest(sample, token);
        var presentation = ScenePresentationWorkspace.CreateForPose(sample.Pose, token);

        Assert.True(input.UsesSourceCoordinates);
        Assert.Same(source, input.Document);
        Assert.Same(source, evaluator.Document);
        Assert.Same(source, sample.Normals.Document);
        Assert.Same(source.Units, presentation.Document.Units);
        Assert.Same(source.SourceBasis, presentation.Document.SourceBasis);
        Assert.Equal(new Vector3(11, 20, 30), sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(Vector3.UnitY, sample.Normals.GetWorldNormals(0).Span[1]);
        await input.DisposeAsync();
        Assert.Equal(0, owner.Releases);
        await input.ReleaseAsync();
        Assert.Equal(1, owner.Releases);
    }

    /// <summary>Opting into coordinates does not opt into the broader numerical-only joint-local skin policy.</summary>
    [Fact]
    public async Task SourceCoordinateInputRetainsSkinAndMaterialAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        await using var skinInput = NativeSceneInput.CreateInSourceCoordinates(SourceDocument(true), 0);
        Assert.Throws<InvalidDataException>(() => skinInput.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
        var material = SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert));
        await using var materialInput =
            NativeSceneInput.CreateInSourceCoordinates(SourceDocument(material: material), 0);
        Assert.Throws<InvalidDataException>(() => materialInput.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
    }

    /// <summary>Failed source-coordinate input admission leaves the exact owner with its caller.</summary>
    [Fact]
    public async Task SourceCoordinateInputValidationDoesNotTakeOwnership()
    {
        var owner = new RecordingOwner();
        Assert.Throws<ArgumentNullException>(() => NativeSceneInput.CreateInSourceCoordinates(null!, 0, owner));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneInput.CreateInSourceCoordinates(Document(), 1, owner));
        Assert.Equal(0, owner.Releases);
        await owner.DisposeAsync();
        Assert.Equal(1, owner.Releases);
    }

    /// <summary>Creates a translated triangle retaining deliberately nonlegacy coordinates and optional unsupported input.</summary>
    /// <param name="jointLocal">Whether to include a broader numerical-only skin declaration.</param>
    /// <param name="material">An optional exact material replacing the ordinary material.</param>
    /// <returns>The immutable source document.</returns>
    private static ModelDocument SourceDocument(bool jointLocal = false, SceneMaterial? material = null)
    {
        var template = Document();
        return new ModelDocument(template.SourceFormat, template.Name, template.Scenes,
            [new SceneNode("root", Matrix4x4.CreateTranslation(10, 20, 30), meshIndex: 0)], template.Meshes,
            [material ?? new SceneMaterial("lit", Vector4.One, unlit: false)],
            skins: jointLocal
                ? [new SceneSkin("joint local", [0], [], 0) { BindMode = SceneSkinBindMode.JointLocalIdentity }]
                : null,
            units: new SceneUnits(.01, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.LeftHanded));
    }

    /// <summary>A one-scene document, the smallest thing the constructor will accept.</summary>
    private static ModelDocument Document(int scenes = 1)
    {
        var definitions = Enumerable.Range(0, scenes)
            .Select(index => new SceneDefinition($"scene{index}", [0])).ToList();
        return new ModelDocument("test", "input", definitions,
            [new SceneNode("root", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("p", [
                        new SceneVertex(Vector3.Zero, Vector3.UnitY, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitY, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitZ, Vector3.UnitY, Vector4.One, Vector2.Zero)
                    ], [0, 1, 2], 0)
                ])
            ],
            [new SceneMaterial("m", Vector4.One)], [], []);
    }

    /// <summary>Repeated disposal of an unclaimed input releases its owner once and clears the retained reference.</summary>
    [Fact]
    public async Task AnUnclaimedInputReleasesItsSourceExactlyOnce()
    {
        var owner = new RecordingOwner();
        var input = new NativeSceneInput(Document(), 0, owner);

        await input.DisposeAsync();
        await input.DisposeAsync();
        await input.DisposeAsync();

        Assert.Equal(1, owner.Releases);
        Assert.Null(input.RetainedSourceOwner);
    }

    /// <summary>Disposal leaves a claimed input's owner retained for the claimant to release.</summary>
    [Fact]
    public async Task DisposingAClaimedInputDoesNotReleaseTheSource()
    {
        // The claim transferred release responsibility to the preparation. Honouring the original
        // handle's Dispose here would free a lease the prepared scene is still rendering from.
        var owner = new RecordingOwner();
        var input = new NativeSceneInput(Document(), 0, owner);
        input.Claim();

        await input.DisposeAsync();

        Assert.Equal(0, owner.Releases);
        Assert.Same(owner, input.RetainedSourceOwner);
    }

    /// <summary>Repeated claimant release calls retire the source owner exactly once.</summary>
    [Fact]
    public async Task TheClaimantReleasesThroughItsOwnRoute()
    {
        var owner = new RecordingOwner();
        var input = new NativeSceneInput(Document(), 0, owner);
        input.Claim();

        await input.ReleaseAsync();
        await input.ReleaseAsync();

        Assert.Equal(1, owner.Releases);
    }

    /// <summary>A second claim is refused with the ownership-transfer diagnostic.</summary>
    [Fact]
    public void AnInputCanBeClaimedOnlyOnce()
    {
        var input = new NativeSceneInput(Document(), 0, new RecordingOwner());
        input.Claim();

        Assert.Contains("only once",
            Assert.Throws<InvalidOperationException>(input.Claim).Message, StringComparison.Ordinal);
    }

    /// <summary>Claiming an already disposed input throws an object-disposed exception.</summary>
    [Fact]
    public async Task AnInputCannotBeClaimedAfterItsOwnDisposalStarted()
    {
        var input = new NativeSceneInput(Document(), 0, new RecordingOwner());
        await input.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(input.Claim);
    }

    /// <summary>Failed disposal reports the exact cause, input and retained owner after one cleanup attempt.</summary>
    [Fact]
    public async Task AFailedOwnerIsReportedAndRetainedRatherThanRetried()
    {
        // Retention is the point: the owner already ran and failed, so calling it again could
        // double-release whatever it did manage to free. The handle keeps it for reporting only.
        var failure = new InvalidOperationException("lease release failed");
        var owner = new RecordingOwner(failure);
        var input = new NativeSceneInput(Document(), 0, owner);

        var thrown = await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.DisposeAsync());

        Assert.Same(failure, thrown.CleanupFailure);
        Assert.Same(input, thrown.FailedInput);
        Assert.Same(owner, thrown.SourceOwner);
        Assert.Same(owner, input.RetainedSourceOwner);
        Assert.Equal(1, owner.Releases);
    }

    /// <summary>Repeated disposal returns the same cleanup exception without invoking the failed owner again.</summary>
    [Fact]
    public async Task ARepeatedDisposeAfterAFailureReturnsTheSameFailureWithoutCallingTheOwnerAgain()
    {
        var owner = new RecordingOwner(new InvalidOperationException("no"));
        var input = new NativeSceneInput(Document(), 0, owner);

        var first = await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.DisposeAsync());
        var second = await Assert.ThrowsAsync<NativeSceneCleanupException>(async () => await input.DisposeAsync());

        Assert.Same(first, second);
        Assert.Equal(1, owner.Releases);
    }

    /// <summary>An input backed only by its document disposes without introducing a retained owner.</summary>
    [Fact]
    public async Task AnInputWithNoSourceOwnerDisposesCleanly()
    {
        var input = new NativeSceneInput(Document(), 0);

        await input.DisposeAsync();

        Assert.Null(input.RetainedSourceOwner);
    }

    /// <summary>Rejecting an invalid scene index leaves source cleanup to the caller.</summary>
    /// <param name="sceneIndex">An index outside the single-scene fixture.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public async Task AnOutOfRangeSceneIndexIsRefusedAndLeavesTheSourceWithTheCaller(int sceneIndex)
    {
        // The constructor's documentation promises ownership stays with the caller on rejection.
        // Taking it and then throwing would leak the lease with no handle left to release it.
        var owner = new RecordingOwner();

        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneInput(Document(), sceneIndex, owner));

        await owner.DisposeAsync();
        Assert.Equal(1, owner.Releases);
    }

    /// <summary>Construction rejects a missing document before an input can be used.</summary>
    [Fact]
    public void ANullDocumentIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new NativeSceneInput(null!, 0));
    }

    /// <summary>Scene-index validation admits the second scene of a two-scene document.</summary>
    [Fact]
    public void TheSecondSceneOfATwoSceneDocumentIsAValidIndex()
    {
        // Without this, the range check could be "index must be zero" and every case above would
        // still pass.
        Assert.Equal(1, new NativeSceneInput(Document(2), 1).SceneIndex);
    }

    /// <summary>The input retains the supplied document instance without copying or replacing it.</summary>
    [Fact]
    public void TheDocumentIsRetainedExactlyAsGiven()
    {
        var document = Document();

        Assert.Same(document, new NativeSceneInput(document, 0).Document);
    }

    /// <summary>Wrapping a typed cleanup failure preserves the original underlying cause.</summary>
    [Fact]
    public async Task ANestedCleanupFailureIsUnwrappedToItsOriginalCause()
    {
        // A release route that already produced a typed failure must not be wrapped twice, or the
        // reported cause becomes the wrapper rather than what actually went wrong.
        var original = new InvalidOperationException("the real cause");
        var input = new NativeSceneInput(Document(), 0);
        var inner = new NativeSceneCleanupException(input, original);

        var outer = new NativeSceneCleanupException(input, inner);

        Assert.Same(original, outer.CleanupFailure);
        await Task.CompletedTask;
    }

    /// <summary>A cleanup exception retains both failures and orders preparation before cleanup in its aggregate cause.</summary>
    [Fact]
    public void APreparationFailureIsCarriedAlongsideTheCleanupFailure()
    {
        var preparation = new TimeoutException("preparation gave up");
        var cleanup = new InvalidOperationException("and release failed too");
        var input = new NativeSceneInput(Document(), 0);

        var thrown = new NativeSceneCleanupException(input, cleanup, preparation);

        Assert.Same(preparation, thrown.PreparationFailure);
        Assert.Same(cleanup, thrown.CleanupFailure);
        var aggregate = Assert.IsType<AggregateException>(thrown.InnerException);
        Assert.Collection(aggregate.InnerExceptions,
            first => Assert.Same(preparation, first),
            second => Assert.Same(cleanup, second));
    }

    /// <summary>Exercises the real browser source lifecycle while rejecting unrelated enumeration and reads.</summary>
    private sealed class AcquisitionSource(string id, Func<int, ValueTask>? release = null) : IAssetSource
    {
        private int _releases;
        private int _successfulReleases;

        /// <summary>Counts every actual source cleanup attempt, including failed attempts.</summary>
        internal int Releases => Volatile.Read(ref _releases);

        /// <summary>Counts completed source retirement independently of attempted cleanup.</summary>
        internal int SuccessfulReleases => Volatile.Read(ref _successfulReleases);

        /// <summary>Gets the source identity supplied to the lifecycle fixture.</summary>
        public string Id => id;

        /// <summary>Gets the fixture label, which is the supplied source identity.</summary>
        public string DisplayName => id;

        /// <summary>Gets ordinal path comparison for the lifecycle fixture.</summary>
        public StringComparer PathComparer => StringComparer.Ordinal;

        /// <summary>Rejects enumeration because this fixture exercises source ownership only.</summary>
        /// <param name="prefix">Unused enumeration prefix.</param>
        /// <param name="cancellationToken">Unused token; enumeration is always unsupported.</param>
        /// <exception cref="NotSupportedException">Enumeration is outside this fixture's supported operations.</exception>
        public IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects payload reads because this fixture exercises source ownership only.</summary>
        /// <param name="reference">Unused asset reference.</param>
        /// <param name="cancellationToken">Unused token; payload reads are always unsupported.</param>
        /// <exception cref="NotSupportedException">Payload access is outside this fixture's supported operations.</exception>
        public ValueTask<Stream> OpenReadAsync(AssetReference reference,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        /// <summary>
        ///     Counts the cleanup attempt, awaits its optional callback and counts success only after that callback
        ///     completes.
        /// </summary>
        /// <remarks>Callback failures propagate and leave the successful-release count unchanged.</remarks>
        public async ValueTask DisposeAsync()
        {
            var attempt = Interlocked.Increment(ref _releases);
            if (release is not null)
            {
                await release(attempt);
            }

            Interlocked.Increment(ref _successfulReleases);
        }
    }

    /// <summary>A source owner that counts its releases and can be made to fail.</summary>
    private sealed class RecordingOwner(Exception? failure = null) : IAsyncDisposable
    {
        public int Releases { get; private set; }

        /// <summary>Counts each release call and returns either a completed operation or the configured failure.</summary>
        public ValueTask DisposeAsync()
        {
            Releases++;
            return failure is null ? ValueTask.CompletedTask : ValueTask.FromException(failure);
        }
    }
}
