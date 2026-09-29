namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Resolves companion candidates against already-retained sources without silently selecting ambiguity.</summary>
/// <param name="owner">The exact source occurrence requesting its companion.</param>
/// <param name="name">The source-native companion name; custom application resolvers may accept virtual paths.</param>
/// <param name="cancellationToken">Cancels companion lookup and is passed unchanged to source operations.</param>
/// <returns>Every applicable exact occurrence. Empty means missing; multiple matches require reader policy.</returns>
/// <remarks>
///     The caller owns this resolver and retains every source it returns through stream disposal.
///     Implementations must not silently reopen an asset path in a new source or discard occurrence tokens.
/// </remarks>
public delegate ValueTask<IReadOnlyList<ModelSourceItem>> ModelCompanionResolver(ModelSourceItem owner,
    string name, CancellationToken cancellationToken);
