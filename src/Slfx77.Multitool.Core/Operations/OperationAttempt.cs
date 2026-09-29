// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Retains either an operation's normal result or its original recoverable failure.</summary>
/// <typeparam name="TResult">The unchanged result type; a successful result may itself be null or false.</typeparam>
/// <remarks>
///     This container does not own or dispose the value or exception. Callers use <see cref="IsSuccess" />
///     to distinguish a completed operation from a failed attempt, independently of the value's meaning.
/// </remarks>
public sealed class OperationAttempt<TResult>
{
    /// <summary>Stores the outcome selected by one of the immutable factories.</summary>
    /// <param name="value">The normally returned value, or default for a failure.</param>
    /// <param name="failure">The original failure, or null for a normal return.</param>
    private OperationAttempt(TResult? value, Exception? failure)
    {
        Value = value;
        Failure = failure;
    }

    /// <summary>Gets the unchanged successful value, or default when the operation failed.</summary>
    public TResult? Value { get; }

    /// <summary>Gets the original recoverable exception, or null after a normal return.</summary>
    public Exception? Failure { get; }

    /// <summary>Gets whether the operation returned normally, including null or false results.</summary>
    public bool IsSuccess => Failure is null;

    /// <summary>Retains a normal return without copying or interpreting its value.</summary>
    /// <param name="value">The successful handler result, including any legitimate null or false.</param>
    /// <returns>An immutable successful attempt with no failure.</returns>
    internal static OperationAttempt<TResult> Succeeded(TResult value)
    {
        return new OperationAttempt<TResult>(value, null);
    }

    /// <summary>Retains an accepted failure without replacing or wrapping its original exception.</summary>
    /// <param name="failure">The nonnull original operation failure.</param>
    /// <returns>An immutable failed attempt whose value is default.</returns>
    /// <exception cref="ArgumentNullException">The failure is null.</exception>
    internal static OperationAttempt<TResult> Failed(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return new OperationAttempt<TResult>(default, failure);
    }
}
