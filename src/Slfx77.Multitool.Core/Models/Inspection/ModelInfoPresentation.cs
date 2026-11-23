// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Prepares bounded source-check pages from metadata without retaining a result's retirement resources.</summary>
/// <remarks>
///     Source order and duplicate labels remain intact. Nested mip and layer-member occurrences are
///     separate pageable entries. Only the requested page is formatted; no geometry, reader or playback owner is retained.
/// </remarks>
public sealed class ModelInfoPresentation
{
    /// <summary>The largest admitted number of metadata entries in one page.</summary>
    public const int MaximumPageSize = 128;

    private const string Prefix = "Models.Info.";
    private readonly ModelSourceCoverage? _coverage;
    private readonly ModelInfoDocument? _document;
    private readonly InspectionDomain _domain;
    private readonly string _file;
    private readonly int[] _layerOffsets;
    private readonly (string Label, object? Value)[] _summary;
    private readonly int[] _textureOffsets;
    private readonly ModelInfoWriterResult[] _writers;

    /// <summary>Snapshots result scalars and indexes immutable metadata while borrowing the existing inspection domain.</summary>
    /// <param name="result">The completed inspection result; input and cache retirement handles are not retained.</param>
    /// <param name="domain">The caller's existing source binding; this type does not create a navigation owner.</param>
    /// <param name="cancellationToken">Cancels metadata indexing, without publishing a partial presentation.</param>
    /// <exception cref="ArgumentNullException">The result or domain is null.</exception>
    /// <exception cref="OverflowException">The number of nested metadata entries exceeds the supported signed index range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels indexing.</exception>
    public ModelInfoPresentation(ModelInfoResult result, InspectionDomain domain,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(domain);
        cancellationToken.ThrowIfCancellationRequested();
        _domain = domain;
        _file = result.File;
        _document = result.Document;
        _coverage = result.Coverage;
        _writers = new ModelInfoWriterResult[result.Writers.Count];
        for (var index = 0; index < _writers.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _writers[index] = result.Writers[index];
        }

        _summary = Summary(result, domain.SourceGeneration);
        _textureOffsets = Offsets(_document?.Textures.Count ?? 0,
            index => _document!.Textures[index].MipLevels.Count, cancellationToken);
        _layerOffsets = Offsets(_document?.Layers.Count ?? 0,
            index => _document!.Layers[index].Members.Count, cancellationToken);
        var sections = new List<ModelInfoSection>
        {
            new(0, ModelInfoSectionKind.Summary, null, Label("Summary"), _summary.Length),
            new(1, ModelInfoSectionKind.Textures, null, Label("Textures"), _textureOffsets[^1]),
            new(2, ModelInfoSectionKind.Coverage, null, Label("Coverage"),
                _coverage is null ? 0 : checked(_coverage.TotalCount + 1)),
            new(3, ModelInfoSectionKind.MaterialPreparation, null, Label("MaterialPreparation"),
                _document?.MaterialPreparationRequirements.Count ?? 0),
            new(4, ModelInfoSectionKind.Layers, null, Label("Layers"), _layerOffsets[^1])
        };
        for (var index = 0; index < _writers.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sections.Add(new ModelInfoSection(sections.Count, ModelInfoSectionKind.Fidelity, index,
                DocumentText.Resource(Prefix + "WriterTitle", index, DocumentText.Raw(_writers[index].Format)),
                checked(1 + (_writers[index].Fidelity?.Rows.Count ?? 0))));
        }

        Sections = sections.AsReadOnly();
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Gets ordered categories, including a separate category for every requested writer occurrence.</summary>
    public IReadOnlyList<ModelInfoSection> Sections { get; }

    /// <summary>Formats only a bounded slice while retaining the exact original domain and source diagnostics.</summary>
    /// <param name="sectionIndex">The zero-based index in <see cref="Sections" />.</param>
    /// <param name="pageIndex">The zero-based page; an empty category admits page zero.</param>
    /// <param name="pageSize">The maximum entries to render, from one through <see cref="MaximumPageSize" />.</param>
    /// <param name="cancellationToken">Cancels before and between prepared entries.</param>
    /// <returns>An immutable document with full category counts and no silently omitted entries.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The category, page or page size is invalid.</exception>
    /// <exception cref="OperationCanceledException">Page preparation is canceled.</exception>
    public ModelInfoPage CreatePage(int sectionIndex, int pageIndex = 0, int pageSize = 32,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(sectionIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sectionIndex, Sections.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        if (pageSize is < 1 or > MaximumPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        }

        var section = Sections[sectionIndex];
        var pageCount = Math.Max(1, ((long)section.TotalItems + pageSize - 1) / pageSize);
        if (pageIndex >= pageCount)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex));
        }

