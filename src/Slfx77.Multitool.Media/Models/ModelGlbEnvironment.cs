// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one GLB writer's validated in-process preparation policy.</summary>
internal sealed class ModelGlbEnvironment : ModelWriterEnvironment
{
    /// <summary>Records the exact writer and its image-working-set limit without launching a decoder.</summary>
    /// <param name="owner">The writer that issued this environment.</param>
    /// <param name="maximumImageWorkingBytes">The aggregate image preparation byte ceiling.</param>
    internal ModelGlbEnvironment(ModelGlbWriter owner, long maximumImageWorkingBytes) : base("glb")
    {
        Owner = owner;
        MaximumImageWorkingBytes = maximumImageWorkingBytes;
    }

    /// <summary>The issuing writer, used to reject substituted configuration.</summary>
    internal ModelGlbWriter Owner { get; }

    /// <summary>The inclusive image preparation budget; the operation still owns process-wide admission.</summary>
    internal long MaximumImageWorkingBytes { get; }
}
