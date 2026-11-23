namespace Slfx77.Multitool.DevTools;

/// <summary>Creates review work queues and rejects stale or incomplete complexity claims.</summary>
public static class ReviewChecks
{
    /// <summary>Preserves prior reviews and marks changed or removed source identities explicitly.</summary>
    public static ReviewLedger Merge(SourceInventory inventory, ReviewLedger? previous)
    {
        var old = (previous?.Methods ?? []).ToDictionary(review => review.Id, StringComparer.Ordinal);
        var result = new List<MethodReview>();
        foreach (var method in inventory.Methods.OrderBy(method => method.Id, StringComparer.Ordinal))
        {
            if (!old.Remove(method.Id, out var review))
            {
                result.Add(new MethodReview { Id = method.Id, SourceHash = method.SourceHash });
                continue;
            }

            result.Add(review.SourceHash == method.SourceHash
                ? review
                : review with { Status = "stale" });
        }

        result.AddRange(old.Values.Select(review => review with { Status = "removed" }));
        return new ReviewLedger { Methods = result.OrderBy(review => review.Id, StringComparer.Ordinal).ToList() };
    }

    /// <summary>Returns every coverage or provenance problem preventing a complete reviewed inventory.</summary>
    public static IReadOnlyList<string> Check(SourceInventory inventory, ReviewLedger ledger)
    {
        var issues = new List<string>();
        if (!inventory.Complete)
        {
            issues.Add("Inventory coverage is incomplete; resolve its diagnostics before claiming completion.");
        }

        var grouped = ledger.Methods.GroupBy(review => review.Id, StringComparer.Ordinal).ToArray();
        foreach (var duplicate in grouped.Where(group => group.Count() != 1))
        {
            issues.Add($"Duplicate review identity: {duplicate.Key}");
        }

        var reviews = grouped.ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        foreach (var method in inventory.Methods)
        {
            if (!reviews.TryGetValue(method.Id, out var review))
            {
                issues.Add($"Missing review: {method.Id}");
                continue;
            }

            if (review.SourceHash != method.SourceHash)
            {
                issues.Add($"Stale source fingerprint: {method.Id}");
            }

            if (review.Status != "reviewed" || string.IsNullOrWhiteSpace(review.InputVariables)
                                            || string.IsNullOrWhiteSpace(review.Time) ||
                                            string.IsNullOrWhiteSpace(review.AuxiliarySpace)
                                            || string.IsNullOrWhiteSpace(review.Assumptions) ||
                                            string.IsNullOrWhiteSpace(review.ExternalCosts)
                                            || string.IsNullOrWhiteSpace(review.Evidence) ||
                                            string.IsNullOrWhiteSpace(review.Reviewer))
            {
                issues.Add($"Incomplete complexity review: {method.Id}");
            }
        }

        return issues;
    }
}