        var start = checked(pageIndex * pageSize);
        var end = (int)Math.Min((long)start + pageSize, section.TotalItems);
        var rows = new List<DocumentSection>();
        var properties = new List<DocumentProperty>();
        for (var index = start; index < end; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (section.Kind == ModelInfoSectionKind.Summary)
            {
                properties.Add(Property(_summary[index].Label, _summary[index].Value));
            }
            else
            {
                rows.Add(Entry(section, index));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var document = new StructuredDocument(_domain, DocumentText.Raw(_file), caption: section.Title,
            properties: properties, sections: rows, note: Label(section.TotalItems == 0 ? "Empty" : "MetadataOnly"));
        return new ModelInfoPage(document, section, pageIndex, pageSize);
    }

    /// <summary>Indexes parent counts without enumerating or formatting child metadata.</summary>
    private static int[] Offsets(int count, Func<int, int> children, CancellationToken cancellationToken)
    {
        var offsets = new int[checked(count + 1)];
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            offsets[index + 1] = checked(offsets[index] + 1 + children(index));
        }

        return offsets;
    }

    /// <summary>Locates the original parent ordinal and child offset in logarithmic time.</summary>
    private static (int Parent, int Child) Locate(int[] offsets, int index)
    {
        var found = Array.BinarySearch(offsets, index);
        var parent = found >= 0 ? found : ~found - 1;
        return (parent, index - offsets[parent] - 1);
    }

    /// <summary>Prepares the requested entry without visiting other entries in its category.</summary>
    private DocumentSection Entry(ModelInfoSection section, int index)
    {
        return section.Kind switch
        {
            ModelInfoSectionKind.Textures => Texture(index),
            ModelInfoSectionKind.Coverage => Coverage(index),
            ModelInfoSectionKind.MaterialPreparation => Preparation(index),
            ModelInfoSectionKind.Layers => Layer(index),
            ModelInfoSectionKind.Fidelity => Fidelity(_writers[section.WriterIndex!.Value], index),
            _ => throw new ArgumentOutOfRangeException(nameof(section))
        };
    }

    /// <summary>Shows a texture's original image identity or one mip declaration, retaining gaps and unknown values.</summary>
    private DocumentSection Texture(int index)
    {
        var (parent, child) = Locate(_textureOffsets, index);
        var texture = _document!.Textures[parent];
        if (child >= 0)
        {
            var mip = texture.MipLevels[child];
            return Section("MipTitle", [
                Property("ImageIndex", texture.Index), Property("Name", texture.Name),
                Property("MipOrdinal", child), Property("MipLevel", mip.Level), Property("Presence", mip.Presence),
                Property("Width", mip.Width), Property("Height", mip.Height), Property("Depth", mip.Depth)
            ], texture.Index, mip.Level);
        }

        return Section("TextureTitle", [
            Property("ImageIndex", texture.Index), Property("Name", texture.Name),
            Property("Width", texture.Width), Property("Height", texture.Height),
            Property("BitsPerPixel", texture.BitsPerPixel),
            Property("Channels", texture.Channels), Property("Compression", texture.Compression),
            Property("Container", texture.Container),
            Property("Layout", texture.Layout), Property("MissingReason", texture.MissingReason),
            Property("MipCount", texture.MipLevels.Count),
            Property("ColorSpace", texture.ColorSpace), Property("Provenance", texture.ColorSpaceProvenance),
            Property("Evidence", texture.ColorSpaceEvidence), Property("Sha256", texture.Sha256),
            Property("Palette", texture.Palette)
        ], texture.Index);
    }

