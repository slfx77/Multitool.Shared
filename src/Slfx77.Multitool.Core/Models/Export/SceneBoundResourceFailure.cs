// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Distinguishes bounded proof-resource refusal from a window arithmetic premise that subdivision might resolve.</summary>
/// <remarks>
///     Preserves the existing exact <see cref="NotSupportedException" /> type, message and optional inner
///     exception. Callers classify the explicit marker instead of matching human-readable exception messages.
/// </remarks>
public static class SceneBoundResourceFailure
{
    /// <summary>Stable exception-data key whose Boolean true value identifies an explicitly marked resource refusal.</summary>
    public const string DataKey = "Slfx77.Multitool.SceneBounds.ResourceFailure";

    /// <summary>Creates the existing unsupported-operation exception with a machine-readable resource marker.</summary>
    /// <param name="message">The unchanged descriptive refusal message.</param>
    /// <param name="innerException">The original failure when preserving a contextual wrapper.</param>
    /// <returns>An exact NotSupportedException, with its resource marker set before publication.</returns>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    public static NotSupportedException Create(string message, Exception? innerException = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        var failure = new NotSupportedException(message, innerException);
        failure.Data[DataKey] = true;
        return failure;
    }

    /// <summary>Tests explicit resource identity without changing or interpreting any exception message.</summary>
    /// <param name="exception">The observed failure, or null.</param>
    /// <returns>True only for an unsupported-operation exception carrying the explicit Boolean marker.</returns>
    public static bool IsResourceFailure(Exception? exception)
    {
        return exception is NotSupportedException && exception.Data[DataKey] is true;
    }
}
