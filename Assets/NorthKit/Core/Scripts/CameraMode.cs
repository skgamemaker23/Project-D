namespace BuilderSystem
{
    /// <summary>
    /// Player view / control mode. Extracted to Core from the (Demo)
    /// <c>CameraModeSwitcher</c> so Builder systems can reason about the current
    /// mode without referencing the Demo implementation that drives it.
    ///
    /// TopDown was removed: the mode was unused, and every system that had to branch on it
    /// (pickup, ghost raycast, demolish range, animator, per-mode button layouts) carried a dead
    /// branch for it. First-person and third-person are the supported modes.
    /// </summary>
    public enum CameraMode { FPS, TPS }
}