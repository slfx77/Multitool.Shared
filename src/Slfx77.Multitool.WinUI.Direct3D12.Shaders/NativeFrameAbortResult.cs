// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Reports definite recording abandonment without combining it with callback or cleanup policy.</summary>
/// <param name="Aborted">Whether an active recording was abandoned and its frame slot advanced.</param>
/// <param name="RecordingFailure">Native Close failure, which poisons future recording but does not imply execution.</param>
/// <param name="NotificationFailure">Participant errors after all abandonment notifications were attempted.</param>
/// <param name="CleanupFailure">Failed abandoned-resource releases retained for a later explicit retry.</param>
public readonly record struct NativeFrameAbortResult(
    bool Aborted,
    Exception? RecordingFailure,
    Exception? NotificationFailure,
    Exception? CleanupFailure);
