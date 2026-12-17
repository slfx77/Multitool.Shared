// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Appends the world viewer probe's checks to a new JSON-lines receipt, one object per line.</summary>
/// <remarks>
///     The receipt is created with <see cref="FileMode.CreateNew" />, so an earlier run is never overwritten. Every line
///     carries the check name, whether it passed (or that it was skipped), optional detail, a sequence number and a
///     timestamp. Lines are flushed as they are written, so a crash keeps every earlier observation.
/// </remarks>
internal sealed class WorldViewerProbeTrace : IDisposable
{
    private readonly StreamWriter _writer;
    private long _sequence;

    /// <summary>Creates the receipt.</summary>
    /// <param name="path">A new file in an existing directory.</param>
    /// <exception cref="IOException">The file already exists.</exception>
    internal WorldViewerProbeTrace(string path)
    {
        FullPath = Path.GetFullPath(path);
        _writer = new StreamWriter(new FileStream(FullPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            { AutoFlush = true };
    }

    /// <summary>Gets the receipt's full path.</summary>
    internal string FullPath { get; }

    /// <summary>Gets the number of checks recorded.</summary>
    internal int Checks { get; private set; }

    /// <summary>Gets the number of failed checks.</summary>
    internal int Failures { get; private set; }

    /// <summary>Gets the number of receipt lines that could not be written.</summary>
    internal int WriteFailures { get; private set; }

    /// <summary>Closes the receipt.</summary>
    public void Dispose()
    {
        _writer.Dispose();
    }

    /// <summary>Records one check.</summary>
    /// <param name="name">The stable check name.</param>
    /// <param name="passed">The observed result.</param>
    /// <param name="detail">Optional observed values.</param>
    /// <returns>The observed result.</returns>
    internal bool Check(string name, bool passed, string? detail = null)
    {
        Checks++;
        if (!passed) Failures++;
        Write(new JsonObject { ["name"] = name, ["passed"] = passed, ["detail"] = detail });
        return passed;
    }

    /// <summary>Records a behavior this probe deliberately does not exercise, and why.</summary>
    /// <param name="name">The stable name.</param>
    /// <param name="reason">Why it is not covered here.</param>
    internal void Skip(string name, string reason)
    {
        Write(new JsonObject { ["name"] = name, ["skipped"] = true, ["detail"] = reason });
    }

    /// <summary>Records an unexpected failure as a failed check.</summary>
    /// <param name="name">Where it happened.</param>
    /// <param name="failure">The exception.</param>
    internal void Fail(string name, Exception failure)
    {
        Check(name, false, failure.ToString());
    }

    /// <summary>Records the final summary line.</summary>
    /// <param name="completed">Whether every stage ran.</param>
    /// <param name="released">Whether the host and the graphics retired.</param>
    internal void Complete(bool completed, bool released)
    {
        Write(new JsonObject
        {
            ["name"] = "completed", ["passed"] = completed && released && Failures == 0, ["checks"] = Checks,
            ["failures"] = Failures, ["released"] = released
        });
    }

    /// <summary>Writes one line with its sequence and timestamp.</summary>
    /// <param name="line">The line.</param>
    private void Write(JsonObject line)
    {
        try
        {
            line["sequence"] = ++_sequence;
            line["timestamp"] = Stopwatch.GetTimestamp();
            _writer.WriteLine(line.ToJsonString());
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            WriteFailures++;
        }
    }
}
