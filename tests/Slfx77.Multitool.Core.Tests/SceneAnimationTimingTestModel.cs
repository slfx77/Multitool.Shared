// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Builds a small structurally valid source with independently clocked channels and exact event metadata.</summary>
internal static class SceneAnimationTimingTestModel
{
    /// <summary>Creates three exact targets without requiring an exporter or a sampler to interpret their source clocks.</summary>
    /// <param name="events">Optional replacement event sequence for collection admission checks.</param>
    /// <returns>An immutable model whose clip and track clocks differ deliberately.</returns>
    internal static ModelDocument Create(IEnumerable<SceneAnimationEvent>? events = null)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var mesh = new SceneMesh("morph", [
            new ScenePrimitive("triangle", vertices, [0, 1, 2],
                morphTargets: [new SceneMorphTarget("target", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])])
        ]);
        var morph = new SceneMorphTrack(0, 1, [0, 1], [0, 1],
            clock: new SceneAnimationClock(2, -.5f, -1, 2, SceneAnimationCycle.Clamp));
        var transform = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3],
            clock: new SceneAnimationClock(.25f, .125f, -2, 3, SceneAnimationCycle.Loop));
        var matrix = new SceneMatrixTrack(2, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(4, 0, 0)],
            SceneMatrixInterpolation.LinearClamped,
            clock: new SceneAnimationClock(3, .75f, -.5f, 4, SceneAnimationCycle.Reverse));
        var clip = new SceneAnimation("unchanged\r\nclip", [morph], "{\"original\":true}", [transform], [matrix], 4,
            clock: new SceneAnimationClock(.5f, 1.25f, -3, 4, SceneAnimationCycle.Reverse),
            timing: new SceneAnimationTiming(30000d / 1001, 1001d / 30, "milliseconds/frame",
                SceneValueProvenance.ReverseEngineered, " source rate retained\r\nwithout resampling "),
            events: events ??
            [
                new SceneAnimationEvent(2, "step\r\n"), new SceneAnimationEvent(-.5f, "start"),
                new SceneAnimationEvent(2, "step\r\n"), new SceneAnimationEvent(-0f, ""),
                new SceneAnimationEvent(1, "A\uD800B")
            ]);
        return new ModelDocument("timing.fixture", "original", [new SceneDefinition("scene", [0, 1, 2])],
        [
            new SceneNode("morph", Matrix4x4.Identity, meshIndex: 0),
            new SceneNode("components", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)),
            new SceneNode("matrix", Matrix4x4.Identity)
        ], [mesh], animations: [clip]);
    }
}
