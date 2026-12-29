using System.Diagnostics;
using System.Text;

namespace CoopTool
{
    static class Load
    {
        internal const int Setup = 0, Network = 1, World = 2, Own = 3, Others = 4;
        static readonly string[] names = { "boss attack setup", "network", "monsters", "own sprites", "other players" };
        static readonly long[] total = new long[5], worst = new long[5];
        static long since;
        static readonly long[] frame = new long[5];
        static int collections, slow, unlisted;
        static float window;

        internal static long Now => Stopwatch.GetTimestamp();

        internal static void Add(int part, long began)
        {
            long took = Now - began;
            total[part] += took;
            frame[part] += took;
            if (took > worst[part]) worst[part] = took;
        }

        internal static void Frame(float seconds, string scene)
        {
            int collected = System.GC.CollectionCount(0);
            if (seconds > 0.05f)
            {
                if (UnityEngine.Time.unscaledTime >= window)
                {
                    if (unlisted > 0) Plugin.Logger.LogInfo($"{unlisted} more slow frames were not listed");
                    window = UnityEngine.Time.unscaledTime + 10;
                    slow = unlisted = 0;
                }
                if (++slow > 20) unlisted++;
                else
                {
                    var line = new StringBuilder($"Slow frame: {seconds * 1000:0} ms ({scene}); .NET collections {collected - collections};");
                    for (int i = 0; i < names.Length; i++) line.Append($" {names[i]} {frame[i] * 1000.0 / Stopwatch.Frequency:0} ms;");
                    Plugin.Logger.LogWarning(line.ToString());
                }
            }
            collections = collected;
            System.Array.Clear(frame, 0, frame.Length);
        }

        internal static void Report()
        {
            long now = Now;
            if (since == 0) since = now;
            if (now - since < 10 * Stopwatch.Frequency) return;
            since = now;
            double perMs = Stopwatch.Frequency / 1000.0, sum = 0;
            var line = new StringBuilder("CoopTool's time in the last 10 s:");
            for (int i = 0; i < names.Length; i++)
            {
                sum += total[i] / perMs;
                line.Append($" {names[i]} {total[i] / perMs:0} ms (worst {worst[i] / perMs:0});");
                total[i] = worst[i] = 0;
            }
            if (sum >= 200) Plugin.Logger.LogInfo(line.ToString());
        }
    }
}
