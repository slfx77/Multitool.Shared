namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Marks an application-owned cache scope used by exactly one model read and its companion work.</summary>
/// <remarks>
///     The operation creates a fresh scope for each item, retains it until reading and companion work stop,
///     then awaits disposal on success, failure or cancellation. The read context and reader only borrow it.
///     Implementations expose their own cache APIs and account for retained bytes through the application's existing
///     resource registry. This interface never acquires a source/session lease or transfers source ownership.
/// </remarks>
public interface IModelReadCacheScope : IAsyncDisposable
{
}
