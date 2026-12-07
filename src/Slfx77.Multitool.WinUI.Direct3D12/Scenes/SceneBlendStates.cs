// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Describes the fixed-function blend state of each stock scene alpha mode.</summary>
internal static class SceneBlendStates
{
    /// <summary>
    ///     Preserves standard transparency and the nonpremultiplied additive and subtractive effect profiles with explicit
    ///     color and alpha factors.
    /// </summary>
    /// <param name="alphaMode">Validated source material alpha behavior.</param>
    /// <param name="dualSourceCoverage">Uses the scene shader's independent coverage output, preserving snapshot alpha.</param>
    /// <returns>
    ///     One target. Blend attenuates the destination. Additive keeps the destination in RGB and alpha and adds the
    ///     source. Subtractive takes the weighted source from destination RGB and keeps destination alpha.
    /// </returns>
    /// <remarks>
    ///     Opaque and Mask disable blending. Subtractive uses reverse subtraction, so the result is destination minus
    ///     source times source alpha. The UNORM target clamps it at zero.
    /// </remarks>
    internal static BlendDescription Create(SceneAlphaMode alphaMode, bool dualSourceCoverage = false)
    {
        var subtractive = alphaMode == SceneAlphaMode.Subtractive;
        var unitDestination = alphaMode is SceneAlphaMode.Additive or SceneAlphaMode.Subtractive;
        var result = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        result.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = alphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive,
            SourceBlend = dualSourceCoverage ? Blend.Source1Alpha : Blend.SourceAlpha,
            DestinationBlend = unitDestination ? Blend.One :
                dualSourceCoverage ? Blend.InverseSource1Alpha : Blend.InverseSourceAlpha,
            BlendOperation = subtractive ? BlendOperation.RevSubtract : BlendOperation.Add,
            SourceBlendAlpha = subtractive ? Blend.Zero :
                dualSourceCoverage ? Blend.Source1Alpha : Blend.One,
            DestinationBlendAlpha = unitDestination ? Blend.One :
                dualSourceCoverage ? Blend.InverseSource1Alpha : Blend.InverseSourceAlpha,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
        return result;
    }
}
