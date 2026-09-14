// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Retains an admitted export's portable outcome even if native progress or terminal presentation fails.</summary>
/// <typeparam name="TInput">The application adapter's captured input and output plan.</typeparam>
/// <remarks>Input ownership follows <see cref="Operation"/>. Native display errors do not change confirmed writes or hide a returned failed input owner.</remarks>
public sealed class ExportPresentationResult<TInput>
{
    /// <summary>Freezes native display failures without replacing the original shared terminal result.</summary>
    /// <param name="operation">The original result after complete processing and input retirement.</param>
    /// <param name="presentationFailures">Native errors observed while this admission owned the display.</param>
    internal ExportPresentationResult(OperationJobResult<TInput, bool> operation, IReadOnlyList<Exception> presentationFailures)
    {
        Operation = operation;
        PresentationFailures = Array.AsReadOnly(presentationFailures.ToArray());
    }

    /// <summary>The original shared terminal result, including ownership returned after any failed release.</summary>
    public OperationJobResult<TInput, bool> Operation { get; }

    /// <summary>Native display failures in observation order, separate from processing or input retirement.</summary>
    public IReadOnlyList<Exception> PresentationFailures { get; }
}
