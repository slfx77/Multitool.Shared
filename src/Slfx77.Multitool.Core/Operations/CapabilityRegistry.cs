namespace Slfx77.Multitool.Core.Operations;

/// <summary>Registers implemented operations without imposing game-specific types on shared code.</summary>
public sealed class CapabilityRegistry
{
    private readonly SortedDictionary<string, OperationCapability> _capabilities = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object> _executables = new(StringComparer.Ordinal);

    /// <summary>Registers a unique capability before the application begins handling requests.</summary>
    /// <param name="capability">The implemented capability and its actual requirements.</param>
    public void Register(OperationCapability capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentException.ThrowIfNullOrWhiteSpace(capability.Id);
        if (!_capabilities.TryAdd(capability.Id, capability))
        {
            throw new ArgumentException($"Capability '{capability.Id}' is already registered.", nameof(capability));
        }
    }

    /// <summary>Registers a descriptor and its executable under one unique invariant identifier.</summary>
    /// <typeparam name="TRequest">The exact accepted request type.</typeparam>
    /// <typeparam name="TResult">The exact returned result type.</typeparam>
    /// <param name="capability">The implemented operation and its actual platform requirements.</param>
    /// <param name="handler">The handler invoked by both GUI and CLI callers.</param>
    /// <exception cref="ArgumentException">The identifier is empty or is already registered.</exception>
    /// <exception cref="ArgumentNullException">The descriptor or handler is null.</exception>
    public void Register<TRequest, TResult>(OperationCapability capability,
        IExecutableOperation<TRequest, TResult> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var registration = new ExecutableOperationRegistration<TRequest, TResult>(handler);
        Register(capability);
        _executables.Add(capability.Id, registration);
    }

    /// <summary>Invokes an executable only when the requested contract matches its registered pair.</summary>
    /// <typeparam name="TRequest">The registered request type.</typeparam>
    /// <typeparam name="TResult">The registered result type.</typeparam>
    /// <param name="id">The invariant operation identifier.</param>
    /// <param name="request">The operation-specific request, passed unchanged to the handler.</param>
    /// <param name="cancellationToken">The invoking job's token, passed without linking browser cancellation.</param>
    /// <returns>The handler's task with its original result, cancellation or failure.</returns>
    /// <exception cref="NotSupportedException">The identifier has no executable registration.</exception>
    /// <exception cref="ArgumentException">The identifier is empty or the requested contract differs.</exception>
    public Task<TResult> ExecuteAsync<TRequest, TResult>(string id, TRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!_executables.TryGetValue(id, out var registration))
        {
            throw new NotSupportedException($"Operation '{id}' has no executable registration.");
        }

        if (registration is not ExecutableOperationRegistration<TRequest, TResult> typed)
        {
            throw new ArgumentException($"Operation '{id}' is registered with a different request/result contract.",
                nameof(id));
        }

        return typed.Handler.ExecuteAsync(request, cancellationToken);
    }

    /// <summary>Lists only descriptors that have an executable registration, in invariant identifier order.</summary>
    /// <returns>An independent snapshot that excludes descriptor-only entries.</returns>
    public IReadOnlyList<OperationCapability> ListExecutable()
    {
        return _capabilities.Values.Where(capability => _executables.ContainsKey(capability.Id)).ToArray();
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
