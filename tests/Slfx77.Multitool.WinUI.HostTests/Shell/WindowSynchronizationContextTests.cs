// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.WinUI.Shell;
using Xunit;

namespace Slfx77.Multitool.WinUI.HostTests.Shell;

/// <summary>What reaches a window thread while it waits for another thread.</summary>
public sealed partial class WindowSynchronizationContextTests
{
    private const uint Probe = 0x8001;
    private const int WindowProcedureIndex = -4;
    private const nint MessageOnly = -3;

    private delegate nint WindowProcedure(nint window, uint message, nint w, nint l);

    /// <summary>
    ///     A message sent during the wait arrives after it. With WinUI's own context it arrives during the wait, which
    ///     in the middle of a layout pass ends the process; that case shows that this check can tell the difference.
    /// </summary>
    /// <param name="kind">What the thread waits for.</param>
    /// <param name="own">Whether the thread has this library's context instead of WinUI's.</param>
    /// <returns>A task that completes when the window thread ends.</returns>
    [Theory]
    [InlineData("lock", true)]
    [InlineData("lock", false)]
    [InlineData("object", true)]
    [InlineData("object", false)]
    [InlineData("event", true)]
    [InlineData("event", false)]
    public Task AMessageSentDuringAWaitArrivesAfterIt(string kind, bool own) => OnWindowThreadAsync(own, () =>
    {
        var gate = new Lock();
        var monitor = new object();
        using var finished = new ManualResetEventSlim();
        using var held = new ManualResetEventSlim();
        var waiting = false;
        bool? arrivedInWait = null;
        WindowProcedure procedure = (window, message, w, l) =>
        {
            if (message == Probe)
            {
                arrivedInWait = Volatile.Read(ref waiting);
            }

            return DefWindowProcW(window, message, w, l);
        };
        var window = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, MessageOnly, 0, 0, 0);
        Assert.NotEqual(0, window);
        SetWindowLongPtrW(window, WindowProcedureIndex, Marshal.GetFunctionPointerForDelegate(procedure));
        var sender = new Thread(() => SendMessageTimeoutW(window, Probe, 0, 0, 0, 10_000, out _));
        var send = () =>
        {
            held.Set();
            Thread.Sleep(100);
            sender.Start();
            Thread.Sleep(400);
        };
        var holder = new Thread(() => Hold(kind, gate, monitor, finished, send));
        holder.Start();
        SpinWait.SpinUntil(() => held.IsSet);

        Volatile.Write(ref waiting, true);
        Wait(kind, gate, monitor, finished);
        Volatile.Write(ref waiting, false);

        // Receives what was sent meanwhile.
        for (var turn = 0; arrivedInWait is null && turn < 500; turn++)
        {
            PeekMessageW(out _, 0, 0, 0, 0);
            Thread.Sleep(10);
        }

        holder.Join();
        DestroyWindow(window);
        GC.KeepAlive(procedure);
        Assert.Equal(!own, arrivedInWait);
    });

    /// <summary>A wait ends with the signaled handle's index, or with Windows' timeout value.</summary>
    /// <returns>A task that completes when the window thread ends.</returns>
    [Fact]
    public Task AWaitReportsItsHandleOrItsTimeout() => OnWindowThreadAsync(true, () =>
    {
        using var first = new ManualResetEvent(false);
        using var second = new ManualResetEvent(true);
        Assert.Equal(1, WaitHandle.WaitAny([first, second], 5_000));
        Assert.Equal(WaitHandle.WaitTimeout, WaitHandle.WaitAny([first], 20));
        Assert.False(first.WaitOne(20));
        first.Set();
        Assert.True(first.WaitOne());
        Assert.IsType<WindowSynchronizationContext>(SynchronizationContext.Current!.CreateCopy());
    });

    /// <summary>Runs the body on another thread while the window thread waits for its end.</summary>
    private static void Hold(string kind, Lock gate, object monitor, ManualResetEventSlim finished, Action body)
    {
        switch (kind)
        {
            case "lock":
                lock (gate)
                {
                    body();
                }

                break;
            case "object":
                lock (monitor)
                {
                    body();
                }

                break;
            default:
                body();
                finished.Set();
                break;
        }
    }

    /// <summary>Waits on the window thread for what <see cref="Hold" /> holds.</summary>
    private static void Wait(string kind, Lock gate, object monitor, ManualResetEventSlim finished)
    {
        switch (kind)
        {
            case "lock":
                gate.Enter();
                gate.Exit();
                break;
            case "object":
                Monitor.Enter(monitor);
                Monitor.Exit(monitor);
                break;
            default:
                finished.Wait();
                break;
        }
    }

    private static Task OnWindowThreadAsync(bool own, Action check)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var controller = DispatcherQueueController.CreateOnCurrentThread();
                if (own)
                {
                    WindowSynchronizationContext.Install();
                }
                else
                {
                    SynchronizationContext.SetSynchronizationContext(
                        new DispatcherQueueSynchronizationContext(controller.DispatcherQueue));
                }

                check();
                controller.ShutdownQueue();
                done.TrySetResult();
            }
            catch (Exception failure)
            {
                done.TrySetException(failure);
            }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint W;
        public nint L;
        public uint Time;
        public int X;
        public int Y;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint CreateWindowExW(uint extended, string type, string? name, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    private static partial nint DefWindowProcW(nint window, uint message, nint w, nint l);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SendMessageTimeoutW(nint window, uint message, nint w, nint l, uint flags, uint timeout,
        out nint result);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);
}
