using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Rounds native presentation surfaces that ignore an ancestor border's corners.</summary>
public static class RoundedClipHelper
{
    /// <summary>Attaches NMT's composition rectangle clip and keeps it sized with the element.</summary>
    /// <param name="element">The presentation surface whose visual receives the clip.</param>
    /// <param name="radius">The finite, nonnegative radius in effective pixels.</param>
    /// <returns>An attachment the view owner disposes when it permanently retires the surface.</returns>
    /// <exception cref="ArgumentNullException">The element is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The radius is negative or nonfinite.</exception>
    public static IDisposable Apply(FrameworkElement element, float radius)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!float.IsFinite(radius) || radius < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius));
        }

        return new RoundedClipAttachment(element, radius);
    }
}
