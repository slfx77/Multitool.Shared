namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Identifies documented Windows H.264 decoder constraints without inferring support for other codecs.</summary>
/// <remarks>
///     This applies to encoded native video tracks, never to a custom decoded raw MediaStreamSource.
///     The minimum is documented at https://learn.microsoft.com/en-us/windows/win32/medfound/h-264-video-decoder.
///     WinRT subtype strings are case-insensitive; Media Foundation GUID aliases are defined in Windows SDK mfapi.h.
/// </remarks>
internal static class NativeVideoProfilePolicy
{
    private static readonly Guid H264Subtype = new("34363248-0000-0010-8000-00aa00389b71");
    private static readonly Guid H264ElementaryStreamSubtype = new("3f40f4f0-5622-4ff8-b6d8-a17a584bee5e");

    /// <summary>Refuses known H.264 dimensions below the Windows decoder's documented minimum on either axis.</summary>
    /// <param name="subtype">The actual native encoded video subtype, or null when it is unknown.</param>
    /// <param name="width">The coded source width in pixels; zero means unknown.</param>
    /// <param name="height">The coded source height in pixels; zero means unknown.</param>
    /// <returns>An invariant reason for this explicit constraint, or null when no refusal is established.</returns>
    /// <remarks>
    ///     Null does not assert codec support. Unknown subtypes and incomplete geometry remain unclassified;
    ///     no maximum size, hardware profile, pixel aspect or decoded-output restriction is inferred.
    /// </remarks>
    internal static string? GetUnsupportedReason(string? subtype, uint width, uint height)
    {
        if (width == 0 || height == 0 || (width >= 48 && height >= 48) || !IsH264(subtype))
        {
            return null;
        }

        return FormattableString.Invariant(
            $"Windows H.264 decoding requires at least 48 x 48 pixels; this track is {width} x {height}.");
    }

    /// <summary>Matches only the two documented H.264 subtypes through WinRT names or Media Foundation aliases.</summary>
    /// <param name="subtype">The native subtype identity without filename or container inference.</param>
    /// <returns>Whether the identity explicitly denotes H.264 or its elementary-stream variant.</returns>
    private static bool IsH264(string? subtype)
    {
        return string.Equals(subtype, "H264", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(subtype, "H264ES", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(subtype, "H264_ES", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(subtype, "MFVideoFormat_H264", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(subtype, "MFVideoFormat_H264_ES", StringComparison.OrdinalIgnoreCase) ||
               (Guid.TryParse(subtype, out var guid) && (guid == H264Subtype || guid == H264ElementaryStreamSubtype));
    }
}
