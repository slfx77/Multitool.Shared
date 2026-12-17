// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Owns one contiguous descriptor allocation whose identity cannot be recreated from its slot index.</summary>
/// <remarks>
///     Dispose returns this exact allocation for reuse and therefore requires caller-proven retirement.
///     Transfer it to a submission retirement owner only for its final frame, after all earlier users retire.
///     Raw handles are borrowed and expire on release. Neither this lease nor its native heap proves GPU completion.
/// </remarks>
public sealed class ShaderDescriptorRange : IDisposable
{
    private readonly ShaderDescriptorHeap _owner;
    private readonly ResourceRangeLease _range;

    /// <summary>Constructs the managed owner before requesting its fallible bounded allocation.</summary>
    /// <param name="owner">Borrowed heap retained through all descriptor uses.</param>
    /// <param name="pool">The exact heap's creating-thread range pool.</param>
    /// <param name="count">Admitted positive contiguous descriptor count.</param>
    internal ShaderDescriptorRange(ShaderDescriptorHeap owner, ResourceRangePool pool, int count)
    {
        _owner = owner;
        _range = pool.Allocate(count);
    }

    /// <summary>Gets the shader-visible base index only while this exact allocation remains live.</summary>
    public int Index
    {
        get
        {
            _owner.VerifyRange(_range);
            return _range.Start;
        }
    }

    /// <summary>Gets the owned descriptor count only while this exact allocation remains live.</summary>
    public int Count
    {
        get
        {
            _owner.VerifyRange(_range);
            return _range.Count;
        }
    }

    /// <summary>Gets the monotonically increasing identity within the exact native heap owner.</summary>
    public long Generation
    {
        get
        {
            _owner.VerifyRange(_range);
            return _range.Generation;
        }
    }

    /// <summary>Returns this exact range once after its caller has proved every GPU user retired.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread, including repeated disposal.</exception>
    /// <remarks>
    ///     Repeated disposal cannot return a subsequent allocation which reused the same slots.
    ///     The heap itself stays alive; its owner must retain it through all outstanding submissions.
    /// </remarks>
    public void Dispose()
    {
        _range.Dispose();
    }

    /// <summary>Gets a bounded descriptor-writing address without transferring ownership.</summary>
    /// <param name="offset">Zero-based descriptor offset within this range.</param>
    /// <returns>A borrowed CPU descriptor which must not outlive or cross this allocation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the range.</exception>
    /// <exception cref="ObjectDisposedException">The range or heap has retired.</exception>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    public CpuDescriptorHandle Cpu(int offset = 0)
    {
        return _owner.Cpu(_range, offset);
    }

    /// <summary>Gets a bounded binding address from a shader-visible heap.</summary>
    /// <param name="offset">Zero-based descriptor offset within this range.</param>
    /// <returns>A borrowed GPU descriptor retained through the last submitted reference to it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the range.</exception>
    /// <exception cref="ObjectDisposedException">The range or heap has retired.</exception>
    /// <exception cref="InvalidOperationException">The heap is CPU-only or access is on another thread.</exception>
    public GpuDescriptorHandle Gpu(int offset = 0)
    {
        return _owner.Gpu(_range, offset);
    }
}
