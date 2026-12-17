namespace Slfx77.Multitool.Core.Caching;

/// <summary>The result of a clear or a limit change: the saved thumbnails and the companions are reported apart.</summary>
/// <param name="Succeeded">Whether the saved thumbnails were cleared or the limit was recorded and applied.</param>
/// <param name="Error">The thumbnail storage failure, when <paramref name="Succeeded" /> is false.</param>
/// <param name="CompanionError">The first companion failure, reported without changing the thumbnail result.</param>
public sealed record ThumbnailCacheOperationResult(bool Succeeded, string? Error, string? CompanionError);
