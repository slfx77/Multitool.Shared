using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies localized labels remain distinct from immutable source text and machine values.</summary>
public sealed class DocumentTextTests
{
    /// <summary>Script code, braces, identifiers, whitespace, and line endings remain exact under language and pseudo changes.</summary>
    [Fact]
    public void RawSourceTextNeverChangesWithTheCatalog()
    {
        const string source = "  function field() { return 1.5; }\r\nfield:{0}\n";
        var text = DocumentText.Raw(source);
        Assert.Same(source, text.Resolve(Catalog("en-US")));
        Assert.Same(source, text.Resolve(Catalog("fr-FR")));
        Assert.Same(source, text.Resolve(Catalog("en-US", true)));
        Assert.Equal("", DocumentText.Raw("").Resolve(Catalog("en-US")));
    }

    /// <summary>Only explicit nested resources translate; scalar formatting follows the supplied catalog culture.</summary>
    [Fact]
    public void ResourceArgumentsAreCopiedAndResolveAgainstTheCurrentCatalog()
    {
        object?[] arguments = [DocumentText.Resource("field"), 1.5m, "field"];
        var message = DocumentText.Resource("message", arguments);
        arguments[0] = DocumentText.Raw("changed");
        arguments[1] = 99;
        arguments[2] = "changed";
        Assert.Equal("Name: 1.5 / field", message.Resolve(Catalog("en-US")));
        Assert.Equal("Nom: 1,5 / field", message.Resolve(Catalog("fr-FR")));
        Assert.Equal("Name: 1.5 / field", message.Resolve(Catalog("en-US")));
        Assert.Equal("[Name~~~~]", DocumentText.Resource("field").Resolve(Catalog("en-US", true)));
    }

    /// <summary>Mutable application objects cannot make an existing immutable message change later.</summary>
    [Fact]
    public void MutableFormatObjectsMustBeExplicitlySnapshotted()
    {
        var mutable = new StringBuilder("initial");
        Assert.Throws<ArgumentException>(() => DocumentText.Resource("single", mutable));
        var text = DocumentText.Resource("single", DocumentText.Raw(mutable.ToString()));
        mutable.Append(" changed");
        Assert.Equal("initial", text.Resolve(Catalog("en-US")));
    }

    /// <summary>Nested resource expressions have finite resolution work and reject oversize argument arrays.</summary>
    [Fact]
    public void ResourceExpressionsHaveExplicitBounds()
    {
        Assert.Throws<ArgumentException>(() =>
            DocumentText.Resource("single", new object?[DocumentText.MaximumFormatArguments + 1]));
        var nested = DocumentText.Raw("value");
        for (var index = 1; index < DocumentText.MaximumNestingDepth; index++)
        {
            nested = DocumentText.Resource("single", nested);
        }

        Assert.Equal("value", nested.Resolve(Catalog("en-US")));
        Assert.Throws<ArgumentException>(() => DocumentText.Resource("single", nested));

        var leaf = DocumentText.Resource("field");
        var broad = DocumentText.Resource("single", Enumerable.Repeat<object?>(leaf, 64).ToArray());
        Assert.Throws<ArgumentException>(() =>
            DocumentText.Resource("single", Enumerable.Repeat<object?>(broad, 64).ToArray()));
    }

    /// <summary>Invalid text inputs and malformed resource formats fail visibly rather than becoming source text.</summary>
    [Fact]
    public void InvalidInputsAndFormatFailuresAreExplicit()
    {
        Assert.Throws<ArgumentNullException>(() => DocumentText.Raw(null!));
        Assert.Throws<ArgumentException>(() => DocumentText.Resource(" "));
        Assert.Throws<ArgumentNullException>(() => DocumentText.Resource("single", null!));
        Assert.Throws<ArgumentNullException>(() => DocumentText.Raw("value").Resolve(null!));
        Assert.Throws<FormatException>(() => DocumentText.Resource("broken", 1).Resolve(Catalog("en-US")));
        Assert.Equal("", DocumentText.Resource("single", (object?)null).Resolve(Catalog("en-US")));
    }

    /// <summary>Creates small real catalogs exercising display culture, fallback, and pseudo-localization.</summary>
    private static StringCatalog Catalog(string culture, bool pseudo = false)
    {
        return new StringCatalog(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string>
                    { ["field"] = "Name", ["message"] = "{0}: {1:0.0} / {2}", ["single"] = "{0}", ["broken"] = "{9}" },
                ["fr-FR"] = new Dictionary<string, string>
                    { ["field"] = "Nom", ["message"] = "{0}: {1:0.0} / {2}" }
            }, CultureInfo.GetCultureInfo(culture), pseudo);
    }
}
