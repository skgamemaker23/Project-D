using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// ONE place to set the project's Core skin.
    ///
    /// Every child skin (InventorySkin, CraftSkin, …) resolves its palette as
    /// <c>core != null ? core : CoreBaseSkin.Fallback</c>. This component pushes the
    /// assigned asset into <see cref="CoreBaseSkin.Default"/>, which Fallback returns —
    /// so any child skin whose [core] field is LEFT EMPTY automatically inherits it.
    /// No more wiring the same CoreBaseSkin into ten different skin assets by hand.
    ///
    /// Usage: drop this on a bootstrap GameObject in the first scene and assign [core].
    /// Alternative with no scene object at all: name your CoreBaseSkin asset
    /// "CoreBaseSkin" and put it in any Resources/ folder — it is then loaded
    /// automatically the first time a skin looks up its palette.
    ///
    /// A child skin that DOES have its own [core] assigned keeps using it: explicit
    /// per-skin overrides still win, this only fills in the blanks.
    /// </summary>
    [DefaultExecutionOrder(-1000)]   // set the palette before any window builds its UI
    public class CoreSkinConfig : MonoBehaviour
    {
        [Header("Global Core skin")]
        [Tooltip("The master skin for EVERY window. Skins whose [core] field is empty " +
                 "will pick it up automatically. A skin with its own core keeps its own.")]
        public CoreBaseSkin core;

        [Tooltip("Apply in the editor too (outside Play Mode), so windows build with this skin.")]
        public bool applyInEditor = true;

        void Awake() => Apply();
        void OnEnable() => Apply();

        void OnValidate()
        {
            if (applyInEditor) Apply();
        }

        /// <summary>Pushes [core] into the global slot every child skin falls back to.</summary>
        public void Apply()
        {
            if (core != null) CoreBaseSkin.Default = core;
        }
    }
}
