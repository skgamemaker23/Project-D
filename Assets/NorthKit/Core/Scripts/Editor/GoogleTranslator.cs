using System;
using System.Text;
using System.Net.Http;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// An editor-only ITranslator via the official Google Cloud Translation API v2.
    /// The buyer enters their own key (not baked into the code). Translates one string at a time.
    /// </summary>
    public class GoogleTranslator : ITranslator, IBatchTranslator
    {
        const string Endpoint = "https://translation.googleapis.com/language/translate/v2";

        readonly string _apiKey;
        readonly string _sourceLang;
        static readonly HttpClient Http = new HttpClient();

        public GoogleTranslator(string apiKey, string sourceLang)
        {
            _apiKey = apiKey;
            _sourceLang = sourceLang;
        }

        // Google wants base codes: zh-Hans → zh-CN, pt-BR → pt.
        static string GoogleCode(string id) => id switch
        {
            "zh-Hans" => "zh-CN",
            "zh-Hant" => "zh-TW",
            "pt-BR" => "pt",
            _ => id,
        };

        public string Translate(string text, string languageId)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(_apiKey)) return null;

            string src = GoogleCode(_sourceLang);
            string dst = GoogleCode(languageId);

            string body =
                "{\"q\":" + JsonStr(text) +
                ",\"source\":\"" + src + "\"" +
                ",\"target\":\"" + dst + "\"" +
                ",\"format\":\"text\"}";

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint + "?key=" + _apiKey);
                req.Content = new StringContent(body, Encoding.UTF8, "application/json");

                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    Debug.LogWarning($"[Google] {(int)resp.StatusCode}: {json}");
                    return null;
                }
                return ExtractTranslated(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Google] " + e.Message);
                return null;
            }
        }
        /// <summary>A batch in one request: Google accepts an array in "q".</summary>
        public System.Collections.Generic.IList<string> TranslateBatch(
            System.Collections.Generic.IList<string> texts, string languageId)
        {
            if (texts == null || texts.Count == 0 || string.IsNullOrEmpty(_apiKey)) return null;

            string src = GoogleCode(_sourceLang);
            string dst = GoogleCode(languageId);

            var sb = new StringBuilder("{\"q\":[");
            for (int i = 0; i < texts.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(JsonStr(texts[i] ?? ""));
            }
            sb.Append("],\"source\":\"").Append(src)
              .Append("\",\"target\":\"").Append(dst)
              .Append("\",\"format\":\"text\"}");

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint + "?key=" + _apiKey);
                req.Content = new StringContent(sb.ToString(), Encoding.UTF8, "application/json");

                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    Debug.LogWarning($"[Google] {(int)resp.StatusCode}: {json}");
                    return null;
                }
                return ExtractAllTranslated(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Google] " + e.Message);
                return null;
            }
        }

        /// <summary>Every translatedText from the response, in order.</summary>
        static System.Collections.Generic.List<string> ExtractAllTranslated(string json)
        {
            var list = new System.Collections.Generic.List<string>();
            const string marker = "\"translatedText\":";
            int at = 0;
            while (true)
            {
                int i = json.IndexOf(marker, at, StringComparison.Ordinal);
                if (i < 0) break;
                i = json.IndexOf('"', i + marker.Length);
                if (i < 0) break;

                var sb = new StringBuilder();
                int j = i + 1;
                for (; j < json.Length; j++)
                {
                    char c = json[j];
                    if (c == '\\' && j + 1 < json.Length)
                    {
                        char n = json[++j];
                        sb.Append(n switch { 'n' => '\n', 'r' => '\r', 't' => '\t', '"' => '"', '\\' => '\\', 'u' => Unicode(json, ref j), _ => n });
                    }
                    else if (c == '"') break;
                    else sb.Append(c);
                }
                list.Add(sb.ToString().Trim());
                at = j + 1;
            }
            return list;
        }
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

        // Google's response: {"data":{"translations":[{"translatedText":"..."}]}}
        static string ExtractTranslated(string json)
        {
            const string marker = "\"translatedText\":";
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
                    sb.Append(n switch { 'n' => '\n', 'r' => '\r', 't' => '\t', '"' => '"', '\\' => '\\', 'u' => Unicode(json, ref j), _ => n });
                }
                else if (c == '"') break;
                else sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        // Google often returns \uXXXX (quotes, apostrophes) — decode them.
        static char Unicode(string s, ref int j)
        {
            if (j + 4 < s.Length && int.TryParse(s.Substring(j + 1, 4),
                System.Globalization.NumberStyles.HexNumber, null, out int code))
            {
                j += 4;
                return (char)code;
            }
            return 'u';
        }
    }
}