namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Separate native and renderer-owned normal allocation limits for one scene renderer.</summary>
/// <remarks>
///     Geometry includes both vertex banks, unique index resources and the fixed selection outline. Textures include
///     every default texture and, at peak, the shared upload pages their staging is packed into, which retire after
///     their copy submission completes. Depth tracks the current physical surface.
///     Inspection separately includes its targets, readback,
///     descriptors and copied pixel results. These limits exclude borrowed CPU poses/images, other descriptors,
///     swap-chain storage, pipeline/driver storage and managed headers.
/// </remarks>
/// <param name="GeometryBytes">Aligned vertex and index allocation limit.</param>
/// <param name="TextureBytes">Peak aligned default-texture and packed upload-page allocation limit.</param>
/// <param name="DepthBytes">Aligned current depth-buffer allocation limit.</param>
/// <param name="PresentedNormalBytes">
///     Combined numeric CPU allowance for two pose identities and their presented or application-requested normal
///     banks. Both uses share this allowance rather than allocating separate workspace pools.
/// </param>
/// <param name="InspectionBytes">Combined aligned picking targets, readback, descriptors and copied pixel results.</param>
/// <param name="DrawOrderBytes">Numeric CPU allowance for draw ordering and cached posed bounds.</param>
/// <param name="TransmissionBytes">
///     Combined aligned opaque samples and resolved mip-chain allowance, unused without
///     transmission.
/// </param>
/// <param name="MultisampleColorBytes">
///     Combined aligned multisample color and single-sample resolve allowance; unused with
///     one sample.
/// </param>
internal readonly record struct SceneRenderBudget(
    ulong GeometryBytes,
    ulong TextureBytes,
    ulong DepthBytes,
    ulong InspectionBytes = 8UL * 1024 * 1024,
    long PresentedNormalBytes = 512L * 1024 * 1024,
    long DrawOrderBytes = 64L * 1024 * 1024,
    ulong TransmissionBytes = 256UL * 1024 * 1024,
    ulong MultisampleColorBytes = 320UL * 1024 * 1024);
