using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.SceneNormalTestScenes;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks authored world tangent bases against independent affine, skin and absolute morph expectations.</summary>
public sealed class SceneTangentBasisTests
{
    /// <summary>Forward tangents preserve shear and handedness while geometric normals retain inverse-transpose reflection.</summary>
    /// <param name="sign">The source bitangent sign.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void RigidBasisPreservesNonuniformShearAndReflection(float sign)
    {
        var matrix = new Matrix4x4(2, 1, 0, 0, 0, 3, 0, 0, 0, 0, -4, 0, 10, 20, 30, 1);
        var result = Evaluate(RigidBasis(matrix, sign: sign));
        Assert.Equal(-Vector3.UnitZ, result.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(new Vector3(2, 1, 0), result.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(new Vector3(0, 3 * sign, 0), result.Normals.GetWorldBitangents(0).Span[0]);
        Assert.Equal(result.Pose.Version, result.Normals.PoseVersion);
    }

    /// <summary>Every authored influence and its inverse bind contributes; the skinned mesh node is not applied again.</summary>
    [Fact]
    public void FiveInfluencesUseTheCompletePaletteForBothDirections()
    {
        var source = Skinned([
                Matrix4x4.CreateScale(1, 2, 3), Matrix4x4.CreateScale(2, 3, 4),
                Matrix4x4.CreateScale(3, 4, 5), Matrix4x4.CreateScale(4, 5, 6), Matrix4x4.CreateScale(-2, -3, 4)
            ],
            [4, 0, 3, 1, 2], [.5f, .125f, .125f, .125f, .125f], Vector3.UnitZ);
        var original = source.Meshes[0].Primitives[0];
        var primitive = new ScenePrimitive("skin", original.Vertices, original.Indices, 0,
            skinInfluences: original.SkinInfluences, tangents: Tangents(1));
        var document = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            [new SceneMesh("mesh", [primitive])], source.Materials, skins: source.Skins);
        var result = Evaluate(document);
        Assert.Equal(new Vector3(.25f, 0, 0), result.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(new Vector3(0, .25f, 0), result.Normals.GetWorldBitangents(0).Span[0]);
        Assert.Equal(Vector3.UnitZ, result.Normals.GetWorldNormals(0).Span[0]);
    }

    /// <summary>Direction deltas precede transformation and repeated seeks restore the same coherent pose and basis.</summary>
    [Fact]
    public void MorphDirectionsSeekAbsolutelyWithoutAccumulation()
    {
        var source = RigidBasis(Matrix4x4.Identity, DirectionTarget());
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(Vector3.UnitY, sample.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(Vector3.UnitZ, sample.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldBitangents(0).Span[0]);
        evaluator.EvaluateClip(sample, 0, .5f, token);
        Near(Vector3.Normalize(new Vector3(0, 1, 1)), sample.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(new Vector3(.5f, 0, .5f), sample.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(new Vector3(.25f, .25f, -.25f), sample.Normals.GetWorldBitangents(0).Span[0]);
        evaluator.EvaluateRest(sample, token);
        Assert.Equal(Vector3.UnitZ, sample.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(Vector3.UnitY, sample.Normals.GetWorldBitangents(0).Span[0]);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(Vector3.UnitZ, sample.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldBitangents(0).Span[0]);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        Assert.Equal(1, sample.Normals.SampleTimeSeconds);
    }

    /// <summary>Absent authored directions preserve legacy normal and tangent policy despite changed morph positions.</summary>
    [Fact]
    public void PositionOnlyMorphDoesNotInferDirectionsAndUnlitBasisStillExists()
    {
        var target = new SceneMorphTarget("position", [Vector3.Zero, new Vector3(0, 0, 50), Vector3.Zero]);
        var token = TestContext.Current.CancellationToken;
        var evaluator =
            new SceneSampleEvaluator(RigidBasis(Matrix4x4.Identity, target, true), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(SceneNormalStatus.Unlit, sample.Normals.GetStatus(0));
        Assert.Equal(Vector3.Zero, sample.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldTangents(0).Span[1]);
        Assert.Equal(Vector3.UnitY, sample.Normals.GetWorldBitangents(0).Span[1]);
        Assert.Equal(50, sample.Pose.GetWorldPositions(0).Span[1].Z);
        var ordinary = Evaluate(Rigid(Matrix4x4.Identity, Vector3.UnitZ));
        Assert.True(ordinary.Normals.GetWorldTangents(0).IsEmpty);
        Assert.True(ordinary.Normals.GetWorldBitangents(0).IsEmpty);
    }

    /// <summary>Tangent-only degeneracy uses the unavailable-basis fallback without disabling a valid geometric normal.</summary>
    /// <param name="kind">Overflow, zero or parallel morphed tangent data.</param>
    [Theory]
    [InlineData("overflow")]
    [InlineData("zero")]
    [InlineData("parallel")]
    public void TangentFailureLeavesGeometricNormalUsable(string kind)
    {
        var delta = kind switch
        {
            "overflow" => new Vector3(float.MaxValue, 0, 0),
            "parallel" => new Vector3(-1, 0, 1),
            _ => -Vector3.UnitX
        };
        var target = new SceneMorphTarget("basis", new Vector3[3], tangentDeltas: Enumerable.Repeat(delta, 3));
        var token = TestContext.Current.CancellationToken;
        var evaluator =
            new SceneSampleEvaluator(RigidBasis(Matrix4x4.CreateScale(4, 1, 1), target), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(SceneNormalStatus.Defined, sample.Normals.GetStatus(0));
        Assert.Equal(Vector3.UnitZ, sample.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(kind == "parallel" ? Vector3.UnitZ : Vector3.Zero, sample.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(Vector3.Zero, sample.Normals.GetWorldBitangents(0).Span[0]);
    }

    /// <summary>An explicitly canceled authored normal retains the existing whole-draw normal diagnostic policy.</summary>
    [Fact]
    public void UndefinedMorphedNormalRetainsExistingDiagnostic()
    {
        var target = new SceneMorphTarget("normal", new Vector3[3], Enumerable.Repeat(-Vector3.UnitZ, 3));
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(RigidBasis(Matrix4x4.Identity, target), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(SceneNormalStatus.UndefinedNormalVector, sample.Normals.GetStatus(0));
        Assert.Equal(3, sample.Normals.GetDiagnostic(0).UndefinedVectorVertexCount);
        Assert.Equal(Vector3.Zero, sample.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(Vector3.Zero, sample.Normals.GetWorldTangents(0).Span[0]);
        Assert.Equal(Vector3.Zero, sample.Normals.GetWorldBitangents(0).Span[0]);
    }

    /// <summary>Both basis banks are preflighted, and cancellation preserves all three published direction buffers.</summary>
    [Fact]
    public void BudgetAndCancellationCoverTheCompleteBasis()
    {
        var token = TestContext.Current.CancellationToken;
        var source = RigidBasis(Matrix4x4.Identity, DirectionTarget());
        var poses = new ScenePoseEvaluator(source, token);
        var pose = poses.CreateWorkspace(0, token);
        var normals = new SceneNormalEvaluator(source, cancellationToken: token);
        var bytes = 3 * (2 * 12 + 1) + 2 * 24 + 3L * IntPtr.Size + 4 * 3 * 12 + 4L * IntPtr.Size;
        var output = normals.CreateWorkspace(pose, bytes, token);
        Assert.Equal(bytes, output.BufferByteCount);
        Assert.Throws<InvalidOperationException>(() => normals.CreateWorkspace(pose, bytes - 1, token));
        poses.EvaluateRest(pose, token);
        normals.Evaluate(pose, output, token);
        var tangent = output.GetWorldTangents(0);
        var bitangent = output.GetWorldBitangents(0);
        poses.EvaluateClip(pose, 0, 1, token);
        Assert.Throws<OperationCanceledException>(() => normals.Evaluate(pose, output, new CancellationToken(true)));
        Assert.Equal(1, output.PoseVersion);
        Assert.Equal(1, output.Version);
        Assert.Equal(Vector3.UnitX, tangent.Span[0]);
        Assert.Equal(Vector3.UnitY, bitangent.Span[0]);
        normals.Evaluate(pose, output, token);
        Assert.Equal(pose.Version, output.PoseVersion);
        Assert.Equal(Vector3.UnitZ, output.GetWorldTangents(0).Span[0]);
        Assert.Equal(Vector3.UnitX, output.GetWorldBitangents(0).Span[0]);
        for (var index = 0; index < 32; index++)
        {
            normals.Evaluate(pose, output, token);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            normals.Evaluate(pose, output, token);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>The actual shared GLB writer retains every authored direction delta without adding absent channels.</summary>
    [Fact]
    public void SharedExporterRetainsNormalAndTangentMorphAccessors()
    {
        var target = DirectionTarget();
        var token = TestContext.Current.CancellationToken;
        var model = ModelRoot.ParseGLB(GltfExporter.Encode(SceneGltfBuilder.Build(
            RigidBasis(Matrix4x4.Identity, target), GltfExportIntent.Viewer, token), token));
        var accessors = model.LogicalMeshes[0].Primitives[0].GetMorphTargetAccessors(0);
        Assert.Equal(target.PositionDeltas, accessors["POSITION"].AsVector3Array());
        Assert.Equal(target.NormalDeltas, accessors["NORMAL"].AsVector3Array());
        Assert.Equal(target.TangentDeltas, accessors["TANGENT"].AsVector3Array());
    }

    /// <summary>Creates three repeated authored tangents while preserving their source sign.</summary>
    /// <param name="sign">Positive or negative one.</param>
    /// <returns>The owned exact vertex-parallel tangent domain.</returns>
    private static SceneTangents Tangents(float sign)
    {
        return new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, sign), 3));
    }

    /// <summary>Creates a target that turns N from Z to Y and T from X to Z.</summary>
    /// <returns>Parallel authored position, normal and tangent deltas.</returns>
    private static SceneMorphTarget DirectionTarget()
    {
        return new SceneMorphTarget("directions", new Vector3[3],
            Enumerable.Repeat(new Vector3(0, 1, -1), 3), Enumerable.Repeat(new Vector3(-1, 0, 1), 3));
    }

    /// <summary>Creates one rigid triangle with optional absolute morph animation and authored tangent basis.</summary>
    /// <param name="matrix">Exact rigid world transform.</param>
    /// <param name="target">Optional target sampled from zero to one over one second.</param>
    /// <param name="unlit">Whether geometry explicitly bypasses normal lighting.</param>
    /// <param name="sign">Unchanged source tangent handedness.</param>
    /// <returns>A complete normalized source consumed by actual shared evaluators and exporters.</returns>
    private static ModelDocument RigidBasis(Matrix4x4 matrix, SceneMorphTarget? target = null, bool unlit = false,
        float sign = 1)
    {
        return new ModelDocument("fixture", "basis", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", matrix, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", Vertices(Vector3.UnitZ), [0, 1, 2], 0,
                        morphTargets: target is null ? [] : [target], tangents: Tangents(sign))
                ])
            ],
            [new SceneMaterial("material", Vector4.One, unlit: unlit)],
            animations: target is null
                ? []
                : [new SceneAnimation("morph", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
    }
}
