// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One destination and its source, camera and sampling policy for headless batch rendering.</summary>
/// <param name="OutputPath">The caller's planned PNG or GIF destination.</param>
/// <param name="Acquire">Creates a fresh owned scene input each time a frame is requested.</param>
/// <param name="RequestAt">Builds a capture request. An animation receives relative clip time in seconds.</param>
/// <param name="Animation">The GIF timing plan. Null requests a single PNG at sample time zero.</param>
/// <param name="Overwrite">Whether to replace an existing file after producing a complete image.</param>
public sealed record NativeSceneRenderJob(string OutputPath, Func<CancellationToken, Task<NativeSceneInput>> Acquire,
    Func<double, NativeSceneCaptureRequest> RequestAt, GifClipTiming? Animation = null, bool Overwrite = false);
