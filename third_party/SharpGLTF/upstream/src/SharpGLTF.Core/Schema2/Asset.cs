using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using SharpGLTF.Collections;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("{Version} {MinVersion} {Generator} {Copyright}")]
public sealed partial class Asset : IChildOf<ModelRoot>
{
    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate.IsTrue(nameof(Version), Version.TryParse(_version, out var ver),
            $"Unknown glTF major asset version: {_version}.");

        validate.IsGreaterOrEqual(nameof(Version), Version, MINVERSION);

        // if (MinVersion > MAXVERSION) result.AddSemanticError( $"Maximum supported version is {MAXVERSION} but found:{MinVersion}");
    }

    #endregion

    #region lifecycle

    internal Asset()
    {
    }

    internal static Asset CreateDefault(string copyright)
    {
        var av = AssemblyInformationalVersion;

        var generator = string.IsNullOrWhiteSpace(av) ? "SharpGLTF" : "SharpGLTF " + av;

        return new Asset
        {
            _generator = generator,
            _copyright = copyright,
            _version = MINVERSION.ToString(),
            _minVersion = null
        };
    }

    void IChildOf<ModelRoot>.SetLogicalParent(ModelRoot parent)
    {
        LogicalParent = parent;
    }

    public ModelRoot LogicalParent { get; private set; }

    #endregion

    #region properties

    public static string AssemblyInformationalVersion
    {
        get
        {
            var av = typeof(Asset).Assembly.GetCustomAttributes(true)
                .OfType<AssemblyInformationalVersionAttribute>()
                .FirstOrDefault();

            return av?.InformationalVersion ?? string.Empty;
        }
    }

    private static readonly Version ZEROVERSION = new(0, 0);
    private static readonly Version MINVERSION = new(2, 0);
    private static readonly Version MAXVERSION = new(2, 0);

    public string Copyright
    {
        get => _copyright;
        set => _copyright = value.AsEmptyNullable();
    }

    public string Generator
    {
        get => _generator;
        set => _generator = value.AsEmptyNullable();
    }

    public Version Version => Version.TryParse(_version, out var ver) ? ver : ZEROVERSION;

    public Version MinVersion => Version.TryParse(_minVersion, out var ver) ? ver : MINVERSION;

    #endregion

    #region extra properties

    // public String Title { get => _GetExtraInfo("title"); set => _SetExtraInfo("title", value); }

    // public String Author { get => _GetExtraInfo("author"); set => _SetExtraInfo("author", value); }

    // public String License { get => _GetExtraInfo("license"); set => _SetExtraInfo("license", value); }

    #endregion
}
