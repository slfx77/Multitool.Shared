namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     A display-only texture filtering policy for the native scene renderer: <see cref="Declared" /> samples every
///     texture exactly as its sampler declares, and <see cref="FilteredDistance" /> also filters minification across a
///     display mip chain, which removes the moire of distant surfaces drawn from a single level.
/// </summary>
/// <remarks>
///     <para>
///         The policy belongs to a preparation (<see cref="NativeScenePreparationOptions.DisplayFiltering" />) and is
///         never written into a document: images, samplers, materials and texture coordinates are unchanged, so model
///         exports, native rows and every caller that keeps the default (<see cref="Declared" />) are untouched.
///     </para>
///     <para>
///         Under <see cref="FilteredDistance" /> each RGBA8 image that has no lower levels for a role it is bound in gets
///         a
///         display chain built at preparation (color averaged in linear light and weighted by alpha, cutout coverage kept,
///         texels outside the addressed window replaced first), and a partial authored chain is completed from its last
///         level. Eligible samplers then filter minification linearly within and between levels and keep their declared
///         wrap
///         modes and magnification: point stays point up close, bilinear stays bilinear. An image whose chain does not fit
///         the retained-pixel or texture budget keeps its declared levels rather than causing an extra budget refusal.
///         Transient allocation or cancellation can still fail preparation. Sixteen-bit images keep their declared
///         levels and sampler policy. Every binding sharing a sampler
///         identity with a selected sixteen-bit image also keeps declared sampling, without adding descriptors.
///     </para>
///     <para>
///         Maximum anisotropy one retains trilinear filtering. Larger policies request native anisotropic minification
///         while preserving point magnification. Native acceptance and frame-cost measurements remain separate.
///     </para>
/// </remarks>
public sealed record NativeSceneDisplayFiltering
{
    /// <summary>The native anisotropy cap; one retains trilinear filtering.</summary>
    public const int MaximumSupportedAnisotropy = 16;

    /// <summary>The maximum anisotropy of <see cref="Recommended" />: trilinear, until a measurement pins a larger one.</summary>
    public const int RecommendedMaximumAnisotropy = 1;

    /// <summary>Retains a validated maximum anisotropy, or zero for the declared policy.</summary>
    /// <param name="maximumAnisotropy">
    ///     Zero for declared sampling, one for trilinear or up to sixteen for anisotropic
    ///     minification.
    /// </param>
    private NativeSceneDisplayFiltering(int maximumAnisotropy)
    {
        MaximumAnisotropy = maximumAnisotropy;
    }

    /// <summary>Gets the policy that samples every texture as its sampler declares, the default of every preparation.</summary>
    public static NativeSceneDisplayFiltering Declared { get; } = new(0);

    /// <summary>Gets the distance filtering the shared world viewer uses by default.</summary>
    public static NativeSceneDisplayFiltering Recommended { get; } = new(RecommendedMaximumAnisotropy);

    /// <summary>
    ///     Gets the maximum anisotropy: zero for <see cref="Declared" />, one for trilinear or up to sixteen for
    ///     anisotropy.
    /// </summary>
    public int MaximumAnisotropy { get; }

    /// <summary>Gets whether minification is filtered across display mip chains.</summary>
    public bool FiltersDistance => MaximumAnisotropy > 0;

    /// <summary>Creates a distance filtering policy.</summary>
    /// <param name="maximumAnisotropy">One for trilinear filtering, or up to <see cref="MaximumSupportedAnisotropy" />.</param>
    /// <returns>The policy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The requested anisotropy is outside the implemented range one through
    ///     sixteen.
    /// </exception>
    public static NativeSceneDisplayFiltering FilteredDistance(int maximumAnisotropy)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumAnisotropy, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumAnisotropy, MaximumSupportedAnisotropy);
        return new NativeSceneDisplayFiltering(maximumAnisotropy);
    }
}
