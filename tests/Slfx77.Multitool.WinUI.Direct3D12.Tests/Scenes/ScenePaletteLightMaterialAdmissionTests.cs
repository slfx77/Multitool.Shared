// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>The programmed material passes Shared's native admission unchanged; the program adds no summary issue.</summary>
public sealed class ScenePaletteLightMaterialAdmissionTests
{
    /// <summary>The factory's Opaque and Mask materials are admitted.</summary>
    /// <param name="keyed">Whether a transparent index is keyed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FactoryMaterialsAreAdmitted(bool keyed)
    {
        var (png, _, digest) = Png(2, 2, static (_, _) => 0);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift",
            transparentIndex: keyed ? 0 : null);
        var document = Document([ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program)],
            [png], [Quad(0)]);
        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
    }

    /// <summary>Near miss: the same source with its render state undeclared has inexact alpha and is refused.</summary>
    [Fact]
    public void UndeclaredRenderStateIsRefused()
    {
        var (png, _, digest) = Png(2, 2, static (_, _) => 0);
        var admitted = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0),
            Constant(digest, ScenePaletteLightValue.Zero));
        var undeclared = SceneMaterial.FromSource("lit", admitted.Source!);
        var document = Document([undeclared], [png], [Quad(0)]);
        Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));
        Assert.NotNull(undeclared.Source?.PaletteLight);
        Assert.Equal(new Vector4(1), admitted.BaseColor);
    }
}
