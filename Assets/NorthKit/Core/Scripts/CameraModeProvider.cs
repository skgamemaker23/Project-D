namespace BuilderSystem
{
    /// <summary>
    /// Single point through which objects that are NOT on the player reach the active camera —
    /// chests, stations, anything that needs to raycast from the player's view.
    ///
    /// Why this exists: components sitting on the player (PickupManager, BuildingSystem) just call
    /// <c>GetComponent&lt;ICameraModeProvider&gt;()</c>. A chest can't — it's a different GameObject —
    /// so it used to fall back to <c>Camera.main</c>. That silently depends on which camera happens
    /// to carry the MainCamera tag, which is fragile in exactly the way that bites a buyer: leave a
    /// stray tagged camera in the scene and every chest stops opening, with no error to explain it.
    ///
    /// The dependency is INVERTED like <see cref="InventoryProvider"/>: CameraModeSwitcher registers
    /// itself on Awake, so the sample scenes need zero setup, and a buyer using their own camera rig
    /// registers any <see cref="ICameraModeProvider"/> instead. With nothing registered,
    /// <see cref="Current"/> is null and callers fall back to Camera.main as before.
    /// </summary>
    public static class CameraModeProvider
    {
        /// <summary>The active camera-mode provider, or null if none is registered.</summary>
        public static ICameraModeProvider Current { get; private set; }

        /// <summary>Register the active provider (CameraModeSwitcher does this itself).</summary>
        public static void Register(ICameraModeProvider provider) => Current = provider;

        /// <summary>Clear the registration (no-op if it isn't the current one).</summary>
        public static void Unregister(ICameraModeProvider provider)
        {
            if (Current == provider) Current = null;
        }

        /// <summary>
        /// The camera to raycast from: the registered provider's active camera, else Camera.main.
        /// Never throws; may return null if the scene has no camera at all.
        /// </summary>
        public static UnityEngine.Camera ActiveCamera()
        {
            var cam = Current?.ActiveCamera();
            return cam != null ? cam : UnityEngine.Camera.main;
        }
    }
}