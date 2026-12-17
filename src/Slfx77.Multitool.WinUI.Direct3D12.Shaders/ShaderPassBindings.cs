// SPDX-License-Identifier: 0BSD

using SharpGen.Runtime;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Records an immutable pass plan against borrowed resources on one thread and device.</summary>
/// <remarks>
///     This object never closes, submits or retires a command list, and owns no native object. All participating
///     resources,
///     descriptors and pipelines must remain alive until the caller establishes GPU retirement. Pass callbacks must bind
///     everything they consume, use only declared resource states, and leave transitions to the plan. They must not
///     submit,
///     reset or close the recording, change resource ownership, or recursively record this binding set.
///     Any callback failure or cancellation invalidates the entire unsubmitted recording. Discard it; do not submit a
///     prefix or infer that transitions ran. Successful recording restores baseline states but does not commit CPU
///     history.
///     The enclosing submission owner must commit/rollback its own history and retain uncertain submitted work.
/// </remarks>
public sealed class ShaderPassBindings
{
    private readonly nint _deviceIdentity;
    private readonly ShaderPassPlan _plan;
    private readonly ShaderPassResourceBinding[] _resources;
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private bool _recording;

    /// <summary>Snapshots bindings and validates native identities and all declared indices without changing GPU state.</summary>
    /// <param name="plan">Compiled immutable execution plan.</param>
    /// <param name="resources">Distinct physical bindings, retained by their external owners.</param>
    /// <param name="declarations">Exact subresources declared by the plan.</param>
    internal ShaderPassBindings(ShaderPassPlan plan, IReadOnlyList<ShaderPassResourceBinding> resources,
        ShaderPassResource[] declarations)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (resources.Count != plan.ResourceCount)
        {
            throw new ArgumentException("The physical binding count does not match the plan.", nameof(resources));
        }

        _plan = plan;
        _resources = resources.ToArray();
        var identities = new HashSet<nint>();
        foreach (var resource in _resources)
        {
            ArgumentNullException.ThrowIfNull(resource);
            resource.Validate();
            if (!identities.Add(resource.ResourceIdentity))
            {
                throw new ArgumentException("Physical bindings cannot alias the same native resource.",
                    nameof(resources));
            }

            if (_deviceIdentity == 0)
            {
                _deviceIdentity = resource.DeviceIdentity;
            }
            else if (_deviceIdentity != resource.DeviceIdentity)
            {
                throw new ArgumentException("Pass resources must belong to one device.", nameof(resources));
            }
        }

        foreach (var declaration in declarations)
        {
            if (declaration.Subresource >= _resources[declaration.ResourceIndex].SubresourceCount)
            {
                throw new ArgumentException("A declared native subresource is outside its bound resource.",
                    nameof(resources));
            }
        }

        plan.ValidateBindings(_resources);
    }

    /// <summary>Records every pass, restores baseline states, then explicitly re-establishes caller bindings on success.</summary>
    /// <typeparam name="TContext">Caller-owned callback context; a value type avoids per-frame closures.</typeparam>
    /// <param name="commands">Existing open direct command list on the bindings' device.</param>
    /// <param name="context">Stable borrowed state used by both callbacks.</param>
    /// <param name="recordPass">Records one pass by zero-based index after its entry barriers.</param>
    /// <param name="restoreBindings">
    ///     Rebinds heaps before roots, applicable root arguments, PSO, IA, OM, viewport/scissor and
    ///     dynamic state needed by subsequent work.
    /// </param>
    /// <param name="cancellationToken">Checked before recording, between passes, and before/after successful restoration.</param>
    /// <exception cref="InvalidOperationException">
    ///     The call is reentrant, on another thread, or uses a foreign device/command
    ///     type.
    /// </exception>
    /// <remarks>No restoration callback runs after failure. The entire recording must then be discarded by its owner.</remarks>
    public void Record<TContext>(ID3D12GraphicsCommandList commands, TContext context,
        Action<ID3D12GraphicsCommandList, int, TContext> recordPass,
        Action<ID3D12GraphicsCommandList, TContext> restoreBindings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(recordPass);
        ArgumentNullException.ThrowIfNull(restoreBindings);
        if (_thread != Environment.CurrentManagedThreadId || _recording)
        {
            throw new InvalidOperationException(
                "Pass bindings require their owning thread and nonreentrant recording.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(commands.NativePointer == 0, commands);
        if (commands.CommandListType != CommandListType.Direct)
        {
            throw new InvalidOperationException("Pass sequences require a direct command list.");
        }

        using (var device = commands.GetDevice<ID3D12Device>())
        using (var identity = device.QueryInterface<ComObject>())
        {
            if (identity.NativePointer != _deviceIdentity)
            {
                throw new InvalidOperationException("The command list belongs to another device.");
            }
        }

        foreach (var resource in _resources)
        {
            resource.Validate();
        }

        _recording = true;
        try
        {
            for (var index = 0; index < _plan.PassCount; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                commands.UnsetRenderTargets();
                _plan.RecordEntry(commands, index, _resources);
                recordPass(commands, index, context);
            }

            cancellationToken.ThrowIfCancellationRequested();
            commands.UnsetRenderTargets();
            _plan.RecordExit(commands, _resources);
            restoreBindings(commands, context);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            _recording = false;
        }
    }
}
