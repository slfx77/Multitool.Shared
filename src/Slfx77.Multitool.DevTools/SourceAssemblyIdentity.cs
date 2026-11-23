using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Slfx77.Multitool.DevTools;

/// <summary>Represents evaluated assembly version/public-key identity without emitting or loading project outputs.</summary>
internal static class SourceAssemblyIdentity
{
    /// <summary>Adds SDK version syntax and captures signing identity for source-to-package symbol binding.</summary>
    /// <param name="root">Absolute selected repository root.</param>
    /// <param name="project">Evaluated current project and its identity inputs.</param>
    /// <param name="projectId">Framework-qualified source owner.</param>
    /// <param name="compilation">Current captured source and package/runtime metadata.</param>
    /// <param name="inventory">Receives identity provenance and captured key exclusions.</param>
    /// <param name="semanticOnly">Whether this project is excluded from authored-body coverage.</param>
    /// <param name="cancellationToken">Cancels syntax and public-key identity queries.</param>
    /// <returns>A source compilation with the declared version and immutable public key.</returns>
    internal static CSharpCompilation Apply(string root, EvaluatedProject project, string projectId,
        CSharpCompilation compilation, SourceInventory inventory, bool semanticOnly,
        CancellationToken cancellationToken)
    {
        var identity = project.AssemblyIdentity ??
                       throw new InvalidDataException("Assembly identity inputs were not evaluated.");
        if (identity.Unsupported is not null)
        {
            throw new InvalidDataException("Unsupported assembly identity: " + identity.Unsupported);
        }

        if (identity.KeyContainer.Length > 0)
        {
            throw new InvalidDataException("Machine signing key containers are not supported by source inventory.");
        }

        if (identity.GenerateVersion)
        {
            var version = Version(identity.AssemblyVersion, identity.Version);
            var attribute = CSharpSyntaxTree.ParseText(
                "[assembly: global::System.Reflection.AssemblyVersionAttribute(\"" + version + "\")]",
                new CSharpParseOptions(compilation.LanguageVersion), cancellationToken: cancellationToken);
            compilation = compilation.AddSyntaxTrees(attribute);
        }

        var attributes = compilation.Assembly.GetAttributes();
        if (attributes.Count(attribute =>
                attribute.AttributeClass?.ToDisplayString() == "System.Reflection.AssemblyVersionAttribute") > 1)
        {
            throw new InvalidDataException(
                "Duplicate assembly-version attributes; source inventory will not choose one.");
        }

        foreach (var attribute in attributes.Where(attribute =>
                     attribute.AttributeClass?.ToDisplayString() == "System.Reflection.AssemblyVersionAttribute"))
        {
            if (attribute.ConstructorArguments.Length != 1 ||
                attribute.ConstructorArguments[0].Value is not string version)
            {
                throw new InvalidDataException("Assembly version attribute did not resolve to one constant string.");
            }

            _ = Version(version, "");
        }

        if (attributes.Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() is "System.Reflection.AssemblyKeyFileAttribute"
                    or "System.Reflection.AssemblyKeyNameAttribute"
                    or "System.Reflection.AssemblySignatureKeyAttribute"))
        {
            throw new InvalidDataException(
                "Source signing attributes require explicit unsupported key resolution; use evaluated project signing inputs.");
        }

