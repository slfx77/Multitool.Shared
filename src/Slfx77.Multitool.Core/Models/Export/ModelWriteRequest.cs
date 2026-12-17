namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Supplies an already admitted writer plan and its preplanned destination.</summary>
public sealed class ModelWriteRequest
{
    /// <summary>Retains the plan and canonicalizes an explicitly absolute output path without filesystem changes.</summary>
    /// <param name="plan">The exact plan; its document and external leases stay alive through writer retirement.</param>
    /// <param name="outputPath">The fully qualified final output file with the selected format's extension.</param>
    /// <param name="progress">Optional borrowed progress sink.</param>
    /// <exception cref="ArgumentException">The path is relative or has the wrong extension.</exception>
    public ModelWriteRequest(ModelWritePlan plan, string outputPath, IProgress<ModelWriteProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!Path.IsPathFullyQualified(outputPath) ||
            !StringComparer.OrdinalIgnoreCase.Equals(Path.GetExtension(outputPath), "." + plan.Options.Format))
        {
            throw new ArgumentException(
                "A model output requires an absolute path with the selected format's extension.", nameof(outputPath));
        }

        Plan = plan;
        OutputPath = Path.GetFullPath(outputPath);
        Progress = progress;
    }

    /// <summary>The source-bound plan; no replacement document can be supplied at write time.</summary>
    public ModelWritePlan Plan { get; }

    /// <summary>The normalized absolute final destination.</summary>
    public string OutputPath { get; }

    /// <summary>The optional borrowed progress sink.</summary>
    public IProgress<ModelWriteProgress>? Progress { get; }
}
