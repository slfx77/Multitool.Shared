namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>A PlayStation or PlayStation 2 memory card opened for reading.</summary>
/// <remarks>
///     The card must stay open while its files are opened. A stream that was already opened does not need the card any
///     more. Nothing is ever written to the card.
/// </remarks>
public interface IMemoryCard : IDisposable
{
    /// <summary>Gets the saves in the order the card lists them.</summary>
    IReadOnlyList<MemoryCardSave> Saves { get; }
}
