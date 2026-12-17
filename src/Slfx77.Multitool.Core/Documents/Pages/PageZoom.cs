// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Documents.Pages;

/// <summary>How large a page is shown: as wide as the view, whole in the view, or at a fixed scale.</summary>
public readonly record struct PageZoom
{
    private const double LeastFit = 0.5;
    private const double MostFit = 3;
    private const double Tolerance = 0.001;

    private PageZoom(bool whole, double? scale) => (Whole, Scale) = (whole, scale);

    /// <summary>The page fills the view's width.</summary>
    public static PageZoom FitWidth { get; } = new(false, null);

    /// <summary>The whole page shows, between half and three times its size.</summary>
    public static PageZoom FitPage { get; } = new(true, null);

    /// <summary>The choices a page bar offers, in order.</summary>
    public static IReadOnlyList<PageZoom> Choices { get; } = [FitWidth, FitPage, At(0.5), At(1), At(1.5), At(2), At(3)];

    /// <summary>Whether the whole page is fitted.</summary>
    public bool Whole { get; }

    /// <summary>The fixed scale, or null for the two fitted sizes.</summary>
    public double? Scale { get; }

    /// <summary>A fixed scale, where 1 is the page's own size.</summary>
    /// <param name="scale">The scale, above zero.</param>
    public static PageZoom At(double scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        return new PageZoom(false, scale);
    }

    /// <summary>The scale a page is drawn at.</summary>
    /// <param name="pageWidth">The page's own width.</param>
    /// <param name="pageHeight">The page's own height.</param>
    /// <param name="viewWidth">The width left for the page.</param>
    /// <param name="viewHeight">The height left for the page.</param>
    /// <returns>The scale; 1 while a size is not known yet.</returns>
    public double ScaleFor(double pageWidth, double pageHeight, double viewWidth, double viewHeight)
    {
        if (Scale is { } scale)
        {
            return scale;
        }
        if (!(pageWidth > 0 && pageHeight > 0 && viewWidth > 0 && viewHeight > 0))
        {
            return 1;
        }
        double wide = viewWidth / pageWidth;
        return Whole ? Math.Clamp(Math.Min(wide, viewHeight / pageHeight), LeastFit, MostFit) : wide;
    }

    /// <summary>The next fixed scale beyond the one shown, whichever choice gave that one.</summary>
    /// <param name="shown">The scale the page is drawn at now.</param>
    /// <param name="larger">Whether to look for a larger scale.</param>
    /// <returns>The choice, or null at the end of the list.</returns>
    public static PageZoom? Next(double shown, bool larger)
    {
        var beyond = Choices.Where(choice => choice.Scale is { } scale && (larger ? scale > shown + Tolerance : scale < shown - Tolerance));
        var found = larger ? beyond.Take(1) : beyond.TakeLast(1);
        return found.Select(choice => (PageZoom?)choice).FirstOrDefault();
    }
}
