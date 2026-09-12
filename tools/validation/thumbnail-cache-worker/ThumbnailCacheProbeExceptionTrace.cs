using System.Runtime.ExceptionServices;
using System.Text.Json;

/// <summary>Optionally records bounded storage failures before the production cache reduces them to LastError.</summary>
/// <remarks>Enable only for validation with MULTITOOL_THUMBNAIL_PROBE_EXCEPTION_TRACE=1. Windows sharing
/// violations are excluded, including a terminal lease timeout. Reporting is best effort and never replaces
/// the original storage failure. This listener does not alter cache results or acceptance requirements.</remarks>
internal sealed class ThumbnailCacheProbeExceptionTrace : IDisposable
{
    private const int SharingViolation = unchecked((int)0x80070020);
    private readonly bool _enabled;
    private int _reported;
    [ThreadStatic] private static bool _reporting;

    /// <summary>Subscribes only when explicitly enabled for this worker process.</summary>
    public ThumbnailCacheProbeExceptionTrace()
    {
        _enabled = Environment.GetEnvironmentVariable("MULTITOOL_THUMBNAIL_PROBE_EXCEPTION_TRACE") == "1";
        if (_enabled) AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;
    }

    /// <summary>Detaches the optional listener when the worker completes or fails.</summary>
    public void Dispose()
    {
        if (_enabled) AppDomain.CurrentDomain.FirstChanceException -= OnFirstChanceException;
    }

    /// <summary>Writes at most sixteen bounded exception records while preventing recursive reporting.</summary>
    private void OnFirstChanceException(object? sender, FirstChanceExceptionEventArgs args)
    {
        var error = args.Exception;
        if (_reporting || error is not (IOException or UnauthorizedAccessException) ||
            error.HResult == SharingViolation || Interlocked.Increment(ref _reported) > 16) return;
        _reporting = true;
        try
        {
            var detail = error.ToString();
            Console.Error.WriteLine(JsonSerializer.Serialize(new { kind = "storage-first-chance",
                error = error.GetType().Name, hresult = error.HResult,
                detail = detail.Length <= 8192 ? detail : detail[..8192] }));
        }
        catch (Exception)
        {
            // A failed diagnostic sink or exception formatter must not escape a first-chance callback.
            // The worker still reports the original operation result through its ordinary protocol.
        }
        finally { _reporting = false; }
    }
}
