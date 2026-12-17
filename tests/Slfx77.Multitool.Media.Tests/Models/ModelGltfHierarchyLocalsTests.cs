// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks local/root evidence against actual encoded SharpGLTF matrices and unchanged source ownership.</summary>
public sealed class ModelGltfHierarchyLocalsTests
{
    /// <summary>The unchanged authored identity used by explicit TRS fixtures.</summary>
    private static SceneTrs IdentityTrs => new(Vector3.Zero, Quaternion.Identity, Vector3.One);

    /// <summary>Stored matrices remain exact during unrelated clips; real sibling channels still animate normally.</summary>
    [Fact]
    public void UnchangedMatrixSurvivesUnrelatedAnimationWithoutDecomposition()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity with { M12 = .001f, M41 = 3, M42 = 4, M43 = 5 };
        var node = new SceneNode("matrix", matrix);
        var proof = ModelGltfHierarchyLocals.Rest(node, null, null, token);
        var document = Document([node, new SceneNode("animated", IdentityTrs)], [0, 1], Animations(1));
        var model = Encode(document, token);
        Assert.Equal(0, proof.MaximumLocalComponentError);
        Assert.Single(proof.DestinationFactors);
        Assert.Equal(matrix, model.LogicalNodes[0].LocalMatrix);
        foreach (var clip in model.LogicalAnimations)
        {
            foreach (var time in new[] { 0f, .25f, 1f, 0f })
            {
                var actual = model.LogicalNodes[0].GetLocalTransform(clip, time).Matrix;
                Assert.Equal(matrix, actual);
                AssertInside(actual, proof.DestinationFactors[0]);
                Assert.Equal(matrix, model.LogicalNodes[0].GetWorldMatrix(clip, time));
            }
        }

