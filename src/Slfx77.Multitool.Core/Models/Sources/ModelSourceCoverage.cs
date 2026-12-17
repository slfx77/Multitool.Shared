using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Owns an independently declared source census and a complete one-to-one classification of its elements.</summary>
/// <remarks>
///     For NIF, the census is the header block table, not the set of blocks successfully yielded by a reader.
///     Supplying only successful classifications cannot lower the denominator: missing, duplicate and foreign IDs fail.
///     Coverage remains outside ModelDocument and never serves as writer fidelity admission.
/// </remarks>
public sealed class ModelSourceCoverage
{
    /// <summary>The inclusive maximum independently declared elements and classifications per source.</summary>
    public const int MaximumElements = 65536;

    /// <summary>The aggregate retained UTF-16 characters across census evidence, elements and classifications.</summary>
    public const int MaximumTextCharacters = 16 * 1024 * 1024;

    private readonly Dictionary<string, ModelSourceClassification> _byIdentity = new(StringComparer.Ordinal);

    /// <summary>Snapshots the independent census first, then requires exactly one disposition for every declared element.</summary>
    /// <param name="source">The complete source occurrence to which this census belongs, retained unchanged.</param>
    /// <param name="censusEvidence">How the source independently declares its element set, at most 4096 characters.</param>
    /// <param name="elements">The independently obtained census, such as the original header block table.</param>
    /// <param name="classifications">The reader's disposition rows; this sequence never establishes the denominator.</param>
    /// <param name="cancellationToken">Cancels before and between both bounded enumerations.</param>
    /// <exception cref="ArgumentException">
    ///     A row is null, duplicates an identity, omits an element, invents an element or
    ///     exceeds a budget.
    /// </exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled; active enumerators are disposed.</exception>
    public ModelSourceCoverage(AssetReference source, string censusEvidence, IEnumerable<ModelSourceElement> elements,
        IEnumerable<ModelSourceClassification> classifications, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(classifications);
        cancellationToken.ThrowIfCancellationRequested();
        ModelSourceGuard.Text(censusEvidence, nameof(censusEvidence), 4096);
        var textCharacters = (long)censusEvidence.Length;
        var declared = new HashSet<string>(StringComparer.Ordinal);
        var census = new List<ModelSourceElement>();
        foreach (var element in elements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (census.Count == MaximumElements)
            {
                throw new ArgumentOutOfRangeException(nameof(elements),
                    "The source census exceeds its element budget.");
            }

            if (element is null)
            {
                throw new ArgumentException("The source census contains a null element.", nameof(elements));
            }

            if (!declared.Add(element.Identity))
            {
                throw new ArgumentException($"The source census repeats identity '{element.Identity}'.",
                    nameof(elements));
            }

            textCharacters += (long)element.Identity.Length + element.Kind.Length;
            CheckTextBudget(textCharacters);
            census.Add(element);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var rows = new List<ModelSourceClassification>();
        foreach (var row in classifications)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows.Count == census.Count)
            {
                throw new ArgumentException("The reader yielded more classifications than the independent census.",
                    nameof(classifications));
            }

            if (row is null)
            {
                throw new ArgumentException("Source classifications contain a null row.", nameof(classifications));
            }

            if (!declared.Contains(row.ElementIdentity))
            {
                throw new ArgumentException($"The reader classified undeclared element '{row.ElementIdentity}'.",
                    nameof(classifications));
            }

            if (!_byIdentity.TryAdd(row.ElementIdentity, row))
            {
                throw new ArgumentException($"The reader classified element '{row.ElementIdentity}' more than once.",
                    nameof(classifications));
            }

            textCharacters += (long)row.ElementIdentity.Length + (row.Reason?.Length ?? 0);
            CheckTextBudget(textCharacters);
            rows.Add(row);
            switch (row.Kind)
            {
                case ModelSourceCoverageKind.Typed: TypedCount++; break;
                case ModelSourceCoverageKind.NativeOnly: NativeOnlyCount++; break;
                case ModelSourceCoverageKind.Dropped: DroppedCount++; break;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (rows.Count != census.Count)
        {
            throw new ArgumentException("The reader omitted classifications from the independent source census.",
                nameof(classifications));
        }

        Source = source;
        CensusEvidence = censusEvidence;
        Elements = census.AsReadOnly();
        Classifications = rows.AsReadOnly();
    }

    /// <summary>The exact original source occurrence, independent of labels and document names.</summary>
    public AssetReference Source { get; }

    /// <summary>The declared independent census origin, preserved verbatim.</summary>
    public string CensusEvidence { get; }

    /// <summary>The source's complete census in declared order, regardless of classification order.</summary>
    public IReadOnlyList<ModelSourceElement> Elements { get; }

    /// <summary>Exactly one disposition per census element, preserved in reader order.</summary>
    public IReadOnlyList<ModelSourceClassification> Classifications { get; }

    /// <summary>The independently declared denominator, never inferred from successful reader output.</summary>
    public int TotalCount => Elements.Count;

    /// <summary>The number of source elements represented by typed model state.</summary>
    public int TypedCount { get; }

    /// <summary>The number retained only as native state with reasons.</summary>
    public int NativeOnlyCount { get; }

    /// <summary>The number deliberately omitted with reasons.</summary>
    public int DroppedCount { get; }

    /// <summary>Resolves one exact census identity without path, case or label fallback.</summary>
    /// <param name="elementIdentity">The exact original identity.</param>
    /// <returns>The one validated disposition for that declared element.</returns>
    /// <exception cref="KeyNotFoundException">The original identity is not in this source census.</exception>
    public ModelSourceClassification GetClassification(string elementIdentity)
    {
        ArgumentNullException.ThrowIfNull(elementIdentity);
        return _byIdentity[elementIdentity];
    }

    /// <summary>Rejects excessive lazy text retention before adding another row to an owned snapshot.</summary>
    private static void CheckTextBudget(long characters)
    {
        if (characters > MaximumTextCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(characters), "The source coverage exceeds its text budget.");
        }
    }
}
