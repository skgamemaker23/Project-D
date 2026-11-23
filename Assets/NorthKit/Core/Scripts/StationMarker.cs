using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Well-known station type tags. Use these constants for the built-in kinds, or type any
    /// custom string on a <see cref="StationMarker"/> — a buyer adds new station kinds without
    /// touching an enum or any code.
    /// </summary>
    public static class StationTypes
    {
        public const string Cooking = "Cooking";
        public const string Baking = "Baking";
        public const string Fermentation = "Fermentation";
    }

    /// <summary>
    /// Neutral Core marker: "I am a crafting station of type X." Pure data, no layer logic.
    ///
    /// The Survival layer (or any consumer) reads <see cref="stationType"/> to decide what can
    /// be crafted here. The type is a free string tag (see <see cref="StationTypes"/> for the
    /// built-in values) so buyers extend station kinds without code. Because the marker is in
    /// Core, station prefabs carry it with no missing scripts on a partial install.
    /// </summary>
    [DisallowMultipleComponent]
    public class StationMarker : MonoBehaviour
    {
        [Tooltip("Station kind as a free text tag (e.g. \"Cooking\", \"Baking\", \"Fermentation\", " +
                 "or your own). See StationTypes for the built-in constants.")]
        public string stationType = StationTypes.Cooking;

        /// <summary>True if this station matches the given type tag (case-sensitive).</summary>
        public bool Is(string type) => stationType == type;
    }
}
