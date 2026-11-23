using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A set of recipes. Stations do not own recipes any more — they ASK for the ones tagged with
    /// their station type, and every book in play answers.
    ///
    /// <b>Why a book instead of a list on each station.</b> A recipe written on the station is
    /// invisible to everything else: no table can list it, nothing can add to it at runtime, and
    /// the same dish authored on two stations is two copies that drift apart. A book is one place
    /// to look and one place to edit.
    ///
    /// <b>Books add up.</b> The base game ships one; a mod, a DLC or a book the player FINDS in
    /// the world simply registers another, and its recipes appear on the matching stations
    /// immediately — no station is edited, no prefab is touched. That is the whole reason the
    /// station asks a registry rather than holding a reference.
    ///
    /// Lives in CORE so every layer can read it: hand-crafting (Inventory), the
    /// workbench (Builder) and the survival stations all ask the same library, and no
    /// layer has to reference another.
    ///
    /// Create: Assets → Create → Core → Data → Recipe Book.
    /// </summary>
    [CreateAssetMenu(fileName = "RecipeBook", menuName = "NorthKit/Core/Data/Recipe Book", order = 13)]
    public class RecipeBook : ScriptableObject
    {
        [Tooltip("Recipes in this book. The station tag on each recipe decides where it shows up.")]
        public List<CraftRecipe> recipes = new List<CraftRecipe>();

        /// <summary>Recipes of this book for a station tag (empty tag ≡ \"Hand\").</summary>
        public IEnumerable<CraftRecipe> For(string stationTag)
        {
            if (recipes == null) yield break;
            foreach (var r in recipes)
            {
                if (r == null || r.result == null) continue;
                if (!string.IsNullOrEmpty(stationTag) && !r.IsStation(stationTag)) continue;
                yield return r;
            }
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (recipes == null) return;
            foreach (var r in recipes)
                if (r != null) r.station = (r.station ?? "").Trim();
        }
#endif
    }

    /// <summary>
    /// Every book currently in play. Stations read from here, so nothing has to hold a reference
    /// to anything.
    ///
    /// <b>Books load themselves</b> from Resources/Recipes, the same way the localization chunks
    /// load from Resources/Localization: drop a book in that folder and it is in the game. Books
    /// found at runtime are added with <see cref="Register"/> and removed with
    /// <see cref="Unregister"/>, which is what makes "the player finds a recipe book" a data
    /// event rather than a code change.
    /// </summary>
    public static class RecipeLibrary
    {
        /// <summary>Resources subfolder scanned on first use.</summary>
        public const string ResourcesFolder = "Recipes";

        static readonly List<RecipeBook> _books = new List<RecipeBook>();
        static bool _loaded;

        /// <summary>Raised when a book is added or removed — open windows rebuild their list.</summary>
        public static event System.Action Changed;

        /// <summary>All registered books, loading the Resources ones on first access.</summary>
        public static IReadOnlyList<RecipeBook> Books
        {
            get { EnsureLoaded(); return _books; }
        }

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            foreach (var book in Resources.LoadAll<RecipeBook>(ResourcesFolder))
                if (book != null && !_books.Contains(book)) _books.Add(book);
        }

        /// <summary>Adds a book — a found artifact, a mod, a DLC. Its recipes appear at once.</summary>
        public static void Register(RecipeBook book)
        {
            EnsureLoaded();
            if (book == null || _books.Contains(book)) return;
            _books.Add(book);
            Changed?.Invoke();
        }

        /// <summary>Removes a book. Recipes only it provided disappear from the stations.</summary>
        public static void Unregister(RecipeBook book)
        {
            if (book == null || !_books.Remove(book)) return;
            Changed?.Invoke();
        }

        /// <summary>
        /// Every recipe for a station tag, across all books. Duplicates are dropped: two books may
        /// legitimately ship the same dish, and the player should see one entry, not two.
        /// </summary>
        public static List<CraftRecipe> For(string stationTag)
        {
            EnsureLoaded();

            var result = new List<CraftRecipe>();
            var seen = new HashSet<ItemData>();

            foreach (var book in _books)
            {
                if (book == null) continue;
                foreach (var recipe in book.For(stationTag))
                {
                    // Identity is the RESULT: the same dish from two books is the same dish.
                    if (!seen.Add(recipe.result)) continue;
                    result.Add(recipe);
                }
            }
            return result;
        }

        /// <summary>
        /// The recipe producing [resultId] for a station. Used by the save file, which stores the
        /// result's stable id instead of a position in a list — a list index breaks the moment a
        /// recipe is reordered or a book is added, and it breaks silently, by cooking the wrong
        /// dish after a load.
        /// </summary>
        public static CraftRecipe FindByResultId(string stationTag, string resultId)
        {
            if (string.IsNullOrEmpty(resultId)) return null;
            foreach (var recipe in For(stationTag))
                if (recipe.result != null && recipe.result.id == resultId) return recipe;
            return null;
        }

        /// <summary>Drops the loaded set — for tests and for reloading content in the editor.</summary>
        public static void Reset()
        {
            _books.Clear();
            _loaded = false;
            Changed?.Invoke();
        }
    }
}