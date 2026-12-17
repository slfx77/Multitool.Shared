// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks static Granny 2 conversion through the registered writer and actual GLB readback.</summary>
public sealed class ModelGlbGranny2StaticTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "mt-granny2-static-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only the temporary output tree owned by this test instance, if publication created it.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-granny2-static-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing to remove a directory outside this static Granny 2 test's ownership.");
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>Raw rest frames and four-slot skin arithmetic retain topology, identity, source data and bounded output.</summary>
    /// <param name="normalLength">The authored normal amplitude retained in source metadata.</param>
    /// <param name="absentComponents">Whether stored translation and rotation are inactive under native frame dispatch.</param>
    /// <param name="compactSkin">Whether an unused skin precedes an empty-bind joint-local skin that becomes output skin zero.</param>
    /// <param name="convertUnits">Whether source units and caller scaling combine into a nonidentity output conversion.</param>
    [Theory]
    [InlineData(1, false, false, false)]
    [InlineData(2, false, false, false)]
    [InlineData(1, true, false, false)]
    [InlineData(1, false, true, false)]
    [InlineData(1, false, false, true)]
    public async Task StaticSkinPublishesBoundedGeometryWithoutMutatingSource(int normalLength, bool absentComponents,
        bool compactSkin, bool convertUnits)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(Vector3.UnitZ * normalLength, absentComponents: absentComponents,
            compactSkin: compactSkin,
            metersPerUnit: convertUnits ? .125 : 1);
        var outputFactor = convertUnits ? .25f : 1;
        var sourceSkinIndex = compactSkin ? 1 : 0;
        var originalNodes = source.Nodes.ToArray();
        var originalSkins = source.Skins.ToArray();
        var originalPrimitive = source.Meshes[0].Primitives[0];
        var originalVertices = originalPrimitive.Vertices.ToArray();
        var originalInfluences = originalPrimitive.SkinInfluences!;
        var originalBytes = originalInfluences.Granny2FourWeightBytes!.ToArray();
        var originalBinds = source.Skins[sourceSkinIndex].InverseBindMatrices.ToArray();
        var poseEvaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var sourcePositions = pose.GetWorldPositions(0).ToArray();
        var sourcePalette = pose.GetSkinMatrices(sourceSkinIndex).ToArray();
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions(scale: convertUnits ? 2 : 1);
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Same(source, plan.Document);
        Assert.Same(source, plan.Layers.Source);

        var resolved = writer.ResolveFidelity(plan, token);
        var path = Path.Combine(_directory, "static.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(resolved.Rows, result.Fidelity.Rows);
        var graph = ModelRoot.Load(path);
        Assert.Empty(graph.LogicalAnimations);
        var skin = Assert.Single(graph.LogicalSkins);
        Assert.Equal(source.Skins[sourceSkinIndex].JointNodeIndices,
            skin.Joints.Select(static joint => joint.LogicalIndex));
        Assert.Equal(compactSkin ? Enumerable.Repeat(Matrix4x4.Identity, 4) : originalBinds, skin.InverseBindMatrices);
        Assert.Equal(0, skin.LogicalIndex);
        Assert.Same(graph.LogicalNodes[5], skin.Skeleton);
        Assert.Same(skin, graph.LogicalNodes[0].Skin);
        var primitive = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.Equal(new uint[] { 0, 1, 2 }, primitive.GetIndices());
        Assert.Equal(originalVertices.Select(static vertex => vertex.TexCoord),
            primitive.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        var joints = primitive.GetVertexAccessor("JOINTS_0").AsVector4Array();
        var weights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array();
        Assert.Equal(originalVertices.Length, positions.Count);
        double maximumPositionError = 0, maximumNormalError = 0;
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            Assert.Equal(new Vector4(0, 1, 2, 3), joints[vertex]);
            var outputPosition = ReadPosition(positions[vertex], joints[vertex], weights[vertex], skin);
            maximumPositionError = Math.Max(maximumPositionError,
                Vector3.Distance(sourcePositions[vertex] * outputFactor, outputPosition));
            var rawNormal = SceneGranny2SkinMath.TransformDirection(originalVertices[vertex].Normal,
                originalInfluences.JointIndices.Skip(vertex * 4).Take(4).ToArray(),
                originalBytes.AsSpan(vertex * 4, 4), sourcePalette, token);
            var outputNormal = ReadNormal(normals[vertex], joints[vertex], weights[vertex], skin);
            maximumNormalError = Math.Max(maximumNormalError, AngleDegrees(rawNormal, outputNormal));
            Assert.InRange(normals[vertex].Length(), .999999f, 1.000001f);
        }

        AssertBounded(result.Fidelity, "transform/granny2-static-position", .0005 * options.Scale,
            maximumPositionError);
        AssertBounded(result.Fidelity, "transform/granny2-static-normal", .1, maximumNormalError);
        var amplitude = Assert.Single(result.Fidelity.Rows,
            static row => row.FeatureId == "transform/granny2-static-normal-length");
        Assert.NotNull(amplitude.Outcome);
        Assert.NotNull(amplitude.Bounds);
        Assert.NotNull(amplitude.Bounds.ObservedError);
        Assert.Equal(1d / 512, amplitude.Bounds.MaximumError);
        if (normalLength == 2)
        {
            Assert.True(amplitude.Bounds.ObservedError >= .999999);
            Assert.Equal(ModelFidelityOutcome.Degraded, amplitude.Outcome);
        }
        else
        {
            // Float rounding of an authored unit normal is far below half of one 8-bit display step.
            Assert.True(amplitude.Bounds.IsWithinLimit);
            Assert.Equal(ModelFidelityOutcome.Converted, amplitude.Outcome);
        }

        var metadata = graph.Extras["multitoolGranny2StaticSources"]!;
        Assert.Equal(1, metadata["version"]!.GetValue<int>());
        Assert.Equal("sourceMetadataOnly", metadata["execution"]!.GetValue<string>());
        Assert.Equal(0, metadata["sourceAnimationCount"]!.GetValue<int>());
        Assert.Equal(4, metadata["nodes"]!.AsArray().Count);
        foreach (var retainedNode in metadata["nodes"]!.AsArray())
        {
            var nodeIndex = retainedNode!["sourceNode"]!.GetValue<int>();
            Assert.Equal((int)source.Nodes[nodeIndex].Granny2Transform!.Value.Components,
                retainedNode["components"]!.GetValue<int>());
        }

        var retainedPrimitive = Assert.Single(metadata["primitives"]!.AsArray())!;
        Assert.Equal(0, retainedPrimitive["sourceMesh"]!.GetValue<int>());
        Assert.Equal(0, retainedPrimitive["sourcePrimitive"]!.GetValue<int>());
        Assert.Equal(4, retainedPrimitive["influencesPerVertex"]!.GetValue<int>());
        Assert.NotNull(retainedPrimitive["normalByteOffset"]);
        Assert.NotNull(retainedPrimitive["weightByteOffset"]);
        Assert.Equal(originalNodes, source.Nodes);
        Assert.Same(originalPrimitive, source.Meshes[0].Primitives[0]);
        Assert.Same(originalInfluences, originalPrimitive.SkinInfluences);
        Assert.Equal(originalVertices, originalPrimitive.Vertices);
        Assert.Equal(originalBytes, originalInfluences.Granny2FourWeightBytes);
        Assert.Equal(originalBinds, source.Skins[sourceSkinIndex].InverseBindMatrices);
        Assert.Equal(originalSkins, source.Skins);
        Assert.Equal(sourceSkinIndex, source.Nodes[0].SkinIndex);
        if (compactSkin)
        {
            Assert.Equal(SceneSkinBindMode.JointLocalIdentity, source.Skins[1].BindMode);
            Assert.Empty(source.Skins[1].InverseBindMatrices);
        }

        Assert.Empty(source.Animations);
    }

    /// <summary>
    ///     A representable scale cannot hide a large difference between source forward normals and target inverse
    ///     transpose.
    /// </summary>
    /// <param name="xScale">A positive or reflected nonuniform scale with the same unacceptable angular error.</param>
    [Theory]
    [InlineData(4f)]
    [InlineData(-4f)]
    public async Task UnboundedNormalChangeRefusesPublication(float xScale)
    {
        var source = Document(new Vector3(1, 0, 1), new Vector3(xScale, 1, 1));
        await AssertRefusedAsync(source, false);
    }

    /// <summary>An ordinary authored animation beside raw rest frames survives full writer lowering and source retention.</summary>
    [Fact]
    public async Task OrdinaryAnimationBesideRawRestIsNotSilentlyDropped()
    {
        var source = Document(Vector3.UnitZ, animated: true);
        var animation = Assert.Single(source.Animations);
        var track = Assert.Single(animation.TransformTracks);
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var path = Path.Combine(_directory, "ordinary-beside-raw.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        var graph = ModelRoot.Load(path);
        var written = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(animation.Name, written.Name);
        Assert.Single(written.Channels);
        Assert.Equal(Vector3.Zero, graph.LogicalNodes[0].GetLocalTransform(written, 0).Translation);
        Assert.Equal(new Vector3(.5f, 0, 0), graph.LogicalNodes[0].GetLocalTransform(written, .5f).Translation);
        Assert.Equal(Vector3.UnitX, graph.LogicalNodes[0].GetLocalTransform(written, 1).Translation);
        var metadata = graph.Extras[ModelGltfGranny2StaticMetadata.ExtrasName]!;
        Assert.Equal(1, metadata["sourceAnimationCount"]!.GetValue<int>());
        var retainedClip = Assert.Single(metadata["clips"]!.AsArray())!;
        Assert.Equal(0, retainedClip["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(0, retainedClip["outputAnimation"]!.GetValue<int>());
        Assert.Empty(retainedClip["tracks"]!.AsArray());
        Assert.Same(animation, Assert.Single(source.Animations));
        Assert.Same(track, Assert.Single(source.Animations[0].TransformTracks));
    }

    /// <summary>Repeated positive source slots remain explicit unsupported data until their target lowering is qualified.</summary>
    [Fact]
    public async Task DuplicatePositiveSourceSlotsAreNotImplicitlyMerged()
    {
        var source = Document(Vector3.UnitZ, duplicateJoint: true);
        var influences = source.Meshes[0].Primitives[0].SkinInfluences!;
        var indices = influences.JointIndices.ToArray();
        var bytes = influences.Granny2FourWeightBytes!.ToArray();
        await AssertRefusedAsync(source);
        Assert.Equal(indices, influences.JointIndices);
        Assert.Equal(bytes, influences.Granny2FourWeightBytes);
    }

    /// <summary>Cancellation during resolution or writing cannot create a target directory or mutate the planned source.</summary>
    [Fact]
    public async Task CanceledStaticConversionDoesNotPublish()
    {
        var source = Document(Vector3.UnitZ);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.ThrowsAny<OperationCanceledException>(() => writer.ResolveFidelity(plan, canceled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
            new ModelWriteRequest(plan, Path.Combine(_directory, "canceled.glb")), canceled.Token));
        Assert.False(Directory.Exists(_directory));
        Assert.Same(source, plan.Document);
        Assert.NotNull(source.Nodes[1].Granny2Transform);
    }

    /// <summary>Checks that unsupported source content fails both public completion routes before filesystem staging.</summary>
    /// <param name="source">The complete source that cannot be lowered within the static contract.</param>
    /// <param name="metadataUnsupported">Whether metadata alone establishes refusal before numerical preparation.</param>
    private async Task AssertRefusedAsync(ModelDocument source, bool metadataUnsupported = true)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.Equal(!metadataUnsupported, plan.IsSupported);
        Assert.Same(source, plan.Document);
        if (metadataUnsupported)
        {
            Assert.NotEmpty(plan.Limitations);
        }

        Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
            new ModelWriteRequest(plan, Path.Combine(_directory, "refused.glb")), token));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>
    ///     Builds a triangle with four distinct original joints and inverse binds that make every positive slot
    ///     observable.
    /// </summary>
    /// <param name="normal">The original unnormalized vertex normal.</param>
    /// <param name="jointScale">Optional common raw scale used to expose forward/inverse-transpose differences.</param>
    /// <param name="animated">Whether an ordinary clip accompanies the raw source frames.</param>
    /// <param name="duplicateJoint">Whether the second positive lane repeats the first joint.</param>
    /// <param name="absentComponents">Whether nonidentity stored fields must be ignored by world dispatch.</param>
    /// <param name="compactSkin">Whether an unused skin precedes the used empty-bind joint-local skin.</param>
    /// <param name="metersPerUnit">The explicit source-unit conversion retained independently of pose sampling.</param>
    /// <returns>An immutable native source with explicit units and coordinate basis.</returns>
    private static ModelDocument Document(Vector3 normal, Vector3? jointScale = null, bool animated = false,
        bool duplicateJoint = false, bool absentComponents = false, bool compactSkin = false, double metersPerUnit = 1)
    {
        int[] row = [0, duplicateJoint ? 0 : 1, 2, 3];
        int[] jointIndices = [.. row, .. row, .. row];
        byte[] weights = [128, 64, 32, 31, 128, 64, 32, 31, 128, 64, 32, 31];
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(jointIndices, weights));
        var frame = absentComponents
            ? new SceneGranny2Frame(new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(0, 0, .5f, .75f),
                Matrix4x4.Identity), SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc53)
            : new SceneGranny2Frame(new SceneGrannySrt(Vector3.Zero, Quaternion.Identity,
                    Matrix4x4.CreateScale(jointScale ?? Vector3.One)),
                SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation |
                SceneGranny2TransformComponents.ScaleShear, SceneGranny2Precision.Pc53);
        SceneNode[] nodes =
        [
            new("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                skinIndex: compactSkin ? 1 : 0),
            new("joint 0", frame), new("joint 1", frame), new("joint 2", frame), new("joint 3", frame),
            new("skeleton", Matrix4x4.Identity, [1, 2, 3, 4])
        ];
        Matrix4x4[] binds =
        [
            Matrix4x4.Identity, Matrix4x4.CreateTranslation(.25f, 0, 0),
            Matrix4x4.CreateTranslation(0, .5f, 0), Matrix4x4.CreateTranslation(0, 0, -.75f)
        ];
        SceneSkin[] skins = compactSkin
            ?
            [
                new SceneSkin("unused skin", [1], [Matrix4x4.CreateTranslation(100, 0, 0)], 5),
                new SceneSkin("skin", [1, 2, 3, 4], [], 5) { BindMode = SceneSkinBindMode.JointLocalIdentity }
            ]
            : [new SceneSkin("skin", [1, 2, 3, 4], binds, 5)];
        SceneAnimation[] animations = animated
            ?
            [
                new SceneAnimation("retained ordinary clip", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])],
                    durationSeconds: 1)
            ]
            : [];
        return new ModelDocument("granny2", "static source", [new SceneDefinition("scene", [0, 5])],
            nodes, [new SceneMesh("mesh", [primitive])], animations: animations,
            skins: skins,
            units: new SceneUnits(metersPerUnit, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Evaluates the written joint matrices and weights independently of source arithmetic or writer certificates.</summary>
    /// <param name="position">The decoded GLB vertex.</param>
    /// <param name="joints">Decoded palette indices.</param>
    /// <param name="weights">Decoded destination weights.</param>
    /// <param name="skin">Decoded destination skin.</param>
    /// <returns>The world position accumulated in binary64 before returning a comparison tuple.</returns>
    private static Vector3 ReadPosition(Vector3 position, Vector4 joints, Vector4 weights, Skin skin)
    {
        double x = 0, y = 0, z = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            var joint = (int)joints[lane];
            var map = skin.InverseBindMatrices[joint] * skin.Joints[joint].WorldMatrix;
            x += ((double)position.X * map.M11 + (double)position.Y * map.M21 + (double)position.Z * map.M31 +
                  map.M41) * weights[lane];
            y += ((double)position.X * map.M12 + (double)position.Y * map.M22 + (double)position.Z * map.M32 +
                  map.M42) * weights[lane];
            z += ((double)position.X * map.M13 + (double)position.Y * map.M23 + (double)position.Z * map.M33 +
                  map.M43) * weights[lane];
        }

        return new Vector3((float)x, (float)y, (float)z);
    }

    /// <summary>Transforms a written normal by the inverse transpose of the complete decoded weighted skin map.</summary>
    /// <param name="normal">The decoded local unit normal.</param>
    /// <param name="joints">Decoded palette indices.</param>
    /// <param name="weights">Decoded destination weights.</param>
    /// <param name="skin">Decoded destination skin.</param>
    /// <returns>The normalized destination world direction.</returns>
    private static Vector3 ReadNormal(Vector3 normal, Vector4 joints, Vector4 weights, Skin skin)
    {
        var map = new Matrix4x4();
        for (var lane = 0; lane < 4; lane++)
        {
            var joint = (int)joints[lane];
            map += skin.InverseBindMatrices[joint] * skin.Joints[joint].WorldMatrix * weights[lane];
        }

        Assert.True(Matrix4x4.Invert(map, out var inverse));
        return Vector3.Normalize(Vector3.TransformNormal(normal, Matrix4x4.Transpose(inverse)));
    }

    /// <summary>Measures direction difference without treating the source normal's amplitude as a unit length.</summary>
    /// <param name="left">The original source forward direction.</param>
    /// <param name="right">The decoded target direction.</param>
    /// <returns>The angle in degrees using binary64 dot, cross and length arithmetic.</returns>
    private static double AngleDegrees(Vector3 left, Vector3 right)
    {
        var x = (double)left.Y * right.Z - (double)left.Z * right.Y;
        var y = (double)left.Z * right.X - (double)left.X * right.Z;
        var z = (double)left.X * right.Y - (double)left.Y * right.X;
        var dot = (double)left.X * right.X + (double)left.Y * right.Y + (double)left.Z * right.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * (180 / Math.PI);
    }

    /// <summary>Requires completed numerical evidence for the requested source conversion quantity.</summary>
    /// <param name="report">The actual published fidelity report.</param>
    /// <param name="feature">The source conversion feature.</param>
    /// <param name="limit">The accepted conversion error budget.</param>
    /// <param name="observed">The largest independently read-back error for this fixture.</param>
    private static void AssertBounded(ModelFidelityReport report, string feature, double limit, double observed)
    {
        var row = Assert.Single(report.Rows, row => row.FeatureId == feature);
        Assert.NotNull(row.Bounds);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.Equal(limit, row.Bounds.MaximumError);
        Assert.InRange(observed, 0, row.Bounds.ObservedError!.Value);
        Assert.StartsWith("granny2.static-", row.ReasonCode);
    }
}
