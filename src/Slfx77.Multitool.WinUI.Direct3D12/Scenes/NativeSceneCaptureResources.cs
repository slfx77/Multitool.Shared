using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains one capture's native readers and source through completion and failed cleanup.</summary>
/// <remarks>
///     The capture gate serializes access. Native release runs on the render thread; source release
///     is asynchronous. Native owners support partial-disposal retry; arbitrary source disposal runs once.
/// </remarks>
/// <param name="source">The prepared input retained until all native readers have been released.</param>
/// <param name="retrySourceCleanup">
///     Whether the source wrapper's entire cleanup delegates to the guarded
///     NativeSceneInput claimant release. Other source wrappers must retain the default one-shot behavior.
/// </param>
[SuppressMessage("Design", "CA1001",
    Justification =
        "ReleaseNative requires render-thread retirement proof before ReleaseSourceAsync; a generic Dispose cannot safely perform these two stages.")]
internal sealed class NativeSceneCaptureResources(IAsyncDisposable source, bool retrySourceCleanup = false)
{
    private readonly RetiredResourceDisposal _native = new();
    private readonly bool _retrySourceCleanup = retrySourceCleanup;
    private bool _retired;
    private IAsyncDisposable? _source = source ?? throw new ArgumentNullException(nameof(source));
    private Task? _sourceRelease;

    /// <summary>Registers a native owner before initialization can allocate resources or submit work.</summary>
    /// <typeparam name="T">The native owner type.</typeparam>
    /// <param name="owner">The resource whose failed disposal must remain reachable.</param>
    /// <param name="stage">Dependency order, with readers released before their prerequisites.</param>
    /// <returns>The registered owner for initialization and rendering.</returns>
    /// <exception cref="InvalidOperationException">Cleanup has already begun.</exception>
    internal T Own<T>(T owner, int stage) where T : IDisposable
    {
        if (_retired)
        {
            throw new InvalidOperationException("Capture resources have already retired.");
        }

        ArgumentNullException.ThrowIfNull(owner);
        _native.Add(owner, typeof(T).Name, stage);
        return owner;
    }

    /// <summary>Proves native completion before releasing readers, retaining every failed prerequisite.</summary>
    /// <param name="proveRetirement">Render-thread fence check; throws if execution remains uncertain.</param>
    /// <remarks>
    ///     A failed proof releases nothing. Once proof succeeds, retries only revisit failed releases.
    ///     Preparation canceled before any native owner was created needs no GPU proof.
    /// </remarks>
    internal void ReleaseNative(Action proveRetirement)
    {
        if (!_retired)
        {
            if (_native.HasPending)
            {
                proveRetirement();
            }

            _retired = true;
        }

        _native.Dispose();
    }

    /// <summary>
    ///     Releases the source after native retirement and explicitly retries only an authorized claimant wrapper's known
    ///     ordered input.
    /// </summary>
    /// <returns>The shared active or successful release, a guarded retry, or the original nonretryable failure.</returns>
    /// <exception cref="InvalidOperationException">Native cleanup has not completed.</exception>
    /// <remarks>
    ///     Arbitrary source callbacks remain one-shot. An authorized wrapper's failed ordered owner can be retried
    ///     only through its claimant release API, while preserving the established native-retirement proof.
    /// </remarks>
    internal Task ReleaseSourceAsync()
    {
        if (!_retired || _native.HasPending)
        {
            throw new InvalidOperationException("Capture source release requires complete native retirement.");
        }

        if (_sourceRelease is null || (_retrySourceCleanup && _sourceRelease.IsFaulted &&
                                       _sourceRelease.Exception?.InnerException is NativeSceneCleanupException
                                       {
                                           SourceOwner: MediaInputOwner or MediaInputLease
                                       }))
        {
            _sourceRelease = ReleaseSourceCoreAsync();
        }

        return _sourceRelease;
    }

    /// <summary>Retains the exact source until its asynchronous disposal succeeds.</summary>
    /// <returns>Completion or the original source cleanup failure.</returns>
    private async Task ReleaseSourceCoreAsync()
    {
        await _source!.DisposeAsync().ConfigureAwait(false);
        _source = null;
    }
}
