// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks exact completed transform ownership and failure-atomic package publication without admitting raw
///     geometry.
/// </summary>
public sealed class BlendNativeHierarchyPackageOwnershipTests
{
    private static readonly int[] Root = [0];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Values = [0, 0, 0, 1, 0, 0];
    private static readonly float[] AddedKey = [.25f];
    private static readonly byte[] ExistingBytes = [7, 3, 9, 1];

    /// <summary>Requests bind the unchanged source, exact layout, scale, candidate owner and completed observed maxima.</summary>
    [Fact]
    public void RequestRejectsForeignOwnersOrAlteredEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var (result, preparation) = Prepare();
        var report = Report(result);
        var request = Request(result, preparation);
        Assert.Same(result, request.NativeHierarchyResult);
        Assert.Same(result.Layout, request.NativeHierarchyLayout);
        Assert.Same(preparation, request.GrannySrtPreparation);
        var anotherLayout = BlendNativeHierarchyLayout.Create(result.Source, Root, token);
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(result.Source, BlendTestWriter.Options(),
            report,
            [], null, null, preparation, anotherLayout, nativeHierarchyResult: result));
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(result.Source, BlendTestWriter.Options(),
            report,
            [], null, null, preparation, nativeHierarchyResult: result));
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(result.Source,
            new ModelConvertOptions("blend", 2), report,
            [], null, null, preparation, result.Layout, nativeHierarchyResult: result));
        Assert.Throws<ArgumentException>(() => Request(result, new BlendGrannySrtPreparation()));
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(result.Source, BlendTestWriter.Options(),
            report,
            [], null, null, nativeHierarchyLayout: result.Layout, nativeHierarchyResult: result));
        var foreign = BlendTestScenes.Minimal();
        var foreignLayout = BlendNativeHierarchyLayout.Create(foreign, Root, token);
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(foreign, BlendTestWriter.Options(), report,
            [], null, null, preparation, foreignLayout, nativeHierarchyResult: result));
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(result.Source, BlendTestWriter.Options(),
            Report(result, 1),
            [], null, null, preparation, result.Layout, nativeHierarchyResult: result));
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(result.Source, BlendTestWriter.Options(),
            new ModelFidelityReport([]),
            [], null, null, preparation, result.Layout, nativeHierarchyResult: result));
    }

    /// <summary>Real completed native hierarchy evidence still cannot substitute for raw-source geometry admission.</summary>
    [Fact]
    public void CompletedTransformResultDoesNotOpenRawAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Raw();
        var source = new ModelDocument("granny2", "raw hierarchy", [new SceneDefinition("scene", Root)],
            [
                new SceneNode("root", new SceneGranny2Frame(SceneGrannySrt.Identity,
                    SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))
            ], [], animations: [curve.SourceAnimation!],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        var (result, preparation) = Prepare(source);
        var request = Request(result, preparation);
        Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
    }

    /// <summary>Candidate replacement after request construction refuses mapping and writing before creating a package.</summary>
    [Fact]
    public async Task StaleRequestCannotMapOrWrite()
    {
        var token = TestContext.Current.CancellationToken;
        var (result, preparation) = Prepare();
        var request = Request(result, preparation);
        preparation.RefineGranny2(Raw(), AddedKey, token);
        Assert.Throws<InvalidOperationException>(() => Request(result, preparation));
        Assert.Throws<InvalidOperationException>(() => BlenderPackageWriter.BuildManifest(request, token));
        using var tree = new BlendTestTree();
        var directory = tree.OutputDirectory;
        var path = Path.Combine(directory, "stale.zip");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    /// <summary>The final progress observer cannot replace native candidates and publish stale transform evidence.</summary>
    [Fact]
    public async Task FinalProgressMutationRetiresStageWithoutPublishing()
    {
        var token = TestContext.Current.CancellationToken;
        var (result, preparation) = Prepare();
        var request = Request(result, preparation);
        using var tree = new BlendTestTree();
        var directory = tree.OutputDirectory;
        var path = Path.Combine(directory, "changed.zip");
        var observed = false;
        var progress = new BlendTestProgress(update =>
        {
            if (update.Unit != "bytes")
            {
                return;
            }

            observed = true;
            Assert.False(File.Exists(path));
            Assert.Single(Directory.EnumerateFiles(directory));
            preparation.RefineGranny2(Raw(), AddedKey, token);
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, progress, token));
        Assert.True(observed);
        Assert.Equal(1, preparation.NativeRevision);
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    /// <summary>Canceled or failed observers retire the staged package while preserving their exact failure.</summary>
    /// <param name="unit">The observer boundary before atomic publication.</param>
    /// <param name="cancel">Whether the observer requests cancellation instead of throwing.</param>
    [Theory]
    [InlineData("primitives", false)]
    [InlineData("bytes", false)]
    [InlineData("primitives", true)]
    [InlineData("bytes", true)]
    public async Task ObserverFailureOrCancellationRetiresStage(string unit, bool cancel)
    {
        var (result, preparation) = Prepare();
        using var tree = new BlendTestTree();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var directory = tree.OutputDirectory;
        var path = Path.Combine(directory, "failed.zip");
        var failure = new InvalidDataException("Fixture observer failure.");
        var observed = false;
        var progress = new BlendTestProgress(update =>
        {
            if (update.Unit != unit)
            {
                return;
            }

            observed = true;
            Assert.False(File.Exists(path));
            if (cancel)
            {
                cancellation.Cancel();
            }
            else
            {
                throw failure;
            }
        });
        if (cancel)
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                BlenderPackageWriter.WriteAsync(Request(result, preparation), path, progress, cancellation.Token));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        else
        {
            var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
                BlenderPackageWriter.WriteAsync(Request(result, preparation), path, progress, cancellation.Token));
            Assert.Same(failure, error);
        }

        Assert.True(observed);
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory));
    }

    /// <summary>Both existing destinations and collisions at final publication preserve the unrelated destination bytes.</summary>
    /// <param name="appearsAtPublication">Whether the destination appears in the final observer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingDestinationIsNeverReplaced(bool appearsAtPublication)
    {
        var token = TestContext.Current.CancellationToken;
        var (result, preparation) = Prepare();
        using var tree = new BlendTestTree();
        var directory = tree.OutputDirectory;
        var path = Path.Combine(directory, "existing.zip");
        if (!appearsAtPublication)
        {
            await File.WriteAllBytesAsync(path, ExistingBytes, token);
        }

        var progress = new BlendTestProgress(update =>
        {
            if (appearsAtPublication && update.Unit == "bytes")
            {
                File.WriteAllBytes(path, ExistingBytes);
            }
        });
        await Assert.ThrowsAsync<IOException>(() =>
            BlenderPackageWriter.WriteAsync(Request(result, preparation), path, progress, token));
        Assert.Equal(ExistingBytes, await File.ReadAllBytesAsync(path, token));
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(directory)));
    }

    /// <summary>A current completed result publishes exactly one finalized package after all observers finish.</summary>
    [Fact]
    public async Task CurrentRequestPublishesCompletePackageAtomically()
    {
        var token = TestContext.Current.CancellationToken;
        var (result, preparation) = Prepare();
        var request = Request(result, preparation);
        var manifest = BlenderPackageWriter.BuildManifest(request, token);
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion, manifest.PackageVersion);
        using var tree = new BlendTestTree();
        var directory = tree.OutputDirectory;
        var path = Path.Combine(directory, "complete.zip");
        var observed = false;
        var progress = new BlendTestProgress(update =>
        {
            Assert.False(File.Exists(path));
            if (update.Unit == "bytes")
            {
                observed = true;
            }
        });
        var written = await BlenderPackageWriter.WriteAsync(request, path, progress, token);
        Assert.True(observed);
        Assert.Equal(path, Assert.Single(Directory.EnumerateFiles(directory)));
        Assert.Equal(new FileInfo(path).Length, written.BytesWritten);
        Assert.Equal(manifest.PackageVersion, written.Manifest.PackageVersion);
        result.RequireCurrentPreparation(preparation);
    }

    /// <summary>Active refinement and reentrant candidate mutation cannot pass the publication owner's synchronous guard.</summary>
    [Fact]
    public void PublicationGuardRejectsActiveRefinementAndReentrantMutation()
    {
        var token = TestContext.Current.CancellationToken;
        var (result, preparation) = Prepare();
        var curve = Raw();
        var published = false;
        result.ExecuteWithCurrentPreparation(preparation, () =>
        {
            Assert.Throws<InvalidOperationException>(() => preparation.RefineGranny2(curve, AddedKey, token));
            published = true;
        });
        Assert.True(published);
        Assert.Equal(0, preparation.NativeRevision);
        var checkedActive = false;
        preparation.RefineGranny2(curve, AddedKey, token, chargeWork: _ =>
        {
            if (checkedActive)
            {
                return;
            }

            checkedActive = true;
            Assert.Throws<InvalidOperationException>(() => result.ExecuteWithCurrentPreparation(preparation,
                () => throw new InvalidDataException("A publication action must not be entered during refinement.")));
        });
        Assert.True(checkedActive);
        Assert.Throws<InvalidOperationException>(() => result.ExecuteWithCurrentPreparation(preparation,
            () => throw new InvalidDataException("A stale publication action must not be entered.")));
    }

    /// <summary>Obtains actual complete transform evidence over an ordinary mesh scene or a supplied original document.</summary>
    private static (BlendNativeHierarchyResult Result, BlendGrannySrtPreparation Preparation) Prepare(
        ModelDocument? source = null)
    {
        var token = TestContext.Current.CancellationToken;
        source ??= BlendTestScenes.Minimal();
        var layout = BlendNativeHierarchyLayout.Create(source, Root, token);
        var preparation = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token), layout,
            preparation, 1, token);
        return (owner.Analyze(static (_, _, _, _) => true, token), preparation);
    }

    /// <summary>Retains the producer's exact transform maxima; the generous test allowance makes no geometry claim.</summary>
    private static ModelFidelityReport Report(BlendNativeHierarchyResult result, double extraObserved = 0)
    {
        return new ModelFidelityReport(result.MaximumAbsoluteComponentErrors.Select((error, node) =>
            new ModelFidelityRow(
                new SceneElementRef(SceneElementKind.Node, node), "transform/world-composition",
                ModelFidelityOutcome.Approximated,
                BlendReasonCodes.NodeWorldCompositionBounded, "Completed transform-only fixture evidence.",
                new ModelFidelityBounds("output world", "matrix-component", Math.Max(1, error + extraObserved),
                    error + extraObserved))));
    }

    /// <summary>Associates one complete result with the same cache used by subsequent package mapping.</summary>
    private static BlenderPackageRequest Request(BlendNativeHierarchyResult result,
        BlendGrannySrtPreparation preparation)
    {
        return new BlenderPackageRequest(result.Source, BlendTestWriter.Options(), Report(result), [], null, null,
            preparation, result.Layout,
            nativeHierarchyResult: result);
    }

    /// <summary>Creates a separate native candidate whose successful refinement invalidates the shared owner's revision.</summary>
    private static BlendAnimationCurve Raw()
    {
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, Times, Values), null,
            null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(0, source)],
            durationSeconds: 1);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }
}
