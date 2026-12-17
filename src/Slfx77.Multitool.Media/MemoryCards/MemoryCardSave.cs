using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>One save on a memory card.</summary>
/// <param name="Name">The save's folder on a PlayStation 2 card, or its file name on a PlayStation one.</param>
/// <param name="Files">The files in the save. A PlayStation save is one file.</param>
/// <param name="Created">When the save was made, or null when the card does not say.</param>
/// <param name="Modified">When the save last changed, or null when the card does not say.</param>
/// <param name="IsDamaged">Whether the list of the save's files could not be read. <paramref name="Files" /> is then empty.</param>
public sealed record MemoryCardSave(string Name, IReadOnlyList<MemoryCardFile> Files, DateTimeOffset? Created,
    DateTimeOffset? Modified, bool IsDamaged = false)
{
    private const string IconFile = "icon.sys";
    private const int MaximumIconBytes = 64 * 1024;
    private const int MaximumModelBytes = 8 * 1024 * 1024;

    /// <summary>Reads the title the console shows for the save.</summary>
    /// <returns>The title's lines, or none when the save holds no readable title.</returns>
    /// <exception cref="ObjectDisposedException">The card has been closed.</exception>
    public IReadOnlyList<string> ReadTitle()
    {
        if (Files.FirstOrDefault(static file => file.Name == IconFile) is { Length: <= MaximumIconBytes } icon)
        {
            return Ps2SaveIcon.TryRead(ReadStart(icon, (int)icon.Length))?.Title ?? [];
        }

        // A PlayStation save carries its title itself, on either console's cards.
        return Files is [var only] && Ps1SaveHeader.TryRead(ReadStart(only, Ps1SaveHeader.Bytes)) is { } header
            ? [header.Title]
            : [];
    }

    /// <summary>Reads the icon of a PlayStation save.</summary>
    /// <returns>The pictures in the order they are shown, or none when the save is not a PlayStation one.</returns>
    /// <exception cref="ObjectDisposedException">The card has been closed.</exception>
    public IReadOnlyList<DecodedImage> ReadIconPictures() =>
        Files is [var only] && only.Name != IconFile ? Ps1SaveIcon.Read(ReadStart(only, Ps1SaveIcon.MaximumBytes)) : [];

    /// <summary>Reads the model the console shows for a PlayStation 2 save in its list of saves.</summary>
    /// <returns>The model, or null when the save has none that can be read.</returns>
    /// <exception cref="ObjectDisposedException">The card has been closed.</exception>
    public Ps2IconModel? ReadIconModel()
    {
        return Ps2SaveIcon.TryRead(ReadIconSettings()) is { } settings ? ReadModel(settings.ListIcon) : null;
    }

    /// <summary>Reads all a view of the save's icon needs. Reads the files again, so call it once for each save.</summary>
    /// <returns>The models with their scene or the pictures, or null when the save has no icon that can be read.</returns>
    /// <exception cref="ObjectDisposedException">The card has been closed.</exception>
    public MemoryCardIcon? ReadIcon()
    {
        if (ReadIconPictures() is { Count: > 0 } pictures)
        {
            return new MemoryCardIcon([], null, pictures);
        }

        var icon = ReadIconSettings();
        if (Ps2SaveIcon.TryRead(icon) is not { } settings)
        {
            return null;
        }

        List<Ps2IconFile> models = [];
        (string Name, Ps2IconUses Use)[] uses =
            [(settings.ListIcon, Ps2IconUses.List), (settings.CopyIcon, Ps2IconUses.Copy), (settings.DeleteIcon, Ps2IconUses.Delete)];
        foreach (var file in uses.GroupBy(static use => use.Name, static use => use.Use))
        {
            if (ReadModel(file.Key) is { } model)
            {
                models.Add(new Ps2IconFile(file.Key, file.Aggregate(static (all, use) => all | use), model));
            }
        }

        return models.Count == 0 ? null : new MemoryCardIcon(models, Ps2IconScene.TryRead(icon), []);
    }

    private byte[] ReadIconSettings() =>
        Files.FirstOrDefault(static file => file.Name == IconFile) is { Length: <= MaximumIconBytes } icon
            ? ReadStart(icon, (int)icon.Length)
            : [];

    private Ps2IconModel? ReadModel(string name) =>
        Files.FirstOrDefault(file => file.Name == name) is { Length: <= MaximumModelBytes } model
            ? Ps2IconModel.TryRead(ReadStart(model, (int)model.Length))
            : null;

    private static byte[] ReadStart(MemoryCardFile file, int length)
    {
        try
        {
            using var stream = file.OpenRead();
            var start = new byte[Math.Min(length, stream.Length)];
            stream.ReadExactly(start);
            return start;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return [];
        }
    }
}
