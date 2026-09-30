// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Keeps exact source clip/track identities beside the corresponding certified helper channels.</summary>
internal sealed record ModelGltfGrannySrtTrack(int AnimationIndex, int TrackIndex, SceneMatrixTrack Source,
    ModelGltfAnimatedAffineResult Factors);
