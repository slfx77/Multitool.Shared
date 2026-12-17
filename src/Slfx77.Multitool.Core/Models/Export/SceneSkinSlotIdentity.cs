namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One retained influence slot's palette identity and actual written weight.</summary>
/// <param name="Joint">The palette joint index, or minus one for an absent slot.</param>
/// <param name="WrittenWeight">The exact written weight, widened to a double.</param>
public readonly record struct SceneSkinSlotIdentity(int Joint, double WrittenWeight)
{
    /// <summary>The identity of a slot beyond the retained influence count.</summary>
    public static SceneSkinSlotIdentity None => new(-1, 0);
}
