// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks portable draw declarations and exact input preparation without constructing native route resources.</summary>
public sealed class NativeSceneDrawRouteAdmissionTests
{
    /// <summary>An explicit factory admits source geometry but remains uncalled during CPU preparation and sampling.</summary>
    /// <param name="sourceCoordinates">Whether the input explicitly retains original unit and basis declarations.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceGeometryRequiresExplicitFactoryWithoutInvokingIt(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Fixture(true, sourceCoordinates);
        var calls = 0;
        Func<INativeSceneDrawRoute> factory = () =>
        {
            calls++;
            throw new InvalidOperationException("CPU preparation must not construct the native route owner.");
        };
        await using var strict = sourceCoordinates
            ? NativeSceneInput.CreateInSourceCoordinates(document, 0)
            : new NativeSceneInput(document, 0);
        Assert.Throws<InvalidDataException>(() => strict.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, true, token));
        await using var input = sourceCoordinates
            ? NativeSceneInput.CreateInSourceCoordinates(document, factory, 0)
            : new NativeSceneInput(document, 0) { DrawRouteFactory = factory };
        var evaluator = input.CreateSampleEvaluator(SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token);
        var sample = evaluator.CreateWorkspace(0, token);
        var baselineDocument = Fixture(false, sourceCoordinates);
        var baseline = sourceCoordinates
            ? SceneSampleEvaluator.CreateInSourceCoordinates(baselineDocument, true, cancellationToken: token)
            : SceneSampleEvaluator.CreateRetainingSourceMaterials(baselineDocument, cancellationToken: token);
        var reference = baseline.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        baseline.EvaluateRest(reference, token);
        Assert.Equal(reference.Pose.GetWorldPositions(0).ToArray(), sample.Pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateClip(sample, 0, 2, token);
        baseline.EvaluateClip(reference, 0, 2, token);
        Assert.Equal(reference.Pose.GetWorldPositions(0).ToArray(), sample.Pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(13, 20, 30), sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(reference.Normals.GetWorldNormals(0).ToArray(), sample.Normals.GetWorldNormals(0).ToArray());
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        Assert.Same(document, evaluator.Document);
        Assert.Same(document, sample.Document);
        Assert.Same(document.Meshes[0].Primitives[0], sample.Document.Meshes[0].Primitives[0]);
        Assert.Same(document.Materials[0].Source, sample.Document.Materials[0].Source);
        Assert.Same(factory, input.DrawRouteFactory);
        Assert.Equal(sourceCoordinates, input.UsesSourceCoordinates);
        Assert.Equal(new byte[] { 1, 241, 2, 242, 3, 243 },
            sample.Document.Meshes[0].Primitives[0].Attributes[0].CopyContent());
        Assert.Equal(0, calls);
    }

    /// <summary>Both actual acquisition branches preserve the factory without replacing the browser's source ownership.</summary>
    /// <param name="withSnapshot">Whether the acquired input must retain the existing browser snapshot.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcquisitionPreservesFactoryAndExistingSourceLease(bool withSnapshot)
    {
        var token = TestContext.Current.CancellationToken;
        await using var session = new BrowserSession();
        var source = new RouteAcquisitionSource();
        await session.ReplaceAsync(source, token);
        var cleanup = new RetainedAsyncDisposal();
        var calls = 0;
        Func<INativeSceneDrawRoute> factory = () =>
        {
            calls++;
            throw new InvalidOperationException("Input acquisition must not construct native resources.");
        };
        var document = Fixture(true);
        await using var input = await NativeSceneInput.AcquireAsync(document, 0,
            withSnapshot ? session.Current : null, cleanup, null, token, factory);
        Assert.Same(factory, input.DrawRouteFactory);
        Assert.Same(document, input.Document);
        Assert.Equal(withSnapshot, input.RetainedSourceOwner is not null);
        await session.DisposeAsync();
        Assert.Equal(withSnapshot ? 0 : 1, source.Releases);
        await input.DisposeAsync();
        Assert.Equal(1, source.Releases);
        Assert.Equal(0, calls);
        Assert.False(cleanup.HasPending);
    }

    /// <summary>A delegate does not weaken structural validation or cancellation and is not invoked on either failure.</summary>
    [Fact]
    public async Task FactoryDoesNotBypassMalformedGeometryOrCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        Func<INativeSceneDrawRoute> factory = () =>
            throw new InvalidOperationException("Rejected CPU inputs must not invoke the route factory.");
        await using var malformed = new NativeSceneInput(Fixture(true, invalidCount: true), 0)
            { DrawRouteFactory = factory };
        Assert.Throws<InvalidDataException>(() => malformed.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token));
        await using var valid = new NativeSceneInput(Fixture(true), 0) { DrawRouteFactory = factory };
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => valid.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, canceled.Token));
        Assert.Throws<ArgumentNullException>(() =>
            NativeSceneInput.CreateInSourceCoordinates(Fixture(true), null!, 0));
        // The original nullable-owner call remains unambiguous and retains its existing signature.
        await using var legacy = NativeSceneInput.CreateInSourceCoordinates(Fixture(false), 0);
        Assert.Null(legacy.DrawRouteFactory);
    }

    /// <summary>Slot zero stays reserved, all additional native slots remain bounded and source ordinals cannot be negative.</summary>
    [Fact]
    public void AttributeBindingRangesRemainExplicit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneVertexAttributeBinding(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneVertexAttributeBinding(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneVertexAttributeBinding(0, 32));
        var binding = new NativeSceneVertexAttributeBinding(int.MaxValue, 31);
        Assert.Equal(int.MaxValue, binding.AttributeIndex);
        Assert.Equal(31, binding.InputSlot);
    }

    /// <summary>Each route snapshots the supplied list while permitting one exact attribute in distinct slots.</summary>
    [Fact]
    public void PrimitiveBindingsAreImmutableWithoutMergingAttributeIdentity()
    {
        var first = new NativeSceneVertexAttributeBinding(7, 1);
        var second = new NativeSceneVertexAttributeBinding(7, 31);
        NativeSceneVertexAttributeBinding[] source = [first, second];
        var route = new NativeScenePrimitiveDrawRoute(4, 2, source);
        source[0] = new NativeSceneVertexAttributeBinding(9, 2);
        Assert.Equal(4, route.MeshIndex);
        Assert.Equal(2, route.PrimitiveIndex);
        Assert.Equal(2, route.Attributes.Count);
        Assert.Same(first, route.Attributes[0]);
        Assert.Same(second, route.Attributes[1]);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<NativeSceneVertexAttributeBinding>)route.Attributes)[0] = source[0]);
        Assert.Empty(new NativeScenePrimitiveDrawRoute(0, 0, []).Attributes);
    }

    /// <summary>Malformed identities, absent bindings, duplicate slots and oversized lists fail before native admission.</summary>
    [Fact]
    public void PrimitiveAdmissionRejectsMalformedBindingLists()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeScenePrimitiveDrawRoute(-1, 0, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeScenePrimitiveDrawRoute(0, -1, []));
        Assert.Throws<ArgumentNullException>(() => new NativeScenePrimitiveDrawRoute(0, 0, null!));
        Assert.Throws<ArgumentException>(() => new NativeScenePrimitiveDrawRoute(0, 0, [null!]));
        Assert.Throws<ArgumentException>(() => new NativeScenePrimitiveDrawRoute(0, 0,
            [new NativeSceneVertexAttributeBinding(0, 1), new NativeSceneVertexAttributeBinding(1, 1)]));
        var excess = Enumerable.Range(0, 32)
            .Select(index => new NativeSceneVertexAttributeBinding(index, index % 31 + 1))
            .ToArray();
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeScenePrimitiveDrawRoute(0, 0, excess));
    }

    /// <summary>Creates an exact analytic animated triangle with optional uninterpreted topology and padded byte tuples.</summary>
    /// <param name="auxiliary">Whether explicit source geometry remains attached to the ordinary triangle.</param>
    /// <param name="sourceCoordinates">Whether original units and basis require the source-coordinate input factory.</param>
    /// <param name="invalidCount">Whether the source stream deliberately omits its final vertex tuple.</param>
    /// <returns>A small immutable source with independent supplied triangles and source-face ordering.</returns>
    private static ModelDocument Fixture(bool auxiliary, bool sourceCoordinates = false, bool invalidCount = false)
    {
        var attributeCount = invalidCount ? 2 : 3;
        byte[] attributeBytes = invalidCount ? [1, 241, 2, 242] : [1, 241, 2, 242, 3, 243];
        var primitive = new ScenePrimitive("same",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0)
        {
            Faces = auxiliary ? new SceneFaceList([3], [2, 1, 0]) : null,
            PointIndices = auxiliary ? new ScenePointIndices(5, [4, 0, 2]) : null,
            Attributes = auxiliary
                ?
                [
                    new SceneAttributeStream("raw", "source.byte", SceneAttributeDomain.Vertex,
                        SceneAttributeComponentType.UInt8, 1, attributeCount, attributeBytes, byteStride: 2)
                ]
                : []
        };
        return new ModelDocument("fixture", "route", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            [new SceneMesh("same", [primitive])],
            [
                SceneMaterial.FromSource("source",
                    new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert))
            ],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [10, 20, 30, 12, 20, 30])])
            ],
            units: sourceCoordinates ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: sourceCoordinates
                ? new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ,
                    SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored, right: Vector3.UnitX)
                : null);
    }

    /// <summary>Observes actual snapshot retention while rejecting unrelated enumeration and payload work.</summary>
    private sealed class RouteAcquisitionSource : IAssetSource
    {
        /// <summary>Counts actual releases after the session and last retained lease have retired.</summary>
        internal int Releases { get; private set; }

        /// <summary>Gets the stable source identity used by draw-route acquisition tests.</summary>
        public string Id => "route-acquisition";

        /// <summary>Gets the fixture label from its source identity.</summary>
        public string DisplayName => Id;

        /// <summary>Gets ordinal path comparison for the draw-route source fixture.</summary>
        public StringComparer PathComparer => StringComparer.Ordinal;

        /// <summary>Rejects enumeration because this fixture only observes source retention.</summary>
        /// <param name="prefix">Unused enumeration prefix.</param>
        /// <param name="cancellationToken">Unused token; enumeration is always unsupported.</param>
        /// <exception cref="NotSupportedException">Enumeration is outside this fixture's supported operations.</exception>
        public IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects payload reads because this fixture only observes source retention.</summary>
        /// <param name="reference">Unused asset reference.</param>
        /// <param name="cancellationToken">Unused token; payload reads are always unsupported.</param>
        /// <exception cref="NotSupportedException">Payload access is outside this fixture's supported operations.</exception>
        public ValueTask<Stream> OpenReadAsync(AssetReference reference,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        /// <summary>Counts each source release and completes synchronously without allocating native route resources.</summary>
        public ValueTask DisposeAsync()
        {
            Releases++;
            return ValueTask.CompletedTask;
        }
    }
}
