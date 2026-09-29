// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Describes one byte reservation without implying GPU completion or resource usability.</summary>
public enum ResourceResidencyState
{
    /// <summary>Bytes are reserved; an attached resource may still need fallible initialization.</summary>
    Reserved,
    /// <summary>Initialization completed, but submission has not published the exact current candidate.</summary>
    Prepared,
    /// <summary>The successfully submitted entry is the current resource for its key.</summary>
    Resident,
    /// <summary>The entry cannot be newly acquired and remains charged until explicit retirement succeeds.</summary>
    Retiring,
    /// <summary>The resource has been released and its reservation returned.</summary>
    Released
}
