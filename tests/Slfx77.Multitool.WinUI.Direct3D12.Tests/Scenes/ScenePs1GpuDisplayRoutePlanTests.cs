// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>What a PS1 GPU route plans, declares and refuses for a Display document, before any native work.</summary>
public sealed class ScenePs1GpuDisplayRoutePlanTests
{
    /// <summary>
    ///     A Display document plans every primitive with no bound stream (the display program reads COLOR_0) and Shared's
    ///     stock submission, on Shared's sRGB target, with no rate, ordering or sky.
    /// </summary>
    [Fact]
    public void ADisplayDocumentPlansWithoutStreamsOnTheSrgbTarget()
    {
        var document = Display(SceneAlphaMode.Mask);
        var plan = ScenePs1GpuRoutePlan.Create(document);

        Assert.Equal(ScenePs1GpuSurfaceKind.Display, plan.Kind);
        var route = Assert.Single(plan.Primitives);
        Assert.Empty(route.Attributes);
        Assert.Equal(NativeSceneBlendSubmission.StockSplit, route.BlendSubmission);
        Assert.Equal(NativeSceneColorDomain.LinearLightSrgb, plan.ColorDomain);
        Assert.Equal(NativeSceneColorDomain.LinearLightSrgb, ScenePs1GpuRoutePlan.ColorDomainOf(document));
        Assert.Null(plan.Ordering);
        Assert.Empty(plan.BlendRates);
        Assert.False(plan.HasSky);
        Assert.Empty(ScenePs1GpuRoutePlan.Bindings(document.Meshes[0].Primitives[0], ScenePs1GpuSurfaceKind.Display));
    }

