using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CoopTool
{
    static class Translator
    {
        static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(5) };
        static readonly ConcurrentQueue<Action> done = new();

        internal static Func<string, Task<string>> Fetch = web.GetStringAsync;

        internal static string Target(string asked, bool canShowArabic)
        {
            var target = (asked ?? "").Trim();
            if (target.Length == 0) return "en";
            return !canShowArabic && target.Split('-')[0].Equals("ar", StringComparison.OrdinalIgnoreCase) ? "en" : target;
        }

        internal static void Ask(string words, string target, Action<string> then, Action<Exception> failed)
        {
            Task.Run(async () =>
            {
                try
                {
                    var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&dt=t&tl=" +
                        Uri.EscapeDataString(target) + "&q=" + Uri.EscapeDataString(words);
                    var translated = Read(await Fetch(url).ConfigureAwait(false), words, target);
                    if (translated != null) done.Enqueue(() => then(translated));
                }
                catch (Exception e) { done.Enqueue(() => failed(e)); }
            });
        }

        internal static void Update()
        {
            while (done.TryDequeue(out var action)) action();
        }

        internal static string Read(string answer, string words, string target)
        {
            using var json = JsonDocument.Parse(answer);
            var root = json.RootElement;
            if (root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String && Same(root[2].GetString(), target))
                return null;
            var text = new StringBuilder();
            if (root[0].ValueKind != JsonValueKind.Array) return null;
            foreach (var part in root[0].EnumerateArray())
                if (part[0].ValueKind == JsonValueKind.String) text.Append(part[0].GetString());
            var translated = text.ToString().Trim();
            return translated.Length == 0 || string.Equals(translated, words, StringComparison.OrdinalIgnoreCase)
                ? null : translated;
        }

        static bool Same(string detected, string target)
        {
            if (string.Equals(detected, target, StringComparison.OrdinalIgnoreCase)) return true;
            var language = detected.Split('-')[0];
            return !language.Equals("zh", StringComparison.OrdinalIgnoreCase) &&
                language.Equals(target.Split('-')[0], StringComparison.OrdinalIgnoreCase);
        }
    }
}
