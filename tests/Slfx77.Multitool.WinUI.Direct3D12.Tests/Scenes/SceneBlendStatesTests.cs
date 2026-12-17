// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pins the fixed-function blend state of each stock alpha mode, with and without dual-source coverage.</summary>
public sealed class SceneBlendStatesTests
{
    /// <summary>
    ///     Blend attenuates the destination, Additive adds to it and Subtractive reverse-subtracts from its RGB while
    ///     keeping its alpha.
    /// </summary>
    /// <param name="mode">The blended alpha mode.</param>
    /// <param name="dualSource">Whether the shader's second output carries coverage.</param>
    /// <param name="source">The expected RGB source factor.</param>
    /// <param name="destination">The expected RGB destination factor.</param>
    /// <param name="operation">The expected RGB operation.</param>
    /// <param name="sourceAlpha">The expected alpha source factor.</param>
    /// <param name="destinationAlpha">The expected alpha destination factor.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Blend, false, Blend.SourceAlpha, Blend.InverseSourceAlpha, BlendOperation.Add,
        Blend.One, Blend.InverseSourceAlpha)]
    [InlineData(SceneAlphaMode.Blend, true, Blend.Source1Alpha, Blend.InverseSource1Alpha, BlendOperation.Add,
        Blend.Source1Alpha, Blend.InverseSource1Alpha)]
    [InlineData(SceneAlphaMode.Additive, false, Blend.SourceAlpha, Blend.One, BlendOperation.Add,
        Blend.One, Blend.One)]
    [InlineData(SceneAlphaMode.Additive, true, Blend.Source1Alpha, Blend.One, BlendOperation.Add,
        Blend.Source1Alpha, Blend.One)]
    [InlineData(SceneAlphaMode.Subtractive, false, Blend.SourceAlpha, Blend.One, BlendOperation.RevSubtract,
        Blend.Zero, Blend.One)]
    [InlineData(SceneAlphaMode.Subtractive, true, Blend.Source1Alpha, Blend.One, BlendOperation.RevSubtract,
        Blend.Zero, Blend.One)]
    public void BlendedModesUseTheirProfile(SceneAlphaMode mode, bool dualSource, Blend source, Blend destination,
        BlendOperation operation, Blend sourceAlpha, Blend destinationAlpha)
    {
        var description = SceneBlendStates.Create(mode, dualSource);
        var target = description.RenderTarget[0];

        Assert.True(target.BlendEnable);
        Assert.Equal(source, target.SourceBlend);
        Assert.Equal(destination, target.DestinationBlend);
        Assert.Equal(operation, target.BlendOperation);
        Assert.Equal(sourceAlpha, target.SourceBlendAlpha);
        Assert.Equal(destinationAlpha, target.DestinationBlendAlpha);
        Assert.Equal(BlendOperation.Add, target.BlendOperationAlpha);
        Assert.Equal(ColorWriteEnable.All, target.RenderTargetWriteMask);
        Assert.False(description.AlphaToCoverageEnable);
        Assert.False(description.IndependentBlendEnable);
    }

    /// <summary>Opaque and Mask write the source unblended into every channel.</summary>
    /// <param name="mode">The depth-writing alpha mode.</param>
    /// <param name="dualSource">Whether the shader's second output carries coverage.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, false)]
    [InlineData(SceneAlphaMode.Opaque, true)]
    [InlineData(SceneAlphaMode.Mask, false)]
    [InlineData(SceneAlphaMode.Mask, true)]
    public void DepthWritingModesDisableBlending(SceneAlphaMode mode, bool dualSource)
    {
        var description = SceneBlendStates.Create(mode, dualSource);

        Assert.False(description.RenderTarget[0].BlendEnable);
        Assert.Equal(ColorWriteEnable.All, description.RenderTarget[0].RenderTargetWriteMask);
        Assert.False(description.AlphaToCoverageEnable);
        Assert.False(description.IndependentBlendEnable);
    }
}
