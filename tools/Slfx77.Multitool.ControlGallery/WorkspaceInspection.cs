// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Reads the concepts' inspector data into the shared document model.</summary>
internal static class WorkspaceInspection
{
    /// <summary>Reads one item. A link's target index points into <paramref name="targets" />, which is filled with the data's own targets.</summary>
    internal static StructuredDocument Read(JsonElement detail, object owner, List<JsonElement> targets)
    {
        targets.Clear();
        JsonElement[] all = [.. detail.GetProperty("sections").EnumerateArray()];
        foreach (var field in all.Where(IsLinks).SelectMany(section => section.GetProperty("fields").EnumerateArray()))
            if (HasTarget(field, out var target)) targets.Add(target);
        var domain = new InspectionDomain(owner, 0, detail, targets, "links", targets.Count);
        List<DocumentReference> links = [], incoming = [];
        List<DocumentSection> sections = [];
        DocumentText? note = null;
        int next = 0;
        foreach (var section in all)
        {
            string title = section.GetProperty("title").GetString()!;
            var fields = section.GetProperty("fields").EnumerateArray();
            if (IsLinks(section))
            {
                (title == "Links" ? links : incoming).AddRange(fields.Select(field => new DocumentReference(DocumentText.Raw(field.GetProperty("value").GetString()!),
                    HasTarget(field, out _) ? new InspectionTarget(domain, next++) : null)));
                continue;
            }
            string? body = section.TryGetProperty("body", out var text) ? text.GetString() : null;
            if (title == "Note" && body is not null)
            {
                note = DocumentText.Raw(body);
                continue;
            }
            sections.Add(new DocumentSection(DocumentText.Raw(title), fields.Select(Property), body is null ? null : [DocumentText.Raw(body)]));
        }
        string? caption = detail.TryGetProperty("caption", out var under) ? under.GetString() : null;
        return new StructuredDocument(domain, DocumentText.Raw(detail.GetProperty("title").GetString()!), caption: caption is null ? null : DocumentText.Raw(caption),
            links: links, incoming: incoming, sections: sections, note: note);
    }

    private static bool IsLinks(JsonElement section) => section.GetProperty("title").GetString() is "Links" or "Referenced by";

    private static bool HasTarget(JsonElement field, out JsonElement target) => field.TryGetProperty("target", out target) && target.ValueKind is JsonValueKind.Number or JsonValueKind.Object;

    private static DocumentProperty Property(JsonElement field) => new(DocumentText.Raw(field.GetProperty("label").GetString()!), DocumentText.Raw(field.GetProperty("value").GetString()!.Replace('\t', ' ')),
        field.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array ? children.EnumerateArray().Select(Property) : null);
}
