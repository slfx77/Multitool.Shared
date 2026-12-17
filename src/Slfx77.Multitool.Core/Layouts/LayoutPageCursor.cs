namespace Slfx77.Multitool.Core.Layouts;

/// <summary>The current page and bounds of an opened layout document.</summary>
public readonly record struct LayoutPageCursor
{
    private LayoutPageCursor(int page, int pageCount)
    {
        Page = page;
        PageCount = pageCount;
    }

    /// <summary>The zero-based page index.</summary>
    public int Page { get; }

    /// <summary>The document's page count.</summary>
    public int PageCount { get; }

    /// <summary>The display page number, starting at one.</summary>
    public int Number => Page + 1;

    /// <summary>Whether another page precedes this page.</summary>
    public bool CanGoPrevious => Page > 0;

    /// <summary>Whether another page follows this page.</summary>
    public bool CanGoNext => Page + 1 < PageCount;

    /// <summary>Clamps a page request to the current document's bounds.</summary>
    public static LayoutPageCursor At(int requested, int pageCount)
    {
        var count = Math.Max(pageCount, 0);
        return new LayoutPageCursor(count == 0 ? 0 : Math.Clamp(requested, 0, count - 1), count);
    }

    /// <summary>Moves by the supplied number of pages if the result remains in bounds.</summary>
    public LayoutPageCursor? Step(int step)
    {
        var page = (long)Page + step;
        return page >= 0 && page < PageCount ? new LayoutPageCursor((int)page, PageCount) : null;
    }
}
