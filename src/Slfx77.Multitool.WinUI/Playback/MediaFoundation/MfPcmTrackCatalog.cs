using System.Globalization;
using System.Runtime.InteropServices;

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
            if (count > 256)
            {
                throw new NotSupportedException("The native PCM reader supports at most 256 source streams.");
            }

            var tracks = new List<NativeFilePcmTrack>();
            for (uint index = 0; index < count; index++)
            {
                var descriptor = MfNative.StreamDescriptor(presentation, index);
                nint handler = 0, type = 0;
                try
                {
                    handler = MfNative.MediaTypeHandler(descriptor);
                    type = ReadOriginalType(handler);
                    if (MfNative.GetGuid(type, MfNative.MajorType) != MfNative.AudioMajor)
                    {
                        continue;
                    }

                    tracks.Add(new NativeFilePcmTrack(
                        MfNative.StreamId(descriptor).ToString(CultureInfo.InvariantCulture), (int)index,
                        ReadLanguage(descriptor), MfNative.GetGuid(type, MfNative.Subtype),
                        ReadOptionalUInt(type, MfNative.AudioRate), ReadOptionalUInt(type, MfNative.AudioChannels)));
                }
                finally
                {
                    if (type != 0)
                    {
                        MfNative.Release(type);
                    }

                    if (handler != 0)
                    {
                        MfNative.Release(handler);
                    }

                    MfNative.Release(descriptor);
                }
            }

            return tracks.AsReadOnly();
        }
        finally
        {
            MfNative.Release(presentation);
        }
    }

    /// <summary>Uses the current source type, or its sole offered type when the source has not selected one yet.</summary>
    /// <remarks>
    ///     IMFMediaTypeHandler.GetCurrentMediaType documents MF_E_NOT_INITIALIZED when no type is set.
    ///     The offered-type fallback does not select a format or infer a preferred index among alternatives.
    /// </remarks>
    /// <param name="handler">The live source descriptor's borrowed media type handler.</param>
    /// <returns>An owned IMFMediaType. The caller retains responsibility for releasing it.</returns>
    /// <exception cref="NotSupportedException">An uninitialized source has no unique offered type.</exception>
    private static nint ReadOriginalType(nint handler)
    {
        try
        {
            return MfNative.CurrentType(handler);
        }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36B6))
        {
            var count = MfNative.OfferedTypeCount(handler);
            if (count != 1)
            {
                throw new NotSupportedException(FormattableString.Invariant(
                        $"The native source has no current media type and offers {count} alternatives; its original format is not uniquely identified."),
                    error);
            }

            return MfNative.OfferedType(handler, 0);
        }
    }

    /// <summary>Uses only a representable duration declared by the actual native source presentation.</summary>
    private static TimeSpan? ReadDuration(nint presentation)
    {
        try
        {
            var ticks = MfNative.GetUInt64(presentation, MfNative.Duration);
            if (ticks > long.MaxValue)
            {
                throw new InvalidDataException("Native source duration exceeds the supported timeline.");
            }

            return TimeSpan.FromTicks((long)ticks);
        }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36E6))
        {
            return null;
        }
    }

    /// <summary>Preserves absent language explicitly while propagating operational attribute errors.</summary>
    private static string? ReadLanguage(nint attributes)
    {
        try
        {
            return MfNative.GetString(attributes, MfNative.Language);
        }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36E6))
        {
            return null;
        }
    }

    /// <summary>Preserves missing numeric metadata, rejecting values outside the portable model.</summary>
    private static int? ReadOptionalUInt(nint attributes, Guid key)
    {
        try
        {
            return checked((int)MfNative.GetUInt32(attributes, key));
        }
        catch (COMException error) when (error.HResult == unchecked((int)0xC00D36E6))
        {
            return null;
        }
    }
}
