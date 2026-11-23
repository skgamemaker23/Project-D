namespace BuilderSystem
{
    /// <summary>
    /// An inversion point in Core: gameplay (stamina) can forbid sprinting, and movement
    /// controllers know nothing about it — they only read <see cref="CanSprint"/>. The same trick as
    /// <see cref="CameraModeProvider"/>: nobody writes → the value stays true, meaning that without
    /// Survival (or with the stamina stat disabled) sprinting is always allowed.
    ///
    /// One player per scene (demo) — hence a simple static field, same as the camera.
    /// </summary>
    public static class SprintGate
    {
        /// <summary>Whether sprinting is currently allowed. The Survival bridge sets it based on stamina; true by default.</summary>
        public static bool CanSprint { get; set; } = true;
    }
}
