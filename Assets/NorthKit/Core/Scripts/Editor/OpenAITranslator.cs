using System;
using System.Text;
using System.Net.Http;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// An editor-only ITranslator via OpenAI Chat Completions. The key is NOT baked into the code —
    /// the buyer enters their own in the Translator… window (stored in EditorPrefs, not the asset).
    /// Translates one string at a time; called from the tables via the Auto-translate button.
    /// Provider choice (OpenAI / Google / Echo) lives in TranslatorSettingsWindow.
    /// </summary>
    public class OpenAITranslator : ITranslator, IBatchTranslator
    {
        const string Endpoint = "https://api.openai.com/v1/chat/completions";
        const string Model = "gpt-4o-mini";   // cheap and good enough for UI strings

        readonly string _apiKey;
        readonly string _sourceLang;   // which language it's translating from (a hint for the model)
        static readonly HttpClient Http = new HttpClient();

        public OpenAITranslator(string apiKey, string sourceLang)
        {
            _apiKey = apiKey;
            _sourceLang = sourceLang;
        }

        // Human-readable language names for the prompt.
        static string LangName(string id) => id switch
        {
            "en" => "English",
            "ru" => "Russian",
            "es" => "Spanish",
            "de" => "German",
            "zh-Hans" => "Simplified Chinese",
            "pt-BR" => "Brazilian Portuguese",
            "fr" => "French",
            "ja" => "Japanese",
            _ => id,
        };

        public string Translate(string text, string languageId)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(_apiKey)) return null;

            string src = LangName(_sourceLang);
            string dst = LangName(languageId);

            // A strict system prompt: translation only, no quotes or explanations,
            // preserving placeholders {0}, [{1}] and punctuation.
            string system =
                $"You are a game UI localizer. Translate from {src} to {dst}. " +
                "Return ONLY the translation, no quotes, no notes. " +
                "Preserve placeholders like {0}, {1}, [{0}] and trailing spaces/punctuation exactly.";

            string body =
                "{\"model\":\"" + Model + "\",\"temperature\":0.2,\"messages\":[" +
                "{\"role\":\"system\",\"content\":" + JsonStr(system) + "}," +
                "{\"role\":\"user\",\"content\":" + JsonStr(text) + "}]}";

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint);
                req.Headers.Add("Authorization", "Bearer " + _apiKey);
                req.Content = new StringContent(body, Encoding.UTF8, "application/json");

                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    Debug.LogWarning($"[OpenAI] {(int)resp.StatusCode}: {json}");
                    return null;
                }
                return ExtractContent(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OpenAI] " + e.Message);
                return null;
            }
        }
        /// <summary>A batch in one prompt: a numbered list goes in, a numbered list comes out.</summary>
        public System.Collections.Generic.IList<string> TranslateBatch(
            System.Collections.Generic.IList<string> texts, string languageId)
        {
            if (texts == null || texts.Count == 0 || string.IsNullOrEmpty(_apiKey)) return null;

            string src = LangName(_sourceLang);
            string dst = LangName(languageId);

            string system =
                $"You are a game UI localizer. Translate each numbered line from {src} to {dst}. " +
                "Return EXACTLY the same number of lines, each prefixed with its number and a tab, " +
                "no quotes, no notes, no blank lines. " +
                "Preserve placeholders like {0}, {1}, [{0}] and trailing punctuation exactly.";

            var user = new StringBuilder();
            for (int i = 0; i < texts.Count; i++)
                user.Append(i + 1).Append('\t').Append((texts[i] ?? "").Replace("\n", " ")).Append('\n');

            string body =
                "{\"model\":\"" + Model + "\",\"temperature\":0.2,\"messages\":[" +
                "{\"role\":\"system\",\"content\":" + JsonStr(system) + "}," +
                "{\"role\":\"user\",\"content\":" + JsonStr(user.ToString()) + "}]}";

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint);
                req.Headers.Add("Authorization", "Bearer " + _apiKey);
                req.Content = new StringContent(body, Encoding.UTF8, "application/json");

                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    Debug.LogWarning($"[OpenAI] {(int)resp.StatusCode}: {json}");
                    return null;
                }

                string content = ExtractContent(json);
                if (string.IsNullOrEmpty(content)) return null;

                // Parse "N<tab>text" back into positions.
                var result = new string[texts.Count];
                foreach (var raw in content.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;

                    int p = 0;
                    while (p < line.Length && char.IsDigit(line[p])) p++;
                    if (p == 0) continue;
                    if (!int.TryParse(line.Substring(0, p), out int idx)) continue;
                    if (idx < 1 || idx > texts.Count) continue;

                    while (p < line.Length && (line[p] == '\t' || line[p] == '.' || line[p] == ')' || line[p] == ' ')) p++;
                    result[idx - 1] = line.Substring(p).Trim();
                }
                return result;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[OpenAI] " + e.Message);
                return null;
            }
        }

        // Escapes a string for JSON.
        static string JsonStr(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
                switch (c)
                {
                    case '\"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            return sb.Append('"').ToString();
        }

        // Extracts content from the response without an external JSON lib (a simple parse).
        static string ExtractContent(string json)
        {
            const string marker = "\"content\":";
            int i = json.IndexOf(marker, StringComparison.Ordinal);
            if (i < 0) return null;
            i = json.IndexOf('"', i + marker.Length);
            if (i < 0) return null;

            var sb = new StringBuilder();
            for (int j = i + 1; j < json.Length; j++)
            {
                char c = json[j];
                if (c == '\\' && j + 1 < json.Length)
                {
                    char n = json[++j];
                    sb.Append(n switch { 'n' => '\n', 'r' => '\r', 't' => '\t', '"' => '"', '\\' => '\\', _ => n });
                }
                else if (c == '"') break;
                else sb.Append(c);
            }
            return sb.ToString().Trim();
        }
    }
}