using System.Collections.Generic;

namespace CoopTool
{
    static class Names
    {
        const int Longest = 24;
        static readonly Dictionary<byte, string> nicknames = new();

        internal static string Of(byte id) => Later(id).ToString();

        // For text that stays on screen: keeps the nickname after the player has left,
        // and words "Player N" in whatever the language is when it is drawn.
        internal static object Later(byte id) => new Named(id, nicknames.TryGetValue(id, out var name) ? name : null);

        sealed class Named
        {
            readonly byte id;
            readonly string nickname;
            public Named(byte id, string nickname) { this.id = id; this.nickname = nickname; }
            public override string ToString() => nickname ?? Loc.T(Phrase.PlayerNumber, id + 1);
        }

        internal static string Clean(string name)
        {
            name = (name ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ')
                .Replace('<', '‹').Replace('>', '›').Replace('{', '(').Replace('}', ')').Trim();
            if (name.Length <= Longest) return name;
            return name.Substring(0, char.IsHighSurrogate(name[Longest - 1]) ? Longest - 1 : Longest);
        }

        internal static bool Learn(byte id, string name)
        {
            name = Clean(name);
            if (name.Length == 0) return nicknames.Remove(id);
            if (nicknames.TryGetValue(id, out var old) && old == name) return false;
            nicknames[id] = name;
            return true;
        }

        internal static void Forget(byte id) => nicknames.Remove(id);
        internal static void Clear() => nicknames.Clear();
    }
}
