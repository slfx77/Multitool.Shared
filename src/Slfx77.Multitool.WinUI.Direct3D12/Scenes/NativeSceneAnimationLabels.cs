namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable presentation labels indexed by the original document animation ordinal.</summary>
/// <remarks>Labels never change authored names, clip identity, playback, capture state or exports.</remarks>
public sealed class NativeSceneAnimationLabels
{
    private readonly string?[] _labels;

    /// <summary>Copies one optional display label for every original document animation.</summary>
    /// <param name="labels">Labels in document order; null or blank entries retain the authored name.</param>
    /// <exception cref="ArgumentNullException">The label sequence is null.</exception>
    public NativeSceneAnimationLabels(IEnumerable<string?> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        _labels = labels.ToArray();
    }

    /// <summary>Gets the exact number of original animation slots represented by this snapshot.</summary>
    public int Count => _labels.Length;

    /// <summary>Resolves a caption without interpreting it as an animation identity.</summary>
    /// <param name="clipIndex">The original zero-based document animation index.</param>
    /// <param name="authoredName">Unchanged source name, including a valid empty or blank name.</param>
    /// <returns>The explicit nonblank label, or the exact authored name.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside this label snapshot.</exception>
    /// <exception cref="ArgumentNullException">The authored name is null.</exception>
    public string GetDisplayName(int clipIndex, string authoredName)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(clipIndex, _labels.Length);
        ArgumentNullException.ThrowIfNull(authoredName);
        var label = _labels[clipIndex];
        return string.IsNullOrWhiteSpace(label) ? authoredName : label;
    }

    /// <summary>Rejects a snapshot that cannot address every original animation in the adopted document.</summary>
    /// <param name="clipCount">The exact document animation count.</param>
    /// <exception cref="ArgumentException">The counts differ.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The supplied count is negative.</exception>
    internal void RequireClipCount(int clipCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipCount);
        if (clipCount != _labels.Length)
        {
            throw new ArgumentException("Animation display labels must match the document animation count.",
                nameof(clipCount));
        }
    }
}
