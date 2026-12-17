// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.SceneNormalTestScenes;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks opt-in source normals without changing shared unlit materials or the existing direction policy.</summary>
public sealed class SceneSourceNormalTests
{
    /// <summary>
    ///     Exact mesh/primitive selection transforms only the requested source despite a shared unlit material and equal
    ///     labels.
    /// </summary>
    /// <param name="meshIndex">The original reusable mesh ordinal.</param>
    /// <param name="primitiveIndex">The original primitive ordinal within that mesh.</param>
    /// <param name="selectedInstance">The expected original draw ordinal in the complete pose.</param>
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 2)]
    public void OnlySelectedSourcePrimitivesBypassTheirSharedUnlitMaterial(int meshIndex, int primitiveIndex,
        int selectedInstance)
    {
        var document = SharedMaterialDocument();
        var material = Assert.Single(document.Materials);
        var evaluator = SceneNormalEvaluator.CreateForSourcePrimitives(document, [(meshIndex, primitiveIndex)],
            cancellationToken: TestContext.Current.CancellationToken);
        var normals = Evaluate(evaluator);
        var stock = SceneNormalTestScenes.Evaluate(document).Normals;
        var empty = Evaluate(SceneNormalEvaluator.CreateForSourcePrimitives(document, [],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(document, evaluator.Document);
        Assert.Same(material, document.Materials[0]);
        Assert.True(material.Unlit);
        for (var index = 0; index < normals.Instances.Count; index++)
        {
            Assert.Equal(SceneNormalStatus.Unlit, stock.GetStatus(index));
            Assert.Equal(SceneNormalStatus.Unlit, empty.GetStatus(index));
            Assert.All(stock.GetWorldNormals(index).ToArray(), value => Assert.Equal(Vector3.Zero, value));
            Assert.All(empty.GetWorldNormals(index).ToArray(), value => Assert.Equal(Vector3.Zero, value));
            if (index == selectedInstance)
            {
                Assert.Equal(SceneNormalStatus.Defined, normals.GetStatus(index));
                Assert.All(normals.GetWorldNormals(index).ToArray(),
                    value => Near(new Vector3(.4472136f, .8944272f, 0), value));
            }
            else
            {
                Assert.Equal(SceneNormalStatus.Unlit, normals.GetStatus(index));
                Assert.All(normals.GetWorldNormals(index).ToArray(), value => Assert.Equal(Vector3.Zero, value));
            }
        }
    }

    /// <summary>
    ///     Changing the caller's selector after factory return cannot replace the evaluator's privately retained source
    ///     choice.
    /// </summary>
    [Fact]
    public void CallerMutationDoesNotChangeTheSelectedSourcePrimitive()
    {
        var document = SharedMaterialDocument();
        (int MeshIndex, int PrimitiveIndex)[] selection = [(0, 1)];
        var evaluator = SceneNormalEvaluator.CreateForSourcePrimitives(document, selection,
            cancellationToken: TestContext.Current.CancellationToken);
        selection[0] = (1, 0);

        var normals = Evaluate(evaluator);

        Assert.Equal(SceneNormalStatus.Unlit, normals.GetStatus(0));
        Assert.Equal(SceneNormalStatus.Defined, normals.GetStatus(1));
        Assert.Equal(SceneNormalStatus.Unlit, normals.GetStatus(2));
        Near(new Vector3(.4472136f, .8944272f, 0), normals.GetWorldNormals(1).Span[0]);
        Assert.All(normals.GetWorldNormals(2).ToArray(), value => Assert.Equal(Vector3.Zero, value));
    }

    /// <summary>Neither negative nor out-of-domain ordinals can become source-normal permission.</summary>
    /// <param name="meshIndex">The deliberately invalid mesh ordinal or a valid mesh holding an invalid primitive.</param>
    /// <param name="primitiveIndex">The deliberately invalid primitive ordinal when the mesh exists.</param>
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(2, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public void InvalidSourceOrdinalsAreRejected(int meshIndex, int primitiveIndex)
    {
        var document = SharedMaterialDocument();

        Assert.Throws<ArgumentOutOfRangeException>("sourcePrimitives", () =>
            SceneNormalEvaluator.CreateForSourcePrimitives(document, [(meshIndex, primitiveIndex)],
                cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Nulls, duplicates, selectors exceeding the complete source domain and pre-cancellation fail explicitly.</summary>
    [Fact]
    public void SelectorPreflightRejectsInvalidOwnershipAndObservesCancellation()
    {
        var document = SharedMaterialDocument();
        Assert.Throws<ArgumentNullException>("document", () =>
            SceneNormalEvaluator.CreateForSourcePrimitives(null!, [],
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("sourcePrimitives", () =>
            SceneNormalEvaluator.CreateForSourcePrimitives(document, null!,
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>("sourcePrimitives", () =>
            SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0), (0, 0)],
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>("sourcePrimitives", () =>
            SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0), (0, 1), (1, 0), (0, 0)],
                cancellationToken: TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0)],
                cancellationToken: canceled.Token));
    }

    /// <summary>Opting in cannot bypass flat shading, singular-map diagnostics or the existing reciprocal-condition threshold.</summary>
    /// <param name="mode">The independent flat, singular or ill-conditioned source fixture.</param>
    /// <param name="expected">The unchanged expected direction policy.</param>
    /// <param name="singular">The exact count of referenced singular vertices.</param>
    /// <param name="conditioned">The exact count rejected by reciprocal condition.</param>
    /// <param name="firstAffected">The first original affected vertex, or minus one for a surface-derived draw.</param>
    [Theory]
    [InlineData("flat", SceneNormalStatus.SurfaceDerived, 0, 0, -1)]
    [InlineData("singular", SceneNormalStatus.SingularMap, 3, 0, 0)]
    [InlineData("conditioned", SceneNormalStatus.IllConditionedMap, 0, 3, 0)]
    public void ExistingFlatAndMapDiagnosticsRemainAuthoritative(string mode, SceneNormalStatus expected,
        int singular, int conditioned, int firstAffected)
    {
        var document = mode switch
        {
            "flat" => SceneFlatNormalTestScenes.Create(unlit: true),
            "singular" => Rigid(Matrix4x4.CreateScale(0, 1, 1), Vector3.UnitZ, true),
            _ => Rigid(Matrix4x4.CreateScale(1, 1, MathF.ScaleB(1, -40)), Vector3.UnitZ, true)
        };
        var normals = Evaluate(SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0)],
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(new SceneNormalDiagnostic(expected, 3, singular, conditioned, 0, firstAffected),
            normals.GetDiagnostic(0));
        Assert.All(normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.Zero, value));
        if (expected == SceneNormalStatus.IllConditionedMap)
        {
            var permitted = Evaluate(SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0)], 0,
                TestContext.Current.CancellationToken));
            Assert.Equal(SceneNormalStatus.Defined, permitted.GetStatus(0));
            Near(Vector3.UnitZ, permitted.GetWorldNormals(0).Span[0]);
        }
    }

    /// <summary>
    ///     Selected normals use the absolute morphed direction and completed skin palette without applying the mesh
    ///     transform twice.
    /// </summary>
    [Fact]
    public void SelectedMorphAndSkinDirectionsFollowTheCurrentAbsolutePose()
    {
        var primitive = new ScenePrimitive("same", Vertices(Vector3.UnitX), [0, 1, 2], 0,
            morphTargets:
            [
                new SceneMorphTarget("direction", new Vector3[3],
                    [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY])
            ],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        var document = new ModelDocument("fixture", "source normals", [new SceneDefinition("same", [0, 2])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1]),
                new SceneNode("joint", Matrix4x4.CreateScale(2, 1, 3)),
                new SceneNode("same", Matrix4x4.CreateScale(7, 11, 13), meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("same", [primitive], morphWeights: [0])],
            [new SceneMaterial("same", Vector4.One, unlit: true)],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(2, 1, [0, 1], [0, 1])])],
            skins: [new SceneSkin("same", [1], [Matrix4x4.Identity])]);
        var token = TestContext.Current.CancellationToken;
        var poses = new ScenePoseEvaluator(document, token);
        var pose = poses.CreateWorkspace(0, token);
        var evaluator = SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0)], cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        poses.EvaluateRest(pose, token);
        evaluator.Evaluate(pose, normals, token);
        Near(Vector3.UnitX, normals.GetWorldNormals(0).Span[0]);

        poses.EvaluateClip(pose, 0, 1, token);
        evaluator.Evaluate(pose, normals, token);

        Assert.Equal(SceneNormalStatus.Defined, normals.GetStatus(0));
        Near(new Vector3(.4472136f, .8944272f, 0), normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(new Vector3(2, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(0, normals.ClipIndex);
        Assert.Equal(pose.Version, normals.PoseVersion);
        poses.EvaluateClip(pose, 0, 0, token);
        evaluator.Evaluate(pose, normals, token);
        Near(Vector3.UnitX, normals.GetWorldNormals(0).Span[0]);
        Assert.True(document.Materials[0].Unlit);
        Assert.Equal(Vector3.UnitX, primitive.Vertices[0].Normal);
    }

    /// <summary>The source selector retains the default constructor's finite half-open threshold contract.</summary>
    /// <param name="threshold">A nonfinite or out-of-range reciprocal-condition threshold.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidThresholdsRetainTheExistingConstructorContract(double threshold)
    {
        var document = SharedMaterialDocument();

        Assert.Throws<ArgumentOutOfRangeException>("minimumReciprocalCondition", () =>
            SceneNormalEvaluator.CreateForSourcePrimitives(document, [(0, 0)], threshold,
                TestContext.Current.CancellationToken));
    }

    /// <summary>Creates three independently selectable source primitives sharing one unlit material and equal labels.</summary>
    /// <returns>A two-mesh document with the same nonuniform rigid scale on both placements.</returns>
    private static ModelDocument SharedMaterialDocument()
    {
        var normal = Vector3.Normalize(new Vector3(1, 1, 0));
        var matrix = Matrix4x4.CreateScale(2, 1, 3);
        return new ModelDocument("fixture", "source normals", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", matrix, meshIndex: 0), new SceneNode("same", matrix, meshIndex: 1)],
            [
                new SceneMesh("same", [
                    new ScenePrimitive("same", Vertices(normal), [0, 1, 2], 0),
                    new ScenePrimitive("same", Vertices(normal), [0, 1, 2], 0)
                ]),
                new SceneMesh("same", [new ScenePrimitive("same", Vertices(normal), [0, 1, 2], 0)])
            ],
            [new SceneMaterial("same", Vector4.One, unlit: true)]);
    }

    /// <summary>Evaluates the actual rest pose with the supplied selector-owning evaluator.</summary>
    /// <param name="evaluator">The current factory result or an empty-selector control.</param>
    /// <returns>The complete original-order normal workspace.</returns>
    private static SceneNormalWorkspace Evaluate(SceneNormalEvaluator evaluator)
    {
        var token = TestContext.Current.CancellationToken;
        var poses = new ScenePoseEvaluator(evaluator.Document, token);
        var pose = poses.CreateWorkspace(0, token);
        poses.EvaluateRest(pose, token);
        var normals = evaluator.CreateWorkspace(pose, token);
        evaluator.Evaluate(pose, normals, token);
        return normals;
    }
}
