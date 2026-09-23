using System.Globalization;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Enumerates native source identities and resolves an exact selected occurrence before decoding.</summary>
internal static class MfPcmTrackCatalog
{
    /// <summary>Copies at most 256 source descriptors, releasing every borrowed COM interface before returning.</summary>
    internal static IReadOnlyList<NativeFilePcmTrack> Read(nint source, out TimeSpan? duration)
    {
        var presentation = MfNative.CreatePresentation(source);
        try
        {
            duration = ReadDuration(presentation);
            var count = MfNative.StreamCount(presentation);
            if (count > 256) throw new NotSupportedException("The native PCM reader supports at most 256 source streams.");
            var tracks = new List<NativeFilePcmTrack>();
            for (uint index = 0; index < count; index++)
            {
                var descriptor = MfNative.StreamDescriptor(presentation, index);
                nint handler = 0, type = 0;
                try
                {
                    handler = MfNative.MediaTypeHandler(descriptor);
                    type = MfNative.CurrentType(handler);
                    if (MfNative.GetGuid(type, MfNative.MajorType) != MfNative.AudioMajor) continue;
                    tracks.Add(new(MfNative.StreamId(descriptor).ToString(CultureInfo.InvariantCulture), (int)index,
                        ReadLanguage(descriptor), MfNative.GetGuid(type, MfNative.Subtype),
                        ReadOptionalUInt(type, MfNative.AudioRate), ReadOptionalUInt(type, MfNative.AudioChannels)));
                }
                finally
                {
                    if (type != 0) MfNative.Release(type);
                    if (handler != 0) MfNative.Release(handler);
                    MfNative.Release(descriptor);
                }
            }
            return tracks.AsReadOnly();
        }
        finally { MfNative.Release(presentation); }
    }

    /// <summary>Uses only a representable duration declared by the actual native source presentation.</summary>
    private static TimeSpan? ReadDuration(nint presentation)
    {
        try
        {
            var ticks = MfNative.GetUInt64(presentation, MfNative.Duration);
            if (ticks > long.MaxValue) throw new InvalidDataException("Native source duration exceeds the supported timeline.");
            return TimeSpan.FromTicks((long)ticks);
        }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36E6)) { return null; }
    }

    /// <summary>Requires one exact source identifier and corroborates known format and language metadata.</summary>
    internal static NativeFilePcmTrack Resolve(IReadOnlyList<NativeFilePcmTrack> tracks, DecodedMediaTrack selected)
    {
        var matches = tracks.Where(track => string.Equals(track.NativeId, selected.NativeId, StringComparison.Ordinal)).ToArray();
        if (matches.Length != 1)
            throw new NotSupportedException("The selected native audio identifier does not resolve to one Media Foundation source stream.");
        var result = matches[0];
        if (!string.IsNullOrWhiteSpace(selected.Language) && !EquivalentLanguage(selected.Language, result.Language))
            throw new NotSupportedException("The selected audio language does not match its Media Foundation source identifier.");
        if (selected.Audio is { } expected &&
            (result.SampleRate != expected.SampleRate || result.Channels != expected.Channels))
            throw new NotSupportedException("The selected audio format does not match its Media Foundation source identifier.");
        return result;
    }

    /// <summary>Compares ISO language aliases only after identity resolution; language never chooses a stream.</summary>
    private static bool EquivalentLanguage(string expected, string? actual)
    {
        if (string.IsNullOrWhiteSpace(actual)) return false;
        if (string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase)) return true;
        return string.Equals(LanguageCode(expected), LanguageCode(actual), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Converts recognized culture language codes to ISO 639-2, retaining unknown identifiers unchanged.</summary>
    private static string LanguageCode(string language)
    {
        try { return CultureInfo.GetCultureInfo(language).ThreeLetterISOLanguageName; }
        catch (CultureNotFoundException) { return language; }
    }

    /// <summary>Preserves absent language explicitly while propagating operational attribute errors.</summary>
    private static string? ReadLanguage(nint attributes)
    {
        try { return MfNative.GetString(attributes, MfNative.Language); }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36E6)) { return null; }
    }

    /// <summary>Preserves missing numeric metadata, rejecting values outside the portable model.</summary>
    private static int? ReadOptionalUInt(nint attributes, Guid key)
    {
        try { return checked((int)MfNative.GetUInt32(attributes, key)); }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36E6)) { return null; }
    }
}