        Assert.Equal(2f, model.LogicalNodes[1].GetLocalTransform(model.LogicalAnimations[0], 1).Matrix.M41);
        Assert.Equal(3f, model.LogicalNodes[1].GetLocalTransform(model.LogicalAnimations[1], 1).Matrix.M11);
        Assert.Equal(matrix, node.LocalTransform);
    }

    /// <summary>Authored rotated, reflected and singular TRS rest receives real construction-error evidence.</summary>
    /// <param name="middleScale">Positive or zero scale, both admitted in an explicit TRS representation.</param>
    [Theory]
    [InlineData(3f)]
    [InlineData(0f)]
    public void AuthoredTrsRestBoundsActualLocalConstruction(float middleScale)
    {
        var token = TestContext.Current.CancellationToken;
        var trs = new SceneTrs(new Vector3(1.25f, -4, 8),
            Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), .7f),
            new Vector3(-2, middleScale, .5f));
        var node = new SceneNode("trs", trs) { WorldComposition = SceneWorldComposition.Granny1Pc53 };
        var proof = ModelGltfHierarchyLocals.Rest(node, null, 4, token);
        // The local proof retains native parent policy, but this independent local-encoding fixture has no parent.
        var model = Encode(Document([new SceneNode("trs", trs)], [0]), token);
        var actual = model.LogicalNodes[0].LocalMatrix;
        AssertInside(actual, Assert.Single(proof.DestinationFactors));
        AssertDifference(actual, node.LocalTransform, proof.MaximumLocalComponentError);
        Assert.True(proof.MaximumLocalComponentError > 0);
        Assert.Equal(4, proof.ParentIndex);
        Assert.Equal(SceneWorldComposition.Granny1Pc53, proof.SourceWorldComposition);
        AssertInside(node.LocalTransform, proof.SourceLocal);
        Assert.Equal(trs, node.LocalTrs);
    }

    /// <summary>
    ///     Stored two-factor affine reconstruction includes factor runtime error without charging hierarchy products
    ///     twice.
    /// </summary>
    [Fact]
    public void ReflectedShearFactorsBoundActualEncodedRest()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity with { M11 = -2, M22 = 3, M12 = .75f, M23 = -.5f, M41 = 17 };
        var node = new SceneNode("shear", matrix);
        Assert.True(ModelGltfAffineFactorization.TryFactor(matrix, out var child, out var parent, out var measured));
        var recipe = new ModelGltfAffineNode(1, child, parent, measured, measured / 3);
        var proof = ModelGltfHierarchyLocals.Rest(node, recipe, null, token);
        var source = Document([node], [0]);
        var lowered =
            ModelGltfAffineLowering.Apply(source, new Dictionary<int, ModelGltfAffineNode> { [0] = recipe }, token);
        var model = Encode(lowered, token);
        var childMatrix = model.LogicalNodes[0].LocalMatrix;
        var parentMatrix = model.LogicalNodes[1].LocalMatrix;
        Assert.Equal(2, proof.DestinationFactors.Count);
        AssertInside(childMatrix, proof.DestinationFactors[0]);
        AssertInside(parentMatrix, proof.DestinationFactors[1]);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                double product = 0;
                for (var inner = 0; inner < 4; inner++)
                {
                    product += (double)childMatrix[row, inner] * parentMatrix[inner, column];
                }

                Assert.InRange(Math.Abs(product - matrix[row, column]), 0, proof.MaximumLocalComponentError);
            }
        }

        var worldProof = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([proof], token));
        AssertDifference(model.LogicalNodes[0].WorldMatrix, matrix, worldProof.MaximumAbsoluteComponentError);
        Assert.Equal(matrix, source.Nodes[0].LocalTransform);
    }

    /// <summary>Coordinate storage, reflection and basis conversion remain bounded through actual clip-aware root sampling.</summary>
    /// <param name="leftHanded">Whether the plan includes its declared forward-axis reflection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CoordinateRootRetainsMatrixAndChargesDeclaredScaleStorage(bool leftHanded)
    {
        var token = TestContext.Current.CancellationToken;
        var basis = new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY,
            leftHanded ? SceneHandedness.LeftHanded : SceneHandedness.RightHanded,
            provenance: SceneValueProvenance.Authored);
        var document = new ModelDocument("fixture", "coordinate", [new SceneDefinition("scene", [0])],
            [new SceneNode("animated", IdentityTrs)], [], animations: Animations(0),
            units: new SceneUnits(.1, SceneValueProvenance.Authored), sourceBasis: basis);
        var coordinates = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(scale: 3), token);
        var proof = ModelGltfHierarchyLocals.Output(coordinates, token);
        var model = Encode(ModelGltfCoordinates.Apply(document, coordinates, token), token);
        var root = model.LogicalNodes[1];
        Assert.Contains(proof.MaximumRootComponentErrors, static value => value > 0);
        Assert.Equal(coordinates.RootTransform, root.LocalMatrix);
        AssertInside(root.LocalMatrix, proof.ActualDestinationRoot);
        foreach (var clip in model.LogicalAnimations)
        {
            Assert.Equal(coordinates.RootTransform, root.GetLocalTransform(clip, .5f).Matrix);
            Assert.Equal(coordinates.RootTransform, root.GetWorldMatrix(clip, .5f));
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var value = coordinates.RootTransform[row, column];
                var ideal = Math.Sign(value) * coordinates.RequestedFactor;
                var lane = row * 4 + column;
                Assert.InRange(ideal, proof.IdealSourceTransform.Components[lane].Low,
                    proof.IdealSourceTransform.Components[lane].High);
                Assert.InRange(Math.Abs(value - ideal), 0, proof.MaximumRootComponentErrors[lane]);
            }
        }

        Assert.Equal(leftHanded, coordinates.RootTransform.GetDeterminant() < 0);
    }

    /// <summary>
    ///     Identity is still an explicit destination root edge; absent physical metadata remains an arithmetic
    ///     assumption.
    /// </summary>
    [Fact]
    public void IdentityCoordinateRootPreservesExactConstants()
    {
        var token = TestContext.Current.CancellationToken;
        var coordinates = ModelGltfCoordinates.Plan(Document([new SceneNode("node", Matrix4x4.Identity)], [0]),
            new ModelConvertOptions(), token);
        var proof = ModelGltfHierarchyLocals.Output(coordinates, token);
        Assert.False(coordinates.UnitsEstablished);
        Assert.False(coordinates.BasisEstablished);
        AssertInside(Matrix4x4.Identity, proof.ActualDestinationRoot);
        AssertInside(Matrix4x4.Identity, proof.IdealSourceTransform);
        Assert.All(proof.MaximumRootComponentErrors, static value => Assert.InRange(value, 0, 1e-14));
    }

    /// <summary>A unit factor preserves the signed ideal axes even when the stored Float32 scale rounds.</summary>
    /// <param name="meters">Declared meters per source unit.</param>
    /// <param name="scale">Requested output scale.</param>
    [Theory]
    [InlineData(1d, 1d)]
    [InlineData(1d, .1d)]
    [InlineData(.1d, 1d)]
    public void UnitFactorPreservesSignedCardinalComponents(double meters, double scale)
    {
        var token = TestContext.Current.CancellationToken;
        var basis = new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitX, SceneHandedness.LeftHanded,
            provenance: SceneValueProvenance.Authored);
        var document = new ModelDocument("fixture", "reflected axes", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [],
            units: new SceneUnits(meters, SceneValueProvenance.Authored), sourceBasis: basis);
        var coordinates = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(scale: scale), token);
        var output = ModelGltfHierarchyLocals.Output(coordinates, token);
        Assert.True(coordinates.RootTransform.M11 < 0);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var stored = coordinates.RootTransform[row, column];
                var ideal = Math.Sign(stored) * (meters * scale);
                var index = row * 4 + column;
                var interval = output.IdealSourceTransform.Components[index];
                Assert.Equal(ideal, interval.Low);
                Assert.Equal(ideal, interval.High);
                var error = output.MaximumRootComponentErrors[index];
                if (stored == ideal)
                {
                    Assert.Equal(0d, error);
                }
                else
                {
                    Assert.InRange(Math.Abs(stored - ideal), 0, error);
                }
            }
        }
        Assert.True(coordinates.RootTransform.GetDeterminant() < 0);
    }

    /// <summary>Unsupported representations and cancellation cannot produce a misleading exact local proof.</summary>
    [Fact]
    public void UnsupportedMatricesCoordinatesAndCancellationRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var singular = new SceneNode("raw zero", Matrix4x4.CreateScale(0));
        Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyLocals.Rest(singular, null, null, token));
        var perspective = new SceneNode("perspective", Matrix4x4.Identity with { M14 = float.Epsilon });
        Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyLocals.Rest(perspective, null, null, token));
        var document = Document([new SceneNode("node", Matrix4x4.Identity)], [0]);
        var unsupported = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(scale: 1e-100), token);
        Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyLocals.Output(unsupported, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfHierarchyLocals.Rest(document.Nodes[0], null, null, canceled.Token));
        var supported = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(), token);
        Assert.Throws<OperationCanceledException>(() => ModelGltfHierarchyLocals.Output(supported, canceled.Token));
    }

    /// <summary>
    ///     Builds unrelated translation and scale clips whose actual channels must continue sampling after the vendor
    ///     correction.
    /// </summary>
    /// <param name="node">The exact animated node index.</param>
    /// <returns>Two independent ordinary clips.</returns>
    private static SceneAnimation[] Animations(int node)
    {
        return
        [
            new("move", [],
                transformTracks:
                [new SceneTransformTrack(node, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 2, 0, 0])]),
            new("scale", [],
                transformTracks:
                [new SceneTransformTrack(node, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 3, 2, 1])])
        ];
    }

    /// <summary>Creates a minimal graph whose source representation remains explicit.</summary>
    /// <param name="nodes">Ordered nodes.</param>
    /// <param name="roots">Scene roots.</param>
    /// <param name="animations">Optional clips.</param>
    /// <returns>The immutable source fixture.</returns>
    private static ModelDocument Document(SceneNode[] nodes, int[] roots, SceneAnimation[]? animations = null)
    {
        return new ModelDocument("fixture", "hierarchy locals", [new SceneDefinition("scene", roots)], nodes, [],
            animations: animations);
    }

    /// <summary>Exercises the production builder, GLB encoder and strict pinned reader.</summary>
    /// <param name="document">An ordinary source graph.</param>
    /// <param name="token">Cancels actual preparation.</param>
    /// <returns>The reloaded graph used by the destination runtime.</returns>
    private static ModelRoot Encode(ModelDocument document, CancellationToken token)
    {
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        return ModelRoot.ReadGLB(stream);
    }

    /// <summary>Checks every actual matrix component against a supplied immutable analytic enclosure.</summary>
    /// <param name="actual">Actual runtime matrix.</param>
    /// <param name="envelope">Certified component bounds.</param>
    private static void AssertInside(Matrix4x4 actual, SceneAffineMatrixEnvelope envelope)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var bound = envelope.Components[row * 4 + column];
                Assert.InRange(actual[row, column], bound.Low, bound.High);
            }
        }
    }

    /// <summary>Checks the complete runtime/source difference without replacing the source by an ideal TRS projection.</summary>
    /// <param name="actual">Actual runtime result.</param>
    /// <param name="source">Original matrix.</param>
    /// <param name="error">Certified bound.</param>
    private static void AssertDifference(Matrix4x4 actual, Matrix4x4 source, double error)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                Assert.InRange(Math.Abs((double)actual[row, column] - source[row, column]), 0, error);
            }
        }
    }
}
