using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Implemented by whatever owns the player's camera rig (the Demo
    /// <c>CameraModeSwitcher</c>, or a buyer's own rig), so Core/Builder/Inventory systems can
    /// ask "which mode are we in, and which camera do I raycast from?" without referencing a
    /// concrete Demo class. If no implementer exists, callers fall back to Camera.main.
    ///
    /// Components ON the player get this with <c>GetComponent&lt;ICameraModeProvider&gt;()</c>
    /// (BuildingSystem, PickupManager). Objects that are NOT on the player — a chest, a station —
    /// go through <see cref="CameraModeProvider"/> instead, which the implementer registers with.
    /// </summary>
    public interface ICameraModeProvider
    {
        /// <summary>The camera/control mode the player is currently in.</summary>
        CameraMode CurrentMode { get; }

        /// <summary>The camera currently driving the view (used for raycasts).</summary>
        Camera ActiveCamera();

        /// <summary>
        /// Re-apply the current mode: re-lock the cursor, re-activate the right
        /// cameras/controllers. Called by the UI when a window closes.
        /// </summary>
        void RefreshState();
    }
}