using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Tunable settings for <see cref="GameClock"/> (Core).
    /// Kept as a ScriptableObject (data, not a script-inspector dump) so designers
    /// tune time without touching code — per the project's "tunables live in data" rule.
    /// Create via: Assets ▶ Create ▶ BuilderSystem ▶ Game Clock Config.
    /// </summary>
    [CreateAssetMenu(
        fileName = "GameClockConfig",
        menuName = "NorthKit/Core/Settings/Game Clock Config")]
    public class GameClockConfig : ScriptableObject
    {
        [Header("Time Scale")]
        [Tooltip("How many in-game seconds pass per one real second.\n" +
                 "Default 60 → 1 real minute = 1 in-game hour, a full day = 24 real minutes.")]
        [Min(0f)]
        public float timeScale = 60f;

        [Header("Day Length")]
        [Tooltip("Length of an in-game day, in IN-GAME seconds. 86400 = 24 in-game hours.")]
        [Min(1f)]
        public float dayLengthGameSeconds = 86400f;

        [Tooltip("Starting in-game time (in in-game seconds from the start of day 1).")]
        [Min(0f)]
        public float startTimeGameSeconds = 0f;
    }
}
