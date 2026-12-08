// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Checks the production route factories before native initialization.</summary>
internal static class WorldViewerProbePaletteLens
{
    /// <summary>Checks scene and capture bindings, legacy routes and environments without a depth scale.</summary>
    internal static void Check(WorldViewerProbeTrace trace)
    {
        const string id = "probe.lens";
        var entries = Enumerable.Range(0, 256)
            .Select(static i => new ScenePaletteEntry((byte)i, (byte)i, (byte)i, 255)).ToArray();
        var png = ScenePaletteIndexImage.EncodePng(1, 1, [1], entries);
        var image = ScenePaletteIndexImage.Decode(png);
        var palette = new ScenePalette("gray", ScenePaletteEncoding.Rgb8, "probe", null, entries,
            new ScenePaletteRule("probe.rgb8", SceneValueProvenance.Authored));
        var scale = new ScenePaletteLightDepthScale(1, 32, 0, 8, 0, 8, 0, 6, .25f, 0, 0,
            Vector3.UnitY, "probe.scale");
        ScenePaletteLightEnvironment Environment(ScenePaletteLightDepthScale? value) =>
            new(id, Matrix4x4.Identity, [new ScenePaletteLightState("default")],
                palettes: [new ScenePaletteLightPalette("gray", palette)], images: [image], depthScale: value);
        var scaled = Environment(scale);
        var flat = Environment(null);
        var program = new ScenePaletteLightProgram(new SceneMaterialRule("probe.material", SceneValueProvenance.Authored),
            id, image.PngSha256, new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], rawFrom: 0),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"));
        var material = ScenePaletteLightMaterials.Create("indexed", new SceneTextureBinding(0, 0), program);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var model = new ModelDocument("fixture", "lens", [new SceneDefinition("main", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("p", vertices, [0, 1, 2], 0)])],
            [material], [new SceneImage("index", png)], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
        var first = new FixedLens(.25f);
        var second = new FixedLens(.75f);
        var factory = ScenePaletteLightRouteFactory.CreateForScenes(_ => scaled);
        using var firstRoute = factory(World(first), model);
        using var secondRoute = factory(World(second), model);
        using var capture = ScenePaletteLightRouteFactory.ForDocument(model, _ => scaled, first)();
        using var ordinary = ScenePaletteLightRouteFactory.Create(_ => scaled)(model);
        using var legacyCapture = ScenePaletteLightRouteFactory.ForDocument(model, _ => scaled)();
        using var unscaled = ScenePaletteLightRouteFactory.ForDocument(model, _ => flat, second)();
        trace.Check("scene-palette-lens-factories-preserve-scene-and-capture-controls",
            Evaluate(secondRoute) == second.State && Evaluate(firstRoute) == first.State &&
            Evaluate(capture) == first.State && first.Calls == 2 && second.Calls == 1);
        trace.Check("scene-palette-lens-legacy-and-unscaled-routes-use-zero-state",
            Evaluate(ordinary) == default && Evaluate(legacyCapture) == default && Evaluate(unscaled) == default &&
            second.Calls == 1);
    }

    private static ScenePaletteLightLensState Evaluate(INativeSceneDrawRoute route) =>
        ((ScenePaletteLightRoute)route).EvaluateLens(Vector3.Zero, Vector3.UnitZ, true);

    private static WorldSceneDocument World(FixedLens control) =>
        new(new MapCoordinateSpace("world", null, "units"), Vector3.UnitY, SceneUnits.Unknown,
            new Bounds3(-Vector3.One, Vector3.One)) { PaletteLightLens = control };

    private sealed class FixedLens(float fade) : IScenePaletteLightLensControl
    {
        internal ScenePaletteLightLensState State { get; } = new(fade, Vector3.UnitX, fade);

        internal int Calls { get; private set; }

        public ScenePaletteLightLensState Evaluate(in ScenePaletteLightLensFrame frame)
        {
            Calls++;
            return State;
        }
    }
}
