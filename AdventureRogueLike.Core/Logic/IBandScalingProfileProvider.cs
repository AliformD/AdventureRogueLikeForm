namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Provides band scaling profiles. Implement this interface to swap in
    /// loot-derived target ratings once gear generation formulas are available.
    /// </summary>
    public interface IBandScalingProfileProvider
    {
        BandScalingProfile GetProfile(ProgressionBand band);
    }
}
