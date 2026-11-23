// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Retains one completed failure graph until projection and its ordered prerequisite retirement succeed.</summary>
/// <param name="projectFailure">Projects the frozen failure graph without disposing its resources.</param>
/// <param name="failure">The original failure or aggregate captured after the action drains.</param>
/// <remarks>
///     The containing retained workflow serializes preparation and explicit retirement attempts.
///     A failed projection is retried ahead of its source lease; successful projection is cached across cleanup failures.
/// </remarks>
internal sealed class DeferredInputFailureProjection(
    Func<Exception, IAsyncDisposable?> projectFailure,
    Exception failure) : IAsyncDisposable
{
    private IAsyncDisposable? _input;
    private bool _prepared;

    /// <summary>Retries unfinished projection, then awaits the same discovered input's current retirement attempt.</summary>
    /// <returns>The ordered input retirement, or immediate completion when projection finds no input.</returns>
    /// <exception cref="Exception">Projection or input retirement fails; later source prerequisites remain retained.</exception>
    public ValueTask DisposeAsync()
    {
        Prepare();
        return _input?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    /// <summary>Projects this failure graph once without releasing any discovered prerequisite.</summary>
    /// <returns>Whether the successful projection owns an input requiring explicit retirement.</returns>
    /// <exception cref="Exception">Projection fails; the graph remains available for an explicit retry.</exception>
    internal bool Prepare()
    {
        if (!_prepared)
        {
            _input = projectFailure(failure);
            _prepared = true;
        }

        return _input is not null;
    }
}
