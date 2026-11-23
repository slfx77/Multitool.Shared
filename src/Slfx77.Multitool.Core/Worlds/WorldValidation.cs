// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Shared admission helpers for world scene elements.</summary>
internal static class WorldValidation
{
    /// <summary>Every defined element flag.</summary>
    private const WorldElementStates AllFlags = WorldElementStates.Disabled | WorldElementStates.Helper |
                                                WorldElementStates.LodStandIn | WorldElementStates.Unselectable;

    /// <summary>Rejects undefined flag bits.</summary>
    /// <param name="flags">The flags.</param>
    /// <param name="parameter">The public argument name.</param>
    internal static void Flags(WorldElementStates flags, string parameter)
    {
        if ((flags & ~AllFlags) != 0)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }

    /// <summary>Copies bounded instances, rejecting default values.</summary>
    /// <param name="items">The caller's instances.</param>
    /// <param name="parameter">The public property name.</param>
    /// <returns>A read-only copy.</returns>
    internal static IReadOnlyList<WorldSceneInstance> Instances(IReadOnlyList<WorldSceneInstance> items,
        string parameter)
    {
        var copy = MapValidation.Copy(items, WorldLimits.MaximumInstances, parameter);
        foreach (var item in copy)
        {
            if (!item.IsInitialized)
            {
                throw new ArgumentException("A world scene instance cannot be the uninitialized default value.",
                    parameter);
            }
        }

        return copy;
    }

    /// <summary>Copies bounded billboards, rejecting default values.</summary>
    /// <param name="items">The caller's billboards.</param>
    /// <param name="parameter">The public property name.</param>
    /// <returns>A read-only copy.</returns>
    internal static IReadOnlyList<WorldSceneBillboard> Billboards(IReadOnlyList<WorldSceneBillboard> items,
        string parameter)
    {
        var copy = MapValidation.Copy(items, WorldLimits.MaximumBillboards, parameter);
        foreach (var item in copy)
        {
            if (!item.IsInitialized)
            {
                throw new ArgumentException("A world scene billboard cannot be the uninitialized default value.",
                    parameter);
            }
        }

        return copy;
    }

    /// <summary>Gets the largest legend ordinal used by a set of elements, or minus one when none is categorized.</summary>
    /// <param name="instances">The instances.</param>
    /// <param name="billboards">The billboards.</param>
    /// <returns>The largest category ordinal.</returns>
    internal static int MaximumCategory(IReadOnlyList<WorldSceneInstance> instances,
        IReadOnlyList<WorldSceneBillboard> billboards)
    {
        var maximum = -1;
        foreach (var instance in instances)
        {
            maximum = Math.Max(maximum, instance.CategoryIndex);
        }

        foreach (var billboard in billboards)
        {
            maximum = Math.Max(maximum, billboard.CategoryIndex);
        }

        return maximum;
    }
}
