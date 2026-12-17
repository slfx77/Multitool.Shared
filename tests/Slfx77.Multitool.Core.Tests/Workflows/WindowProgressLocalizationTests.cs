// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Workflows;

/// <summary>Checks live progress localization against the real catalogs, scope lifetime and guarded presentation.</summary>
public sealed class WindowProgressLocalizationTests
{
    /// <summary>Language changes retain the visible phase and restore hidden resource labels with their latest fraction.</summary>
    [Fact]
    public void LanguageChangesPreserveTopAndHiddenScopeState()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var language = CreateLanguage();
        controller.ConfigureLanguage(language);
        using var first = controller.BeginResource("Progress.Extract", false, "bank.pre");
        first.Report(1, 4);
        host.Drain();
        AssertSnapshot(host, "Extracting bank.pre", 0.25);
        using var second = controller.BeginResource("Progress.Audio", true, "song");
        second.Report(1, 2);
        host.Drain();
        AssertSnapshot(host, "Audio song", 0.5, true);

        first.SetLabelResource("Progress.Count", 2);
        first.Report(3, 4);
        host.Drain();
        AssertSnapshot(host, "Audio song", 0.5, true);
        language.SetLanguage("fr-FR");
        host.Drain();
        AssertSnapshot(host, "Son song", 0.5, true);
        language.SetLanguage(DisplayLanguage.PseudoLanguage);
        host.Drain();
        var top = Assert.IsType<WindowProgressSnapshot>(host.Last);
        Assert.StartsWith("[Audio song", top.Label);
        Assert.EndsWith("]", top.Label);
        Assert.Contains("~", top.Label);
        Assert.Equal(0.5, top.Fraction);
        Assert.True(top.Indeterminate);

