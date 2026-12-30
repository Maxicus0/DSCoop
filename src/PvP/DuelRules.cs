using System;
using System.Collections.Generic;

namespace CoopTool
{
    sealed class DuelRules
    {
        internal const byte Challenge = 20, Accept = 21, Decline = 22, Begin = 23, End = 24, Struck = 25, Fell = 26, Landed = 27;
        internal const byte TimeUp = 31, Beaten = 32, Drawn = 33;

        internal enum Phase { Idle, Asking, Asked, Accepted, Duelling }

        internal Phase Now { get; private set; }
        internal byte Other { get; private set; }

        internal bool Won { get; private set; }
        internal bool Tied { get; private set; }
        internal Action Hurt, Hit, Expired, Lost;
        internal bool Referee(byte me) => Now == Phase.Duelling && me < Other;

        readonly Action<byte, byte> send;
        readonly HashSet<byte> waiting = new();

        internal DuelRules(Action<byte, byte> send) => this.send = send;

        internal void Ask(byte me, IEnumerable<byte> others)
        {
            if (Now != Phase.Idle) return;
            waiting.Clear();
            waiting.UnionWith(others);
            if (waiting.Count == 0) return;
            Now = Phase.Asking;
            send(Challenge, me);
        }

        internal void Answer(bool yes)
        {
            if (Now != Phase.Asked) return;
            send(yes ? Accept : Decline, Other);
            Now = yes ? Phase.Accepted : Phase.Idle;
        }

        internal void Strike()
        {
            if (Now == Phase.Duelling) send(Struck, Other);
        }

        internal void Took()
        {
            if (Now == Phase.Duelling) send(Landed, Other);
        }

        internal void Fall()
        {
            if (Now != Phase.Duelling) return;
            send(Fell, Other);
            Won = false;
            Now = Phase.Idle;
        }

        internal void Expire()
        {
            if (Now == Phase.Duelling) send(TimeUp, Other);
        }

        internal void Overrule()
        {
            if (Now == Phase.Duelling) send(Beaten, Other);
        }

        internal void Tie()
        {
            if (Now != Phase.Duelling) return;
            send(Drawn, Other);
            Won = false;
            Tied = true;
            Now = Phase.Idle;
        }

        internal void Stop(byte me)
        {
            if (Now == Phase.Asked) { Answer(false); return; }
            if (Now == Phase.Asking) send(End, me);
            else if (Now != Phase.Idle) send(End, Other);
            Now = Phase.Idle;
        }

        internal void Receive(byte me, byte from, byte kind, byte number)
        {
            if (kind == Challenge)
            {
                if (Now == Phase.Idle || (Now == Phase.Asking && from < me)) { Now = Phase.Asked; Other = from; }
                else if (Now != Phase.Asking) send(Decline, from);
            }
            else if (kind == Accept && number == me)
            {
                if (Now != Phase.Asking) return;
                Now = Phase.Duelling;
                Won = Tied = false;
                Other = from;
                send(Begin, from);
            }
            else if (kind == Decline && number == me)
            {
                if (Now != Phase.Asking) return;
                waiting.Remove(from);
                if (waiting.Count == 0) Now = Phase.Idle;
            }
            else if (kind == Begin && (Now == Phase.Asked || Now == Phase.Accepted) && from == Other)
            {
                Won = Tied = false;
                Now = number == me && Now == Phase.Accepted ? Phase.Duelling : Phase.Idle;
            }
            else if (kind == Struck && Now == Phase.Duelling && from == Other && number == me)
                Hurt?.Invoke();
            else if (kind == Landed && Now == Phase.Duelling && from == Other && number == me)
                Hit?.Invoke();
            else if (kind == TimeUp && Now == Phase.Duelling && from == Other && number == me)
                Expired?.Invoke();
            else if (kind == Beaten && Now == Phase.Duelling && from == Other && number == me)
                Lost?.Invoke();
            else if (kind == Drawn && Now == Phase.Duelling && from == Other && number == me)
            {
                Tied = true;
                Now = Phase.Idle;
            }
            else if (kind == Fell && Now == Phase.Duelling && from == Other && number == me)
            {
                Won = true;
                Now = Phase.Idle;
            }
            else if (kind == End && from == Other && (number == from || number == me) && Now != Phase.Asking)
                Now = Phase.Idle;
        }

        internal void Left(byte id)
        {
            if (Now == Phase.Asking)
            {
                waiting.Remove(id);
                if (waiting.Count == 0) Now = Phase.Idle;
            }
            else if (id == Other) Now = Phase.Idle;
        }

        internal void Clear()
        {
            Now = Phase.Idle;
            waiting.Clear();
        }
    }
}
