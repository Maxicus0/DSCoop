using System;

namespace CoopTool
{
    // Speed hacks such as Cheat Engine's change the timers a game counts with, but usually not the
    // system's date and time. If the two drift apart, a clear time cannot be trusted.
    sealed class ClockGuard
    {
        const double Window = 1, Tolerance = 0.15, Gap = 5;
        const int Needed = 3;
        double timer, wall;
        bool started;
        int wrong;

        internal bool Tripped { get; private set; }

        internal void Reset()
        {
            started = false;
            wrong = 0;
            Tripped = false;
        }

        // Both in seconds: the game's kind of timer, and the system's clock.
        internal void Tick(double timerNow, double wallNow)
        {
            if (!started) { (timer, wall, started) = (timerNow, wallNow, true); return; }
            double counted = timerNow - timer, passed = wallNow - wall;
            if (counted < Window && passed < Window) return;
            (timer, wall) = (timerNow, wallNow);
            // The PC slept or the clock was set: nothing can be said about this stretch.
            if (passed < 0 || (passed > Gap && counted > Gap)) return;
            // One odd stretch can be a clock correction; several in a row are not.
            wrong = Math.Abs(counted - passed) > Tolerance * Math.Max(counted, passed) ? wrong + 1 : 0;
            if (wrong >= Needed) Tripped = true;
        }
    }
}