        second.Dispose();
        host.Drain();
        var restored = Assert.IsType<WindowProgressSnapshot>(host.Last);
        Assert.StartsWith("[Converting 2 files", restored.Label);
        Assert.Equal(0.75, restored.Fraction);
        Assert.False(restored.Indeterminate);
        language.SetLanguage("en-US");
        host.Drain();
        AssertSnapshot(host, "Converting 2 files", 0.75);
        Assert.Empty(host.Failures);
    }

    /// <summary>Both admission and label replacement snapshot caller arrays before deferred localization uses them.</summary>
    [Fact]
    public void ResourceArgumentsRemainCapturedAcrossUpdatesAndLanguages()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var language = CreateLanguage();
        controller.ConfigureLanguage(language);
        object?[] admissionArguments = ["original.pre"];
        using var scope = controller.BeginResource("Progress.Extract", false, admissionArguments);
        admissionArguments[0] = "mutated.pre";
        scope.Report(1, 4);
        host.Drain();
        AssertSnapshot(host, "Extracting original.pre", 0.25);

        object?[] replacementArguments = ["original song"];
        scope.SetLabelResource("Progress.Audio", replacementArguments);
        replacementArguments[0] = "mutated song";
        host.Drain();
        AssertSnapshot(host, "Audio original song", 0.25);
        language.SetLanguage("fr-FR");
        host.Drain();
        AssertSnapshot(host, "Son original song", 0.25);
        Assert.Empty(host.Failures);
    }

    /// <summary>A raw override stops localization without losing progress and a later resource override restores it.</summary>
    [Fact]
    public void RawOverrideRelinquishesTheResourceDescriptor()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var language = CreateLanguage();
        controller.ConfigureLanguage(language);
        using var scope = controller.BeginResource("Progress.Extract", true, "bank.pre");
        scope.Report(1, 2);
        host.Drain();
        scope.SetLabel("Source {0} stays raw");
        host.Drain();
        var count = host.Published.Count;
        host.EnqueueFailure = new IOException("Raw progress must not dispatch on a language change.");
        language.SetLanguage("fr-FR");
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        AssertSnapshot(host, "Source {0} stays raw", 0.5, true);
        Assert.Empty(host.Failures);

        host.EnqueueFailure = null;
        scope.SetLabelResource("Progress.Audio", "song");
        host.Drain();
        AssertSnapshot(host, "Son song", 0.5, true);
    }

    /// <summary>Resources require the window language, while raw document labels and late valid admission stay compatible.</summary>
    [Fact]
    public void LanguageConfigurationHasOneBorrowedOwnerAndRetiredAdmissionIsInert()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var raw = controller.Begin(DocumentText.Raw("Original {0}"));
        Assert.Throws<InvalidOperationException>(() => controller.BeginResource("Progress.Extract", false, "bank.pre"));
        Assert.Throws<InvalidOperationException>(() => raw.SetLabelResource("Progress.Extract", "bank.pre"));
        host.Drain();
        AssertSnapshot(host, "Original {0}", 0);
        var language = CreateLanguage();
        controller.ConfigureLanguage(language);
        var count = host.Published.Count;
        controller.ConfigureLanguage(language);
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        var other = CreateLanguage();
        Assert.Throws<InvalidOperationException>(() => controller.ConfigureLanguage(other));
        var expression = DocumentText.Resource("Progress.Audio", "song");
        using var localized = controller.Begin(expression, true);
        localized.Report(1, 4);
        host.Drain();
        AssertSnapshot(host, "Audio song", 0.25, true);
        other.SetLanguage("fr-FR");
        host.Drain();
        AssertSnapshot(host, "Audio song", 0.25, true);

        controller.Dispose();
        count = host.Published.Count;
        host.EnqueueFailure = new IOException("Retired progress must not dispatch.");
        controller.ConfigureLanguage(other);
        language.SetLanguage("fr-FR");
        other.SetLanguage(DisplayLanguage.PseudoLanguage);
        using var retired = controller.BeginResource("Progress.Extract", false, "late.pre");
        retired.SetLabelResource("Progress.Audio", "late song");
        retired.Report(1, 1);
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        Assert.Null(host.Last);
        Assert.Empty(host.Failures);
    }

    /// <summary>A retired resource scope releases its descriptor and cannot dispatch or revive on language changes.</summary>
    [Fact]
    public void RetiredResourceScopeCannotRevive()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var language = CreateLanguage();
        controller.ConfigureLanguage(language);
        using var scope = controller.BeginResource("Progress.Audio", false, "song");
        host.Drain();
        scope.Dispose();
        host.Drain();
        Assert.Null(host.Last);
        var count = host.Published.Count;
        host.EnqueueFailure = new IOException("Retired scope must not dispatch.");
        scope.SetLabelResource("Progress.Extract", "late.pre");
        scope.Report(1, 1);
        scope.SetIndeterminate(true);
        language.SetLanguage("fr-FR");
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        Assert.Empty(host.Failures);
    }

    /// <summary>Failed native clearing still detaches localization, and retry reports the exact original cleanup error.</summary>
    [Fact]
    public void FailedClearDetachesLanguageBeforeTheRetry()
    {
        var host = new WindowProgressTestHost();
        var controller = host.Controller;
        var language = CreateLanguage();
        controller.ConfigureLanguage(language);
        using var scope = controller.BeginResource("Progress.Audio", false, "song");
        host.Drain();
        var original = new IOException("Native clear failed.");
        host.BeforePresent = (snapshot, _) =>
        {
            if (snapshot is null && host.ClearAttempts == 1)
            {
                throw original;
            }
        };
        Assert.Same(original, Assert.Throws<IOException>(controller.Dispose));
        var count = host.Published.Count;
        host.EnqueueFailure = new IOException("Detached localization must not dispatch.");
        language.SetLanguage("fr-FR");
        scope.SetLabelResource("Progress.Extract", "late.pre");
        host.Drain();
        Assert.Equal(count, host.Published.Count);
        Assert.Same(original, Assert.Single(host.Failures));
        AssertSnapshot(host, "Audio song", 0);
        Assert.Same(original, Assert.Throws<IOException>(controller.Dispose));
        Assert.Null(host.Last);
        Assert.Equal(2, host.ClearAttempts);
        Assert.Same(original, Assert.Single(host.Failures));
    }

    /// <summary>Malformed resource formatting preserves the last display and exact diagnostic through recovery and retirement.</summary>
    [Fact]
    public void FormatFailureRetainsTheOriginalDiagnosticAndLastPublication()
    {
        var host = new WindowProgressTestHost();
        var controller = host.Controller;
        controller.ConfigureLanguage(CreateLanguage());
        using var scope = controller.BeginResource("Progress.Audio", false, "song");
        scope.Report(1, 2);
        host.Drain();
        var count = host.Published.Count;
        scope.SetLabelResource("Progress.Bad", "only one argument");
        host.Drain();
        var original = Assert.IsType<FormatException>(Assert.Single(host.Failures));
        Assert.Equal(count, host.Published.Count);
        AssertSnapshot(host, "Audio song", 0.5);
        scope.SetLabelResource("Progress.Extract", "recovered.pre");
        host.Drain();
        AssertSnapshot(host, "Extracting recovered.pre", 0.5);
        Assert.Same(original, Assert.Throws<FormatException>(controller.Dispose));
        Assert.Null(host.Last);
        Assert.Same(original, Assert.Throws<FormatException>(controller.Dispose));
        Assert.Same(original, Assert.Single(host.Failures));
        Assert.Equal(1, host.ClearAttempts);
    }

    /// <summary>A language switch during real catalog lookup rejects the earlier catalog's in-flight label.</summary>
    [Fact]
    public void ReentrantCatalogLanguageChangeCannotPublishTheOldLanguage()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var armed = false;
        DisplayLanguage? language = null;
        language = CreateLanguage(() =>
        {
            if (!armed)
            {
                return;
            }

            armed = false;
            language!.SetLanguage("fr-FR");
        });
        controller.ConfigureLanguage(language);
        using var scope = controller.BeginResource("Progress.Extract", false, "bank.pre");
        scope.Report(1, 4);
        armed = true;
        host.Drain();
        AssertSnapshot(host, "Extraction bank.pre", 0.25);
        Assert.Single(host.Published);
        Assert.Empty(host.Failures);
    }

    /// <summary>Replacing a keyed label during catalog lookup gives the raw replacement exclusive publication authority.</summary>
    [Fact]
    public void ReentrantCatalogRawOverrideCannotPublishTheResourceLabel()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var armed = false;
        WindowProgressScope? scope = null;
        var language = CreateLanguage(() =>
        {
            if (!armed)
            {
                return;
            }

            armed = false;
            scope!.SetLabel("Raw replacement {0}");
        });
        controller.ConfigureLanguage(language);
        using var active = controller.BeginResource("Progress.Extract", true, "bank.pre");
        scope = active;
        active.Report(1, 2);
        armed = true;
        host.Drain();
        AssertSnapshot(host, "Raw replacement {0}", 0.5, true);
        Assert.Single(host.Published);
        Assert.Empty(host.Failures);
    }

    /// <summary>Scope or window retirement during catalog lookup clears progress before any stale resource label can appear.</summary>
    /// <param name="retireController">Whether lookup retires the entire window instead of only its current scope.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReentrantCatalogRetirementCannotPublishTheRetiredLabel(bool retireController)
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        var armed = false;
        WindowProgressScope? scope = null;
        var language = CreateLanguage(() =>
        {
            if (!armed)
            {
                return;
            }

            armed = false;
            if (retireController)
            {
                controller.Dispose();
            }
            else
            {
                scope!.Dispose();
            }
        });
        controller.ConfigureLanguage(language);
        using var active = controller.BeginResource("Progress.Extract", false, "bank.pre");
        scope = active;
        armed = true;
        host.Drain();
        Assert.Null(Assert.Single(host.Published));
        Assert.Empty(host.Failures);
    }

    /// <summary>Creates production catalogs with two display languages and an optional reentrant dictionary lookup.</summary>
    /// <param name="onLookup">An optional callback during resource lookup, outside the progress controller's state lock.</param>
    /// <returns>A real display-language owner whose dictionaries remain fixed for the test.</returns>
    private static DisplayLanguage CreateLanguage(Action? onLookup = null)
    {
        var comparer = EqualityComparer<string>.Create((left, right) =>
        {
            onLookup?.Invoke();
            return StringComparer.Ordinal.Equals(left, right);
        }, static value => StringComparer.Ordinal.GetHashCode(value));
        var catalogs = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en-US"] = new Dictionary<string, string>(comparer)
            {
                ["Progress.Extract"] = "Extracting {0}",
                ["Progress.Audio"] = "Audio {0}",
                ["Progress.Count"] = "Converting {0} files",
                ["Progress.Bad"] = "Broken {1}"
            },
            ["fr-FR"] = new Dictionary<string, string>(comparer)
            {
                ["Progress.Extract"] = "Extraction {0}",
                ["Progress.Audio"] = "Son {0}",
                ["Progress.Count"] = "Conversion de {0} fichiers",
                ["Progress.Bad"] = "Erreur {1}"
            }
        };
        return new DisplayLanguage((culture, pseudo) => new StringCatalog(catalogs, culture, pseudo),
            CultureInfo.GetCultureInfo("en-US"), "en-US");
    }

    /// <summary>Checks the actual committed production snapshot without substituting a presentation implementation.</summary>
    /// <param name="host">The existing deterministic dispatcher and guarded presenter.</param>
    /// <param name="label">The expected resolved or exact raw label.</param>
    /// <param name="fraction">The expected retained progress fraction.</param>
    /// <param name="indeterminate">Whether this scope's numeric percentage remains hidden.</param>
    private static void AssertSnapshot(WindowProgressTestHost host, string label, double fraction,
        bool indeterminate = false)
    {
        var snapshot = Assert.IsType<WindowProgressSnapshot>(host.Last);
        Assert.Equal(label, snapshot.Label);
        Assert.Equal(fraction, snapshot.Fraction);
        Assert.Equal(indeterminate, snapshot.Indeterminate);
    }
}
