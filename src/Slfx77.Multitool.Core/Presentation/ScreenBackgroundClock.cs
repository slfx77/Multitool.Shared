// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Checks a screen background source's clock declaration and converts its rate to a tick interval.</summary>
/// <remarks>
///     Hosts check a source with <see cref="Validate" /> before they show it or capture it, so a source that declares a
///     rate or a first frame outside its domain fails visibly instead of drawing at a guessed frame.
/// </remarks>
public static class ScreenBackgroundClock
{
    /// <summary>The largest rate a source may declare, in frames a second.</summary>
    public const double MaximumFramesPerSecond = 1000;

    /// <summary>Rejects a source whose rate or first frame lies outside its domain.</summary>
    /// <param name="source">The source to check.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <see cref="IScreenBackgroundSource.FramesPerSecond" /> is not finite or lies outside 0 to
    ///     <see cref="MaximumFramesPerSecond" />, or <see cref="IScreenBackgroundSource.FirstFrame" /> is negative.
    /// </exception>
    public static void Validate(IScreenBackgroundSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rate = source.FramesPerSecond;
        if (!double.IsFinite(rate) || rate < 0 || rate > MaximumFramesPerSecond)
        {
            var name = source.GetType().FullName;
            throw new ArgumentException(
                $"The screen background source {name} declares a rate outside 0 to 1,000 frames a second.",
                nameof(source));
        }

        if (source.FirstFrame < 0)
        {
            throw new ArgumentException(
                $"The screen background source {source.GetType().FullName} declares a negative first frame.",
                nameof(source));
        }
    }

    /// <summary>Gets the time between two ticks of a source that advances with time.</summary>
    /// <param name="source">A source declaring a positive rate.</param>
    /// <returns>One over the source's rate, at least one millisecond.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source's declaration is invalid, or its rate is zero.</exception>
    public static TimeSpan Interval(IScreenBackgroundSource source)
    {
        Validate(source);
        var rate = source.FramesPerSecond;
        if (rate <= 0)
        {
            throw new ArgumentException(
                $"The screen background source {source.GetType().FullName} does not advance with time.",
                nameof(source));
        }

        return TimeSpan.FromSeconds(1 / rate);
    }
}