    /// <summary>Preserves independent census order and resolves each disposition by its exact source identity.</summary>
    private DocumentSection Coverage(int index)
    {
        var coverage = _coverage!;
        if (index == 0)
        {
            return Section("Coverage", [
                Property("SourceId", coverage.Source.SourceId), Property("Path", coverage.Source.Path),
                Property("Occurrence", coverage.Source.OccurrenceId), Property("Evidence", coverage.CensusEvidence),
                Property("Total", coverage.TotalCount), Property("Typed", coverage.TypedCount),
                Property("NativeOnly", coverage.NativeOnlyCount), Property("Dropped", coverage.DroppedCount)
            ]);
        }

        var element = coverage.Elements[index - 1];
        var disposition = coverage.GetClassification(element.Identity);
        return Section("CoverageTitle", [
            Property("Identity", element.Identity), Property("SourceKind", element.Kind),
            Property("Disposition", disposition.Kind), Property("Reason", disposition.Reason)
        ], index - 1);
    }

    /// <summary>Shows one original material index and its unresolved interpretation without inferring completion.</summary>
    private DocumentSection Preparation(int index)
    {
        var item = _document!.MaterialPreparationRequirements[index];
        return Section("MaterialTitle", [
            Property("MaterialIndex", item.MaterialIndex), Property("Code", item.Requirement.Code),
            Property("Reason", item.Requirement.Reason)
        ], item.MaterialIndex);
    }

    /// <summary>Retains every repeated node membership and the exact source-declared layer identity.</summary>
    private DocumentSection Layer(int index)
    {
        var (parent, child) = Locate(_layerOffsets, index);
        var layer = _document!.Layers[parent];
        if (child >= 0)
        {
            return Section("MemberTitle", [
                Property("LayerIndex", parent), Property("Identity", layer.Id),
                Property("MemberOrdinal", child), Property("NodeIndex", layer.Members[child])
            ], parent, child);
        }

        return Section("LayerTitle", [
            Property("LayerIndex", parent), Property("Identity", layer.Id), Property("Name", layer.Label),
            Property("DefaultOn", layer.DefaultOn), Property("SourceKind", layer.SourceKind),
            Property("ExclusiveGroup", layer.ExclusiveGroup),
            Property("MemberCount", layer.Members.Count)
        ], parent);
    }

    /// <summary>Shows explicit writer admission, pending classifications and numerical bounds without implying execution.</summary>
    private static DocumentSection Fidelity(ModelInfoWriterResult writer, int index)
    {
        if (index == 0)
        {
            var report = writer.Fidelity;
            var properties = new List<DocumentProperty>
            {
                Property("Writer", writer.Format), Property("Failure", writer.Failure),
                Property("RequiresExecutable", writer.RequiresExecutable),
                Property("ExecutableLocated", writer.ExecutableLocated),
                Property("ExecutablePath", writer.ExecutablePath),
                Property("ExecutableVersion", writer.ExecutableVersion?.ToString()),
                Property("ExecutionEvidence", Label("NotExecuted")), Property("Total", report?.Rows.Count),
                Property("Pending", report?.PendingCount),
                Property("Resolved", report is null ? null : report.Rows.Count - report.PendingCount)
            };
            foreach (var outcome in Enum.GetValues<ModelFidelityOutcome>())
            {
                properties.Add(Property("Outcome." + outcome, report?.Count(outcome)));
            }

            return Section("Fidelity", properties);
        }

        var row = writer.Fidelity!.Rows[index - 1];
        return Section("FidelityTitle", [
            Property("ElementKind", row.Target.Kind), Property("ElementIndex", row.Target.Index),
            Property("PrimitiveIndex", row.Target.PrimitiveIndex), Property("MorphIndex", row.Target.MorphTargetIndex),
            Property("FeatureId", row.FeatureId), Property("Resolution", Label(row.IsPending ? "Pending" : "Resolved")),
            Property("Outcome", row.Outcome is null ? Label("Pending") : Value(row.Outcome)),
            Property("Code", row.ReasonCode),
            Property("Reason", row.Description), Property("BoundDomain", row.Bounds?.Domain),
            Property("BoundUnit", row.Bounds?.Unit),
            Property("MaximumError", row.Bounds?.MaximumError), Property("ObservedError", row.Bounds?.ObservedError),
            Property("WithinLimit", row.Bounds is { ObservedError: not null } bounds ? bounds.IsWithinLimit : null)
        ], index - 1);
    }

