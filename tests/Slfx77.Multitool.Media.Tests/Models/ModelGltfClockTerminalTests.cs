// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks exact terminal clock mapping and the permanent hold after an outer clock clamps.</summary>
public sealed class ModelGltfClockTerminalTests
{
    /// <summary>A terminal inner wrap must become the held source pose, including in the published GLB.</summary>
    /// <param name="interpolation">The ordinary channel's interpolation.</param>
    /// <param name="cycle">Whether the inner clock wraps or holds its endpoint.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear, SceneAnimationCycle.Loop)]
    [InlineData(SceneInterpolation.Step, SceneAnimationCycle.Loop)]
    [InlineData(SceneInterpolation.Linear, SceneAnimationCycle.Clamp)]
    [InlineData(SceneInterpolation.Step, SceneAnimationCycle.Clamp)]
    public async Task OuterClampRetainsExactTerminalPose(SceneInterpolation interpolation, SceneAnimationCycle cycle)
    {
        var token = TestContext.Current.CancellationToken;
        var outer = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, 0, 0, 1, cycle);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 0.5f, 1],
            [0, 0, 0, 0.5f, 0, 0, 1, 0, 0], interpolation, inner);
        var clip = new SceneAnimation("terminal", [], transformTracks: [track], clock: outer);
        var source = Document(clip);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        if (cycle == SceneAnimationCycle.Loop)
        {
            Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.clock-identity");
        }

        var directory = Directory.CreateTempSubdirectory("multitool-terminal-clock-").FullName;
        try
        {
            var path = Path.Combine(directory, "terminal.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            var graph = ModelRoot.Load(path);
            var animation = Assert.Single(graph.LogicalAnimations);
            var sampler = animation.FindTranslationChannel(graph.LogicalNodes[0])!.GetTranslationSampler()
                .CreateCurveSampler();
            foreach (var time in new[] { 0.25f, 0.75f, 1f, 1.25f, 10f })
            {
                var mapped = inner.Map(outer.Map(time));
                var expected = mapped;
                if (interpolation == SceneInterpolation.Step && mapped < 1)
                {
                    expected = mapped < 0.5f ? 0 : 0.5f;
                }

                Assert.Equal(expected, sampler.GetPoint(time).X, 5);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Builds a minimal triangle in the writer's declared identity coordinate system.</summary>
    /// <param name="clip">The clocked translation under test.</param>
    /// <returns>An independently owned document suitable for writer admission.</returns>
    private static ModelDocument Document(SceneAnimation clip)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("synthetic", "terminal clock", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])],
            [], [], [], [clip], units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
