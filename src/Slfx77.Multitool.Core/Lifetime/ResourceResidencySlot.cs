// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Retains exact current candidate and resident identities independently of dictionary callbacks.</summary>
/// <typeparam name="TKey">Complete source, occurrence and appearance identity within one cache domain.</typeparam>
/// <typeparam name="TResource">Resource whose final release requires caller-proven retirement.</typeparam>
internal sealed class ResourceResidencySlot<TKey, TResource> where TKey : notnull where TResource : class, IDisposable
{
    /// <summary>Creates a key slot before a reservation becomes observable.</summary>
    /// <param name="key">The immutable dictionary identity supplied by the caller.</param>
    internal ResourceResidencySlot(TKey key)
    {
        Key = key;
    }

    /// <summary>Gets the original key used to remove an empty slot.</summary>
    internal TKey Key { get; }

    /// <summary>Gets or sets whether this exact slot still belongs to the cache's current key domain.</summary>
    internal bool IsCurrent { get; set; } = true;

    /// <summary>Gets or sets the sole candidate allowed to publish into this slot.</summary>
    internal ResourceResidencyEntry<TKey, TResource>? Pending { get; set; }

    /// <summary>Gets or sets the resource available to new borrowers.</summary>
    internal ResourceResidencyEntry<TKey, TResource>? Resident { get; set; }
}
