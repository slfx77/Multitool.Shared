namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Retains valid display scale and pending change notification, including transitions read before mounting.</summary>
internal sealed class ThumbnailScaleState
{
    private bool _changed;
    private double _value = 1;

    /// <summary>Reads an available native scale, retaining the last valid value when no usable root exists.</summary>
    /// <param name="availableScale">The current native root's scale, or null while unattached.</param>
    /// <returns>A finite positive scale, initially one.</returns>
    internal double Read(double? availableScale)
    {
        if (availableScale is { } scale && double.IsFinite(scale) && scale > 0)
        {
            _changed |= _value != scale;
            _value = scale;
        }

        return _value;
    }

    /// <summary>Consumes pending valid scale transitions only when the gallery observes a usable native root.</summary>
    /// <param name="availableScale">The current observed root's scale.</param>
    /// <returns>Whether the owning gallery should notify its consumers.</returns>
    internal bool Observe(double? availableScale)
    {
        if (availableScale is not { } scale || !double.IsFinite(scale) || scale <= 0)
        {
            return false;
        }

        Read(scale);
        if (!_changed)
        {
            return false;
        }

        _changed = false;
        return true;
    }
}
