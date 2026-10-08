// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Resolves a world scene's opaque content keys into the documents the shared default renderer draws.</summary>
/// <remarks>
///     Keys are the adapter's own (archive paths, variant suffixes, record identities); Shared never parses them.
///     Geometry stays in <see cref="ModelDocument" />, so a scene references each model once by key however many times
///     it is placed. Renderers cache results by key for the provider's lifetime and may request the same key
///     concurrently; implementations must be thread-safe and observe cancellation. A consumer renderer that resolves
///     keys itself does not need a provider.
/// </remarks>
public interface IWorldSceneContentProvider
{
    /// <summary>Loads the model a model or terrain key names.</summary>
    /// <param name="modelKey">The key from an instance or chunk.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The model, or null when the key resolves to nothing; renderers remember the miss.</returns>
    /// <exception cref="OperationCanceledException">The load was canceled.</exception>
    ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default);

    /// <summary>Loads the image a sprite key names.</summary>
    /// <param name="spriteKey">The key from a billboard.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The straight-alpha image, or null when the key resolves to nothing.</returns>
    /// <exception cref="OperationCanceledException">The load was canceled.</exception>
    ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default);
}