    /// <summary>An empty plan keeps the packet kind, so a document without programs is planned as before.</summary>
    [Fact]
    public void AnEmptyPlanIsOfThePacketKind()
    {
        var plain = new ScenePrimitive("plain", Vertices(), [0, 1, 2], 0);
        var document = Document([new SceneMaterial("plain", Vector4.One)], [], [new SceneMesh("plain", [plain])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);

        var plan = ScenePs1GpuRoutePlan.Create(document);
        Assert.True(plan.IsEmpty);
        Assert.Equal(ScenePs1GpuSurfaceKind.Packet, plan.Kind);
    }

    /// <summary>
    ///     A Display surface draws once in either pass, with NeversoftMultitool's v6 surface flags: the texture and the
    ///     mask, and no perspective, dither or display-target bit.
    /// </summary>
    [Fact]
    public void ADisplaySurfaceDrawsOnceWithTextureAndMaskFlags()
    {
        var document = Display(SceneAlphaMode.Mask);
        var material = document.Materials[0];
        var program = material.Source!.Ps1Gpu!;
        const uint coverage = ScenePs1GpuConstants.Textured | ScenePs1GpuConstants.Mask;

        Assert.Equal(coverage, ScenePs1GpuConstants.SurfaceFlags(material, program));
        var steps = new ScenePs1GpuDrawStep[ScenePs1GpuDrawStep.MaximumSteps];
        foreach (var inspection in (bool[])[false, true])
        {
            Assert.Equal(1, ScenePs1GpuDrawStep.Plan(material, program, inspection, true, false, steps));
            Assert.Equal(new ScenePs1GpuDrawStep(ScenePs1GpuPipelines.Variant(inspection, true, true, false), coverage),
                steps[0]);
        }

        var untextured = Display(SceneAlphaMode.Opaque, false).Materials[0];
        Assert.Equal(0u, ScenePs1GpuConstants.SurfaceFlags(untextured, untextured.Source!.Ps1Gpu!));
    }

    /// <summary>
    ///     The display family reads position, linear COLOR_0 and base UV from slot 0, as NeversoftMultitool's v6 layout
    ///     does, and its corner family adds the corner's clip position, colour and texel address at slot 3; neither reads
    ///     the packet streams' slots.
    /// </summary>
    [Fact]
    public void TheDisplayLayoutsReadColor0FromSlotZero()
    {
        (string, long, Format, long, long)[] display =
        [
            ("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
            ("COLOR", 0, Format.R32G32B32A32_Float, NativeSceneVertexLayout.ColorOffset, 0),
            ("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0)
        ];
        const int slot = ScenePs1GpuPipelines.CornerSlot;
        (string, long, Format, long, long)[] corner =
        [
            .. display,
            ("TEXCOORD", 5, Format.R32G32B32A32_Float, ScenePs1Corner.ClipPositionOffset, slot),
            ("COLOR", 5, Format.R32G32B32A32_Float, ScenePs1Corner.ColorOffset, slot),
            ("TEXCOORD", 6, Format.R32G32_Float, ScenePs1Corner.TexCoordOffset, slot)
        ];
        Assert.Equal(display, Shape(ScenePs1GpuPipelines.DisplayInputElements));
        Assert.Equal(corner, Shape(ScenePs1GpuPipelines.DisplayCornerInputElements));
    }

    /// <summary>A Display document with a blended material is refused by name.</summary>
    [Fact]
    public void ABlendedDisplaySurfaceIsRefusedByName()
    {
        var refusal = Assert.Throws<NotSupportedException>(() =>
            ScenePs1GpuRoutePlan.Create(Display(SceneAlphaMode.Blend)));

        Assert.Contains("Material 0 (surface) has the alpha mode Blend", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     NeversoftMultitool draws the inspection fill on revision-4 packets only: a Display document refuses it by the
    ///     document's name, and plans with the defaults.
    /// </summary>
    [Fact]
    public void TheInspectionFillIsRefusedForADisplayDocumentByName()
    {
        var document = Display(SceneAlphaMode.Opaque, false);

        var refusal = Assert.Throws<NotSupportedException>(() =>
            ScenePs1GpuRoutePlan.Create(document, null, new ScenePs1GpuRouteOptions { InspectionFill = true }));
        Assert.Contains($"'{document.Name}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("InspectionFill", refusal.Message, StringComparison.Ordinal);
        Assert.False(ScenePs1GpuRoutePlan.Create(document, null, ScenePs1GpuRouteOptions.Default).InspectionFill);
    }

    /// <summary>A corner source may replace every channel of a Display primitive; the corner colour replaces COLOR_0.</summary>
    [Fact]
    public void ACornerSourceMayReplaceEveryChannelOfADisplayPrimitive()
    {
        var document = Display(SceneAlphaMode.Mask);
        const ScenePs1CornerChannels all = ScenePs1CornerChannels.ClipPosition | ScenePs1CornerChannels.Color |
                                           ScenePs1CornerChannels.TexCoord;
        var source = new ScenePs1CornerTestScenes.TestSource([new ScenePs1CornerTarget(0, 0, all)],
            ScenePs1CornerTestScenes.Keep);

        var plan = ScenePs1GpuRoutePlan.Create(document, source, ScenePs1GpuRouteOptions.Default);
        Assert.Same(source, plan.Corners);
        Assert.Equal(all, Assert.Single(plan.CornerTargets).Value);
    }

    /// <summary>
    ///     The v6 sky is not read from the game yet (NeversoftMultitool's revision-6 route has no sky layer), so a
    ///     Display document whose node is presented as sky is refused by the node's name, as a named gap.
    /// </summary>
    [Fact]
    public void ADisplayDocumentWithASkyNodeIsRefusedByName()
    {
        var refusal = Assert.Throws<NotSupportedException>(() =>
            ScenePs1GpuRoutePlan.Create(Display(SceneAlphaMode.Opaque, sky: true)));

        Assert.Contains("PS1 GPU node 0 (node) is presented as sky", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("the v6 sky is not read from the game yet", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A one-triangle Display document: COLOR_0 per corner, no packet stream, a 1x1 image when textured, and one node
    ///     (a sky node when asked).
    /// </summary>
    private static ModelDocument Display(SceneAlphaMode alphaMode, bool textured = true, bool sky = false)
    {
        int? image = textured ? 0 : null;
        var images = textured
            ? new[] { Png(1, 1, static (_, _) => new ScenePaletteEntry(200, 100, 50, 255)) }
            : Array.Empty<byte[]>();
        var presentation = sky ? new SceneNodePresentation(true) : null;
        return Document([Material("surface", ScenePs1GpuProgram.CreateDisplay(Rule), image, alphaMode)], images,
            [new SceneMesh("mesh", [new ScenePrimitive("surface", Vertices(), [0, 1, 2], 0)])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0, presentation: presentation)]);
    }

    /// <summary>One triangle's corners, each with its own linear COLOR_0 and texel address.</summary>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new(Vector3.Zero, Vector3.UnitZ, new Vector4(0.5f, 0.25f, 1f, 1f), Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, new Vector4(0f, 1f, 0.1f, 1f), Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, new Vector4(0.9f, 0.8f, 0f, 1f), Vector2.UnitY)
        ];
    }

    /// <summary>The semantic, index, format, offset and slot of each input element.</summary>
    private static (string, long, Format, long, long)[] Shape(IEnumerable<InputElementDescription> elements)
    {
        return
        [
            .. elements.Select(static element => (element.SemanticName, (long)element.SemanticIndex, element.Format,
                (long)element.AlignedByteOffset, (long)element.Slot))
        ];
    }
}