        if (identity.KeyFile.Length > 0)
        {
            var relative = SourceDiscovery.Normalize(Path.GetRelativePath(root, identity.KeyFile));
            var key = SemanticReferenceProjects.RequireContainedFile(root, relative);
            if (!Path.GetExtension(key).Equals(".snk", StringComparison.OrdinalIgnoreCase)
                && !Path.GetExtension(key).Equals(".pub", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Only explicit .snk/.pub signing key files are supported; certificate/password resolution is not evaluated.");
            }

            var before = ReportJson.HashFile(key);
            var keyOptions = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithCryptoKeyFile(key).WithStrongNameProvider(new DesktopStrongNameProvider());
            // The public Roslyn key reader understands both private-key and public-key blobs.
            // Freeze only the resulting public key in the real compilation; no private key is emitted or retained there.
            var probe = CSharpCompilation.Create("SemanticKeyProbe", options: keyOptions);
            var publicKey = probe.Assembly.Identity.PublicKey;
            if (publicKey.IsDefaultOrEmpty)
            {
                throw new InvalidDataException("Roslyn could not read the declared signing key.");
            }

            if (ReportJson.HashFile(key) != before)
            {
                throw new InvalidDataException("Signing key changed while its identity was captured.");
            }

            compilation = compilation.WithOptions(compilation.Options.WithCryptoPublicKey(publicKey)
                .WithPublicSign(identity.PublicSign).WithDelaySign(identity.DelaySign));
            inventory.Exclusions.Add(new ExcludedSource(relative,
                    semanticOnly ? "semantic-reference-signing-key" : "assembly-signing-key",
                    projectId +
                    ": Public-key identity only; private bytes are not reported and no assembly is emitted.")
                { SourceHash = before });
        }
        else if (identity.SignAssembly || identity.PublicSign || identity.DelaySign == true)
        {
            throw new InvalidDataException("Signing was requested without an explicit supported key file.");
        }

        foreach (var diagnostic in compilation.GetDeclarationDiagnostics(cancellationToken)
                     .Where(diagnostic => diagnostic.Id is "CS7034" or "CS7035" or "CS8357"))
        {
            throw new InvalidDataException("Unsupported source assembly version: " +
                                           diagnostic.GetMessage(CultureInfo.InvariantCulture));
        }

        var assemblyId = "source-assembly:" + projectId;
        inventory.Nodes.Add(new GraphNode(assemblyId, "assembly", compilation.Assembly.Identity.GetDisplayName()));
        inventory.Edges.Add(new GraphEdge(projectId, assemblyId, "assembly-identity",
            "resolved-from-source-and-evaluation",
            identity.GenerateVersion
                ? "SDK assembly-version syntax plus captured source/public-key identity; no project output DLL."
                : "Assembly version from captured source declarations; captured public-key identity; no project output DLL."));
        return compilation;
    }

    /// <summary>
    ///     Uses the SDK numeric version default only for a supported finite version spelling; wildcards remain
    ///     unsupported.
    /// </summary>
    /// <param name="explicitVersion">Optional evaluated AssemblyVersion override.</param>
    /// <param name="packageVersion">Evaluated Version used by the SDK GetAssemblyVersion default.</param>
    /// <returns>An explicit four-part CLR assembly version.</returns>
    private static string Version(string explicitVersion, string packageVersion)
    {
        var value = explicitVersion;
        if (value.Length == 0)
        {
            var buildParts = packageVersion.Split('+');
            var releaseParts = buildParts[0].Split('-', 2);
            if (buildParts.Length > 2 || (buildParts.Length == 2 && !IsVersionSuffix(buildParts[1]))
                                      || (releaseParts.Length == 2 && !IsVersionSuffix(releaseParts[1])))
            {
                throw new InvalidDataException("Unsupported package-version spelling for SDK assembly identity.");
            }

            value = releaseParts[0];
        }

        var components = value.Split('.');
        if (components.Length is < 2 or > 4 || components.Any(component =>
                                                component.Length == 0 || component.Any(character =>
                                                    !char.IsAsciiDigit(character)))
                                            || !System.Version.TryParse(value, out var parsed) ||
                                            parsed.Major >= ushort.MaxValue || parsed.Minor >= ushort.MaxValue
                                            || parsed.Build >= ushort.MaxValue || parsed.Revision >= ushort.MaxValue)
        {
            throw new InvalidDataException(
                "Assembly identity requires a finite numeric version; wildcard/invalid versions are unsupported.");
        }

        return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision))
            .ToString();
    }

    /// <summary>Admits only nonempty dot-separated ASCII identifiers in the bounded SDK version suffix.</summary>
    /// <param name="suffix">Prerelease or build suffix without its separator.</param>
    /// <returns>Whether the suffix has the supported NuGet identifier spelling.</returns>
    private static bool IsVersionSuffix(string suffix)
    {
        return suffix.Split('.').All(identifier => identifier.Length > 0
                                                   && identifier.All(character =>
                                                       char.IsAsciiLetterOrDigit(character) || character == '-'));
    }
}
