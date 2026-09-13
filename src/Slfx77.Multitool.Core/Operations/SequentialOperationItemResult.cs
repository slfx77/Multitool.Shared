namespace Slfx77.Multitool.Core.Operations;

/// <summary>Associates an unchanged adapter result with its exact planned occurrence.</summary>
/// <typeparam name="TInput">The input and output plan type.</typeparam>
/// <typeparam name="TResult">The adapter's result type.</typeparam>
/// <param name="Index">Zero-based position; equal display names remain separate occurrences.</param>
/// <param name="Input">The original planned item, retaining relative path and provenance when supplied by the adapter.</param>
/// <param name="Result">The returned success or expected-failure result.</param>
public sealed record SequentialOperationItemResult<TInput, TResult>(int Index, TInput Input, TResult Result);
