namespace Slfx77.Multitool.Core.Operations;

/// <summary>Registers implemented operations without imposing game-specific types on shared code.</summary>
public sealed class CapabilityRegistry
{
    private readonly SortedDictionary<string, OperationCapability> _capabilities = new(StringComparer.Ordinal);

    /// <summary>Registers a unique capability before the application begins handling requests.</summary>
    /// <param name="capability">The implemented capability and its actual requirements.</param>
    public void Register(OperationCapability capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentException.ThrowIfNullOrWhiteSpace(capability.Id);
        if (!_capabilities.TryAdd(capability.Id, capability))
            throw new ArgumentException($"Capability '{capability.Id}' is already registered.", nameof(capability));
    }

    /// <summary>Returns a deterministic snapshot suitable for GUI menus and CLI capability output.</summary>
    /// <returns>The implemented capabilities in identifier order.</returns>
    public IReadOnlyList<OperationCapability> List()
    {
        return _capabilities.Values.ToArray();
    }

    /// <summary>Finds a capability by its invariant identifier.</summary>
    /// <param name="id">The operation identifier.</param>
    /// <returns>The capability, or null when the application does not implement it.</returns>
    public OperationCapability? Find(string id)
    {
        return _capabilities.GetValueOrDefault(id);
    }
}
