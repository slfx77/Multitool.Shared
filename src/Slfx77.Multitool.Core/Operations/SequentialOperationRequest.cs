namespace Slfx77.Multitool.Core.Operations;

/// <summary>A fixed ordered job plan whose source resources remain owned by its caller until execution finishes.</summary>
/// <typeparam name="TInput">An adapter's input, options, planned output and source identity.</typeparam>
/// <typeparam name="TResult">The adapter's unchanged per-item result, including expected failures.</typeparam>
public sealed class SequentialOperationRequest<TInput, TResult>
{
    /// <summary>Copies the input sequence and retains synchronous observers without capturing a synchronization context.</summary>
    /// <param name="items">The finite plan; item objects and their borrowed resources must remain valid during execution.</param>
    /// <param name="starting">Called immediately before each handler; index is zero-based.</param>
    /// <param name="completed">Called after the handler returns and cancellation is checked, before starting the next item.</param>
    /// <exception cref="ArgumentNullException">The input sequence is null.</exception>
    /// <remarks>
    ///     Observers run on the execution thread and must not be async-void. They may cancel or throw; their exceptions
    ///     stop the job without rollback.
    /// </remarks>
    public SequentialOperationRequest(IEnumerable<TInput> items, Action<int, TInput>? starting = null,
        Action<SequentialOperationItemResult<TInput, TResult>>? completed = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = Array.AsReadOnly(items.ToArray());
        Starting = starting;
        Completed = completed;
    }

    /// <summary>The independent collection snapshot; referenced item contents are not deep-copied.</summary>
    public IReadOnlyList<TInput> Items { get; }

    /// <summary>The synchronous pre-item observer, or null.</summary>
    public Action<int, TInput>? Starting { get; }

    /// <summary>The synchronous completion observer, or null.</summary>
    public Action<SequentialOperationItemResult<TInput, TResult>>? Completed { get; }
}
