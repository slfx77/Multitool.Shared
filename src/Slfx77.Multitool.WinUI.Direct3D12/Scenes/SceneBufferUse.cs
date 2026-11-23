using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Tracks the last submitted read of one independently writable scene buffer bank or range.</summary>
/// <param name="device">The only queue/device allowed to record this storage.</param>
internal sealed class SceneBufferUse(Direct3D12Device device) : ISubmissionParticipant
{
    private ulong _lastUseFence;

    /// <summary>Captures the already-signaled fence or retains uncertainty; abandoned recordings add no readers.</summary>
    /// <param name="outcome">Actual queue classification supplied after the recording callback expires.</param>
    public void OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        if (outcome == SubmissionOutcome.SubmissionUncertain)
        {
            _lastUseFence = ulong.MaxValue;
        }
        else if (outcome == SubmissionOutcome.Submitted)
        {
            _lastUseFence = Math.Max(_lastUseFence, device.LastSignaledFence);
        }
    }

    /// <summary>Waits for this storage's readers before CPU overwrite; never infers retirement from presentation.</summary>
    /// <param name="owner">Device owning the buffer being modified.</param>
    internal void PrepareWrite(Direct3D12Device owner)
    {
        if (!ReferenceEquals(owner, device))
        {
            throw new ArgumentException("Buffer use belongs to another device.", nameof(owner));
        }

        device.PrepareResourceUpdates(_lastUseFence);
    }

    /// <summary>Registers this exact storage before any draw or copy in the active recording can consume it.</summary>
    internal void EnlistRead()
    {
        device.EnlistCurrentFrame(this);
    }
}
