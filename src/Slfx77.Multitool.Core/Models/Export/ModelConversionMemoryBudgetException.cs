using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>A reader exceeded an optional smaller estimate and can retry under its original conservative admission.</summary>
/// <param name="message">The reason that the bounded read needs its original reservation.</param>
/// <param name="innerException">The allocation limit reported by the source reader.</param>
/// <param name="prepareRetry">Pins the original source identities on the fresh, fully admitted read context.</param>
public sealed class ModelConversionMemoryBudgetException(string message, Exception innerException, Action<ModelReadContext> prepareRetry)
    : Exception(message, innerException)
{
    internal Action<ModelReadContext> PrepareRetry { get; } = prepareRetry ?? throw new ArgumentNullException(nameof(prepareRetry));
}
