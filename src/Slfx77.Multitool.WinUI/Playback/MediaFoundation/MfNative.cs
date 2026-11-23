using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Provides the narrow unmanaged Media Foundation calls used by an independent native PCM cursor.</summary>
/// <remarks>
///     Signatures and vtable slots follow Windows SDK 10.0.26100.0 mfapi.h, mfidl.h, mfobjects.h and
///     mfreadwrite.h. Callers establish their COM apartment, balance startup, and retain valid interface pointers.
///     Returned interface pointers own one reference. Native failures retain their HRESULT; this layer makes no
///     codec-fallback decision.
/// </remarks>
internal static unsafe partial class MfNative
{
    /// <summary>The media type's major-kind GUID attribute.</summary>
    internal static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");

    /// <summary>The media type's encoding-subtype GUID attribute.</summary>
    internal static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");

    /// <summary>The UINT32 audio channel-count attribute.</summary>
    internal static readonly Guid AudioChannels = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");

    /// <summary>The UINT32 audio frames-per-second attribute.</summary>
    internal static readonly Guid AudioRate = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");

    /// <summary>The UINT32 bytes-per-interleaved-frame attribute.</summary>
    internal static readonly Guid AudioBlockAlignment = new("322de230-9eeb-43bd-ab7a-ff412251541d");

    /// <summary>The UINT32 bits-per-channel-sample attribute.</summary>
    internal static readonly Guid AudioBitsPerSample = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");

    /// <summary>The stream descriptor's authored language string attribute.</summary>
    internal static readonly Guid Language = new("00af2180-bdc2-423c-abca-f503593bc121");

    /// <summary>The presentation descriptor's declared UINT64 duration in 100-nanosecond units.</summary>
    internal static readonly Guid Duration = new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");

    /// <summary>The audio major-media-type identifier.</summary>
    internal static readonly Guid AudioMajor = new("73647561-0000-0010-8000-00aa00389b71");

    /// <summary>The IEEE floating-point audio subtype, using WAVE_FORMAT_IEEE_FLOAT.</summary>
    internal static readonly Guid FloatSubtype = new("00000003-0000-0010-8000-00aa00389b71");

    private static readonly Guid AudioAverageBytes = new("1aab75c8-cfef-451c-ab95-ac034b8e1731");
    private static readonly Guid MediaSourceInterface = new("279a808d-aec7-40c8-9c6b-a6b492c78a66");
    private static readonly Guid AsyncCallback = new("1e3dbeac-bb43-4c35-b507-cd644464c965");
    private static readonly Guid DisconnectSource = new("56b67165-219e-456d-a22e-2d3004c7fe56");
    private static readonly Guid ExtendedReader = new("7b981cf0-560e-4116-9875-b099895f23d7");

    /// <summary>Acquires one full Media Foundation initialization reference for the owning cursor.</summary>
    internal static void Startup()
    {
        Marshal.ThrowExceptionForHR(MFStartup(0x00020070, 0));
    }

    /// <summary>Releases one successful startup reference after native sources, readers and callbacks drain.</summary>
    internal static void Shutdown()
    {
        Marshal.ThrowExceptionForHR(MFShutdown());
    }

    /// <summary>Resolves an absolute file path to an owned IMFMediaSource without creating an interactive player.</summary>
    /// <param name="path">The immutable prepared file retained by the caller throughout native opening and use.</param>
    /// <returns>An owned IMFMediaSource pointer requiring explicit shutdown before its final release.</returns>
    /// <exception cref="ArgumentException">The path is blank or not fully qualified.</exception>
    /// <exception cref="InvalidDataException">The resolver returns a different object kind or a null successful result.</exception>
    internal static nint OpenSource(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("Native media requires an absolute prepared file path.", nameof(path));
        }

