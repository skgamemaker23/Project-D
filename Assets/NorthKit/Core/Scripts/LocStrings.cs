using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// One chunk of UI strings = (module × language). A list of key→value pairs.
    /// Keys carry the module prefix: "ui.save.slot", "ui.workbench.title".
    /// A module that isn't installed has no chunks, so it has no keys.
    /// </summary>
    [CreateAssetMenu(fileName = "LocStrings_module_xx", menuName = "NorthKit/Core/UI/Loc Strings")]
    public class LocStrings : ScriptableObject
    {
        [System.Serializable]
        public struct Pair
        {
            [Tooltip("A key with the module prefix, e.g. \"ui.save.slot\".")]
            public string key;
            [TextArea(1, 2)] public string value;
        }

        [Tooltip("Language code: en / ru / es / de / zh-Hans.")]
        public string languageId = "en";

        public Pair[] entries = new Pair[0];

        public IEnumerable<KeyValuePair<string, string>> AsPairs()
        {
            if (entries == null) yield break;
            foreach (var e in entries)
                if (!string.IsNullOrEmpty(e.key))
                    yield return new KeyValuePair<string, string>(e.key, e.value);
        }
    }

    /// <summary>
    /// An auto-loader. On startup loads EVERY chunk from any
    /// Resources/Localization/ folder and registers them with Loc. Zero manual references:
    /// drop a file in such a folder and it gets picked up (an inversion, like SaveRegistry).
    /// </summary>
    public static class LocStringsLoader
    {
        public const string ResourceFolder = "Localization";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void LoadAll()
        {
            Loc.Clear();
            var chunks = Resources.LoadAll<LocStrings>(ResourceFolder);
            foreach (var c in chunks)
                if (c != null) Loc.Register(c.languageId, c.AsPairs());
        }
    }
}