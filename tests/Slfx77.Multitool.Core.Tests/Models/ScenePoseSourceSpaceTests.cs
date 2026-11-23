// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit source coordinate and bind evaluation without weakening legacy or unrelated pose admission.</summary>
public sealed class ScenePoseSourceSpaceTests
{
    /// <summary>Explicit material retention reaches presentation and rest bounds without property tracks or source changes.</summary>
    /// <param name="sourceCoordinates">Whether units and basis are explicitly retained in addition to materials.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryGeometryRetainsSourceMaterialsByIdentity(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var order = new SceneDrawOrder(-7, SceneDrawSort.BackToFront);
        var state = new SceneRenderState(drawOrder: order);
        var material = new SceneMaterial("ordered", Vector4.One) { RenderState = state };
        var source = MaterialFixture(material, sourceCoordinates);
        Assert.Empty(source.Animations);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(source, token));
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(source, token));
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(source, false, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(source, token));
        Assert.Throws<InvalidDataException>(() => new ScenePresentationWorkspace(source, 0, token));
        var broader = ScenePoseEvaluator.CreateSourceSpace(source, token);
        Assert.Throws<InvalidDataException>(() =>
            ScenePresentationWorkspace.CreateForPose(broader.CreateWorkspace(0, token), token));
        if (sourceCoordinates)
        {
            Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateRetainingSourceMaterials(source, token));
        }

        var evaluator = sourceCoordinates
            ? ScenePoseEvaluator.CreateInSourceCoordinates(source, true, token)
            : ScenePoseEvaluator.CreateRetainingSourceMaterials(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Same(source, evaluator.Document);
        Assert.Same(source, pose.Document);
        Assert.Same(material, evaluator.Document.Materials[0]);
        var retainedState = Assert.IsType<SceneRenderState>(evaluator.Document.Materials[0].RenderState);
        Assert.Same(state, retainedState);
        Assert.Same(order, retainedState.DrawOrder);
        Assert.Same(source.Units, evaluator.Document.Units);
        Assert.Same(source.SourceBasis, evaluator.Document.SourceBasis);
        Assert.False(evaluator.HasPropertyTracks);
        Assert.Equal(new Vector3(10, 20, 30), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(new Vector3(11, 20, 30), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(new Vector3(10, 21, 30), pose.GetWorldPositions(0).Span[2]);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, token);
        presentation.Update(pose, null, token);
        Assert.Same(source, presentation.Document);
        Assert.Same(material, presentation.Document.Materials[0]);
        var bounds = Assert.IsType<Bounds3>(presentation.MeasurePreviewBounds(pose, token));
        var restBounds = Assert.IsType<Bounds3>(presentation.MeasureRestPreviewBounds(pose.BufferByteCount, token));
        Assert.Equal(new Vector3(10, 20, 30), bounds.Minimum);
        Assert.Equal(new Vector3(11, 21, 30), bounds.Maximum);
        Assert.Equal(bounds.Minimum, restBounds.Minimum);
        Assert.Equal(bounds.Maximum, restBounds.Maximum);
        Assert.Same(pose, presentation.Pose);
        Assert.Equal(1, presentation.Version);
        Assert.Null(presentation.Camera);
        Assert.Throws<InvalidOperationException>(() =>
            presentation.MeasureRestPreviewBounds(pose.BufferByteCount - 1, token));
    }

    /// <summary>
    ///     Material retention leaves malformed indices, absolute morphs, ordinary raw normals and stale metadata
    ///     rejected.
    /// </summary>
    /// <param name="invalid">The independent malformed pose domain.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MaterialRetentionPreservesOtherPoseGuards(int invalid)
    {
        var token = TestContext.Current.CancellationToken;
        var material = new SceneMaterial("ordered", Vector4.One)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(1))
        };
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateRetainingSourceMaterials(
            Fixture(false, false, invalid, material), token));
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(
            Fixture(true, true, invalid, material), true, token));
    }

    /// <summary>Material retention does not grant the broader source-space identity-bind interpretation.</summary>
    /// <param name="authoredIdentity">Whether identity binds are stored explicitly.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaterialRetentionRejectsJointLocalIdentity(bool authoredIdentity)
    {
        var token = TestContext.Current.CancellationToken;
        var source = JointLocalFixture(false, authoredIdentity);
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateRetainingSourceMaterials(source, token));
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(source, true, token));
        var broader = ScenePoseEvaluator.CreateSourceSpace(source, token);
        Assert.Throws<InvalidDataException>(() =>
            ScenePresentationWorkspace.CreateForPose(broader.CreateWorkspace(0, token), token));
    }

    /// <summary>
    ///     Structural material validation, preparation ownership, null checks and cancellation remain separate and
    ///     explicit.
    /// </summary>
    [Fact]
    public void MaterialRetentionPreservesStructuralAndPreparationGuards()
    {
        var token = TestContext.Current.CancellationToken;
        var invalid = MaterialFixture(new SceneMaterial("invalid", new Vector4(float.NaN, 1, 1, 1)), false);
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateRetainingSourceMaterials(invalid, token));
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(invalid, true, token));
        var requirement = new SceneMaterialPreparationRequirement("fixture.texture", "Decode the original texture.");
        var material = SceneMaterial.FromSource("pending", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert, requiredPreparation: requirement));
        var source = MaterialFixture(material, false);
        Assert.Same(source, ScenePoseEvaluator.CreateRetainingSourceMaterials(source, token).Document);
        Assert.Same(source, ScenePoseEvaluator.CreateInSourceCoordinates(source, true, token).Document);
        Assert.Throws<NotSupportedException>(() => SceneValidation.RequirePreparedMaterials(source, token));
        Assert.Throws<ArgumentNullException>(() => ScenePoseEvaluator.CreateRetainingSourceMaterials(null!, token));
        Assert.Throws<ArgumentNullException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(null!, true, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ScenePoseEvaluator.CreateRetainingSourceMaterials(source, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(source, true, canceled.Token));
    }

    /// <summary>Unresolved static materials remain owned and unrenderable while source-space geometry can still be evaluated.</summary>
    [Fact]
    public void SourceMaterialPreparationDoesNotBlockNumericalPose()
    {
        var token = TestContext.Current.CancellationToken;
        var requirement = new SceneMaterialPreparationRequirement("fixture.texture", "Decode the original texture.");
        var material = SceneMaterial.FromSource("pending", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert, requiredPreparation: requirement));
        var source = Fixture(false, false, material: material);

        Assert.Empty(source.Animations);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(source, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(source, token));
        Assert.Throws<NotSupportedException>(() => SceneValidation.RequirePreparedMaterials(source, token));

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);

        Assert.Same(source, evaluator.Document);
        Assert.Same(material, evaluator.Document.Materials[0]);
        Assert.Same(requirement, evaluator.Document.Materials[0].Source!.RequiredPreparation);
        Assert.Equal(new Vector3(10, 20, 30), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(new Vector3(11, 20, 30), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(new Vector3(10, 21, 30), pose.GetWorldPositions(0).Span[2]);
        Assert.Throws<NotSupportedException>(() => SceneValidation.RequirePreparedMaterials(source, token));
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateSourceSpace(
            Fixture(false, false, 0, material), token));
    }

    /// <summary>
    ///     Declared source coordinates stay attached to the original owner and never change frames, palettes or
    ///     positions.
    /// </summary>
    /// <param name="units">Whether the source declares centimeters.</param>
    /// <param name="basis">Whether the source declares negative-Z forward.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SourceCoordinatesRequireExplicitAdmissionAndDoNotAlterNumericalPose(bool units, bool basis)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(units, basis);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(source, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(source, token));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var baseline = new ScenePoseEvaluator(Fixture(false, false), token);
        var reference = baseline.CreateWorkspace(0, token);
        baseline.EvaluateRest(reference, token);

        Assert.Same(source, evaluator.Document);
        Assert.Same(source, pose.Document);
        Assert.Same(source.Units, evaluator.Document.Units);
        Assert.Same(source.SourceBasis, evaluator.Document.SourceBasis);
        Assert.Same(source.Nodes[0], evaluator.Document.Nodes[0]);
        Assert.Same(source.Skins[0], evaluator.Document.Skins[0]);
        Assert.Equal(reference.LocalMatrices.ToArray(), pose.LocalMatrices.ToArray());
        Assert.Equal(reference.WorldMatrices.ToArray(), pose.WorldMatrices.ToArray());
        Assert.Equal(reference.GetSkinMatrices(0).ToArray(), pose.GetSkinMatrices(0).ToArray());
        Assert.Equal(reference.GetWorldPositions(0).ToArray(), pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(10, 20, 30), pose.WorldMatrices.Span[0].Translation);
        Assert.Equal(new Vector3(9, 18, 27), pose.GetSkinMatrices(0).Span[0].Translation);
        Assert.Equal(new Vector3(10, 20, 30), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(SceneGranny2Precision.Pc24, source.Nodes[0].Granny2Transform!.Value.Precision);
    }

    /// <summary>
    ///     Deferring coordinate interpretation does not admit bad scene indices, absolute morphs, ordinary raw normals or
    ///     stale metadata.
    /// </summary>
    [Fact]
    public void SourceSpaceRetainsAllOtherPoseValidation()
    {
        for (var invalid = 0; invalid < 4; invalid++)
        {
            var source = Fixture(true, true, invalid);
            Assert.Throws<InvalidDataException>(() =>
                ScenePoseEvaluator.CreateSourceSpace(source, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Null, cancellation and workspace scene-range checks remain explicit on the source-space path.</summary>
    [Fact]
    public void SourceSpaceCancellationAndOwnershipAdmissionRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true, true);
        Assert.Throws<ArgumentNullException>(() => ScenePoseEvaluator.CreateSourceSpace(null!, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePoseEvaluator.CreateSourceSpace(source, canceled.Token));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.CreateWorkspace(1, token));
        Assert.Throws<OperationCanceledException>(() => evaluator.CreateWorkspace(0, canceled.Token));
    }

    /// <summary>Joint-local palettes retain stored world bits and source bind storage without an identity product.</summary>
    /// <param name="raw">Whether the joint and vertex influences retain Granny 2 arithmetic.</param>
    /// <param name="authoredIdentity">Whether the source stores an identity bind rather than an empty palette.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void JointLocalIdentityUsesStoredJointWorld(bool raw, bool authoredIdentity)
    {
        var token = TestContext.Current.CancellationToken;
        var source = JointLocalFixture(raw, authoredIdentity);
        var skin = source.Skins[0];
        var storedBinds = skin.InverseBindMatrices;
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(source, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(source, token));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);

        Assert.Same(source, evaluator.Document);
        Assert.Same(source, pose.Document);
        Assert.Same(skin, evaluator.Document.Skins[0]);
        Assert.Same(storedBinds, evaluator.Document.Skins[0].InverseBindMatrices);
        Assert.Equal(authoredIdentity ? 1 : 0, storedBinds.Count);
        if (authoredIdentity)
        {
            Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(storedBinds[0].M12));
        }

        Assert.Equal(MatrixBits(pose.WorldMatrices.Span[0]), MatrixBits(pose.GetSkinMatrices(0).Span[0]));
        Assert.Equal(new Vector3(10, 20, 30), pose.WorldMatrices.Span[0].Translation);
        Assert.Equal(new Vector3(10, 24, 39), pose.GetWorldPositions(0).Span[0]);
        if (!raw)
        {
            Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(pose.GetSkinMatrices(0).Span[0].M12));
        }
    }

    /// <summary>
    ///     Source bind admission still rejects nonidentity binds, wrong counts, invalid joints and invalid influence
    ///     domains.
    /// </summary>
    [Fact]
    public void JointLocalIdentityRetainsPaletteAndInfluenceValidation()
    {
        for (var invalid = 0; invalid < 5; invalid++)
        {
            var source = JointLocalFixture(invalid == 4, true, invalid);
            Assert.Throws<InvalidDataException>(() =>
                ScenePoseEvaluator.CreateSourceSpace(source, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Creates one ordinary translated triangle carrying the exact material owner and optional source coordinates.</summary>
    /// <param name="material">The original material retained on the triangle.</param>
    /// <param name="sourceCoordinates">Whether to attach nonlegacy units and basis without changing numbers.</param>
    /// <returns>An immutable ordinary-geometry document without property-animation tracks.</returns>
    private static ModelDocument MaterialFixture(SceneMaterial material, bool sourceCoordinates)
    {
        return new ModelDocument("fixture", "material-retention", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.CreateTranslation(10, 20, 30), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ], [material],
            units: sourceCoordinates ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: sourceCoordinates
                ? new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.LeftHanded)
                : null);
    }

    /// <summary>Creates a singular joint-local source with exact signed-zero storage and independent malformed-domain choices.</summary>
    /// <param name="raw">Whether to use native frames and four ordered raw byte slots.</param>
    /// <param name="authoredIdentity">Whether to retain one authored identity bind.</param>
    /// <param name="invalid">Optional malformed palette or influence domain; minus one keeps the source valid.</param>
    /// <returns>An owned source whose direct joint world has no inverse.</returns>
    private static ModelDocument JointLocalFixture(bool raw, bool authoredIdentity, int invalid = -1)
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var identity = Matrix4x4.Identity;
        identity.M12 = negativeZero;
        Matrix4x4[] binds = authoredIdentity ? [identity] : [];
        if (invalid == 0)
        {
            binds = [Matrix4x4.CreateTranslation(1, 0, 0)];
        }

        if (invalid == 1)
        {
            binds = [identity, identity];
        }

        var skin = new SceneSkin("joint-local", [invalid == 2 ? 9 : 0], binds, 0)
        {
            BindMode = SceneSkinBindMode.JointLocalIdentity
        };
        var weight = invalid == 3 ? .5f : 1f;
        var influences = new SceneSkinInfluences(1, [0, 0, 0], [weight, weight, weight]);
        if (raw)
        {
            var joints = new int[12];
            if (invalid == 4)
            {
                joints[3] = 9;
            }

            influences =
                SceneSkinInfluences.FromGranny2FourWeightSse(joints, [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]);
        }

        SceneVertex[] vertices =
        [
            new(new Vector3(1, 2, 3), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(2, 2, 3), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(1, 3, 3), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var scale = Matrix4x4.CreateScale(0, 2, 3);
        var world = scale;
        world.M12 = negativeZero;
        world.Translation = new Vector3(10, 20, 30);
        var joint = new SceneNode("joint", world, [1]);
        if (raw)
        {
            var frame = new SceneGranny2Frame(new SceneGrannySrt(world.Translation, Quaternion.Identity, scale),
                SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation |
                SceneGranny2TransformComponents.ScaleShear, SceneGranny2Precision.Pc24);
            joint = new SceneNode("joint", frame, [1]);
        }

        return new ModelDocument("fixture", "joint-local-source", [new SceneDefinition("scene", [0])],
            [joint, new SceneNode("mesh", Matrix4x4.CreateTranslation(999, 999, 999), meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("primitive", vertices, [0, 1, 2], skinInfluences: influences)])],
            skins: [skin]);
    }

    /// <summary>Observes every stored matrix lane, including signed zeros, without performing floating-point arithmetic.</summary>
    /// <param name="matrix">The completed stored world or palette matrix.</param>
    /// <returns>The sixteen exact binary32 lane encodings in row order.</returns>
    private static int[] MatrixBits(Matrix4x4 matrix)
    {
        return
        [
            BitConverter.SingleToInt32Bits(matrix.M11), BitConverter.SingleToInt32Bits(matrix.M12),
            BitConverter.SingleToInt32Bits(matrix.M13), BitConverter.SingleToInt32Bits(matrix.M14),
            BitConverter.SingleToInt32Bits(matrix.M21), BitConverter.SingleToInt32Bits(matrix.M22),
            BitConverter.SingleToInt32Bits(matrix.M23), BitConverter.SingleToInt32Bits(matrix.M24),
            BitConverter.SingleToInt32Bits(matrix.M31), BitConverter.SingleToInt32Bits(matrix.M32),
            BitConverter.SingleToInt32Bits(matrix.M33), BitConverter.SingleToInt32Bits(matrix.M34),
            BitConverter.SingleToInt32Bits(matrix.M41), BitConverter.SingleToInt32Bits(matrix.M42),
            BitConverter.SingleToInt32Bits(matrix.M43), BitConverter.SingleToInt32Bits(matrix.M44)
        ];
    }

    /// <summary>Creates one native translation joint and a separately transformed skinned mesh with exact source coordinates.</summary>
    /// <param name="units">Whether to retain an unapplied centimeter declaration.</param>
    /// <param name="basis">Whether to retain an unapplied negative-Z-forward declaration.</param>
    /// <param name="invalid">Optional independent malformed pose domain; minus one keeps the source valid.</param>
    /// <param name="material">An optional original material retained on the triangle without interpreting its pixels.</param>
    /// <returns>An owned synthetic document without a runtime coordinate conversion.</returns>
    private static ModelDocument Fixture(bool units, bool basis, int invalid = -1, SceneMaterial? material = null)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(1, 2, 3), new Vector3(0, 0, 2), Vector4.One, Vector2.Zero),
            new(new Vector3(2, 2, 3), new Vector3(0, 0, 2), Vector4.One, Vector2.UnitX),
            new(new Vector3(1, 3, 3), new Vector3(0, 0, 2), Vector4.One, Vector2.UnitY)
        ];
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]);
        if (invalid == 2)
        {
            influences = new SceneSkinInfluences(4, influences.JointIndices, influences.Weights);
        }

        SceneMorphTarget[] morphs = [];
        if (invalid == 1)
        {
            morphs =
            [
                new SceneMorphTarget("absolute", [],
                    absolutePositions: vertices.Select(static vertex => vertex.Position))
            ];
        }

        var primitive = new ScenePrimitive("raw", vertices, [0, 1, 2], material is null ? null : 0,
            morphTargets: morphs, skinInfluences: influences);
        var frame = new SceneGranny2Frame(
            new SceneGrannySrt(new Vector3(10, 20, 30), Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc24);
        SceneNativeState[] native = [];
        if (invalid == 3)
        {
            native = [new SceneNativeState(new SceneElementRef(SceneElementKind.Node, 9), "fixture.stale", 1, "{}")];
        }

        return new ModelDocument("fixture", "source-space", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("joint", frame, [1]),
                new SceneNode("mesh", Matrix4x4.CreateTranslation(999, 999, 999), meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive])], material is null ? null : [material],
            defaultSceneIndex: invalid == 0 ? 1 : 0, sourceIdentity: "source-space-fixture",
            skins: [new SceneSkin("skin", [0], [Matrix4x4.CreateTranslation(-1, -2, -3)], 0)],
            units: units ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: basis
                ? new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored, right: Vector3.UnitX)
                : null,
            nativeStates: native);
    }
}
