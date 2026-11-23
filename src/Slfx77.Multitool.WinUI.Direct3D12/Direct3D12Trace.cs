using System.Text.Json.Nodes;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Contains optional diagnostic failures so they cannot interrupt a native ownership transfer.</summary>
/// <param name="sink">Borrowed development sink, or null when native event recording is disabled.</param>
internal sealed class Direct3D12Trace(Action<string, JsonObject?>? sink)
{
    /// <summary>Gets or sets whether development-only boundary events are recorded.</summary>
    /// <remarks>
    ///     Ordinary runs stay quiet. Verbose recording exists to close the untraced window between a
    ///     layout callback and swap-chain reallocation, where a native fail-fast leaves no managed evidence.
    ///     It adds sink calls on the UI thread and is not part of any acceptance profile.
    /// </remarks>
    internal bool Verbose { get; set; }

    /// <summary>Gets the number of sink failures, independently from graphics failures.</summary>
    internal int FailureCount { get; private set; }

    /// <summary>Gets the last contained sink failure without invoking a second diagnostic callback.</summary>
    internal Exception? LastFailure { get; private set; }

    /// <summary>Records actual observations without allowing a sink exception to change graphics ownership.</summary>
    /// <param name="name">Invariant diagnostic event identifier.</param>
    /// <param name="details">Owned event fields, available for the sink to retain.</param>
    internal void Write(string name, JsonObject? details = null)
    {
        try
        {
            sink?.Invoke(name, details);
        }
        catch (Exception exception)
        {
            FailureCount++;
            LastFailure = exception;
        }
    }

    /// <summary>Records a development boundary event only while verbose recording is enabled.</summary>
    /// <param name="name">Invariant diagnostic event identifier.</param>
    /// <param name="details">Owned event fields, available for the sink to retain.</param>
    internal void WriteVerbose(string name, JsonObject? details = null)
    {
        if (Verbose)
        {
            Write(name, details);
        }
    }
}
