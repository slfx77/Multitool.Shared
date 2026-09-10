using System.Text.Json.Nodes;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Contains optional diagnostic failures so they cannot interrupt a native ownership transfer.</summary>
/// <param name="sink">Borrowed development sink, or null when native event recording is disabled.</param>
internal sealed class Direct3D12Trace(Action<string, JsonObject?>? sink)
{
    /// <summary>Gets the number of sink failures, independently from graphics failures.</summary>
    internal int FailureCount { get; private set; }

    /// <summary>Gets the last contained sink failure without invoking a second diagnostic callback.</summary>
    internal Exception? LastFailure { get; private set; }

    /// <summary>Records actual observations without allowing a sink exception to change graphics ownership.</summary>
    /// <param name="name">Invariant diagnostic event identifier.</param>
    /// <param name="details">Owned event fields, available for the sink to retain.</param>
    internal void Write(string name, JsonObject? details = null)
    {
        try { sink?.Invoke(name, details); }
        catch (Exception exception)
        {
            FailureCount++;
            LastFailure = exception;
        }
    }
}
