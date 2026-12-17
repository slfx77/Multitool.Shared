// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Reads actual GLB normal morphs and compares their completed skin transport with literal native shear results.</summary>
public sealed class ModelGlbGranny2NormalCorrectionTests : IDisposable
{
    private static readonly int[] ExpectedJointNodes = [1, 3];

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "mt-granny2-normal-" + Guid.NewGuid().ToString("N"));

    /// <summary>Deletes only this fixture's validated temporary output directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Cleanup validates the exact owned temporary boundary before recursive deletion.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
                       .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                   Path.DirectorySeparatorChar;
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-granny2-normal-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Normal correction cleanup left its owned temporary directory.");
        }

        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }
    }

    /// <summary>
    ///     Static native forward normals survive shear, compacted skin identity and an optional exact output basis
    ///     change.
    /// </summary>
    /// <param name="compactSkin">Whether the used source skin follows an unused palette.</param>
    /// <param name="zUp">Whether output requires the exact (x,z,-y) coordinate rotation.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task StaticShearReadsBackCorrectedNormals(bool compactSkin, bool zUp)
    {
        return VerifyAsync(compactSkin, zUp, false, TestContext.Current.CancellationToken);
    }

    /// <summary>A changing parent scale retains a complete clip whose decoded morph normals agree at independent times.</summary>
    [Fact]
    public Task AnimatedParentScaleReadsBackCorrectedNormals()
    {
        return VerifyAsync(false, false, true, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Publishes the product writer result and checks source immutability, literal geometry and completed direction
    ///     bounds.
    /// </summary>
    /// <param name="compactSkin">Whether source skin ordinal differs from the emitted skin ordinal.</param>
    /// <param name="zUp">Whether the source uses a Z-up coordinate system.</param>
    /// <param name="animated">Whether an ordinary parent scale changes the native skin palette.</param>
    /// <param name="token">Cancellation for preparation and publication.</param>
    private async Task VerifyAsync(bool compactSkin, bool zUp, bool animated, CancellationToken token)
    {
        var source = Source(compactSkin, zUp, animated);
        var original = source.Meshes[0].Primitives[0];
        var vertices = original.Vertices.ToArray();
        var indices = original.Indices.ToArray();
        var slots = original.SkinInfluences!.JointIndices.ToArray();
        var bytes = original.SkinInfluences.Granny2FourWeightBytes!.ToArray();
        var nodes = source.Nodes.ToArray();
        var skins = source.Skins.ToArray();
        var originalFrame = source.Nodes[1].Granny2Transform;
        var scaleValues = animated ? source.Animations[0].TransformTracks[0].Values.ToArray() : [];
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(_directory, "corrected.glb")),
            token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);

        var graph = ModelRoot.Load(result.OutputPath);
        var node = graph.LogicalNodes[0];
        var primitive = Assert.Single(node.Mesh.Primitives);
        var skin = Assert.Single(graph.LogicalSkins);
        Assert.Same(skin, node.Skin);
        Assert.Equal(0, skin.LogicalIndex);
        Assert.Equal(ExpectedJointNodes, skin.Joints.Select(static joint => joint.LogicalIndex));
        Assert.Equal(new[] { Matrix4x4.Identity, Matrix4x4.Identity }, skin.InverseBindMatrices);
        Assert.Equal(new uint[] { 0, 1, 2 }, primitive.GetIndices());
        Assert.Equal(vertices.Select(static vertex => vertex.Position),
            primitive.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(vertices.Select(static vertex => vertex.TexCoord),
            primitive.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        Assert.Equal(vertices.Select(static vertex => vertex.Color),
            primitive.GetVertexAccessor("COLOR_0").AsVector4Array());
        Assert.Equal(9, primitive.MorphTargetsCount);
        Assert.Equal(9, node.MorphWeights.Count);
        for (var target = 0; target < 9; target++)
        {
            var accessors = primitive.GetMorphTargetAccessors(target);
            Assert.All(accessors["POSITION"].AsVector3Array(), static value => Assert.Equal(Vector3.Zero, value));
            Assert.DoesNotContain("TANGENT", accessors.Keys);
            var expectedDelta = Vector3.Zero;
            expectedDelta[target % 3] = target / 3 == 1 ? 1 : 0;
            foreach (var delta in accessors["NORMAL"].AsVector3Array())
            {
                Assert.Equal(expectedDelta, delta);
            }
        }

        Animation? animation = null;
        if (animated)
        {
            animation = Assert.Single(graph.LogicalAnimations);
            Assert.Equal("parent scale", animation.Name);
            var sampler = animation.FindMorphChannel(node).GetMorphSampler();
            Assert.Equal(AnimationInterpolationMode.LINEAR, sampler.InterpolationMode);
            foreach (var key in sampler.GetLinearKeys())
            {
                Assert.Equal(9, key.Value.Length);
            }
        }
        else
        {
            Assert.Empty(graph.LogicalAnimations);
        }

        double maximumNormal = 0, maximumPosition = 0;
        foreach (var seconds in animated ? new[] { 0f, .125f, .3f, .75f, 1f } : new[] { 0f })
        {
            var scale = animated ? 1 + seconds / 64 : 1;
            var expectedNormal = ConvertBasis(new Vector3(1, scale, 0), zUp);
            var morph = animation is null
                ? node.MorphWeights.ToArray()
                : animation.FindMorphChannel(node).GetMorphSampler().CreateCurveSampler().GetPoint(seconds);
            for (var vertex = 0; vertex < vertices.Length; vertex++)
            {
                var joints = primitive.GetVertexAccessor("JOINTS_0").AsVector4Array()[vertex];
                var weights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[vertex];
                Assert.Equal(new Vector4(1, 0, 1, 0), joints);
                Assert.Equal(new Vector4(0, 1, 0, 0), weights);
                var palette = ReadPalette(skin, joints, weights, animation, seconds);
                var baseNormal = primitive.GetVertexAccessor("NORMAL").AsVector3Array()[vertex];
                Assert.Equal(Vector3.UnitY, baseNormal);
                var localNormal = baseNormal;
                for (var target = 0; target < morph.Length; target++)
                {
                    localNormal += primitive.GetMorphTargetAccessors(target)["NORMAL"].AsVector3Array()[vertex] *
                                   morph[target];
                }

                Assert.True(Matrix4x4.Invert(palette, out var inverse));
                var normalMap = Matrix4x4.Transpose(inverse);
                var oldNormal = Vector3.TransformNormal(baseNormal, normalMap);
                Assert.True(Angle(expectedNormal, oldNormal) > .1,
                    "This fixture must reject the uncorrected inverse-transpose path.");
                var actualNormal = Vector3.TransformNormal(localNormal, normalMap);
                maximumNormal = Math.Max(maximumNormal, Angle(expectedNormal, actualNormal));
                var position = vertices[vertex].Position;
                var expectedPosition =
                    ConvertBasis(new Vector3(position.X + position.Y, position.Y * scale, position.Z), zUp);
                maximumPosition = Math.Max(maximumPosition,
                    Vector3.Distance(expectedPosition, Vector3.Transform(position, palette)));
            }
        }

        Assert.InRange(maximumNormal, 0, .1);
        Assert.InRange(maximumPosition, 0, .0005);
        var normalRow = Assert.Single(result.Fidelity.Rows,
            static row => row.FeatureId == "transform/granny2-static-normal");
        Assert.NotNull(normalRow.Bounds);
        Assert.True(normalRow.Bounds.IsWithinLimit);
        Assert.Equal(.1, normalRow.Bounds.MaximumError);
        // Clip normals have no proven row any more: the decoded morph normals above stay within 0.1 degrees, and the
        // clip's positions are measured in the saved file by the saved-pose row.
        Assert.DoesNotContain(result.Fidelity.Rows, static row => row.FeatureId.StartsWith(
            "transform/granny2-animated-", StringComparison.Ordinal));
        if (animated)
        {
            var row = Assert.Single(result.Fidelity.Rows,
                static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
            Assert.Equal(ModelGlbSavedPoseFidelity.MeasuredReason, row.ReasonCode);
            Assert.True(row.Bounds!.IsWithinLimit);
            Assert.Equal(.0005, row.Bounds.MaximumError);
        }
        else
        {
            Assert.DoesNotContain(result.Fidelity.Rows,
                static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
            Assert.InRange(maximumNormal, 0, normalRow.Bounds.ObservedError!.Value);
        }

        Assert.Equal(vertices, original.Vertices);
        Assert.Equal(indices, original.Indices);
        Assert.Equal(slots, original.SkinInfluences.JointIndices);
        Assert.Equal(bytes, original.SkinInfluences.Granny2FourWeightBytes);
        Assert.Equal(nodes, source.Nodes);
        Assert.Equal(skins, source.Skins);
        Assert.Equal(originalFrame, source.Nodes[1].Granny2Transform);
        Assert.Empty(original.MorphTargets);
        Assert.Null(source.Nodes[0].MorphWeights);
        if (animated)
        {
            Assert.Equal(new float[] { 0, 1 }, source.Animations[0].TransformTracks[0].Times);
            Assert.Equal(scaleValues, source.Animations[0].TransformTracks[0].Values);
            Assert.Empty(source.Animations[0].MorphTracks);
        }
    }

    /// <summary>Builds a literal shear with one positive byte slot and distinct retained zero-slot palette identities.</summary>
    /// <param name="compactSkin">Whether a second source palette is the only drawn skin.</param>
    /// <param name="zUp">Whether source Y rotates to destination negative Z.</param>
    /// <param name="animated">Whether parent Y scale varies linearly from one to 65/64.</param>
    /// <returns>The immutable native source; expected normals are (1,scale,0), without a production evaluator oracle.</returns>
    private static ModelDocument Source(bool compactSkin, bool zUp, bool animated)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitY, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitY, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitY, Vector4.One, Vector2.UnitY)
        ];
        var primitive = new ScenePrimitive("sheared triangle", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(
                [1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0], [0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0]));
        var frame = new SceneGranny2Frame(new SceneGrannySrt(Vector3.Zero, Quaternion.Identity,
                Matrix4x4.Identity with { M21 = 1 }), SceneGranny2TransformComponents.ScaleShear,
            SceneGranny2Precision.Pc53);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var used = new SceneSkin("used", [1, 3], [Matrix4x4.Identity, Matrix4x4.Identity], 2);
        SceneSkin[] skins = compactSkin ? [new SceneSkin("unused", [3], [Matrix4x4.Identity], 2), used] : [used];
        SceneAnimation[] clips = animated
            ?
            [
                new SceneAnimation("parent scale", [], transformTracks:
                    [new SceneTransformTrack(2, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 1, 65f / 64, 1])],
                    durationSeconds: 1)
            ]
            : [];
        return new ModelDocument("granny2", "native normal correction", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("mesh", identity, meshIndex: 0, skinIndex: compactSkin ? 1 : 0),
                new SceneNode("native joint", frame), new SceneNode("skeleton", identity, [1, 3]),
                new SceneNode("zero-weight joint", identity)
            ], [new SceneMesh("triangle", [primitive])], animations: clips,
            skins: skins, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(zUp ? Vector3.UnitZ : Vector3.UnitY, zUp ? Vector3.UnitY : -Vector3.UnitZ,
                SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Applies the independently specified exact cardinal output conversion.</summary>
    /// <param name="value">Native document-space point or direction.</param>
    /// <param name="zUp">Whether to rotate the source axes.</param>
    /// <returns>The literal target-space tuple.</returns>
    private static Vector3 ConvertBasis(Vector3 value, bool zUp)
    {
        return zUp ? new Vector3(value.X, value.Z, -value.Y) : value;
    }

    /// <summary>Composes decoded bind/joint matrices and all four decoded weight slots independently of writer preparation.</summary>
    /// <param name="skin">Actual saved skin.</param>
    /// <param name="joints">Saved ordered palette indices.</param>
    /// <param name="weights">Saved complete weights.</param>
    /// <param name="animation">Saved clip, or null for rest.</param>
    /// <param name="seconds">Independent replay time.</param>
    /// <returns>The complete written skin map.</returns>
    private static Matrix4x4 ReadPalette(Skin skin, Vector4 joints, Vector4 weights, Animation? animation,
        float seconds)
    {
        var result = new Matrix4x4();
        for (var slot = 0; slot < 4; slot++)
        {
            var joint = (int)joints[slot];
            var world = animation is null
                ? skin.Joints[joint].WorldMatrix
                : skin.Joints[joint].GetWorldMatrix(animation, seconds);
            result += skin.InverseBindMatrices[joint] * world * weights[slot];
        }

        return result;
    }

    /// <summary>Measures angular difference with binary64 cross and dot arithmetic without assuming unit input amplitudes.</summary>
    /// <param name="expected">Literal native forward direction.</param>
    /// <param name="actual">Decoded morph/skin direction.</param>
    /// <returns>Angular error in degrees.</returns>
    private static double Angle(Vector3 expected, Vector3 actual)
    {
        var x = (double)expected.Y * actual.Z - (double)expected.Z * actual.Y;
        var y = (double)expected.Z * actual.X - (double)expected.X * actual.Z;
        var z = (double)expected.X * actual.Y - (double)expected.Y * actual.X;
        var dot = (double)expected.X * actual.X + (double)expected.Y * actual.Y + (double)expected.Z * actual.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
    }
}
