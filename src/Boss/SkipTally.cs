using System.Collections.Generic;

namespace CoopTool
{
    public class SkipTally
    {
        readonly Dictionary<(string, int), HashSet<byte>> pressed = new(), finished = new();

        static HashSet<byte> Of(Dictionary<(string, int), HashSet<byte>> votes, string scene, int number)
        {
            if (!votes.TryGetValue((scene, number), out var set)) votes[(scene, number)] = set = new HashSet<byte>();
            return set;
        }

        public void Press(string scene, int number, byte id) => Of(pressed, scene, number).Add(id);

        public void Finish(string scene, int number, byte id) => Of(finished, scene, number).Add(id);

        public void Cancel(string scene, int number) => Of(pressed, scene, number).Clear();

        public bool Asked(string scene, int number) => Of(pressed, scene, number).Count > 0;

        public bool Agreed(string scene, int number, byte id) => Of(pressed, scene, number).Contains(id);

        public int Ready(string scene, int number, IEnumerable<byte> needed)
        {
            HashSet<byte> yes = Of(pressed, scene, number), done = Of(finished, scene, number);
            int count = 0;
            foreach (var id in needed) if (yes.Contains(id) || done.Contains(id)) count++;
            return count;
        }

        public void Clear()
        {
            pressed.Clear();
            finished.Clear();
        }
    }
}
