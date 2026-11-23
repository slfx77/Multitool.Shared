namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Chooses which generated display mip chains a texture graph holds within its budget: cheapest first, never refusing
///     a graph the declared plans fit.
/// </summary>
/// <remarks>
///     <para>
///         Each candidate is one image's cost with and without its chain (default texture plus raw staging footprint).
///         Chains are ordered by extra cost, ties by image ordinal. If the complete graph fits, every chain is admitted.
///         Otherwise a bounded binary search keeps an exactly checked fitting prefix of that order. Packed-page charges
///         are not additive or assumed monotonic; the result is conservative, not a maximum-cardinality claim. Every
///         accepted nonzero prefix has its complete packed staging and default allocations checked exactly.
///         An optional descriptor predicate also constrains every accepted prefix; descriptor pressure reduces
///         optional chains instead of refusing a declared graph that fits both budgets.
///     </para>
///     <para>
///         The scene itself is refused only when its declared plans alone exceed the budget, as before display filtering
///         existed; the caller refuses that before admission. Pure and deterministic. Portable: the headless test
///         project links this file.
///     </para>
/// </remarks>
internal static class SceneDisplayMipAdmission
{
    /// <summary>Orders candidates cheapest first: by extra cost, then by image ordinal.</summary>
    /// <param name="candidates">The candidates.</param>
    /// <returns>Positions into <paramref name="candidates" />, in admission order.</returns>
    /// <exception cref="ArgumentNullException">The candidates are null.</exception>
    internal static int[] Order(IReadOnlyList<Candidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var order = new int[candidates.Count];
        for (var index = 0; index < order.Length; index++)
        {
            order[index] = index;
        }

        Array.Sort(order, (left, right) =>
        {
            var byCost = candidates[left].Extra.CompareTo(candidates[right].Extra);
            return byCost != 0 ? byCost : candidates[left].Ordinal.CompareTo(candidates[right].Ordinal);
        });
        return order;
    }

    /// <summary>Counts the candidates admitted, in <see cref="Order" />'s order, whose exact total fits the budget.</summary>
    /// <param name="candidates">The candidates.</param>
    /// <param name="order">The admission order from <see cref="Order" />.</param>
    /// <param name="declaredTotal">The exact total with every image at its declared levels.</param>
    /// <param name="budget">The inclusive budget the declared total fits.</param>
    /// <param name="exactTotal">The exact total with the first given count of ordered chains admitted.</param>
    /// <param name="fitsDescriptors">An optional exact descriptor-cap check for that same prefix, including zero.</param>
    /// <returns>How many of the ordered chains are admitted, from zero to all of them.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The order does not cover the candidates, or the declared descriptor graph does not
    ///     fit.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The declared total exceeds the budget.</exception>
    internal static int CountAdmitted(IReadOnlyList<Candidate> candidates, IReadOnlyList<int> order,
        ulong declaredTotal, ulong budget, Func<int, ulong> exactTotal, Func<int, bool>? fitsDescriptors = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(exactTotal);
        if (order.Count != candidates.Count || order.Any(index => index < 0 || index >= candidates.Count) ||
            order.Distinct().Count() != candidates.Count)
        {
            throw new ArgumentException("The admission order must list every candidate once.", nameof(order));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(declaredTotal, budget);
        if (fitsDescriptors is not null && !fitsDescriptors(0))
        {
            throw new ArgumentException("The declared descriptor graph must fit before optional chain admission.",
                nameof(fitsDescriptors));
        }

        if (order.Count == 0 || Fits(order.Count))
        {
            return order.Count;
        }

        // Every retained bound is checked exactly. Packed-page cost need not be monotonic; this deliberately returns
        // a conservative fitting prefix, not a claim to find the globally largest subset or prefix.
        var fits = 0;
        var exceeds = order.Count;
        while (exceeds - fits > 1)
        {
            var middle = fits + (exceeds - fits) / 2;
            if (Fits(middle))
            {
                fits = middle;
            }
            else
            {
                exceeds = middle;
            }
        }

        return fits;

        // <summary>Checks the descriptor allowance before evaluating the exact allocation charge for one prefix.</summary>
        // <param name="count">Number of candidates taken from the validated admission order.</param>
        // <returns>True when the optional descriptor predicate accepts and the exact charge is within the budget.</returns>
        // <remarks>
        //     Short-circuits the allocation callback when descriptors do not fit. Callback failures, including
        //     cancellation, propagate; this predicate does not assume that packed allocation costs are monotonic.
        // </remarks>
        bool Fits(int count)
        {
            return (fitsDescriptors?.Invoke(count) ?? true) && exactTotal(count) <= budget;
        }
    }

    /// <summary>One image's allocation cost with and without its display chain.</summary>
    /// <param name="Ordinal">The image's ordinal in the graph's creation order, the tie-break.</param>
    /// <param name="WithChain">Default-texture bytes and raw staging footprint with the chain, used only to order candidates.</param>
    /// <param name="WithoutChain">The same bytes at the image's declared levels.</param>
    internal readonly record struct Candidate(int Ordinal, ulong WithChain, ulong WithoutChain)
    {
        /// <summary>Gets the bytes the chain adds, zero when it adds none.</summary>
        internal ulong Extra => WithChain > WithoutChain ? WithChain - WithoutChain : 0;
    }
}
