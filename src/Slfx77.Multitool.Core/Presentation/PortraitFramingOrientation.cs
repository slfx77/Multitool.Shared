namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Selects an explicit subject-relative portrait camera without inferring subject type from anatomy availability.</summary>
public enum PortraitFramingOrientation
{
    /// <summary>A shallow three-quarter character view, with its authored facing direction projected to the right.</summary>
    CharacterFacingRight,

    /// <summary>A true isometric object view, with its authored front projected toward the image's lower-left corner.</summary>
    ObjectFrontLowerLeft
}
