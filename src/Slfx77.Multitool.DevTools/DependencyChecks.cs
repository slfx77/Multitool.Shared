using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Slfx77.Multitool.DevTools;

/// <summary>Checks or materializes an exact central package policy before NuGet restore runs.</summary>
public static class DependencyChecks
{
    /// <summary>Finds missing, differing, floating, or ambiguous central versions for the policy's package set.</summary>
    public static IReadOnlyList<string> Check(string root, DependencyPolicy policy)
    {
        Validate(policy);
        var path = Path.Combine(Path.GetFullPath(root), "Directory.Packages.props");
        if (!File.Exists(path))
        {
            return ["Missing Directory.Packages.props; run dependencies sync before restore."];
        }

        var document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        var issues = new List<string>();
        foreach (var package in policy.Packages.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var entries = FindVersions(document, package.Key).ToArray();
            if (entries.Length != 1)
            {
                issues.Add($"{package.Key}: expected one unconditional PackageVersion, found {entries.Length}.");
                continue;
            }

            if (entries[0].AncestorsAndSelf().Any(element => element.Attribute("Condition") is not null))
            {
                issues.Add($"{package.Key}: policy-managed PackageVersion has a condition.");
            }

            var actual = Version(entries[0]);
            if (actual != package.Value)
            {
                issues.Add($"{package.Key}: expected {package.Value}, found {actual}.");
            }
        }

        var central = CentralSettings(document).ToArray();
        if (central.Length != 1 || !IsUnconditionalTrue(central[0]))
        {
            issues.Add(
                "Directory.Packages.props requires exactly one unconditional true ManagePackageVersionsCentrally property.");
        }

        return issues;
    }

    /// <summary>Updates only explicit policy entries in a repository-owned props file without restoring packages.</summary>
    public static void Sync(string root, DependencyPolicy policy)
    {
        Validate(policy);
        var path = Path.Combine(Path.GetFullPath(root), "Directory.Packages.props");
        var document = File.Exists(path) ? XDocument.Load(path) : new XDocument(new XElement("Project"));
        var project = document.Root ?? throw new InvalidDataException("Central package file has no root element.");
        var namespaceName = project.Name.Namespace;
        var central = CentralSettings(document).ToArray();
        if (central.Length == 0)
        {
            project.AddFirst(new XElement(namespaceName + "PropertyGroup",
                new XElement(namespaceName + "ManagePackageVersionsCentrally", "true")));
        }
        else if (central.Length != 1 || !IsUnconditionalTrue(central[0]))
        {
            throw new InvalidDataException(
                "Central package management must have one unconditional true property before syncing.");
        }

        var group = project.Elements().FirstOrDefault(element => element.Name.LocalName == "ItemGroup"
                                                                 && (string?)element.Attribute("Label") ==
                                                                 "Multitool dependency policy");
        if (group is null)
        {
            group = new XElement(namespaceName + "ItemGroup", new XAttribute("Label", "Multitool dependency policy"));
            project.Add(group);
        }
        else if (group.AncestorsAndSelf().Any(element => element.Attribute("Condition") is not null))
        {
            throw new InvalidDataException("The Multitool dependency policy ItemGroup must be unconditional.");
        }

        foreach (var package in policy.Packages.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var entries = FindVersions(document, package.Key).ToArray();
            if (entries.Length > 1 || entries.Any(element =>
                    element.AncestorsAndSelf().Any(ancestor => ancestor.Attribute("Condition") is not null)))
            {
                throw new InvalidDataException(
                    $"Refusing to overwrite ambiguous or conditional versions for {package.Key}.");
            }

            if (entries.Length == 0)
            {
                group.Add(new XElement(namespaceName + "PackageVersion", new XAttribute("Include", package.Key),
                    new XAttribute("Version", package.Value)));
            }
            else
            {
                entries[0].Elements().Where(element => element.Name.LocalName == "Version").Remove();
                entries[0].SetAttributeValue("Version", package.Value);
            }
        }

        ReportJson.WriteText(path, document + "\n");
    }

    /// <summary>Rejects empty policies and non-exact package versions instead of letting restore select a version.</summary>
    private static void Validate(DependencyPolicy policy)
    {
        if (policy.SchemaVersion != 1 || string.IsNullOrWhiteSpace(policy.Version) || policy.Packages.Count == 0)
        {
            throw new InvalidDataException(
                "Dependency policy requires schemaVersion 1, a version, and package entries.");
        }

        foreach (var package in policy.Packages)
        {
            if (string.IsNullOrWhiteSpace(package.Key) || string.IsNullOrWhiteSpace(package.Value)
                                                       || !Regex.IsMatch(package.Value,
                                                           @"^\d+\.\d+\.\d+(?:\.\d+)?(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$",
                                                           RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
            {
                throw new InvalidDataException(
                    $"Policy package {package.Key} requires an exact literal package version.");
            }
        }
    }

    /// <summary>Finds both Include and Update central-version entries, leaving duplicates visible.</summary>
    private static IEnumerable<XElement> FindVersions(XDocument document, string name)
    {
        return document.Descendants()
            .Where(element => element.Name.LocalName == "PackageVersion"
                              && string.Equals(
                                  (string?)element.Attribute("Include") ?? (string?)element.Attribute("Update"), name,
                                  StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Retains every central-management declaration so duplicate or misplaced settings remain visible.</summary>
    private static IEnumerable<XElement> CentralSettings(XDocument document)
    {
        return document.Descendants().Where(element => element.Name.LocalName == "ManagePackageVersionsCentrally");
    }

    /// <summary>Accepts a literal true property only in a direct, unconditional project PropertyGroup.</summary>
    private static bool IsUnconditionalTrue(XElement element)
    {
        return element.Parent?.Name.LocalName == "PropertyGroup" && element.Parent.Parent == element.Document?.Root &&
               !element.AncestorsAndSelf().Any(ancestor => ancestor.Attribute("Condition") is not null) &&
               element.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads an MSBuild version attribute or child metadata element.</summary>
    private static string Version(XElement element)
    {
        return (string?)element.Attribute("Version")
               ?? element.Elements().FirstOrDefault(child => child.Name.LocalName == "Version")?.Value ?? "unresolved";
    }
}