    /// <summary>Copies only scalar summary evidence, explicitly excluding source and cache retirement handles.</summary>
    private static (string Label, object? Value)[] Summary(ModelInfoResult result, long generation)
    {
        var model = result.Document;
        var memory = result.Memory;
        return
        [
            ("File", result.File), ("SourceId", result.Reference.SourceId), ("Path", result.Reference.Path),
            ("Occurrence", result.Reference.OccurrenceId), ("Generation", generation),
            ("Provenance", result.Provenance),
            ("ExplicitlyNamed", result.ExplicitlyNamed), ("Status", result.Status), ("Reason", result.Reason),
            ("CleanupFailure", result.CleanupFailure), ("InputRetirementPending", result.UnretiredInput is not null),
            ("CacheRetirementPending", result.UnretiredCache is not null), ("ExitCode", result.ExitCode),
            ("Elapsed", result.Elapsed), ("FormatEvidence", result.FormatEvidence), ("Format", model?.Format),
            ("Name", model?.Name), ("Identity", model?.SourceIdentity), ("Vertices", model?.Vertices),
            ("Faces", model?.Faces),
            ("Animated", model?.IsAnimated), ("Skeleton", model?.HasSkeleton), ("Animations", model?.NumAnimations),
            ("Cameras", model?.NumCameras),
            ("NativeStates", model?.NativeStateCount), ("TextureCount", model?.Textures.Count),
            ("LayerCount", model?.Layers.Count),
            ("PreparationCount", model?.MaterialPreparationRequirements.Count),
            ("MetersPerUnit",
                model?.Units is { Provenance: not SceneValueProvenance.Unknown } units ? units.MetersPerUnit : null),
            ("UnitsProvenance", model?.Units?.Provenance),
            ("UnitsEvidence", model?.Units?.Evidence), ("Up", model?.Basis?.Up), ("Forward", model?.Basis?.Forward),
            ("Right", model?.Basis?.Right), ("Handedness", model?.Basis?.Handedness),
            ("Normalized", model?.Basis?.NormalizedByReader), ("BasisProvenance", model?.Basis?.Provenance),
            ("BasisEvidence", model?.Basis?.Evidence), ("SourceBytes", memory?.Estimate.SourceBytes),
            ("CompanionBytes", memory?.Estimate.CompanionBytes),
            ("RequiredBytes", memory?.Estimate.RequiredAvailableBytes),
            ("EstimateEvidence", memory?.Estimate.Evidence), ("PeakPrivateBytes", memory?.PeakPrivateBytes),
            ("PeakWorkingSetBytes", memory?.PeakWorkingSetBytes),
            ("MinimumAvailableBytes", memory?.MinimumAvailableBytes),
            ("AdmissionWait", memory?.AdmissionWait)
        ];
    }

    /// <summary>Constructs a localized group header around the already bounded requested entry.</summary>
    private static DocumentSection Section(string key, IEnumerable<DocumentProperty> properties,
        params object?[] arguments)
    {
        return new DocumentSection(DocumentText.Resource(Prefix + key, arguments), properties);
    }

    /// <summary>Pairs a localized label with an explicit raw scalar or localizable state.</summary>
    private static DocumentProperty Property(string key, object? value)
    {
        return new DocumentProperty(Label(key), Value(value));
    }

    /// <summary>Creates an unresolved shared-catalog label so language changes need no new page.</summary>
    private static DocumentText Label(string key)
    {
        return DocumentText.Resource(Prefix + key);
    }

    /// <summary>Formats scalar evidence invariantly while preserving localized unknown, boolean and enum states.</summary>
    private static DocumentText Value(object? value)
    {
        return value switch
        {
            null => Label("Unknown"),
            DocumentText text => text,
            bool boolean => Label(boolean ? "Yes" : "No"),
            Enum enumeration when Enum.IsDefined(enumeration.GetType(), enumeration) => Label(
                enumeration.GetType().Name + "." + enumeration),
            Enum enumeration => DocumentText.Raw(enumeration.ToString()),
            Vector3 vector => DocumentText.Raw(string.Create(CultureInfo.InvariantCulture,
                $"{vector.X:R}, {vector.Y:R}, {vector.Z:R}")),
            IFormattable scalar =>
                DocumentText.Raw(scalar.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty),
            string text => DocumentText.Raw(text),
            _ => throw new ArgumentException("Only immutable inspection scalar values are supported.", nameof(value))
        };
    }
}
