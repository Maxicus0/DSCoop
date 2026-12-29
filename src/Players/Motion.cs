using System;
using System.Collections.Generic;

namespace CoopTool
{
    public sealed class Motion
    {
        public const double Delay = 0.1;
        const double Jump = 4;

        readonly List<State> history = new();
        double offset = double.MaxValue;

        public void Add(State state, double now)
        {
            if (history.Count > 0 && state.Time <= history[^1].Time) return;
            offset = offset == double.MaxValue ? now - state.Time : Math.Min(now - state.Time, offset + 0.0005);
            history.Add(state);
            if (history.Count > 32) history.RemoveAt(0);
        }

        public bool At(double now, out State from, out State to, out float between)
        {
            from = to = default;
            between = 0;
            if (history.Count == 0) return false;
            double time = now - offset - Delay;
            int i = history.Count - 1;
            while (i > 0 && history[i].Time > time) i--;
            from = history[i];
            to = history[Math.Min(i + 1, history.Count - 1)];
            if (to.Time > from.Time) between = (float)Math.Clamp((time - from.Time) / (to.Time - from.Time), 0, 1);
            if (from.Scene != to.Scene || Math.Abs(to.X - from.X) > Jump || Math.Abs(to.Y - from.Y) > Jump)
            {
                if (between < 1) to = from;
                else from = to;
            }
            return true;
        }

        public void Clear()
        {
            history.Clear();
            offset = double.MaxValue;
        }
    }
}
