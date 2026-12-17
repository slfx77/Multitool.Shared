// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks the measured saved-pose normal row of the GLB writer and the refinement of generated normal-correction
///     keys by sampled angular deviation, on small Granny 2 fixtures.
/// </summary>
/// <remarks>
///     Expected values come from s14-normals/python/fixtures.py and refinement_unit.py (binary64 models of the writer
///     and reader, Float32 where the file stores values).
/// </remarks>
public sealed class ModelGlbSavedNormalTests : IDisposable
{
    private const string DirectoryPrefix = "mt-saved-normal-";

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), DirectoryPrefix + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this test instance's resolved direct child of the system temporary directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_directory));
        var temporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(DirectoryPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing to remove a directory outside this saved-normal test's ownership.");
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }
    }

    /// <summary>
    ///     A sheared joint under a parent whose Y scale grows from 1 to 1.25 in one LINEAR span: the correction weights
    ///     W = J J^T - I are quadratic in time there, so keys at the span ends alone leave the corrected normal 0.354
    ///     degrees from the source at t = 0.4375. The probe bound at the middle, 0.0123460 rad, asks for 5 pieces;
    ///     after that one pass every probe is within 5.95e-4 rad, under the 8.73e-4 rad allowance.
    /// </summary>
    [Fact]
    public void CorrectionThatBendsInsideASpanGetsOneRefinedTimeSet()
    {
        var token = TestContext.Current.CancellationToken;
        var refinement = new ModelGltfGranny2NormalRefinement(Matrix4x4.Identity, static _ => { },
            static _ => { });

        var (keys, values) = refinement.Refine([0, 1], Sample([0, 1], 1.25f), times => Sample(times, 1.25f),
            seconds => Palettes(seconds, 1.25f), token);

        Assert.Equal(new[] { 0f, .2f, .4f, .6f, .8f, 1f }, keys);
        Assert.Equal(1, refinement.Passes);
        Assert.False(refinement.Exhausted);
        Assert.InRange(refinement.LargestDeviation, 5.94e-4, 5.96e-4);
        var expected = Sample(keys, 1.25f)[0];
        Assert.Equal(expected, values[0]);
    }

    /// <summary>
    ///     The existing correction fixture's parent scale of 65/64 bends its weights by 6.01e-5 rad at most, inside the
    ///     allowance, so its keys stay the span ends and its file is unchanged.
    /// </summary>
    [Fact]
    public void CorrectionWithinTheAllowanceKeepsItsKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var refinement = new ModelGltfGranny2NormalRefinement(Matrix4x4.Identity, static _ => { },
            static _ => { });
        var initial = Sample([0, 1], 65f / 64);

        var (keys, values) = refinement.Refine([0, 1], initial, times => Sample(times, 65f / 64),
            seconds => Palettes(seconds, 65f / 64), token);

        Assert.Equal(new[] { 0f, 1f }, keys);
        Assert.Same(initial, values);
        Assert.Equal(0, refinement.Passes);
        Assert.InRange(refinement.LargestDeviation, 5.9e-5, 6.1e-5);
    }

    /// <summary>
    ///     Through the registry, the bending correction is written with keys at 0, 0.2, ..., 1 and the measured normal
    ///     row is Approximated: 0.01703 degrees at t = 0.1, against 0.354 degrees with the span ends alone. The planned
    ///     feature census holds and the position row is measured as before.
    /// </summary>
    [Fact]
    public async Task RefinedCorrectionIsMeasuredWithinTheLimit()
    {
        var token = TestContext.Current.CancellationToken;
        var (resolved, result, path) = await WriteAsync(CorrectionSource(1.25f), token);

        Assert.Null(result.Reason);
        Assert.NotNull(ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity));
        var row = ModelGlbSavedPoseRows.MeasuredNormal(result.Fidelity);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(ModelGlbSavedNormalFidelity.MeasuredReason, row.ReasonCode);
        Assert.Equal(.1, row.Bounds!.MaximumError);
        Assert.InRange(row.Bounds.ObservedError!.Value, .0169, .0172);
        Assert.Contains("in clip 0 'parent scale' at t = 0.1", row.Description, StringComparison.Ordinal);
        var graph = ModelRoot.Load(path);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0])
            .GetMorphSampler();
        Assert.Equal(AnimationInterpolationMode.LINEAR, sampler.InterpolationMode);
        Assert.Equal(new[] { 0f, .2f, .4f, .6f, .8f, 1f }, sampler.GetLinearKeys().Select(static key => key.Key));
    }

    /// <summary>
    ///     A vertex blended 128/127 between a joint whose parent scales Y to 2 and a still joint: the native forward
    ///     direction and a reader that blends the joints' inverse transposes part by 19.5105 degrees at t = 1, which no
    ///     single-joint correction can cover. The file is published with the normal row Degraded and naming the place,
    ///     the position row stays Approximated, the reason states the miss after any position sentence, and the row
    ///     states 22.689 degrees for a reader that inverts the blended matrix.
    /// </summary>
    [Fact]
    public async Task BlendedJointWithNonUniformScaleGivesADegradedNormalRow()
    {
        var token = TestContext.Current.CancellationToken;
        var (resolved, result, _) = await WriteAsync(BlendSource(), token);

        Assert.NotNull(ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity,
            normalDegraded: true));
        var row = ModelGlbSavedPoseRows.MeasuredNormal(result.Fidelity);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(ModelGlbSavedNormalFidelity.ExceededReason, row.ReasonCode);
        Assert.InRange(row.Bounds!.ObservedError!.Value, 19.510, 19.511);
        Assert.False(row.Bounds.IsWithinLimit);
        Assert.Contains("beyond the limit of 0.1 degrees, in clip 0 'parent scale' at t = 1 s, instance 0",
            row.Description, StringComparison.Ordinal);
        Assert.Contains("vertex 0.", row.Description, StringComparison.Ordinal);
        Assert.Contains("measures 22.68", row.Description, StringComparison.Ordinal);
        Assert.Equal(resolved.Count(ModelFidelityOutcome.Degraded) + 1,
            result.Fidelity.Count(ModelFidelityOutcome.Degraded));
        Assert.NotNull(result.Reason);
        Assert.StartsWith("Saved file normals exceed 0.1 degrees at instance 0, vertex 0, clip 0 'parent scale', " +
                          "t = 1 s: 19.51", result.Reason, StringComparison.Ordinal);
    }

    /// <summary>The planned row states its limit as a target, its reader rule and the planned reason.</summary>
    [Fact]
    public async Task PlannedNormalRowStatesItsRuleAndLimit()
    {
        var token = TestContext.Current.CancellationToken;
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);

        var plan = registry.Plan(BlendSource(), environment, options, token);

        var row = Assert.Single(plan.Fidelity.Rows,
            static candidate => candidate.FeatureId == ModelGlbSavedNormalFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedNormalFidelity.Target, row.Target);
        Assert.Equal(ModelGlbSavedNormalFidelity.PlannedReason, row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(.1, row.Bounds!.MaximumError);
        Assert.Equal(.1, row.Bounds.ObservedError);
        Assert.Contains("inverse transpose of each joint matrix blended by the vertex weights", row.Description,
            StringComparison.Ordinal);
        Assert.Contains("native forward direction arithmetic", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Writes one source through the registry and returns the resolved report, the result and the path.
    /// </summary>
    /// <param name="source">The source document.</param>
    /// <param name="token">Cancels planning and writing.</param>
    /// <returns>The resolved report, the converted result and the written path.</returns>
    private async Task<(ModelFidelityReport Resolved, ModelWriteResult Result, string Path)> WriteAsync(
        ModelDocument source, CancellationToken token)
    {
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var resolved = registry.ResolveFidelity(plan, token);
        var path = Path.Combine(_directory, "normals.glb");
        var result = await registry.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        return (resolved, result, path);
    }

    /// <summary>
    ///     The sheared joint matrix under the parent's Y scale at one time, as a row-vector palette entry.
    /// </summary>
    /// <param name="seconds">The clip time in [0, 1].</param>
    /// <param name="endScale">The parent's Y scale at t = 1.</param>
    /// <returns>Rows (1, 0, 0), (1, s, 0), (0, 0, 1) with s = 1 + (endScale - 1) t.</returns>
    private static Matrix4x4 Joint(float seconds, float endScale)
    {
        return Matrix4x4.Identity with { M21 = 1, M22 = 1 + (endScale - 1) * seconds };
    }

    /// <summary>The exact correction weights of the one corrected node 0 at each time, with O the identity.</summary>
    /// <param name="times">The sampled times.</param>
    /// <param name="endScale">The parent's Y scale at t = 1.</param>
    /// <returns>Nine weights per time.</returns>
    private static Dictionary<int, float[]> Sample(IReadOnlyList<float> times, float endScale)
    {
        var values = new float[times.Count * ModelGltfNormalCorrectionBasis.TargetCount];
        for (var key = 0; key < times.Count; key++)
        {
            var joint = Joint(times[key], endScale);
            ModelGltfNormalCorrectionBasis.Weights(joint, Matrix4x4.Identity, joint)
                .CopyTo(values, key * ModelGltfNormalCorrectionBasis.TargetCount);
        }

        return new Dictionary<int, float[]> { [0] = values };
    }

    /// <summary>The source and destination joint matrices of node 0, equal as in the writer's fixture.</summary>
    /// <param name="seconds">The probe time.</param>
    /// <param name="endScale">The parent's Y scale at t = 1.</param>
    /// <returns>One entry for node 0.</returns>
    private static IReadOnlyDictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)> Palettes(float seconds,
        float endScale)
    {
        var joint = Joint(seconds, endScale);
        return new Dictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)> { [0] = (joint, joint) };
    }

    /// <summary>
    ///     The single-joint shear fixture of <see cref="ModelGlbGranny2NormalCorrectionTests" />, with the parent's Y
    ///     scale growing linearly from 1 to the given value over one second.
    /// </summary>
    /// <param name="endScale">The parent's Y scale at t = 1.</param>
    /// <returns>A native source whose every vertex has one 255 byte on the sheared joint.</returns>
    private static ModelDocument CorrectionSource(float endScale)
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
        var clip = new SceneAnimation("parent scale", [], transformTracks:
            [new SceneTransformTrack(2, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 1, endScale, 1])],
            durationSeconds: 1);
        return new ModelDocument("granny2", "bending normal correction", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("mesh", identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("native joint", frame), new SceneNode("skeleton", identity, [1, 3]),
                new SceneNode("zero-weight joint", identity)
            ], [new SceneMesh("triangle", [primitive])], animations: [clip],
            skins: [new SceneSkin("used", [1, 3], [Matrix4x4.Identity, Matrix4x4.Identity], 2)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>
    ///     Three vertices with normal (c, c, 0), c = sqrt(1/2), blended 128/127 between a native joint under a parent
    ///     whose Y scale goes from 1 to 2 over one second and a still native joint. At rest both joints are identity.
    /// </summary>
    /// <returns>A native source with no single-joint correction: its bytes are not one 255 slot.</returns>
    private static ModelDocument BlendSource()
    {
        var c = MathF.Sqrt(.5f);
        var normal = new Vector3(c, c, 0);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
        ];
        var primitive = new ScenePrimitive("blended triangle", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(
                [0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1], [128, 127, 0, 0, 128, 127, 0, 0, 128, 127, 0, 0]));
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc53);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var clip = new SceneAnimation("parent scale", [], transformTracks:
            [new SceneTransformTrack(4, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 1, 2, 1])],
            durationSeconds: 1);
        return new ModelDocument("granny2", "blended non-uniform scale", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("mesh", identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("scaled joint", frame), new SceneNode("skeleton", identity, [4, 3]),
                new SceneNode("still joint", frame), new SceneNode("scaled parent", identity, [1])
            ], [new SceneMesh("triangle", [primitive])], animations: [clip],
            skins: [new SceneSkin("blend", [1, 3], [Matrix4x4.Identity, Matrix4x4.Identity], 2)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
