using System;
using System.Collections.Generic;
using System.Linq;
using SharpGLTF.IO;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

partial class ModelRoot
{
    #region properties

    public bool MeshQuantizationAllowed => _extensionsRequired.Contains("KHR_mesh_quantization");

    #endregion

    #region API

    /// <summary>Declares the caller's support policy for emitted KHR_animation_pointer channels.</summary>
    /// <param name="required">
    ///     Whether consumers must support the extension; false declares optional use without removing an
    ///     earlier requirement.
    /// </param>
    /// <remarks>
    ///     The extension permits optional use. Requiring it is an explicit caller policy, not an automatic
    ///     change to existing pointer channels. This declaration does not create or validate animation targets.
    /// </remarks>
    public void UseAnimationPointer(bool required = true)
    {
        _SetExtensionUsage("KHR_animation_pointer", true, required);
    }

    /// <summary>Declares the caller's support policy for an emitted, registered extension.</summary>
    /// <param name="extensionName">An exact name from <see cref="ExtensionsFactory.SupportedExtensions" />.</param>
    /// <param name="required">Whether consumers must support the extension; false does not remove an earlier requirement.</param>
    /// <exception cref="ArgumentException">The extension name is empty or unsupported.</exception>
    /// <remarks>
    ///     This declaration does not create backing objects, validate their use or alter policies for other extensions.
    ///     The caller must emit the declared extension; serialization discovers actual used extensions from those objects.
    /// </remarks>
    public void UseExtension(string extensionName, bool required = true)
    {
        Guard.NotNullOrEmpty(extensionName, nameof(extensionName));
        if (!ExtensionsFactory.SupportedExtensions.Contains(extensionName, StringComparer.Ordinal))
            throw new ArgumentException("The extension must be registered before declaring its support policy.",
                nameof(extensionName));
        _SetExtensionUsage(extensionName, true, required);
    }

    internal void UpdateExtensionsSupport()
    {
        var used = GatherUsedExtensions();

        // update the used list
        _extensionsUsed.Clear();
        _extensionsUsed.AddRange(used);

        _SetExtensionUsage("KHR_mesh_quantization", _extensionsUsed.Contains("KHR_mesh_quantization"), true);
    }

    internal IEnumerable<string> GatherUsedExtensions()
    {
        // retrieve ALL the property based objects of the whole model.
        var allObjects = new[] { this }
            .Concat(GetLogicalChildrenFlattened())
            .ToList();

        // check all the extensions used by each object
        var used = new HashSet<string>();

        // search for known extensions
        foreach (var c in allObjects)
        {
            var ids = c.Extensions
                .Select(item => ExtensionsFactory.Identify(c.GetType(), item.GetType()))
                .Where(item => !string.IsNullOrWhiteSpace(item));

            used.UnionWith(ids);
        }

        // search for unknown extensions
        foreach (var unk in allObjects.SelectMany(item => item.Extensions).OfType<UnknownNode>())
        {
            used.Add(unk.Name);
        }

        // search for special cases

        var isQuantized = MeshPrimitive.CheckAttributesQuantizationRequired(this);
        if (isQuantized) used.Add("KHR_mesh_quantization");

        return used;
    }

    private void _SetExtensionUsage(string extension, bool used, bool required)
    {
        if (!used)
        {
            _extensionsUsed.Remove(extension);
            _extensionsRequired.Remove(extension);
            return;
        }

        if (!_extensionsUsed.Contains(extension)) _extensionsUsed.Add(extension);
        if (required && !_extensionsRequired.Contains(extension)) _extensionsRequired.Add(extension);
    }

    internal void _ValidateExtensions(ValidationContext validate)
    {
        foreach (var iex in IncompatibleExtensions)
        {
            validate._LinkThrow("Extensions", iex);
        }

        foreach (var ext in GatherUsedExtensions())
        {
            if (!_extensionsUsed.Contains(ext)) validate._LinkThrow("Extensions", ext);
        }
    }

    #endregion
}
