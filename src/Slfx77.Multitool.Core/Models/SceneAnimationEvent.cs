// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains one signed source event time and its opaque original text without interpreting game commands.</summary>
/// <remarks>
///     Order and duplicate events belong to the containing clip. Text preserves its exact UTF-16 code units,
///     including empty strings, whitespace, CRLF and unpaired surrogates. Native state retains original encoded bytes.
/// </remarks>
public sealed class SceneAnimationEvent
{
    /// <summary>Copies one finite signed event time and unchanged text.</summary>
    /// <param name="timeSeconds">The finite original time, without normalization to a clip origin.</param>
    /// <param name="text">The exact opaque text, including empty or malformed UTF-16 content.</param>
    /// <exception cref="ArgumentOutOfRangeException">The event time is nonfinite.</exception>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public SceneAnimationEvent(float timeSeconds, string text)
    {
        if (!float.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds));
        }

        ArgumentNullException.ThrowIfNull(text);
        TimeSeconds = timeSeconds;
        Text = text;
    }

    /// <summary>The original signed finite event time.</summary>
    public float TimeSeconds { get; }

    /// <summary>The unchanged opaque event string.</summary>
    public string Text { get; }
}
