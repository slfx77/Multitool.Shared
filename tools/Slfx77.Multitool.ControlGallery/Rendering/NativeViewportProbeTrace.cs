using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Writes explicit native fixture evidence without relying on JSON reflection or application diagnostics.</summary>
internal sealed class NativeViewportProbeTrace : IDisposable
{
    private readonly StreamWriter _writer;
    private long _sequence;
    /// <summary>Gets diagnostic write failures separately from successful native ownership operations.</summary>
    internal int FailureCount { get; private set; }
    /// <summary>Gets the last evidence-writing failure without invoking another fallible diagnostic sink.</summary>
    internal Exception? LastFailure { get; private set; }

    /// <summary>Creates one new, caller-selected trace file which remains readable by the native harness.</summary>
    /// <param name="path">New local JSON-lines output path.</param>
    internal NativeViewportProbeTrace(string path)
    {
        _writer = new StreamWriter(new FileStream(Path.GetFullPath(path), FileMode.CreateNew,
            FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    }

    /// <summary>Appends an invariant event and its actual native observations.</summary>
    /// <param name="name">Stable diagnostic event identifier.</param>
    /// <param name="details">Owned diagnostic fields; this method adds sequence and process timing.</param>
    internal void Write(string name, JsonObject? details = null)
    {
        try
        {
            details ??= new JsonObject();
            details["event"] = name;
            details["sequence"] = ++_sequence;
            details["timestamp"] = Stopwatch.GetTimestamp();
            details["processId"] = Environment.ProcessId;
            details["threadId"] = Environment.CurrentManagedThreadId;
            _writer.WriteLine(details.ToJsonString());
        }
        catch (Exception exception)
        {
            // Diagnostic failure must not interrupt an already completed ownership transfer.
            FailureCount++;
            LastFailure = exception;
        }
    }

    /// <summary>Flushes and closes only this fixture's evidence file.</summary>
    public void Dispose() => _writer.Dispose();
}
