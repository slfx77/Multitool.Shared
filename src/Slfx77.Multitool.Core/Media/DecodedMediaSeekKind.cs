namespace Slfx77.Multitool.Core.Media;

/// <summary>The decoder's implemented method of reaching another presentation position.</summary>
public enum DecodedMediaSeekKind
{
    /// <summary>The selected streams cannot be repositioned.</summary>
    None,

    /// <summary>Repositioning reconstructs state by replaying earlier samples.</summary>
    Replay,

    /// <summary>Repositioning uses an index or directly addressable samples.</summary>
    Indexed
}
