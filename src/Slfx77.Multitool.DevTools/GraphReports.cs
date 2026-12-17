using System.Globalization;
using System.Security;
using System.Text;
using System.Xml;

namespace Slfx77.Multitool.DevTools;

/// <summary>Writes complete static graphs in machine-readable, textual, DOT, and SVG representations.</summary>
public static class GraphReports
{
    /// <summary>Writes separate dependency projections without truncating large node or edge sets.</summary>
    public static void Write(string directory, SourceInventory inventory)
    {
        Directory.CreateDirectory(directory);
        ReportJson.Write(Path.Combine(directory, "graph.json"), new
        {
            schemaVersion = 1,
            coverage =
                "Evaluated managed projects and direct static semantic dependencies; dynamic, virtual, reflection, and missing-reference limitations remain explicit.",
            completeSourceInventory = inventory.Complete,
            inventory.Diagnostics,
            inventory.Nodes,
            inventory.Edges
        });
        WriteProjection(directory, "projects", inventory, ["project-reference"]);
        WriteProjection(directory, "packages", inventory,
            ["package-reference", "resolved-package", "package-dependency"]);
        WriteProjection(directory, "types", inventory, ["type-signature"]);
        WriteProjection(directory, "calls", inventory, ["call"]);
    }

    /// <summary>Writes one unabridged projection and retains isolated nodes of its primary kind.</summary>
    private static void WriteProjection(string directory, string name, SourceInventory inventory, string[] edgeKinds)
    {
        var edges = inventory.Edges.Where(edge => edgeKinds.Contains(edge.Kind, StringComparer.Ordinal)).ToArray();
        var ids = edges.SelectMany(edge => new[] { edge.From, edge.To }).ToHashSet(StringComparer.Ordinal);
        var primaryKind = name switch
        {
            "projects" => "project", "packages" => "package", "types" => "type", _ => "method"
        };
        var nodes = inventory.Nodes.Where(node => ids.Contains(node.Id) || node.Kind == primaryKind).ToArray();
        var indexes = nodes.Select((node, index) => (node.Id, index))
            .ToDictionary(item => item.Id, item => item.index, StringComparer.Ordinal);
        var dot = new StringBuilder("digraph dependencies {\n  rankdir=LR;\n");
        var plain = new StringBuilder("Static " + name + " graph. Runtime targets are not inferred.\n\nNodes:\n");
        foreach (var node in nodes)
        {
            dot.Append("  n").Append(indexes[node.Id]).Append(" [label=\"").Append(DotEscape(node.Label))
                .Append("\"];\n");
            plain.Append(node.Id).Append('\t').Append(node.Kind).Append('\t').AppendLine(node.Label);
        }

        plain.AppendLine("\nEdges:");
        foreach (var edge in edges)
        {
            dot.Append("  n").Append(indexes[edge.From]).Append(" -> n").Append(indexes[edge.To])
                .Append(" [label=\"").Append(DotEscape(edge.Kind + ": " + edge.Resolution)).Append("\"];").AppendLine();
            plain.Append(edge.From).Append(" -> ").Append(edge.To).Append('\t').Append(edge.Kind)
                .Append('\t').Append(edge.Resolution).Append('\t').AppendLine(edge.Detail);
        }

        dot.AppendLine("}");
        ReportJson.WriteText(Path.Combine(directory, name + ".dot"), dot.ToString());
        ReportJson.WriteText(Path.Combine(directory, name + ".txt"),
            plain.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
        WriteSvg(Path.Combine(directory, name + ".svg"), name, nodes, edges, indexes);
    }

    /// <summary>Renders every node and edge in a deterministic grid with full labels available in tooltips.</summary>
    private static void WriteSvg(string path, string name, GraphNode[] nodes, GraphEdge[] edges,
        Dictionary<string, int> indexes)
    {
        const int columns = 4;
        const int columnWidth = 420;
        const int rowHeight = 72;
        var rows = Math.Max(1, (nodes.Length + columns - 1) / columns);
        var height = 70L + (long)rows * rowHeight;
        var svg = new StringBuilder();
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1680\" height=\"")
            .Append(height.ToString(CultureInfo.InvariantCulture)).Append("\" viewBox=\"0 0 1680 ")
            .Append(height.ToString(CultureInfo.InvariantCulture)).Append("\">\n")
            .Append("<title>").Append(XmlEscape(name)).Append(" static dependency graph</title>\n")
            .Append(
                "<defs><marker id=\"arrow\" markerWidth=\"6\" markerHeight=\"6\" refX=\"5\" refY=\"3\" orient=\"auto\"><path d=\"M0,0 L6,3 L0,6 Z\" fill=\"#667085\"/></marker></defs>\n")
            .Append("<rect width=\"100%\" height=\"100%\" fill=\"#fafafa\"/>\n")
            .Append("<text x=\"20\" y=\"26\" font-family=\"sans-serif\" font-size=\"16\">")
            .Append(XmlEscape(
                $"{name}: {nodes.Length} nodes, {edges.Length} edges. Full static graph; hover for labels. Runtime targets are not inferred."))
            .Append("</text>\n<g stroke=\"#667085\" stroke-opacity=\"0.25\" fill=\"none\">\n");
        foreach (var edge in edges)
        {
            var from = indexes[edge.From];
            var to = indexes[edge.To];
            var x1 = from % columns * columnWidth + 210;
            var y1 = from / columns * rowHeight + 92;
            var x2 = to % columns * columnWidth + 210;
            var y2 = to / columns * rowHeight + 68;
            svg.Append(CultureInfo.InvariantCulture,
                    $"<path d=\"M{x1},{y1} L{x2},{y2}\" marker-end=\"url(#arrow)\"><title>")
                .Append(XmlEscape(edge.From + " → " + edge.To + " (" + edge.Resolution + ")"))
                .Append("</title></path>\n");
        }

        svg.Append("</g>\n<g font-family=\"sans-serif\" font-size=\"11\">\n");
        for (var index = 0; index < nodes.Length; index++)
        {
            var node = nodes[index];
            var x = index % columns * columnWidth + 10;
            var y = index / columns * rowHeight + 54;
            var label = node.Label.Length > 58 ? node.Label[..55] + "..." : node.Label;
            svg.Append(CultureInfo.InvariantCulture,
                $"<g><title>{XmlEscape(node.Id + "\n" + node.Label)}</title><rect x=\"{x}\" y=\"{y}\" width=\"400\" height=\"40\" rx=\"4\" fill=\"white\" stroke=\"#344054\"/><text x=\"{x + 8}\" y=\"{y + 24}\">{XmlEscape(label)}</text></g>\n");
        }

        svg.Append("</g>\n</svg>\n");
        ReportJson.WriteText(path, svg.ToString());
    }

    /// <summary>Escapes full labels for Graphviz string literals.</summary>
    private static string DotEscape(string value)
    {
        return Printable(value).Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r", "", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    /// <summary>Escapes user-controlled labels for XML text and attributes.</summary>
    private static string XmlEscape(string value)
    {
        return SecurityElement.Escape(Printable(value));
    }

    /// <summary>Preserves XML-invalid control characters as visible Unicode escapes in visual labels.</summary>
    private static string Printable(string value)
    {
        var result = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (XmlConvert.IsXmlChar(character))
            {
                result.Append(character);
            }
            else if (char.IsHighSurrogate(character) && index + 1 < value.Length &&
                     char.IsLowSurrogate(value[index + 1]))
            {
                result.Append(character).Append(value[++index]);
            }
            else
            {
                result.Append("\\u").Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
            }
        }

        return result.ToString();
    }
}
