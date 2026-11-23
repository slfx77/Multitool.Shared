using Vortice.Direct3D12;
using Vortice.DXGI;
using Feature = Vortice.Direct3D12.Feature;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits a common scene color/depth sample count from the actual graphics adapter's capabilities.</summary>
internal static class SceneMultisampling
{
    /// <summary>
    ///     Selects four samples only when the declared color format supports rendering, blending, resolve and matching
    ///     depth.
    /// </summary>
    /// <param name="device">Borrowed initialized device queried on its owning thread.</param>
    /// <param name="preferred">Four for multisampling when supported, or one for the existing direct-target path.</param>
    /// <param name="requireSampleLoad">Also requires typed multisample shader reads for the opaque transmission snapshot.</param>
    /// <param name="colorDomain">The immutable color format used by views, blending and resolve.</param>
    /// <param name="depthFormat">Exact depth storage shared by the bound view and pipeline.</param>
    /// <param name="displayBlends">Also admits the paired UNORM blend view at the same sample count.</param>
    /// <returns>Four at quality zero when every required capability is present; otherwise one.</returns>
    /// <remarks>
    ///     Only reported capability absence selects one sample. Device/query failures propagate; allocation
    ///     failures are handled by the target owner and never silently select a different rendering path.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The preference is neither one nor four.</exception>
    /// <exception cref="InvalidOperationException">The device is unavailable or the call occurs on another thread.</exception>
    internal static uint SelectSampleCount(Direct3D12Device device, uint preferred = 4, bool requireSampleLoad = false,
        NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float, bool displayBlends = false)
    {
        ArgumentNullException.ThrowIfNull(device);
        device.VerifyAccess();
        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("Scene sample admission requires an initialized device.");
        }

        if (preferred is not (1 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(preferred), "Scene targets support one or four samples.");
        }

        var colorFormat = NativeSceneColorPolicy.TargetFormat(colorDomain);
        if (displayBlends && (colorDomain != NativeSceneColorDomain.LinearLightSrgb ||
                              !SupportsFormat(device.Device, colorFormat,
                                  FormatSupport1.Texture2D | FormatSupport1.RenderTarget | FormatSupport1.Blendable)))
        {
            throw new NotSupportedException("Stock display blending requires both sRGB and UNORM render/blend views.");
        }

        if ((colorDomain == NativeSceneColorDomain.DisplaySrgbOpaque || displayBlends) &&
            !SupportsFormat(device.Device, Format.B8G8R8A8_UNorm,
                FormatSupport1.Texture2D | FormatSupport1.RenderTarget | FormatSupport1.Blendable))
        {
            throw new NotSupportedException("The adapter does not support display-space UNORM rendering and blending.");
        }

        var depthTargetFormat = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        const FormatSupport1 depthRequired = FormatSupport1.Texture2D | FormatSupport1.DepthStencil;
        if (!SupportsFormat(device.Device, depthTargetFormat, depthRequired))
        {
            throw new NotSupportedException(
                $"The adapter does not support the declared depth format {depthTargetFormat}.");
        }

        if (preferred == 1)
        {
            return 1;
        }

        var colorRequired = FormatSupport1.Texture2D | FormatSupport1.RenderTarget |
                            FormatSupport1.Blendable | FormatSupport1.MultisampleRendertarget |
                            FormatSupport1.MultisampleResolve;
        if (requireSampleLoad)
        {
            colorRequired |= FormatSupport1.MultisampleLoad | FormatSupport1.ShaderLoad;
        }

        var displaySupported = !displayBlends ||
                               (SupportsFormat(device.Device, Format.B8G8R8A8_UNorm, FormatSupport1.Texture2D |
                                    FormatSupport1.RenderTarget | FormatSupport1.Blendable |
                                    FormatSupport1.MultisampleRendertarget) &&
                                SupportsSamples(device.Device, Format.B8G8R8A8_UNorm, preferred));
        return displaySupported && SupportsFormat(device.Device, colorFormat, colorRequired) &&
               SupportsSamples(device.Device, colorFormat, preferred) &&
               SupportsSamples(device.Device, depthTargetFormat, preferred)
            ? preferred
            : 1;
    }

    /// <summary>Queries required typed-format operations without turning native query failures into capability absence.</summary>
    /// <param name="device">Borrowed native adapter device.</param>
    /// <param name="format">The exact typed view or resolve format.</param>
    /// <param name="required">All format operations required by scene rendering.</param>
    /// <returns>Whether the driver reports every requested operation.</returns>
    private static bool SupportsFormat(ID3D12Device device, Format format, FormatSupport1 required)
    {
        var support = new FeatureDataFormatSupport { Format = format };
        if (!device.CheckFeatureSupport(Feature.FormatSupport, ref support))
        {
            device.DeviceRemovedReason.CheckError();
            throw new InvalidOperationException($"The scene format-support query failed for {format}.");
        }

        return (support.Support1 & required) == required;
    }

    /// <summary>Queries whether standard quality zero exists for the exact format and sample count.</summary>
    /// <param name="device">Borrowed native adapter device.</param>
    /// <param name="format">The color or depth format shared by its resource and pipeline view.</param>
    /// <param name="sampleCount">The requested multisample count.</param>
    /// <returns>Whether at least one quality level is reported.</returns>
    private static bool SupportsSamples(ID3D12Device device, Format format, uint sampleCount)
    {
        var support = new FeatureDataMultisampleQualityLevels { Format = format, SampleCount = sampleCount };
        if (!device.CheckFeatureSupport(Feature.MultisampleQualityLevels, ref support))
        {
            device.DeviceRemovedReason.CheckError();
            throw new InvalidOperationException(
                $"The scene multisample-quality query failed for {format} at {sampleCount} samples.");
        }

        return support.NumQualityLevels > 0;
    }
}