        var resolver = RequireOwned(MFCreateSourceResolver(out var created), created);
        nint resolved = 0;
        try
        {
            var objectType = -1;
            fixed (char* url = path)
            {
                Marshal.ThrowExceptionForHR(
                    ((delegate* unmanaged[Stdcall]<nint, char*, uint, nint, int*, nint*, int>)Table(resolver)[3])(
                        resolver, url, 1, 0, &objectType, &resolved));
            }

            if (objectType != 0 || resolved == 0)
            {
                throw new InvalidDataException("The source resolver did not return a media source.");
            }

            var iid = MediaSourceInterface;
            nint source = 0;
            var result =
                ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Table(resolved)[0])(resolved, &iid, &source);
            return RequireOwned(result, source);
        }
        finally
        {
            Release(resolved);
            Release(resolver);
        }
    }

    /// <summary>Obtains the source's owned presentation descriptor for exact stream enumeration.</summary>
    /// <param name="source">A live borrowed IMFMediaSource.</param>
    /// <returns>An owned IMFPresentationDescriptor.</returns>
    internal static nint CreatePresentation(nint source)
    {
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Table(source)[8])(source, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Reads the number of source stream descriptors without selecting or decoding a stream.</summary>
    /// <param name="presentation">A live borrowed IMFPresentationDescriptor.</param>
    /// <returns>The native descriptor count.</returns>
    internal static uint StreamCount(nint presentation)
    {
        uint value = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Table(presentation)[33])(presentation, &value));
        return value;
    }

    /// <summary>Obtains one exact source descriptor by its source-wide collection index.</summary>
    /// <param name="presentation">A live borrowed IMFPresentationDescriptor.</param>
    /// <param name="index">The source-wide descriptor index.</param>
    /// <returns>An owned IMFStreamDescriptor; its current presentation-selected flag is not changed.</returns>
    internal static nint StreamDescriptor(nint presentation, uint index)
    {
        var selected = 0;
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, uint, int*, nint*, int>)Table(presentation)[34])(
            presentation, index, &selected, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Reads a source descriptor's native identifier, distinct from its collection index.</summary>
    /// <param name="descriptor">A live borrowed IMFStreamDescriptor.</param>
    /// <returns>The source's native stream identifier.</returns>
    internal static uint StreamId(nint descriptor)
    {
        uint value = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Table(descriptor)[33])(descriptor, &value));
        return value;
    }

    /// <summary>Obtains the descriptor's owned media-type handler for original encoding inspection.</summary>
    /// <param name="descriptor">A live borrowed IMFStreamDescriptor.</param>
    /// <returns>An owned IMFMediaTypeHandler.</returns>
    internal static nint MediaTypeHandler(nint descriptor)
    {
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Table(descriptor)[34])(descriptor, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Obtains the original current type without configuring a decoder.</summary>
    /// <param name="handler">A live borrowed IMFMediaTypeHandler.</param>
    /// <returns>An owned IMFMediaType.</returns>
    internal static nint CurrentType(nint handler)
    {
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Table(handler)[7])(handler, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Counts offered source types without requiring the handler to have selected a current type.</summary>
    /// <param name="handler">A live borrowed IMFMediaTypeHandler.</param>
    /// <returns>The exact supported-type count.</returns>
    internal static uint OfferedTypeCount(nint handler)
    {
        uint value = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Table(handler)[4])(handler, &value));
        return value;
    }

    /// <summary>Obtains one explicitly offered media type without selecting it or configuring a decoder.</summary>
    /// <param name="handler">A live borrowed IMFMediaTypeHandler.</param>
    /// <param name="index">An index validated against its offered count.</param>
    /// <returns>An owned IMFMediaType requiring release.</returns>
    internal static nint OfferedType(nint handler, uint index)
    {
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Table(handler)[5])(handler, index, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Reads an exact GUID attribute, preserving native missing-attribute and type-mismatch errors.</summary>
    /// <param name="attributes">A borrowed IMFAttributes-derived interface.</param>
    /// <param name="key">The required attribute key.</param>
    /// <returns>The unchanged GUID value.</returns>
    internal static Guid GetGuid(nint attributes, Guid key)
    {
        Guid value = default;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, Guid*, Guid*, int>)Table(attributes)[10])(attributes, &key, &value));
        return value;
    }

    /// <summary>Reads an exact UINT32 attribute without supplying an invented format default.</summary>
    /// <param name="attributes">A borrowed IMFAttributes-derived interface.</param>
    /// <param name="key">The required attribute key.</param>
    /// <returns>The unchanged unsigned value.</returns>
    internal static uint GetUInt32(nint attributes, Guid key)
    {
        uint value = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, Guid*, uint*, int>)Table(attributes)[7])(attributes, &key, &value));
        return value;
    }

    /// <summary>Reads an exact UINT64 attribute while preserving missing-value and native type-mismatch errors.</summary>
    /// <param name="attributes">A borrowed IMFAttributes-derived interface.</param>
    /// <param name="key">The required attribute key.</param>
    /// <returns>The unchanged unsigned value, whose units are defined by the requested attribute.</returns>
    internal static ulong GetUInt64(nint attributes, Guid key)
    {
        ulong value = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, Guid*, ulong*, int>)Table(attributes)[8])(attributes, &key, &value));
        return value;
    }

    /// <summary>Reads a bounded source string without asking native code to allocate an unbounded result.</summary>
    /// <param name="attributes">A borrowed IMFAttributes-derived interface.</param>
    /// <param name="key">The required string key.</param>
    /// <returns>The exact string, including an intentionally empty value.</returns>
    /// <exception cref="InvalidDataException">
    ///     The attribute exceeds 4096 UTF-16 characters or changes beyond the reserved
    ///     buffer.
    /// </exception>
    internal static string GetString(nint attributes, Guid key)
    {
        uint length = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, Guid*, uint*, int>)Table(attributes)[11])(attributes, &key, &length));
        if (length > 4096)
        {
            throw new InvalidDataException("The native media attribute exceeds the bounded text limit.");
        }

        var buffer = new char[checked((int)length + 1)];
        uint written = 0;
        fixed (char* text = buffer)
        {
            Marshal.ThrowExceptionForHR(
                ((delegate* unmanaged[Stdcall]<nint, Guid*, char*, uint, uint*, int>)Table(attributes)[12])(
                    attributes, &key, text, (uint)buffer.Length, &written));
        }

        if (written > length)
        {
            throw new InvalidDataException("The native media attribute changed beyond its reserved buffer.");
        }

        return new string(buffer, 0, (int)written);
    }

    /// <summary>Creates float32 interleaved output at the exact original sample rate and channel count.</summary>
    /// <param name="rate">Original audio frames per second, without resampling.</param>
    /// <param name="channels">Original channels, without downmixing.</param>
    /// <returns>An owned IMFMediaType; the source reader still decides whether it supports this conversion.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Rate or channel count is zero.</exception>
    /// <exception cref="OverflowException">The requested format's native byte-rate attributes cannot fit UINT32.</exception>
    internal static nint CreateAudioType(uint rate, uint channels)
    {
        ArgumentOutOfRangeException.ThrowIfZero(rate);
        ArgumentOutOfRangeException.ThrowIfZero(channels);
        var alignment = checked(channels * 4);
        var averageBytes = checked(rate * alignment);
        var type = RequireOwned(MFCreateMediaType(out var created), created);
        try
        {
            SetGuid(type, MajorType, AudioMajor);
            SetGuid(type, Subtype, FloatSubtype);
            SetUInt32(type, AudioRate, rate);
            SetUInt32(type, AudioChannels, channels);
            SetUInt32(type, AudioBitsPerSample, 32);
            SetUInt32(type, AudioBlockAlignment, alignment);
            SetUInt32(type, AudioAverageBytes, averageBytes);
            return type;
        }
        catch
        {
            Release(type);
            throw;
        }
    }

    /// <summary>Creates an asynchronous source reader borrowing the supplied source and unmanaged callback.</summary>
    /// <param name="source">The live IMFMediaSource; its explicit shutdown remains the caller's responsibility.</param>
    /// <param name="callback">A live IMFSourceReaderCallback pointer, retained by native reader configuration.</param>
    /// <returns>An owned IMFSourceReader. Releasing it disconnects rather than implicitly shutting down the source.</returns>
    internal static nint CreateReader(nint source, nint callback)
    {
        if (source == 0)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (callback == 0)
        {
            throw new ArgumentNullException(nameof(callback));
        }

        var attributes = RequireOwned(MFCreateAttributes(out var created, 2), created);
        try
        {
            var key = AsyncCallback;
            Marshal.ThrowExceptionForHR(
                ((delegate* unmanaged[Stdcall]<nint, Guid*, nint, int>)Table(attributes)[27])(attributes, &key,
                    callback));
            SetUInt32(attributes, DisconnectSource, 1);
            return RequireOwned(MFCreateSourceReaderFromMediaSource(source, attributes, out var reader), reader);
        }
        finally
        {
            Release(attributes);
        }
    }

    /// <summary>Selects or deselects a source-reader stream without replacing its native collection identity.</summary>
    /// <param name="reader">A borrowed IMFSourceReader.</param>
    /// <param name="index">Native stream index or a documented reader sentinel.</param>
    /// <param name="selected">Whether future read requests may use that stream.</param>
    internal static void Select(nint reader, uint index, bool selected)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint, int, int>)Table(reader)[4])(reader, index, selected ? 1 : 0));
    }

    /// <summary>Obtains the first original type for an exact reader stream before PCM conversion.</summary>
    /// <param name="reader">A borrowed IMFSourceReader.</param>
    /// <param name="index">The source-wide reader stream index.</param>
    /// <returns>An owned IMFMediaType for native media-type index zero.</returns>
    internal static nint NativeType(nint reader, uint index)
    {
        nint value = 0;
        var result =
            ((delegate* unmanaged[Stdcall]<nint, uint, uint, nint*, int>)Table(reader)[5])(reader, index, 0, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Obtains the negotiated reader type so the caller can verify actual PCM output.</summary>
    /// <param name="reader">A borrowed IMFSourceReader.</param>
    /// <param name="index">The selected source-wide reader stream index.</param>
    /// <returns>An owned IMFMediaType describing current output.</returns>
    internal static nint CurrentReaderType(nint reader, uint index)
    {
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Table(reader)[6])(reader, index, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Requests the supplied output type without silently changing its rate or channel attributes.</summary>
    /// <param name="reader">A borrowed IMFSourceReader.</param>
    /// <param name="index">The selected source-wide stream index.</param>
    /// <param name="type">A borrowed IMFMediaType; native negotiation retains any necessary reference.</param>
    internal static void SetType(nint reader, uint index, nint type)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint, uint*, nint, int>)Table(reader)[7])(reader, index, null, type));
    }

    /// <summary>Queues one asynchronous sample request; the registered callback owns its completion observation.</summary>
    /// <param name="reader">A borrowed reader created with an asynchronous callback.</param>
    /// <param name="index">The selected source-wide stream index.</param>
    internal static void RequestRead(nint reader, uint index)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint, uint, uint*, uint*, long*, nint*, int>)Table(reader)[9])(
                reader, index, 0, null, null, null, null));
    }

    /// <summary>Requests cancellation of pending stream reads; the owner still waits for the native flush callback.</summary>
    /// <param name="reader">A borrowed asynchronous IMFSourceReader.</param>
    /// <param name="index">A stream index or all-streams sentinel.</param>
    internal static void Flush(nint reader, uint index)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint, int>)Table(reader)[10])(reader, index));
    }

    /// <summary>Shuts down the explicitly owned source after its reader and callbacks have been drained.</summary>
    /// <param name="source">The live IMFMediaSource whose ownership remains with the caller until release.</param>
    internal static void ShutdownSource(nint source)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, int>)Table(source)[12])(source));
    }

    /// <summary>Obtains an owned extended reader for inspection before the first sample request.</summary>
    internal static nint ExtendedSourceReader(nint reader)
    {
        var id = ExtendedReader;
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Table(reader)[0])(reader, &id, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Returns an owned, ordered reader transform, or zero only at the documented end of its chain.</summary>
    /// <remarks>The caller may inspect this transform but must not change its types or process samples.</remarks>
    internal static nint ReaderTransform(nint extendedReader, uint stream, uint index, out Guid category)
    {
        nint value = 0;
        Guid actualCategory = default;
        var result = ((delegate* unmanaged[Stdcall]<nint, uint, uint, Guid*, nint*, int>)Table(extendedReader)[16])(
            extendedReader, stream, index, &actualCategory, &value);
        category = actualCategory;
        if (result == unchecked((int)0xC00D36BF))
        {
            Release(value);
            return 0;
        }

        return RequireOwned(result, value);
    }

    /// <summary>Identifies the loaded module containing an actual COM method without calling that method.</summary>
    /// <returns>The module path, bounded loaded PE headers and method offset; no native reference escapes.</returns>
    internal static (string Path, byte[] Headers, uint MethodOffset, ulong LoadedBase)? MethodModule(nint instance,
        int slot)
    {
        var address = (nint)Table(instance)[slot];
        if (address == 0 || GetModuleHandleExW(4, address, out var module) == 0)
        {
            return null;
        }

        try
        {
            return ModuleEvidence(module, address);
        }
        finally
        {
            _ = FreeLibrary(module);
        }
    }

    /// <summary>Observes an already-loaded pipeline DLL, without loading a replacement or probing registrations.</summary>
    internal static (string Path, byte[] Headers, uint MethodOffset, ulong LoadedBase)? LoadedModule(string name)
    {
        fixed (char* text = name)
        {
            if (GetModuleHandleExW(0, (nint)text, out var module) == 0)
            {
                return null;
            }

            try
            {
                return ModuleEvidence(module, 0);
            }
            finally
            {
                _ = FreeLibrary(module);
            }
        }
    }

    /// <summary>Copies at most one page of PE headers while the loader reference is held, rejecting unusual layouts.</summary>
    private static (string Path, byte[] Headers, uint MethodOffset, ulong LoadedBase)? ModuleEvidence(nint module,
        nint method)
    {
        var name = new char[32768];
        uint length;
        fixed (char* text = name)
        {
            length = GetModuleFileNameW(module, text, (uint)name.Length);
        }

        if (length == 0 || length >= name.Length || Marshal.ReadInt16(module) != 0x5a4d)
        {
            return null;
        }

        var peOffset = Marshal.ReadInt32(module, 0x3c);
        if (peOffset is < 64 or > 1024 || Marshal.ReadInt32(module, peOffset) != 0x4550)
        {
            return null;
        }

        var optional = peOffset + 24;
        var magic = (ushort)Marshal.ReadInt16(module, optional);
        if (magic is not (0x10b or 0x20b))
        {
            return null;
        }

        var headerSize = Marshal.ReadInt32(module, optional + 60);
        var imageSize = (uint)Marshal.ReadInt32(module, optional + 56);
        var offset = method == 0 ? 0UL : (nuint)method - (ulong)(nuint)module;
        if (headerSize < optional + 68 || headerSize > 4096 || offset >= imageSize)
        {
            return null;
        }

        var headers = new byte[headerSize];
        Marshal.Copy(module, headers, 0, headers.Length);
        return (new string(name, 0, (int)length), headers, (uint)offset, (nuint)module);
    }

    /// <summary>Reads an event's operation status without confusing it with the status of the attribute call itself.</summary>
    /// <param name="mediaEvent">A borrowed IMFMediaEvent valid during the source-reader callback.</param>
    /// <returns>The event's exact HRESULT, including a failure for the callback owner to propagate.</returns>
    internal static int EventStatus(nint mediaEvent)
    {
        var status = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, int*, int>)Table(mediaEvent)[35])(mediaEvent, &status));
        return status;
    }

    /// <summary>Reads the native sample size before any contiguous-buffer allocation is requested.</summary>
    /// <param name="sample">A borrowed IMFSample retained from the native callback.</param>
    /// <returns>The total payload byte count.</returns>
    internal static uint SampleLength(nint sample)
    {
        uint value = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Table(sample)[45])(sample, &value));
        return value;
    }

    /// <summary>Obtains one contiguous buffer only after the caller has admitted the sample's bounded total length.</summary>
    /// <param name="sample">A borrowed, size-validated IMFSample.</param>
    /// <returns>An owned IMFMediaBuffer, potentially allocated by native conversion.</returns>
    internal static nint SampleBuffer(nint sample)
    {
        nint value = 0;
        var result = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Table(sample)[41])(sample, &value);
        return RequireOwned(result, value);
    }

    /// <summary>Locks a retained buffer for a bounded copy and reports its current payload length.</summary>
    /// <param name="buffer">A borrowed IMFMediaBuffer which outlives the matching unlock.</param>
    /// <param name="data">Borrowed bytes valid only until <see cref="Unlock" />.</param>
    /// <param name="currentLength">Bytes of initialized payload.</param>
    /// <exception cref="InvalidDataException">Native lock results exceed the buffer capacity or omit nonempty data.</exception>
    internal static void Lock(nint buffer, out nint data, out uint currentLength)
    {
        byte* pointer = null;
        uint capacity = 0;
        uint length = 0;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, byte**, uint*, uint*, int>)Table(buffer)[3])(
            buffer, &pointer, &capacity, &length));
        if (length > capacity || (length != 0 && pointer == null))
        {
            Unlock(buffer);
            throw new InvalidDataException("The native media buffer returned inconsistent lock bounds.");
        }

        data = (nint)pointer;
        currentLength = length;
    }

    /// <summary>Ends a successful buffer lock before its reference or owning sample can be released.</summary>
    /// <param name="buffer">The same borrowed IMFMediaBuffer passed to a successful lock.</param>
    internal static void Unlock(nint buffer)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, int>)Table(buffer)[4])(buffer));
    }

    /// <summary>Acquires a caller-owned reference while a callback's borrowed pointer is still valid.</summary>
    /// <param name="instance">A live borrowed IUnknown-derived interface.</param>
    internal static void AddRef(nint instance)
    {
        ((delegate* unmanaged[Stdcall]<nint, uint>)Table(instance)[1])(instance);
    }

    /// <summary>Releases one owned interface reference; a null pointer represents no ownership.</summary>
    /// <param name="instance">An owned IUnknown-derived interface or zero.</param>
    internal static void Release(nint instance)
    {
        if (instance != 0)
        {
            _ = ((delegate* unmanaged[Stdcall]<nint, uint>)Table(instance)[2])(instance);
        }
    }

    /// <summary>Writes one GUID attribute on an owned configuration object.</summary>
    private static void SetGuid(nint attributes, Guid key, Guid value)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, Guid*, Guid*, int>)Table(attributes)[24])(attributes, &key, &value));
    }

    /// <summary>Writes one UINT32 attribute on an owned configuration object.</summary>
    private static void SetUInt32(nint attributes, Guid key, uint value)
    {
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged[Stdcall]<nint, Guid*, uint, int>)Table(attributes)[21])(attributes, &key, value));
    }

    /// <summary>Returns a valid interface vtable without creating a runtime COM wrapper or taking ownership.</summary>
    /// <param name="instance">A live, correctly typed borrowed interface pointer.</param>
    /// <returns>The borrowed native vtable.</returns>
    private static void** Table(nint instance)
    {
        if (instance == 0)
        {
            throw new ArgumentNullException(nameof(instance));
        }

        return *(void***)instance;
    }

    /// <summary>Transfers a successful native out-reference or retires it before propagating the original HRESULT failure.</summary>
    /// <param name="result">The native factory or interface-query HRESULT.</param>
    /// <param name="instance">Its initialized out-reference.</param>
    /// <returns>The successful owned nonnull interface.</returns>
    private static nint RequireOwned(int result, nint instance)
    {
        if (result < 0)
        {
            Release(instance);
            Marshal.ThrowExceptionForHR(result);
        }

        if (instance == 0)
        {
            throw new InvalidDataException("Media Foundation returned a null successful interface.");
        }

        return instance;
    }

    /// <summary>Imports full Media Foundation startup without changing COM apartment ownership.</summary>
    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFStartup(uint version, uint flags);

    /// <summary>Imports the release of one successful Media Foundation startup reference.</summary>
    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFShutdown();

    /// <summary>Imports an owned resolver creation from the Windows 7-and-later platform DLL.</summary>
    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateSourceResolver(out nint resolver);

    /// <summary>Imports an owned attribute store with space for the requested initial entries.</summary>
    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateAttributes(out nint attributes, uint initialSize);

    /// <summary>Imports an empty owned media type for exact float PCM negotiation.</summary>
    [LibraryImport("mfplat.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateMediaType(out nint mediaType);

    /// <summary>Imports the asynchronous reader factory over an explicitly retained source and callback configuration.</summary>
    [LibraryImport("mfreadwrite.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MFCreateSourceReaderFromMediaSource(nint source, nint attributes, out nint reader);

    /// <summary>Acquires a transient module reference by loaded name or by an address inside its image.</summary>
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleExW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetModuleHandleExW(uint flags, nint nameOrAddress, out nint module);

    /// <summary>Copies the loader-recorded filename into a bounded caller buffer.</summary>
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleFileNameW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetModuleFileNameW(nint module, char* filename, uint capacity);

    /// <summary>Balances the transient reference acquired while observing a loaded module.</summary>
    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int FreeLibrary(nint module);
}
