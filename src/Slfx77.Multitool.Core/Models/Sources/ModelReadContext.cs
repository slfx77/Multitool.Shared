namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Borrowed per-item read dependencies, with no source, stream, resolver or cache ownership transfer.</summary>
public sealed class ModelReadContext
{
    /// <summary>Borrows a readable input and a fresh caller-owned cache scope for one exact occurrence.</summary>
    /// <param name="item">The retained source occurrence supplied to the reader.</param>
    /// <param name="input">Caller-owned readable stream positioned at source start; the reader must leave it open.</param>
    /// <param name="cacheScope">A fresh per-item scope disposed by the operation after all companion work stops.</param>
    /// <param name="nativeDetail">The explicitly requested native byte retention level.</param>
    /// <param name="appOptions">Opaque application strings copied into a bounded immutable ordinal snapshot.</param>
    /// <param name="companionResolver">Borrowed resolver; null uses existing retained-source sibling/basename resolution.</param>
    /// <param name="purpose">
    ///     Conversion by default; inspection retains encoded images, while preview prepares display pixels
    ///     without requiring known physical units.
    /// </param>
    /// <exception cref="ArgumentException">The input is unreadable, positioned past its start, or an option/detail is invalid.</exception>
    public ModelReadContext(ModelSourceItem item, Stream input, IModelReadCacheScope cacheScope,
        ModelNativeDetail nativeDetail = ModelNativeDetail.Metadata,
        IReadOnlyDictionary<string, string>? appOptions = null, ModelCompanionResolver? companionResolver = null,
        ModelReadPurpose purpose = ModelReadPurpose.Conversion)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(cacheScope);
        if (!input.CanRead || (input.CanSeek && input.Position != 0))
        {
            throw new ArgumentException("The borrowed input must be readable at source start.", nameof(input));
        }

        if (!Enum.IsDefined(nativeDetail))
        {
            throw new ArgumentOutOfRangeException(nameof(nativeDetail));
        }

        if (!Enum.IsDefined(purpose))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose));
        }

        Item = item;
        Input = input;
        CacheScope = cacheScope;
        NativeDetail = nativeDetail;
        Purpose = purpose;
        AppOptions = ModelOptionBag.Copy(appOptions);
        CompanionResolver = companionResolver ?? ResolveWithinSourceAsync;
    }

    /// <summary>The exact retained occurrence associated with this read.</summary>
    public ModelSourceItem Item { get; }

    /// <summary>The borrowed native input; the operation opens and disposes it once around the read.</summary>
    public Stream Input { get; }

    /// <summary>The borrowed per-item cache scope; never a global cache or source owner.</summary>
    public IModelReadCacheScope CacheScope { get; }

    /// <summary>The native raw-byte retention policy.</summary>
    public ModelNativeDetail NativeDetail { get; }

    /// <summary>
    ///     The read's purpose; inspection retains encoded images, while preview prepares pixels and may retain unknown
    ///     physical units.
    /// </summary>
    public ModelReadPurpose Purpose { get; }

    /// <summary>Immutable opaque application options, interpreted only by the application's reader.</summary>
    public IReadOnlyDictionary<string, string> AppOptions { get; }

    /// <summary>The borrowed resolver; all returned source owners stay retained by its caller.</summary>
    public ModelCompanionResolver CompanionResolver { get; }

    /// <summary>Resolves every candidate within the owner's already-retained source using the existing policy.</summary>
    private static async ValueTask<IReadOnlyList<ModelSourceItem>> ResolveWithinSourceAsync(ModelSourceItem owner,
        string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await Assets.CompanionResolver.FindAsync(owner.Source, owner.Reference, name, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var items = new ModelSourceItem[entries.Count];
        for (var index = 0; index < entries.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            items[index] = new ModelSourceItem(owner.Source, entries[index]);
        }

        return Array.AsReadOnly(items);
    }
}
