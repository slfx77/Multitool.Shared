// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Compiles a bounded, caller-ordered sequence of direct-queue passes and exact subresource transitions.</summary>
/// <remarks>
///     Compilation performs no native calls. It preserves supplied order, including deliberate previous-frame history;
///     dependencies cannot reorder passes. Only conventional direct-queue read/write states are admitted. Aliasing,
///     split barriers, simultaneous-access promotion/decay, cross-queue work and ray-tracing state are outside this
///     contract.
///     Bind distinct physical resources before recording and retain them until the caller's GPU retirement completes.
/// </remarks>
public sealed class ShaderPassPlan
{
    private const int MaximumDeclarations = 65536;
    private const int MaximumUses = 1048576;

    private const ResourceStates ReadStates = ResourceStates.VertexAndConstantBuffer | ResourceStates.IndexBuffer |
                                              ResourceStates.DepthRead | ResourceStates.NonPixelShaderResource |
                                              ResourceStates.PixelShaderResource |
                                              ResourceStates.IndirectArgument | ResourceStates.CopySource |
                                              ResourceStates.ResolveSource;

    private const ResourceStates WriteStates = ResourceStates.RenderTarget | ResourceStates.UnorderedAccess |
                                               ResourceStates.DepthWrite | ResourceStates.StreamOut |
                                               ResourceStates.CopyDest | ResourceStates.ResolveDest;

    private readonly ShaderPassBarrier[][] _barriers;
    private readonly string[] _names;
    private readonly ShaderPassResource[] _resources;
    private readonly ShaderPassBarrier[] _restore;

    /// <summary>Snapshots and validates declarations, then compiles transitions without native allocation or recording.</summary>
    /// <param name="resources">One to 65,536 unique resource/subresource pairs with explicit baseline states.</param>
    /// <param name="passes">One to 65,536 passes in execution order, with at most 1,048,576 combined uses/dependencies.</param>
    /// <exception cref="ArgumentException">Identities, states, uses, or earlier-pass dependencies are invalid.</exception>
    public ShaderPassPlan(IReadOnlyList<ShaderPassResource> resources, IReadOnlyList<ShaderPassDefinition> passes)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(passes);
        ArgumentOutOfRangeException.ThrowIfLessThan(resources.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resources.Count, MaximumDeclarations);
        ArgumentOutOfRangeException.ThrowIfLessThan(passes.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(passes.Count, MaximumDeclarations);
        _resources = resources.ToArray();
        var identities = new HashSet<(int, uint)>();
        var physical = new HashSet<int>();
        foreach (var resource in _resources)
        {
            if (resource.ResourceIndex < 0 || resource.ResourceIndex >= _resources.Length ||
                resource.Subresource == uint.MaxValue ||
                !identities.Add((resource.ResourceIndex, resource.Subresource)))
            {
                throw new ArgumentException(
                    "Resource declarations need distinct exact subresources and bounded binding indices.",
                    nameof(resources));
            }

            ValidateState(resource.RestingState);
            physical.Add(resource.ResourceIndex);
        }

        ResourceCount = physical.Count;
        if (physical.Max() != ResourceCount - 1)
        {
            throw new ArgumentException("Physical resource binding indices must be contiguous from zero.",
                nameof(resources));
        }

        _names = new string[passes.Count];
        _barriers = new ShaderPassBarrier[passes.Count][];
        var states = _resources.Select(static resource => resource.RestingState).ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var totalUses = 0;
        for (var index = 0; index < passes.Count; index++)
        {
            var pass = passes[index] ??
                       throw new ArgumentException("Pass declarations cannot be null.", nameof(passes));
            ArgumentException.ThrowIfNullOrWhiteSpace(pass.Name);
            ArgumentNullException.ThrowIfNull(pass.Uses);
            ArgumentNullException.ThrowIfNull(pass.Dependencies);
            if (pass.Uses.Count > MaximumUses - totalUses)
            {
                throw new ArgumentException("The pass use budget is exceeded.", nameof(passes));
            }

            totalUses += pass.Uses.Count;
            if (pass.Dependencies.Count > MaximumUses - totalUses)
            {
                throw new ArgumentException("The dependency budget is exceeded.", nameof(passes));
            }

            totalUses += pass.Dependencies.Count;
            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dependency in pass.Dependencies)
            {
                if (dependency is null || !names.Contains(dependency) || !dependencies.Add(dependency))
                {
                    throw new ArgumentException(
                        $"Pass '{pass.Name}' requires a distinct earlier dependency '{dependency}'.", nameof(passes));
                }
            }

            if (!names.Add(pass.Name))
            {
                throw new ArgumentException($"Pass '{pass.Name}' is repeated.", nameof(passes));
            }

            _names[index] = pass.Name;
            _barriers[index] = CompilePass(pass.Uses, states);
        }

        var restore = new List<ShaderPassBarrier>();
        for (var index = 0; index < states.Length; index++)
        {
            var resource = _resources[index];
            if (states[index] != resource.RestingState)
            {
                restore.Add(new ShaderPassBarrier(resource.ResourceIndex, resource.Subresource, states[index],
                    resource.RestingState));
            }
        }

