using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Bridges one asynchronous source-reader request to an awaitable result without polling or a clock.</summary>
/// <remarks>
///     Native references retain the callback handle. Cancellation flushes the reader and awaits its
///     acknowledgement before relinquishing pending sample ownership. Callers serialize reads and disposal.
/// </remarks>
internal sealed class MfSourceReaderCallback : IDisposable
{
    private readonly object _gate = new();
    private Exception? _eventFailure;
    private TaskCompletionSource? _flush;
    private uint _flushStream;
    private nint _pointer;
    private TaskCompletionSource<MfReadSample>? _read;

    /// <summary>Allocates an explicit COM callback with one owner reference and no runtime COM projection.</summary>
    internal unsafe MfSourceReaderCallback()
    {
        var state = (MfCallbackState*)NativeMemory.AllocZeroed((nuint)sizeof(MfCallbackState));
        try
        {
            state->Vtable = Vtable;
            state->Handle = GCHandle.ToIntPtr(GCHandle.Alloc(this));
            state->References = 1;
            _pointer = (nint)state;
        }
        catch
        {
            NativeMemory.Free(state);
            throw;
        }
    }

    internal bool HasRequested { get; private set; }

    /// <summary>The borrowed callback pointer, retained by the reader when supplied in its attributes.</summary>
    internal nint Pointer => _pointer;

    private static unsafe nint* Vtable { get; } = CreateVtable();

    /// <summary>Releases the managed owner's COM reference after reader and sample retirement.</summary>
    public void Dispose()
    {
        var pointer = Interlocked.Exchange(ref _pointer, 0);
        if (pointer != 0)
        {
            MfNative.Release(pointer);
        }
    }

