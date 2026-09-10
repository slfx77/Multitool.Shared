namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Associates a shared gallery tile with the application's exact typed source reference.</summary>
/// <typeparam name="TReference">The source identity required by the application's decoder adapter.</typeparam>
public abstract class ThumbnailItem<TReference> : ThumbnailTile where TReference : notnull
{
    /// <summary>The exact source reference supplied by the application adapter.</summary>
    public required TReference Reference { get; init; }
}
