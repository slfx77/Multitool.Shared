using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>The window thread's synchronization context, whose blocking waits deliver no window messages.</summary>
/// <remarks>
///     While a window thread waits for a lock or an event, .NET normally lets Windows deliver messages to it. WinUI may
///     be in the middle of a layout pass or an event at that moment, and a message that enters it a second time ends the
///     process with 0xC000027B (0x8000FFFF inside) and no managed exception. A lock shared with a worker is enough: a
///     tile that queues its thumbnail while the worker takes the queue's lock. With this context the thread only waits,
///     and the messages follow afterwards. Work posted to the dispatcher queue runs as with WinUI's own context.
///     The window thread must therefore never wait for a worker that needs an answer from this thread, through a sent
///     window message or an object bound to its apartment; nor for pending finalizers, which may release such objects.
///     .NET itself waits for them on this thread when the process ends, so <see cref="Start" /> removes the context as
///     soon as the application has ended.
/// </remarks>
public sealed partial class WindowSynchronizationContext : DispatcherQueueSynchronizationContext
{
    private const uint WaitFailed = 0xFFFFFFFF;
    private readonly DispatcherQueue _queue;

    /// <summary>Creates the context of a window thread.</summary>
    /// <param name="queue">The thread's dispatcher queue.</param>
    public WindowSynchronizationContext(DispatcherQueue queue) : base(queue)
    {
        _queue = queue;
        SetWaitNotificationRequired();
    }

    /// <summary>Runs an application on the calling thread with this context and returns when it has ended.</summary>
    /// <param name="createApplication">Creates the application object; WinUI keeps it.</param>
    /// <remarks>The thread's earlier context is restored on the way out, after a failure too.</remarks>
    public static void Start(Action createApplication)
    {
        ArgumentNullException.ThrowIfNull(createApplication);
        var before = Current;
        try
        {
            Application.Start(_ =>
            {
                Install();
                createApplication();
            });
        }
        finally
        {
            SetSynchronizationContext(before);
        }
    }

    /// <summary>Makes this the calling window thread's context, which must not outlast the thread's application.</summary>
    internal static void Install()
    {
        SetSynchronizationContext(new WindowSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
    }

    /// <inheritdoc />
    public override SynchronizationContext CreateCopy()
    {
        return new WindowSynchronizationContext(_queue);
    }

    /// <summary>Waits as .NET asks, without receiving messages.</summary>
    /// <param name="waitHandles">The handles to wait for.</param>
    /// <param name="waitAll">Whether all of them must be signaled.</param>
    /// <param name="millisecondsTimeout">The longest wait, or -1 for no limit.</param>
    /// <returns>The index of the signaled handle, or Windows' value for a timeout or an abandoned mutex.</returns>
    /// <exception cref="Win32Exception">Windows refused the wait.</exception>
    public override int Wait(nint[] waitHandles, bool waitAll, int millisecondsTimeout)
    {
        ArgumentNullException.ThrowIfNull(waitHandles);
        var result = WaitForMultipleObjectsEx((uint)waitHandles.Length, waitHandles, waitAll,
            unchecked((uint)millisecondsTimeout), false);
        return result != WaitFailed ? unchecked((int)result) : throw new Win32Exception();
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint WaitForMultipleObjectsEx(uint count, [In] nint[] handles,
        [MarshalAs(UnmanagedType.Bool)] bool waitAll, uint milliseconds, [MarshalAs(UnmanagedType.Bool)] bool alertable);
}
