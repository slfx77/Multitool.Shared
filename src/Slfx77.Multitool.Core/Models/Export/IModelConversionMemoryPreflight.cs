using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Refines a conversion estimate from source headers whose reads are independently bounded.</summary>
public interface IModelConversionMemoryPreflight
{
    /// <summary>Only select inputs whose opening and header inspection can safely precede model admission.</summary>
    bool Applies(ModelOutputItem item, IReadOnlyDictionary<string, string> readerOptions);

    /// <summary>Captures enforced bounds in this read's cache and leaves its primary stream at its original position.</summary>
    ValueTask<ModelMemoryEstimate> PrepareAsync(ModelReadContext context, ModelMemoryEstimate conservative,
        CancellationToken cancellationToken);
}
