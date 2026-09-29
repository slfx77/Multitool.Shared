namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Records one retired model execution without discarding a returned publication during a late stop request.</summary>
/// <typeparam name="T">The operation's item result.</typeparam>
public sealed class ModelMemoryRunResult<T>
{
    /// <summary>Freezes the retired action's value, fault and independent stop observations.</summary>
    internal ModelMemoryRunResult(T? result, Exception? failure, bool admitted, bool canceled,
        bool memoryPressure, ModelMemoryUsage usage)
    {
        Result = result;
        Failure = failure;
        Admitted = admitted;
        Canceled = canceled;
        MemoryPressure = memoryPressure;
        Usage = usage;
    }

    /// <summary>
    ///     The action's returned value, retained even when cancellation or pressure was observed after it committed
    ///     output.
    /// </summary>
    public T? Result { get; }

    /// <summary>An observation, action or cancellation-callback failure; null for an ordinary requested stop.</summary>
    public Exception? Failure { get; }

    /// <summary>Whether the fixed admission requirement was met before action execution was considered.</summary>
    public bool Admitted { get; }

    /// <summary>Whether the caller requested cancellation before retirement completed.</summary>
    public bool Canceled { get; }

    /// <summary>
    ///     Whether admission timed out or running work crossed the 2 GiB reserve; the batch must stop admitting further
    ///     items.
    /// </summary>
    public bool MemoryPressure { get; }

    /// <summary>The estimate, wait duration and observed process/system bounds.</summary>
    public ModelMemoryUsage Usage { get; }
}
