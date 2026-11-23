using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Translator selection for the localization tables: OpenAI (GPT), Google,
    /// LibreTranslate or Echo. Keys are stored locally in EditorPrefs and do NOT end
    /// up in the asset. LibreTranslate needs no key — just the local server's address
    /// (http://localhost:5000 by default).
    /// </summary>
    public class TranslatorSettingsWindow : EditorWindow
    {
        const string ProviderPref = "BuilderSystem.Tr.Provider";   // openai / google / libre / echo
        const string OpenAIKeyPref = "BuilderSystem.OpenAI.Key";
        const string GoogleKeyPref = "BuilderSystem.Google.Key";
        const string LibreUrlPref = "BuilderSystem.Libre.Url";
        const string SrcPref = "BuilderSystem.Tr.Src";

        int _provider;                    // 0 OpenAI, 1 Google, 2 Libre, 3 Echo
        string _openAiKey = "", _googleKey = "", _libreUrl = "http://localhost:5000", _src = "ru";

        static readonly string[] Providers = { "OpenAI (GPT)", "Google Translate", "LibreTranslate (free, local)", "Echo (stub)" };

        [MenuItem("Tools/NorthKit/Localization/Translator…")]
        static void Open() => GetWindow<TranslatorSettingsWindow>("Translator");

        void OnEnable()
        {
            _provider = ProviderIndex(EditorPrefs.GetString(ProviderPref, "echo"));
            _openAiKey = EditorPrefs.GetString(OpenAIKeyPref, "");
            _googleKey = EditorPrefs.GetString(GoogleKeyPref, "");
            _libreUrl = EditorPrefs.GetString(LibreUrlPref, "http://localhost:5000");
            _src = EditorPrefs.GetString(SrcPref, "ru");
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Translator for the localization tables", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Keys are stored only on this machine (EditorPrefs) and do NOT end up in the asset.\n" +
                "OpenAI: platform.openai.com/api-keys  (needs API balance)\n" +
                "Google: console.cloud.google.com → Cloud Translation API → key\n" +
                "LibreTranslate: free, no key — spin up a local server (see the instructions).",
                MessageType.Info);

            EditorGUILayout.Space(6);
            _provider = EditorGUILayout.Popup("Service", _provider, Providers);
            _src = EditorGUILayout.TextField("Source language", _src);

            EditorGUILayout.Space(4);
            switch (_provider)
            {
                case 0: _openAiKey = EditorGUILayout.PasswordField("OpenAI API Key", _openAiKey); break;
                case 1: _googleKey = EditorGUILayout.PasswordField("Google API Key", _googleKey); break;
                case 2:
                    _libreUrl = EditorGUILayout.TextField("Server address", _libreUrl);
                    EditorGUILayout.LabelField(" ", "No key needed. The server must be running.", EditorStyles.miniLabel);
                    break;
                default: EditorGUILayout.LabelField("Echo just copies the source text (no translation)."); break;
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Save and activate"))
            {
                EditorPrefs.SetString(OpenAIKeyPref, _openAiKey);
                EditorPrefs.SetString(GoogleKeyPref, _googleKey);
                EditorPrefs.SetString(LibreUrlPref, _libreUrl);
                EditorPrefs.SetString(SrcPref, _src);
                EditorPrefs.SetString(ProviderPref, ProviderId(_provider));
                Apply(_provider, _openAiKey, _googleKey, _libreUrl, _src);
                ShowNotification(new GUIContent("Active: " + Providers[_provider]));
            }

            EditorGUILayout.Space(6);
            string active = TranslationService.Active switch
            {
                OpenAITranslator => "OpenAI",
                GoogleTranslator => "Google",
                LibreTranslator => "LibreTranslate",
                _ => "Echo",
            };
            EditorGUILayout.LabelField("Currently active:", active);
        }

        static void Apply(int provider, string openAiKey, string googleKey, string libreUrl, string src)
        {
            TranslationService.Active = provider switch
            {
                0 => new OpenAITranslator(openAiKey, src),
                1 => new GoogleTranslator(googleKey, src),
                2 => new LibreTranslator(libreUrl, src),
                _ => new EchoTranslator(),
            };
        }

        static int ProviderIndex(string id) => id switch { "openai" => 0, "google" => 1, "libre" => 2, _ => 3 };
        static string ProviderId(int i) => i switch { 0 => "openai", 1 => "google", 2 => "libre", _ => "echo" };

        [InitializeOnLoadMethod]
        static void AutoActivate()
        {
            string id = EditorPrefs.GetString(ProviderPref, "echo");
            string src = EditorPrefs.GetString(SrcPref, "ru");
            switch (id)
            {
                case "openai":
                    var ok = EditorPrefs.GetString(OpenAIKeyPref, "");
                    if (!string.IsNullOrEmpty(ok)) TranslationService.Active = new OpenAITranslator(ok, src);
                    break;
                case "google":
                    var gk = EditorPrefs.GetString(GoogleKeyPref, "");
                    if (!string.IsNullOrEmpty(gk)) TranslationService.Active = new GoogleTranslator(gk, src);
                    break;
                case "libre":
                    var url = EditorPrefs.GetString(LibreUrlPref, "http://localhost:5000");
                    TranslationService.Active = new LibreTranslator(url, src);
                    break;
            }
        }
    }
}