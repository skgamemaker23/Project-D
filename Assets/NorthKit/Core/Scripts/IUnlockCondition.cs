namespace BuilderSystem
{
    /// <summary>
    /// Progression hook. A recipe or building piece may carry one of these; the game asks
    /// <see cref="IsUnlocked"/> before showing or allowing it. This asset ships NO progression
    /// system — only this contract, a default that is always unlocked, and the call sites.
    ///
    /// A buyer implements their own condition (player level, quest flag, owned item, research
    /// state, …) as a plain [System.Serializable] class and assigns it to the carrier's
    /// [SerializeReference] field in the inspector — no changes to this package required.
    /// </summary>
    public interface IUnlockCondition
    {
        /// <summary>True if the thing carrying this condition is currently available.</summary>
        bool IsUnlocked();
    }

    /// <summary>
    /// Default condition: always unlocked. Use it as an explicit "no restriction" value.
    /// A null condition is also treated as unlocked — see <see cref="UnlockConditionExtensions"/>.
    /// </summary>
    [System.Serializable]
    public class AlwaysUnlocked : IUnlockCondition
    {
        public bool IsUnlocked() => true;
    }

    /// <summary>Helpers for treating an absent (null) condition as "open".</summary>
    public static class UnlockConditionExtensions
    {
        /// <summary>
        /// True if there is no condition (null → no restriction) or the condition reports
        /// unlocked. Safe to call on a null reference (extension method).
        /// </summary>
        public static bool IsUnlockedOrOpen(this IUnlockCondition condition) =>
            condition == null || condition.IsUnlocked();
    }
}
