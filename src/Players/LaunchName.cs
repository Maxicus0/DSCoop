using System;
using System.Collections.Generic;
using System.Text;

namespace CoopTool
{
    // Reads "-coopnick Name" from the game's launch arguments, so that each copy of the game
    // started by a script can have its own nickname.
    static class LaunchName
    {
        const string Option = "-coopnick";

        internal static string From(string commandLine)
        {
            var args = Split(commandLine ?? "");
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i].StartsWith(Option + "=", StringComparison.OrdinalIgnoreCase))
                    return args[i].Substring(Option.Length + 1).Trim();
                if (!args[i].Equals(Option, StringComparison.OrdinalIgnoreCase)) continue;
                // Several words are joined, in case Steam drops the quotation marks on the way.
                var words = new List<string>();
                for (int j = i + 1; j < args.Count && !args[j].StartsWith("-"); j++) words.Add(args[j]);
                return string.Join(" ", words).Trim();
            }
            return "";
        }

        static List<string> Split(string line)
        {
            var args = new List<string>();
            var word = new StringBuilder();
            bool quoted = false;
            foreach (var c in line)
            {
                if (c == '"') quoted = !quoted;
                else if (!quoted && char.IsWhiteSpace(c))
                {
                    if (word.Length > 0) args.Add(word.ToString());
                    word.Clear();
                }
                else word.Append(c);
            }
            if (word.Length > 0) args.Add(word.ToString());
            return args;
        }
    }
}
