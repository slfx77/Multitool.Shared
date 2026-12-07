// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>How long one scene adoption took, from the host's request to the scene's first presented frame.</summary>
/// <param name="RequestIdentity">The view's identity for the request, as the view snapshot's RequestIdentity reports it.</param>
/// <param name="Ordinal">
///     The 1-based order of this view's completed adoptions; it counts this view's adoptions only. The compiled
///     shaders are kept for the whole process and the pipelines for the window's device, both shared by every view, so
///     ordinal 1 is cold only for the first view to adopt on its device in a fresh process. Use
///     <see cref="ShaderCompilations" /> and <see cref="PipelinesCreated" /> to tell a cold adoption from a warm one.
/// </param>
/// <param name="RequestedTimestamp">Stopwatch timestamp of the host's request.</param>
/// <param name="PresentedTimestamp">Stopwatch timestamp at which the scene's first frame presented.</param>
/// <param name="AdmissionMilliseconds">
///     A presenter's own work before it hands the scene to the view: adapter preparation and draw statistics. Zero
///     when the host called the view directly.
/// </param>
/// <param name="RetirementMilliseconds">
///     Waiting for superseded preparations and retiring the previously shown scene, including its GPU retirement.
/// </param>
/// <param name="PreparationMilliseconds">
///     CPU scene preparation on a worker: input acquisition, sampling, normals and image decoding.
/// </param>
/// <param name="FramingMilliseconds">
///     From the end of preparation to the commit, where a presenter frames the camera and waits for layout. Zero for
///     a direct replacement.
/// </param>
/// <param name="LoadMilliseconds">
///     From mounting the new native viewport to the start of its device resources: visual-tree loading, including any
///     time the view stayed hidden or inactive.
/// </param>
/// <param name="DeviceResourcesMilliseconds">
///     Renderer initialization on the device: shader compilation, pipeline states, buffers and texture uploads.
/// </param>
/// <param name="FirstFrameMilliseconds">
///     From the end of device resources to the first present: surface creation and the first frame's update, record
///     and present.
/// </param>
/// <remarks>
///     The phases follow one another and add up to <see cref="TotalMilliseconds" />. A presenter retires the previous
///     scene during its commit; a direct replacement retires it before preparing. All values come from the view's UI
///     thread.
/// </remarks>
public readonly record struct NativeSceneAdoptionTiming(
    long RequestIdentity,
    long Ordinal,
    long RequestedTimestamp,
    long PresentedTimestamp,
    double AdmissionMilliseconds,
    double RetirementMilliseconds,
    double PreparationMilliseconds,
    double FramingMilliseconds,
    double LoadMilliseconds,
    double DeviceResourcesMilliseconds,
    double FirstFrameMilliseconds)
{
    /// <summary>Gets the shader programs the native compiler compiled during renderer initialization.</summary>
    /// <remarks>
    ///     Read from the process-wide shader cache counts around initialization, so a compilation another thread ran at
    ///     the same time, such as a thumbnail capture, is included. Zero means every program came from memory.
    /// </remarks>
    public long ShaderCompilations { get; init; }

    /// <summary>Gets the shader requests answered from the process-wide cache during renderer initialization.</summary>
    /// <remarks>Counted like <see cref="ShaderCompilations" />, including other threads' requests in the same span.</remarks>
    public long ShaderCacheHits { get; init; }

    /// <summary>Gets the pipeline states renderer initialization created on the device's pipeline library.</summary>
    /// <remarks>Zero when every kept pipeline was reused, or when the renderer created none through the library.</remarks>
    public long PipelinesCreated { get; init; }

    /// <summary>Gets the pipeline states renderer initialization reused from the device's pipeline library.</summary>
    public long PipelinesReused { get; init; }

    /// <summary>Gets the time from the host's request to the first presented frame, in milliseconds.</summary>
    public double TotalMilliseconds => AdmissionMilliseconds + RetirementMilliseconds + PreparationMilliseconds +
                                       FramingMilliseconds + LoadMilliseconds + DeviceResourcesMilliseconds +
                                       FirstFrameMilliseconds;
}
