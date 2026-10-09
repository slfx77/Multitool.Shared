using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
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
    /// <summary>Separately admitted ordering reaches coherent samples and presentation without rewriting source data.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdmittedOrderingSurvivesSampleAndPresentationPreparation(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var material = new SceneMaterial("ordered", Vector4.One, unlit: true)
        {
            RenderState = new SceneRenderState(drawOrder: new Core.Models.SceneDrawOrder(3, SceneDrawSort.Authored))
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
        var evaluator = input.CreateSampleEvaluator(SceneNormalEvaluator.DefaultMinimumReciprocalCondition, true, token);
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
        await using var skinInput = NativeSceneInput.CreateInSourceCoordinates(SourceDocument(jointLocal: true), 0);
        Assert.Throws<InvalidDataException>(() => skinInput.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
        var material = SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert));
        await using var materialInput = NativeSceneInput.CreateInSourceCoordinates(SourceDocument(material: material), 0);
        Assert.Throws<InvalidDataException>(() => materialInput.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
    }

    /// <summary>Failed source-coordinate input admission leaves the exact owner with its caller.</summary>
    [Fact]
    public async Task SourceCoordinateInputValidationDoesNotTakeOwnership()
    {
        var owner = new RecordingOwner();
        Assert.Throws<ArgumentNullException>(() => NativeSceneInput.CreateInSourceCoordinates(null!, 0, owner));
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneInput.CreateInSourceCoordinates(Document(), 1, owner));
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

    [Fact]
    public void AnInputCanBeClaimedOnlyOnce()
    {
        var input = new NativeSceneInput(Document(), 0, new RecordingOwner());
        input.Claim();

        Assert.Contains("only once",
            Assert.Throws<InvalidOperationException>(input.Claim).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnInputCannotBeClaimedAfterItsOwnDisposalStarted()
    {
        var input = new NativeSceneInput(Document(), 0, new RecordingOwner());
        await input.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(input.Claim);
    }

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

    [Fact]
    public async Task AnInputWithNoSourceOwnerDisposesCleanly()
    {
        var input = new NativeSceneInput(Document(), 0);

        await input.DisposeAsync();

        Assert.Null(input.RetainedSourceOwner);
    }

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

    [Fact]
    public void ANullDocumentIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new NativeSceneInput(null!, 0));
    }

    [Fact]
    public void TheSecondSceneOfATwoSceneDocumentIsAValidIndex()
    {
        // Without this, the range check could be "index must be zero" and every case above would
        // still pass.
        Assert.Equal(1, new NativeSceneInput(Document(2), 1).SceneIndex);
    }

    [Fact]
    public void TheDocumentIsRetainedExactlyAsGiven()
    {
        var document = Document();

        Assert.Same(document, new NativeSceneInput(document, 0).Document);
    }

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

    /// <summary>A source owner that counts its releases and can be made to fail.</summary>
    private sealed class RecordingOwner(Exception? failure = null) : IAsyncDisposable
    {
        public int Releases { get; private set; }

        public ValueTask DisposeAsync()
        {
            Releases++;
            return failure is null ? ValueTask.CompletedTask : ValueTask.FromException(failure);
        }
    }
}
