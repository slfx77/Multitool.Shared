namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Identifies parent rows and their following child rows in a grouped display list.</summary>
/// <remarks>Applications supply row identity and ordering; this marker does not own or retain rows.</remarks>
public interface IGroupedListEntry
{
    /// <summary>Gets whether this row belongs to the preceding parent row instead of starting a group.</summary>
    bool IsChildEntry { get; }
}
