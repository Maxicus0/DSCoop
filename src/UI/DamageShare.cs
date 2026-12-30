using System;
using System.Collections.Generic;

namespace CoopTool
{
    class DamageShare
    {
        readonly Dictionary<int, (long Mine, long Theirs)> dealt = new();

        internal void Add(int boss, int mine, int theirs)
        {
            dealt.TryGetValue(boss, out var sum);
            dealt[boss] = (sum.Mine + Math.Max(mine, 0), sum.Theirs + Math.Max(theirs, 0));
        }

        internal int Percent(int? boss)
        {
            long mine = 0, all = 0;
            foreach (var pair in dealt)
            {
                if (boss != null && pair.Key != boss) continue;
                mine += pair.Value.Mine;
                all += pair.Value.Mine + pair.Value.Theirs;
            }
            return all == 0 ? 0 : (int)Math.Round(100.0 * mine / all);
        }

        internal void Clear() => dealt.Clear();
    }
}
