// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Records;

/// <summary>Everything a record view draws for one record: a title, an optional caption and its sections.</summary>
/// <param name="Title">The record's title, drawn as the view's heading.</param>
/// <param name="Caption">The optional secondary line under the title.</param>
/// <param name="Sections">The sections in display order.</param>
public sealed record RecordDocument(string Title, string? Caption, IReadOnlyList<RecordSection> Sections);
