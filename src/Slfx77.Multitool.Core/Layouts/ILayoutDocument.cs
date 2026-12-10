namespace Slfx77.Multitool.Core.Layouts;

/// <summary>A native layout whose pages share the same pixel dimensions.</summary>
public interface ILayoutDocument
{
    /// <summary>The number of pages. An empty document has zero pages.</summary>
    int PageCount { get; }

    /// <summary>A page's width in pixels.</summary>
    int Width { get; }

    /// <summary>A page's height in pixels.</summary>
    int Height { get; }

    /// <summary>Draws a zero-based page on a worker and returns tightly packed, premultiplied BGRA pixels.</summary>
    byte[] Draw(int pageIndex, CancellationToken cancellationToken);
}
