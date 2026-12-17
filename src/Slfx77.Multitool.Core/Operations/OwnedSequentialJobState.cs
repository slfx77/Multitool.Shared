namespace Slfx77.Multitool.Core.Operations;

/// <summary>Retains one admitted job until execution, callbacks, and its release attempt finish.</summary>
/// <typeparam name="TInput">The captured input type.</typeparam>
/// <typeparam name="TResult">The adapter result type.</typeparam>
/// <remarks>Cancellation fields use the controller's gate; accounting collections have one sequential worker.</remarks>
internal sealed class OwnedSequentialJobState<TInput, TResult>
{
    /// <summary>Creates private state before the controller publishes admission or invokes callbacks.</summary>
    /// <param name="owner">The controller that owns cancellation admission.</param>
    /// <param name="id">The reserved monotonic identity.</param>
    /// <param name="request">The existing immutable input plan and request observers.</param>
    /// <param name="inputOwner">The exclusive resource ownership transferred by successful admission.</param>
    /// <param name="predecessor">The completion including all preceding execution and cleanup.</param>
    internal OwnedSequentialJobState(OwnedSequentialJob<TInput, TResult> owner, long id,
        SequentialOperationRequest<TInput, TResult> request, IAsyncDisposable? inputOwner, Task predecessor)
    {
        Owner = owner;
        Id = id;
        Request = request;
        InputOwner = inputOwner;
        Predecessor = predecessor;
        Token = Cancellation.Token;
        Results = new List<SequentialOperationItemResult<TInput, TResult>>(request.Items.Count);
    }

    /// <summary>The controller whose gate protects cancellation admission.</summary>
    internal OwnedSequentialJob<TInput, TResult> Owner { get; }

    /// <summary>The admitted identity.</summary>
    internal long Id { get; }

    /// <summary>The captured input sequence and original request observers.</summary>
    internal SequentialOperationRequest<TInput, TResult> Request { get; }

    /// <summary>The exclusive input owner, or null for resources retained by the application.</summary>
    internal IAsyncDisposable? InputOwner { get; }

    /// <summary>The previous job's complete retirement; cleared after it is observed.</summary>
    internal Task Predecessor { get; set; }

    /// <summary>The internal token source, released after cancellation dispatch and registration drain.</summary>
    internal CancellationTokenSource Cancellation { get; } = new();

    /// <summary>The cached token passed unchanged to the item operation.</summary>
    internal CancellationToken Token { get; }

    /// <summary>The completion marker published before callback reentry becomes possible.</summary>
    internal TaskCompletionSource<OperationJobResult<TInput, TResult>> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The external token registration, detached asynchronously before token-source retirement.</summary>
    internal CancellationTokenRegistration ExternalRegistration { get; set; }

    /// <summary>The already-published asynchronous cancellation callback completion.</summary>
    internal Task<Exception?> CancellationCompletion { get; set; } = Task.FromResult<Exception?>(null);

    /// <summary>Whether one cancellation dispatch has been admitted under the controller gate.</summary>
    internal bool CancellationRequested { get; set; }

    /// <summary>Whether retirement has closed further cancellation admission.</summary>
    internal bool CancellationClosed { get; set; }

    /// <summary>Confirmed handler returns, appended before the batch's post-handler cancellation check.</summary>
    internal List<SequentialOperationItemResult<TInput, TResult>> Results { get; }

    /// <summary>Progress listener failures contained by the one sequential worker.</summary>
    internal List<Exception> PresentationFailures { get; } = [];
}