    /// <summary>Requests exactly one sample, disposing any canceled callback result after the native flush drains.</summary>
    internal async ValueTask<MfReadSample> ReadAsync(nint reader, uint stream, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        TaskCompletionSource<MfReadSample> request;
        lock (_gate)
        {
            if (_eventFailure is { } failure)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

            if (_read is not null || _flush is not null)
            {
                throw new InvalidOperationException("A native request is already pending.");
            }

            _read = request =
                new TaskCompletionSource<MfReadSample>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        var transferred = false;
        var drained = false;
        var issued = false;
        try
        {
            using (new MfComApartment())
            {
                MfNative.RequestRead(reader, stream);
            }

            issued = HasRequested = true;
            var result = await request.Task.WaitAsync(token).ConfigureAwait(false);
            transferred = true;
            return result;
        }
        catch (Exception error)
        {
            try
            {
                if (issued)
                {
                    await FlushAsync(reader, stream).ConfigureAwait(false);
                }

                drained = true;
            }
            catch (Exception cleanup)
            {
                error.Data["MfSourceReader.FlushFailure"] = cleanup;
            }

            throw;
        }
        finally
        {
            lock (_gate)
            {
                if ((transferred || drained) && ReferenceEquals(_read, request))
                {
                    if (!transferred && request.Task.IsCompletedSuccessfully)
                    {
                        using (new MfComApartment())
                        {
                            request.Task.Result.Dispose();
                        }
                    }

                    _read = null;
                }
            }
        }
    }

    /// <summary>Propagates an original asynchronous source failure even while buffered PCM can satisfy the next read.</summary>
    internal void ThrowIfFailed()
    {
        Exception? failure;
        lock (_gate)
        {
            failure = _eventFailure;
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Discards a canceled request's eventual result only after the reader has flushed successfully.</summary>
    internal void DiscardDrainedRead()
    {
        lock (_gate)
        {
            if (_read?.Task.IsCompletedSuccessfully == true)
            {
                _read.Task.Result.Dispose();
            }

            _read = null;
        }
    }

    /// <summary>Cancels native requests and waits for OnFlush; cancellation cannot bypass input retirement.</summary>
    internal async ValueTask FlushAsync(nint reader, uint stream)
    {
        TaskCompletionSource operation;
        lock (_gate)
        {
            if (_flush is not null)
            {
                throw new InvalidOperationException("A native flush is already pending.");
            }

            _flushStream = stream;
            _flush = operation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        try
        {
            using (new MfComApartment())
            {
                MfNative.Flush(reader, stream);
            }

            await operation.Task.ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_flush, operation))
                {
                    _flush = null;
                }
            }
        }
    }

    /// <summary>Completes a single read while retaining no unsolicited native samples.</summary>
    private void ReadCompleted(int status, uint stream, uint flags, long timestamp, nint sample)
    {
        lock (_gate)
        {
            if (status < 0)
            {
                _read?.TrySetException(Marshal.GetExceptionForHR(status)!);
                return;
            }

            var result = new MfReadSample(stream, flags, timestamp, sample);
            if (_read is null || !_read.TrySetResult(result))
            {
                result.Dispose();
            }
        }
    }

    /// <summary>Records an unexpected callback exception without allowing it to cross the COM ABI.</summary>
    private void Failed(Exception error)
    {
        lock (_gate)
        {
            _eventFailure ??= error;
            _read?.TrySetException(error);
        }
    }

    /// <summary>Completes flushing only after preceding managed callback ownership operations have left the gate.</summary>
    private void Flushed(uint stream)
    {
        lock (_gate)
        {
            if (_flush is not null && _flushStream == stream)
            {
                _flush.TrySetResult();
            }
        }
    }

    /// <summary>Obtains the strongly retained managed callback while a native caller holds a COM reference.</summary>
    private static unsafe MfSourceReaderCallback Target(MfCallbackState* state)
    {
        return (MfSourceReaderCallback)GCHandle.FromIntPtr(state->Handle).Target!;
    }

    /// <summary>Creates the process-lifetime IMFSourceReaderCallback vtable defined in mfreadwrite.h.</summary>
    private static unsafe nint* CreateVtable()
    {
        var table = (nint*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(MfSourceReaderCallback),
            6 * sizeof(nint));
        table[0] = (nint)(delegate* unmanaged[Stdcall]<MfCallbackState*, Guid*, nint*, int>)&QueryInterface;
        table[1] = (nint)(delegate* unmanaged[Stdcall]<MfCallbackState*, uint>)&AddRef;
        table[2] = (nint)(delegate* unmanaged[Stdcall]<MfCallbackState*, uint>)&Release;
        table[3] =
            (nint)(delegate* unmanaged[Stdcall]<MfCallbackState*, int, uint, uint, long, nint, int>)&OnReadSample;
        table[4] = (nint)(delegate* unmanaged[Stdcall]<MfCallbackState*, uint, int>)&OnFlush;
        table[5] = (nint)(delegate* unmanaged[Stdcall]<MfCallbackState*, uint, nint, int>)&OnEvent;
        return table;
    }

    /// <summary>Exposes only IUnknown and IMFSourceReaderCallback, with ordinary COM reference ownership.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int QueryInterface(MfCallbackState* state, Guid* iid, nint* result)
    {
        if (result == null)
        {
            return unchecked((int)0x80004003);
        }

        *result = 0;
        if (iid == null || (*iid != new Guid("00000000-0000-0000-c000-000000000046") &&
                            *iid != new Guid("deec8d99-fa1d-4d82-84c2-2c8969944867")))
        {
            return unchecked((int)0x80004002);
        }

        Interlocked.Increment(ref state->References);
        *result = (nint)state;
        return 0;
    }

    /// <summary>Retains the callback's native storage and managed target.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe uint AddRef(MfCallbackState* state)
    {
        return (uint)Interlocked.Increment(ref state->References);
    }

    /// <summary>Releases native storage only after its final COM reference has returned.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe uint Release(MfCallbackState* state)
    {
        var remaining = Interlocked.Decrement(ref state->References);
        if (remaining == 0)
        {
            GCHandle.FromIntPtr(state->Handle).Free();
            NativeMemory.Free(state);
        }

        return (uint)remaining;
    }

    /// <summary>Accepts borrowed callback samples, retaining only the active request's sample.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int OnReadSample(MfCallbackState* state, int status, uint stream, uint flags, long timestamp,
        nint sample)
    {
        var target = Target(state);
        try
        {
            target.ReadCompleted(status, stream, flags, timestamp, sample);
        }
        catch (Exception error)
        {
            target.Failed(error);
        }

        return 0;
    }

    /// <summary>Acknowledges the source reader's completed flush operation.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int OnFlush(MfCallbackState* state, uint stream)
    {
        var target = Target(state);
        try
        {
            target.Flushed(stream);
        }
        catch (Exception error)
        {
            target.Failed(error);
        }

        return 0;
    }

    /// <summary>Propagates native source event failures without allowing an exception across the COM ABI.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int OnEvent(MfCallbackState* state, uint stream, nint mediaEvent)
    {
        var target = Target(state);
        try
        {
            var status = MfNative.EventStatus(mediaEvent);
            if (status < 0)
            {
                target.Failed(Marshal.GetExceptionForHR(status)!);
            }
        }
        catch (Exception error)
        {
            target.Failed(error);
        }

        return 0;
    }
}
