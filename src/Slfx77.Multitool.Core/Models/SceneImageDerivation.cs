namespace Slfx77.Multitool.Core.Models;

/// <summary>Records image-production provenance without asking a writer to execute application recipe names.</summary>
public sealed class SceneImageDerivation
{
    /// <summary>The maximum number of input occurrences retained by one derivation.</summary>
    public const int MaximumInputs = 65536;

    /// <summary>The maximum object-shaped diagnostic/recipe parameter text.</summary>
    public const int MaximumDetailsCharacters = 1024 * 1024;

    /// <summary>Snapshots exact input image indices, preserving order and repeated operands.</summary>
    /// <param name="recipe">Nonblank invariant producer recipe identity.</param>
    /// <param name="inputImageIndices">
    ///     Other document image indices in operand order. The owning source's Original
    ///     is an implicit local input; empty is permitted for local recovery or a procedural source.
    /// </param>
    /// <param name="detailsJson">Optional object-shaped parameters or loss counters, retained only as provenance.</param>
    /// <param name="reason">Optional explanation of recovery or derivation, preserved exactly.</param>
    /// <param name="payload">
    ///     Optional owned recovery/generated result, kept separate from original and lossless standard
    ///     bytes.
    /// </param>
    /// <param name="descriptor">Output storage metadata required together with a produced payload.</param>
    /// <exception cref="ArgumentException">An identity, input index, input budget or details budget is invalid.</exception>
    /// <exception cref="System.Text.Json.JsonException">Details are malformed JSON.</exception>
    public SceneImageDerivation(string recipe, IEnumerable<int> inputImageIndices,
        string? detailsJson = null, string? reason = null, SceneImagePayload? payload = null,
        SceneTextureDescriptor? descriptor = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipe);
        ArgumentNullException.ThrowIfNull(inputImageIndices);
        if (detailsJson?.Length > MaximumDetailsCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(detailsJson),
                "Image derivation details exceed their text budget.");
        }

        if (reason is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        }

        if (payload is null != descriptor is null)
        {
            throw new ArgumentException("A produced image payload and its descriptor must be supplied together.",
                nameof(payload));
        }

        var indices = new List<int>();
        foreach (var index in inputImageIndices)
        {
            if (indices.Count == MaximumInputs)
            {
                throw new ArgumentOutOfRangeException(nameof(inputImageIndices),
                    "Image derivation inputs exceed their row budget.");
            }

            ArgumentOutOfRangeException.ThrowIfNegative(index);
            indices.Add(index);
        }

        Recipe = recipe;
        InputImageIndices = indices.AsReadOnly();
        DetailsJson = SceneCollections.Extras(detailsJson);
        Reason = reason;
        Payload = payload;
        Descriptor = descriptor;
    }

    /// <summary>The producing adapter's recipe identifier; it is not a writer-dispatch key.</summary>
    public string Recipe { get; }

    /// <summary>Exact input image occurrences in operand order.</summary>
    public IReadOnlyList<int> InputImageIndices { get; }

    /// <summary>Object-shaped provenance such as explicit recovery losses.</summary>
    public string? DetailsJson { get; }

    /// <summary>The explanation supplied by the reader.</summary>
    public string? Reason { get; }

    /// <summary>An independently owned produced result, never implicitly classified as lossless re-containerization.</summary>
    public SceneImagePayload? Payload { get; }

    /// <summary>The produced result's storage metadata, or null when no result bytes are retained.</summary>
    public SceneTextureDescriptor? Descriptor { get; }
}
