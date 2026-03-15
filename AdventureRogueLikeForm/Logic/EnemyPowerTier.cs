namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Enemy power tier used to determine raw stat generation relative to band targets.
    ///
    /// Band-relative scaling rules (apply before passing raw values to CombatStatScaler):
    ///   Elite:  for each level below band max, reduce expected raw value by 2%.
    ///   Normal: for each level below band max, reduce expected raw value by 4%.
    ///   Boss:   always uses 100% of the band target.
    ///   FinalBoss: uses its own special tuned profile (band 50 space, separately configured).
    /// </summary>
    public enum EnemyPowerTier
    {
        Normal,
        Elite,
        Boss,
        FinalBoss
    }
}
