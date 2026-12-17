// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Owns a bounded native test submission and retains every dependency if GPU retirement is uncertain.</summary>
internal sealed class ShaderPipelineGpuFixture : IDisposable
{
    private static readonly ConcurrentBag<ShaderPipelineGpuFixture> Unretired = new();
    private readonly AutoResetEvent _completed = new(false);
    private readonly ID3D12Fence _fence = null!;
    private readonly List<IDisposable> _owned = [];
    private readonly ID3D12CommandQueue _queue = null!;
    private bool _disposed;
    private bool _retired;
    private bool _submitted;

    /// <summary>Creates a device, direct recorder and fence, cleaning up any unsubmitted partial construction.</summary>
    /// <param name="warpOnly">Selects WARP explicitly instead of preferring a hardware adapter.</param>
    internal ShaderPipelineGpuFixture(bool warpOnly = false)
    {
        try
        {
            Own(_completed);
            Device = Own(warpOnly ? CreateWarpDevice() : CreateDevice());
            _queue = Own(
                Device.CreateCommandQueue<ID3D12CommandQueue>(new CommandQueueDescription(CommandListType.Direct)));
            _fence = Own(Device.CreateFence<ID3D12Fence>());
            var allocator = Own(Device.CreateCommandAllocator<ID3D12CommandAllocator>(CommandListType.Direct));
            Commands = Own(Device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, allocator));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Gets the borrowed hardware or explicitly selected WARP device retained through all owned resources.</summary>
    internal ID3D12Device Device { get; } = null!;

    /// <summary>Gets the borrowed open recorder for the fixture's single bounded submission.</summary>
    internal ID3D12GraphicsCommandList Commands { get; } = null!;

    /// <summary>Releases in reverse order only after retirement; uncertain submitted work retains the complete device graph.</summary>
    /// <exception cref="InvalidOperationException">Submitted work remains live, so resources are retained until process exit.</exception>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_submitted && !_retired && Device.DeviceRemovedReason.Success)
        {
            Unretired.Add(this);
            throw new InvalidOperationException(
                "The test retained its device and submitted resources because GPU retirement is uncertain.");
        }

        for (var index = _owned.Count - 1; index >= 0; index--)
        {
            _owned[index].Dispose();
        }

        _owned.Clear();
    }

    /// <summary>Retains a newly created resource until the entire submission has retired.</summary>
    /// <typeparam name="T">The disposable native or managed resource type.</typeparam>
    /// <param name="resource">A newly owned resource; callers must not dispose it separately.</param>
    /// <returns>The same resource for initialization or recording.</returns>
    internal T Own<T>(T resource) where T : IDisposable
    {
        _owned.Add(resource);
        return resource;
    }

    /// <summary>Executes once and proves completion using a fresh fence before permitting CPU reads or disposal.</summary>
    /// <exception cref="InvalidOperationException">The submission is repeated or its bounded retirement cannot be proven.</exception>
    internal void ExecuteAndWait()
    {
        if (_submitted)
        {
            throw new InvalidOperationException("The test submission is one-shot.");
        }

        Commands.Close();
        _submitted = true;
        _queue.ExecuteCommandList(Commands);
        _queue.Signal(_fence, 1).CheckError();
        if (_fence.CompletedValue < 1)
        {
            _fence.SetEventOnCompletion(1, _completed.SafeWaitHandle.DangerousGetHandle()).CheckError();
            if (!_completed.WaitOne(TimeSpan.FromSeconds(10)))
            {
                throw new InvalidOperationException(
                    "The test GPU did not complete its bounded submission within ten seconds.");
            }
        }

        Device.DeviceRemovedReason.CheckError();
        if (_fence.CompletedValue is < 1 or ulong.MaxValue)
        {
            throw new InvalidOperationException("The test GPU fence did not prove healthy completion.");
        }

        _retired = true;
    }

    /// <summary>Uses the first hardware device supporting feature level 11.0, with an explicit WARP fallback.</summary>
    /// <returns>An independently owned device; Windows creation failures propagate instead of skipping the test.</returns>
    internal static ID3D12Device CreateDevice()
    {
        using var factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        for (uint index = 0; factory.EnumAdapters1(index, out var adapter).Success && adapter is not null; index++)
        {
            using (adapter)
            {
                if ((adapter.Description1.Flags & AdapterFlags.Software) != 0)
                {
                    continue;
                }

                var result = D3D12.D3D12CreateDevice(adapter, FeatureLevel.Level_11_0, out ID3D12Device? device);
                if (result.Success && device is not null)
                {
                    return device;
                }

                device?.Dispose();
            }
        }

        return CreateWarpDevice();
    }

    /// <summary>Creates a software device for deterministic native ownership and transfer tests.</summary>
    /// <returns>An independently owned WARP device; native creation failures propagate.</returns>
    internal static ID3D12Device CreateWarpDevice()
    {
        using var factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        using var warp = factory.EnumWarpAdapter<IDXGIAdapter>();
        var fallback = D3D12.D3D12CreateDevice(warp, FeatureLevel.Level_11_0, out ID3D12Device? software);
        if (fallback.Failure || software is null)
        {
            software?.Dispose();
            fallback.CheckError();
            throw new InvalidOperationException("WARP did not return a D3D12 device.");
        }

        return software;
    }
}
