using System;
using System.Text;
using System.Net.Http;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// An editor-only ITranslator via a local LibreTranslate (open-source, free, no key needed).
    /// The buyer runs their own server (Docker/Python) at http://localhost:5000 and translates
    /// offline, with no limits. The server address is configurable (defaults to localhost:5000).
    /// </summary>
    public class LibreTranslator : ITranslator, IBatchTranslator
    {
        readonly string _baseUrl;      // e.g. http://localhost:5000
        readonly string _sourceLang;
        readonly string _apiKey;       // usually empty; only needed on some public servers
        static readonly HttpClient Http = new HttpClient();

        public LibreTranslator(string baseUrl, string sourceLang, string apiKey = "")
        {
            _baseUrl = string.IsNullOrEmpty(baseUrl) ? "http://localhost:5000" : baseUrl.TrimEnd('/');
            _sourceLang = sourceLang;
            _apiKey = apiKey ?? "";
        }

        // LibreTranslate wants base codes: zh-Hans → zh, pt-BR → pt.
        static string LibreCode(string id) => id switch
        {
            "zh-Hans" => "zh",
            "zh-Hant" => "zt",
            "pt-BR" => "pt",
            _ => id,
        };

        public string Translate(string text, string languageId)
        {
            if (string.IsNullOrEmpty(text)) return null;

            string src = LibreCode(_sourceLang);
            string dst = LibreCode(languageId);

            string body =
                "{\"q\":" + JsonStr(text) +
                ",\"source\":\"" + src + "\"" +
                ",\"target\":\"" + dst + "\"" +
                ",\"format\":\"text\"" +
                (string.IsNullOrEmpty(_apiKey) ? "" : ",\"api_key\":" + JsonStr(_apiKey)) +
                "}";

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/translate");
                req.Content = new StringContent(body, Encoding.UTF8, "application/json");

                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    Debug.LogWarning($"[Libre] {(int)resp.StatusCode}: {json}");
                    return null;
                }
                return ExtractTranslated(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Libre] " + e.Message + "  (is the server running at " + _baseUrl + "?)");
                return null;
            }
        }
        /// <summary>A batch in one request: LibreTranslate accepts an array in "q".</summary>
        public System.Collections.Generic.IList<string> TranslateBatch(
            System.Collections.Generic.IList<string> texts, string languageId)
        {
            if (texts == null || texts.Count == 0) return null;

            string src = LibreCode(_sourceLang);
            string dst = LibreCode(languageId);

            var sb = new StringBuilder("{\"q\":[");
            for (int i = 0; i < texts.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(JsonStr(texts[i] ?? ""));
            }
            sb.Append("],\"source\":\"").Append(src)
              .Append("\",\"target\":\"").Append(dst)
              .Append("\",\"format\":\"text\"");
            if (!string.IsNullOrEmpty(_apiKey)) sb.Append(",\"api_key\":").Append(JsonStr(_apiKey));
            sb.Append('}');

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/translate");
                req.Content = new StringContent(sb.ToString(), Encoding.UTF8, "application/json");

                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    Debug.LogWarning($"[Libre] {(int)resp.StatusCode}: {json}");
                    return null;
                }
                return ExtractTranslatedArray(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Libre] " + e.Message + "  (is the server running at " + _baseUrl + "?)");
                return null;
            }
        }

        /// <summary>With an array input, Libre returns "translatedText": ["a","b",...].</summary>
        static System.Collections.Generic.List<string> ExtractTranslatedArray(string json)
        {
            const string marker = "\"translatedText\":";
            int i = json.IndexOf(marker, StringComparison.Ordinal);
            if (i < 0) return null;
            i += marker.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length || json[i] != '[') return null;   // not an array — let it fall through to line-by-line mode

            var list = new System.Collections.Generic.List<string>();
            int j = i + 1;
            while (j < json.Length)
            {
                while (j < json.Length && (json[j] == ',' || char.IsWhiteSpace(json[j]))) j++;
                if (j >= json.Length || json[j] == ']') break;
                if (json[j] != '"') break;

                var sb = new StringBuilder();
                for (j++; j < json.Length; j++)
                {
                    char c = json[j];
                    if (c == '\\' && j + 1 < json.Length)
                    {
                        char n = json[++j];
                        sb.Append(n switch { 'n' => '\n', 'r' => '\r', 't' => '\t', '"' => '"', '\\' => '\\', 'u' => Unicode(json, ref j), _ => n });
                    }
                    else if (c == '"') { j++; break; }
                    else sb.Append(c);
                }
                list.Add(sb.ToString().Trim());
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

        // Response: {"translatedText":"..."}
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