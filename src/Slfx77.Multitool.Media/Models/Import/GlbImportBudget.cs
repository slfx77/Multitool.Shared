namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Accounts conservatively for admitted payload and construction copies throughout one import.</summary>
internal sealed class GlbImportBudget
{
    private readonly long _maximum;
    private long _used;

    /// <summary>Creates an independent counter for the validated caller limit.</summary>
    /// <param name="maximum">The positive admitted payload ceiling.</param>
    internal GlbImportBudget(long maximum)
    {
        _maximum = maximum;
    }

    /// <summary>Admits a payload before allocation; retained buffers and temporary copies are both charged.</summary>
    /// <param name="bytes">Nonnegative additional bytes, calculated with checked arithmetic by the caller.</param>
    internal void Add(long bytes)
    {
        if (bytes < 0 || bytes > _maximum - _used)
        {
            throw new InvalidDataException($"GLB import exceeds its {_maximum} byte decoded-payload limit.");
        }

        _used += bytes;
    }
}
