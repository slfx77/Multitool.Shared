// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Direct3D12;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Holds a real direct queue behind a CPU-signaled fence with bounded emergency release.</summary>
/// <param name="device">Borrowed device retained until the enclosing probe proves queue retirement.</param>
internal sealed class NativeProbeQueueGate(Direct3D12Device device) : IDisposable
{
    private readonly ManualResetEventSlim _release = new();
    private ID3D12Fence? _fence;
    private Thread? _worker;
    private int _delay;
    private int _forced;
    private Exception? _failure;
    private bool _disposed;

    /// <summary>Gets whether the independent three-second watchdog had to release a stuck test.</summary>
    internal bool ForcedOpen => Volatile.Read(ref _forced) != 0;

    /// <summary>Gets the actual native gate state, independently of the recorder's completion fence.</summary>
    internal bool IsOpen => _fence?.CompletedValue >= 1;

    /// <summary>Starts the safety worker before queueing the native wait; the containing probe already owns this gate.</summary>
    internal void Block()
    {
        if (_fence is not null) throw new InvalidOperationException("A probe gate is one-shot.");
        _fence = device.Device.CreateFence<ID3D12Fence>();
        _worker = new Thread(ReleaseWhenRequested) { IsBackground = true };
        _worker.Start();
        device.Queue.Wait(_fence, 1).CheckError();
    }

    /// <summary>Schedules release after the UI thread has had time to enter its production bank-reuse wait.</summary>
    internal void OpenAfterDelay()
    {
        Volatile.Write(ref _delay, 150);
        _release.Set();
    }

    /// <summary>Opens a started gate immediately, including when a probe assertion or cancellation fails.</summary>
    internal void Open()
    {
        Volatile.Write(ref _delay, 0);
        _release.Set();
        _fence?.Signal(1);
    }

    /// <summary>Signals from a dedicated CPU thread so UI-thread native fence waits cannot prevent safe release.</summary>
    private void ReleaseWhenRequested()
    {
        try
        {
            if (!_release.Wait(TimeSpan.FromSeconds(3))) Interlocked.Exchange(ref _forced, 1);
            var delay = Volatile.Read(ref _delay);
            if (delay > 0) Thread.Sleep(delay);
            _fence!.Signal(1);
        }
        catch (Exception error) { _failure = error; }
    }

    /// <summary>Joins the worker after caller-proven queue retirement before releasing its native fence.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        Open();
        if (_worker is not null && !_worker.Join(TimeSpan.FromSeconds(5)))
#pragma warning disable S3877 // Retain the fence and wait handle while the worker may still use them; the owner retries cleanup.
            throw new InvalidOperationException("The bounded probe queue gate did not stop.");
#pragma warning restore S3877
        _worker = null;
        _fence?.Dispose();
        _fence = null;
        _release.Dispose();
        _disposed = true;
        if (_failure is not null) throw new InvalidOperationException("The probe queue gate failed.", _failure);
    }
}
