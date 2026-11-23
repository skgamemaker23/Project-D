using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Core game-time clock. A neutral, layer-agnostic single source of TIME:
    /// it only advances game-time and raises a tick — it knows nothing about
    /// aging, food spoilage, or day/night. Subscribers in their own layers
    /// (e.g. BuildingAgingService in Builder, survival systems) listen to
    /// <see cref="OnTick"/> and do their own work.
    ///
    /// Respects pausing: it advances from Time.deltaTime, which is already 0 when
    /// the game is paused via Time.timeScale, and also honours <see cref="Paused"/>.
    ///
    /// Forward-compatible: exposes current time / day so a future day-night demo
    /// (Survival) can read it — without the clock itself doing anything visual.
    /// Add this component to a persistent Core/manager object and assign a config.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameClock : MonoBehaviour
    {
        public static GameClock Instance { get; private set; }

        [Tooltip("Tunable time settings (speed, day length, start). Empty = built-in defaults.")]
        public GameClockConfig config;

        [Tooltip("When true, game-time is frozen regardless of Time.timeScale.")]
        public bool Paused;

        /// <summary>Accumulated game-time in game-seconds (double for long-session precision).</summary>
        public double GameTime { get; private set; }

        /// <summary>Game-seconds per real-second (from config; 60 if no config).</summary>
        public float TimeScale => config != null ? config.timeScale : 60f;

        /// <summary>Length of one game-day in game-seconds (from config).</summary>
        public float DayLength => config != null ? Mathf.Max(1f, config.dayLengthGameSeconds) : 86400f;

        /// <summary>1-based day number.</summary>
        public int Day => (int)(GameTime / DayLength) + 1;

        /// <summary>Time within the current day, normalised 0..1 (0 = day start). For future day/night.</summary>
        public float TimeOfDay01 => (float)((GameTime % DayLength) / DayLength);

        /// <summary>
        /// Raised once per frame while time advances. Argument = game-seconds elapsed
        /// this frame (already scaled and pause-aware). Never raised with ≤ 0.
        /// </summary>
        public event System.Action<float> OnTick;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            GameTime = config != null ? config.startTimeGameSeconds : 0.0;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Paused) return;

            // Time.deltaTime is already scaled by Time.timeScale, so a Unity pause
            // (timeScale = 0) freezes the clock automatically.
            float elapsed = Time.deltaTime * TimeScale;
            if (elapsed <= 0f) return;

            GameTime += elapsed;
            OnTick?.Invoke(elapsed);
        }
        /// <summary>
        /// Set the in-game time directly (when loading a save).
        /// Does NOT raise OnTick: subscribers shouldn't have to handle a multi-day jump
        /// in a single frame (BuildingAgingService would age every building to dust at once).
        /// </summary>
        public void SetGameTime(double gameSeconds)
        {
            GameTime = System.Math.Max(0.0, gameSeconds);
        }
    }
}
