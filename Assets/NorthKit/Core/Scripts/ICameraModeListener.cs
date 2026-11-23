using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Reacts to a camera mode switch (FPS ⇄ TPS).
    ///
    /// Exists solely so <c>CameraModeSwitcher</c> does NOT know about
    /// <c>BuildingSystem</c>. The camera switcher used to do
    /// <c>GetComponent&lt;BuildingSystem&gt;()</c> for a single call — and that
    /// one line pulled the entire paid Builder assembly into Demo. A free-version buyer
    /// couldn't even compile the demo scene.
    ///
    /// The dependency is INVERTED, like <see cref="IHitReceiver"/> and
    /// <see cref="InventoryProvider"/>: the contract lives in Core, the implementation in Builder.
    /// No Builder → no listeners → the camera just switches, silently.
    ///
    /// Implemented on the same GameObject as <c>CameraModeSwitcher</c> (i.e. on the player):
    /// it polls its own components via <c>GetComponents&lt;ICameraModeListener&gt;()</c>.
    /// </summary>
    public interface ICameraModeListener
    {
        /// <summary>
        /// The camera mode changed. <paramref name="activeCamera"/> — the camera that's
        /// actually rendering the picture now (not Camera.main: that resolves by tag and can be wrong).
        /// </summary>
        void OnModeChanged(CameraMode mode, Camera activeCamera);
    }
}
