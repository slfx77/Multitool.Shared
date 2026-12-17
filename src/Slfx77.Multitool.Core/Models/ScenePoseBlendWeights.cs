namespace Slfx77.Multitool.Core.Models;

/// <summary>Independent accumulated normal weights for one node's animated properties.</summary>
internal struct ScenePoseBlendWeights
{
    /// <summary>Total weight of channels targeting local translation.</summary>
    internal double Translation;

    /// <summary>Total weight of channels targeting local rotation.</summary>
    internal double Rotation;

    /// <summary>Total weight of channels targeting local scale.</summary>
    internal double Scale;

    /// <summary>Total weight of channels targeting the complete local matrix.</summary>
    internal double Matrix;

    /// <summary>Total weight of complete morph vectors targeting this node.</summary>
    internal double Morph;
}