        // Final UAV ordering makes results visible to the caller even when the baseline itself is UAV.
        foreach (var resource in _resources.Where(static item => item.RestingState == ResourceStates.UnorderedAccess)
                     .DistinctBy(static item => item.ResourceIndex))
        {
            restore.Add(new ShaderPassBarrier(resource.ResourceIndex, resource.Subresource, default, default, true));
        }

        _restore = restore.ToArray();
    }

    /// <summary>Gets the required number of distinct physical resource bindings.</summary>
    public int ResourceCount { get; }

    /// <summary>Gets the number of passes, which execute in their original declaration order.</summary>
    public int PassCount => _names.Length;

    /// <summary>Returns the original stable name for a pass index used by the recording callback.</summary>
    /// <param name="index">Zero-based pass index.</param>
    /// <returns>The immutable ordinal pass identity.</returns>
    public string GetPassName(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _names.Length);
        return _names[index];
    }

    /// <summary>Validates native identities, devices and subresource bounds once before creating reusable borrowed bindings.</summary>
    /// <param name="resources">Distinct physical resources on one device, in declared binding order.</param>
    /// <returns>A recorder bound to the current thread that owns no native resources.</returns>
    public ShaderPassBindings Bind(IReadOnlyList<ShaderPassResourceBinding> resources)
    {
        return new ShaderPassBindings(this, resources, _resources);
    }

    /// <summary>Checks each compiled native state against the bound resource's dimension and creation flags.</summary>
    /// <param name="resources">Identity- and bounds-validated physical resources.</param>
    internal void ValidateBindings(ShaderPassResourceBinding[] resources)
    {
        foreach (var resource in _resources)
        {
            resources[resource.ResourceIndex].ValidateState(resource.RestingState);
        }

        foreach (var pass in _barriers)
        foreach (var barrier in pass)
        {
            if (!barrier.UnorderedAccess)
            {
                resources[barrier.ResourceIndex].ValidateState(barrier.After);
            }
        }
    }

    /// <summary>Emits entry barriers for a previously compiled pass.</summary>
    /// <param name="commands">Caller-owned open recorder.</param>
    /// <param name="index">Validated pass index.</param>
    /// <param name="resources">Validated physical bindings.</param>
    internal void RecordEntry(ID3D12GraphicsCommandList commands, int index, ShaderPassResourceBinding[] resources)
    {
        foreach (var barrier in _barriers[index])
        {
            barrier.Record(commands, resources);
        }
    }

    /// <summary>Restores exact baseline resource states after every pass completed successfully.</summary>
    /// <param name="commands">Caller-owned open recorder.</param>
    /// <param name="resources">Validated physical bindings.</param>
    internal void RecordExit(ID3D12GraphicsCommandList commands, ShaderPassResourceBinding[] resources)
    {
        foreach (var barrier in _restore)
        {
            barrier.Record(commands, resources);
        }
    }

    /// <summary>Compiles one pass's transitions, rejecting simultaneous incompatible uses before any native recording.</summary>
    /// <param name="uses">Complete per-subresource usage for this pass.</param>
    /// <param name="states">Private working states updated only during plan construction.</param>
    /// <returns>Entry transitions and conservative whole-resource UAV ordering operations.</returns>
    private ShaderPassBarrier[] CompilePass(IReadOnlyList<ShaderPassUse> uses, ResourceStates[] states)
    {
        var seen = new HashSet<int>();
        var uavs = new HashSet<int>();
        var barriers = new List<ShaderPassBarrier>();
        foreach (var use in uses)
        {
            if ((uint)use.SubresourceIndex >= states.Length || !seen.Add(use.SubresourceIndex))
            {
                throw new ArgumentException("Pass uses must name distinct declared subresources.", nameof(uses));
            }

            ValidateState(use.State);
            var resource = _resources[use.SubresourceIndex];
            var before = states[use.SubresourceIndex];
            if (before != use.State)
            {
                barriers.Add(new ShaderPassBarrier(resource.ResourceIndex, resource.Subresource, before, use.State));
            }
            else if (use.State == ResourceStates.UnorderedAccess && uavs.Add(resource.ResourceIndex))
            {
                barriers.Add(
                    new ShaderPassBarrier(resource.ResourceIndex, resource.Subresource, default, default, true));
            }

            states[use.SubresourceIndex] = use.State;
        }

        return barriers.ToArray();
    }

    /// <summary>Rejects unknown, cross-queue and incompatible read/write states while preserving compatible read combinations.</summary>
    /// <param name="state">Caller-declared state for one exact subresource.</param>
    private static void ValidateState(ResourceStates state)
    {
        var write = state & WriteStates;
        if ((state & ~(ReadStates | WriteStates)) != 0 ||
            (write != 0 && (state != write || ((uint)write & ((uint)write - 1)) != 0)))
        {
            throw new ArgumentException(
                "Pass states require one conventional write state or compatible direct-queue read states.",
                nameof(state));
        }
    }
}
