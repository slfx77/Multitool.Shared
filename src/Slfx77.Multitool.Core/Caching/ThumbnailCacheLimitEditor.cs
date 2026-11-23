namespace Slfx77.Multitool.Core.Caching;

/// <summary>Decides when a slider's new thumbnail cache limit is applied; portable and independent of any UI framework.</summary>
/// <remarks>
///     A limit applies when the pointer releases the thumb, when the caller's 750 ms quiet timer elapses after a key
///     or value change, or when focus leaves the slider; never while the thumb is being dragged. Each commit returns
///     the newest value once; the caller applies only the newest pending limit. Use on one thread.
/// </remarks>
public sealed class ThumbnailCacheLimitEditor
{
    /// <summary>The quiet time after a key or value change before the limit applies.</summary>
    public static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(750);

    /// <summary>Starts at the limit currently in force.</summary>
    /// <param name="applied">The recorded limit.</param>
    public ThumbnailCacheLimitEditor(ThumbnailCacheLimit applied)
    {
        Applied = applied;
        Value = applied.Steps;
    }

    /// <summary>The last limit handed out for applying, or the recorded one.</summary>
    public ThumbnailCacheLimit Applied { get; private set; }

    /// <summary>The slider's current step count.</summary>
    public int Value { get; private set; }

    /// <summary>Whether the pointer is dragging the thumb.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Whether the slider shows a value that has not been applied.</summary>
    public bool HasPendingChange => Value != Applied.Steps;

    /// <summary>Records a slider value change.</summary>
    /// <param name="steps">The new step count, clamped to 0 to 1,024.</param>
    /// <returns>Whether the caller should (re)start its quiet timer; false while dragging or when nothing changed.</returns>
    public bool Change(int steps)
    {
        Value = Math.Clamp(steps, 0, ThumbnailCacheLimit.MaximumSteps);
        return !IsDragging && HasPendingChange;
    }

    /// <summary>Records that the pointer started dragging the thumb.</summary>
    public void BeginDrag()
    {
        IsDragging = true;
    }

    /// <summary>Records that the pointer released the thumb.</summary>
    /// <returns>The limit to apply now, or null when the value did not change.</returns>
    public ThumbnailCacheLimit? EndDrag()
    {
        IsDragging = false;
        return Commit();
    }

    /// <summary>Records that the quiet timer elapsed.</summary>
    /// <returns>The limit to apply now, or null while dragging or when nothing changed.</returns>
    public ThumbnailCacheLimit? QuietTimeElapsed()
    {
        return IsDragging ? null : Commit();
    }

    /// <summary>Records that keyboard focus left the slider.</summary>
    /// <returns>The limit to apply now, or null while dragging or when nothing changed.</returns>
    public ThumbnailCacheLimit? FocusLost()
    {
        return IsDragging ? null : Commit();
    }

    /// <summary>Resets to a measured limit, for example after an apply failed or another window changed it.</summary>
    /// <param name="recorded">The limit now in force.</param>
    /// <returns>Whether the slider value changed and must be redrawn.</returns>
    /// <remarks>A value the user is still editing (dragging, or changed and not yet committed) is kept.</remarks>
    public bool Reset(ThumbnailCacheLimit recorded)
    {
        var editing = IsDragging || HasPendingChange;
        Applied = recorded;
        if (editing || Value == recorded.Steps)
        {
            return false;
        }

        Value = recorded.Steps;
        return true;
    }

    /// <summary>Hands out the pending value once.</summary>
    private ThumbnailCacheLimit? Commit()
    {
        if (!HasPendingChange)
        {
            return null;
        }

        Applied = ThumbnailCacheLimit.FromSteps(Value);
        return Applied;
    }
}
