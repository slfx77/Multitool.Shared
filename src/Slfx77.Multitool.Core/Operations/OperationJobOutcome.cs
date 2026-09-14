namespace Slfx77.Multitool.Core.Operations;

/// <summary>Describes execution and retirement of an admitted sequential job.</summary>
public enum OperationJobOutcome
{
    /// <summary>Every planned item returned and input retirement succeeded.</summary>
    Completed,

    /// <summary>The job stopped for its own cancellation without another execution or retirement failure.</summary>
    Canceled,

    /// <summary>Execution, cancellation dispatch, or input retirement failed.</summary>
    Faulted
}
