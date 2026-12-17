// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The color capture and the whole-frame inspection image of the same frame, from one retired attempt.</summary>
/// <param name="Color">
///     The image and report of the color frame, rendered and read back by the same commands as
///     <see cref="NativeSceneCapture.CaptureWithReportAsync" /> for the same request, before the inspection pass records.
/// </param>
/// <param name="Inspection">The inspection image of the same frame, with the color image's width and height.</param>
/// <remarks>No native resource or source lifetime is retained. A failed or canceled attempt returns neither value.</remarks>
public sealed record NativeSceneInspectionCaptureResult(
    NativeSceneCaptureResult Color,
    NativeSceneInspectionImage Inspection);
