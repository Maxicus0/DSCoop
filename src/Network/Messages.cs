namespace CoopTool
{
    public struct Part
    {
        public int Key;
        public long Frame;
        public float X, Y, ScaleX, ScaleY, Angle;
        public bool FlipX, FlipY;
        public int Layer, Order;
        public int Group;
        public float R, G, B, A;
    }

    public struct Hit
    {
        public string Scene, Target;
        public float X, Y;
        public int Damage;
        public int Anim, From;
        public bool Lethal;
        public int Id;
    }

    public struct Mob
    {
        public int Id;
        public string Name;
        public float X, Y;
        public float Facing;
        public bool Dead;
        public bool Invincible;
    }

    public struct Wish
    {
        public byte Kind;
        public int Value;
        public string Key;
    }

    public struct Cue
    {
        public string Scene;
        public byte Kind;
        public byte Number, From;
        public byte Power;
    }

    public struct Cast
    {
        public string Scene;
        public byte Kind, What;
        public int Id;
        public float X, Y, A, B;
    }

    public struct Summon
    {
        public string Scene;
        public float X, Y;
    }

    public struct Sight
    {
        public int Seed;
        public string Name;
        public byte Number, Step;
        public float X, Y;
    }

    public struct Attack
    {
        public string Scene, Tree, Name;
        public int Index;
        public float X, Y;
        public int Seed;
        public float BossX, BossY;
        public int Platform, Flames;
        public byte Target;
    }

    public struct Ail
    {
        public int Id;
        public byte[] Shown;
        public (byte At, string Text)[] Texts;
    }

    public struct Ails
    {
        public string Scene;
        public Ail[] List;
        public byte From;
    }

    public struct Chase
    {
        public int Seed;
        public byte Kind, Index;
        public float Time;
        public float X, Y, Angle;
    }

    public struct Pop
    {
        public string Scene;
        public byte Kind;
        public float X, Y;
    }

    public struct Crowd
    {
        public string Scene;
        public double Time;
        public Mob[] Mobs;
    }

    public struct Wave
    {
        public string Scene;
        public bool Wake;
        public byte Index;
        public float X, Y;
    }

    public struct RoomView
    {
        public int Theme;
        public (string Key, int Level)[] Levels;
        public (string Boss, int Status)[] Bosses;
        public (int Theme, int Value)[] Cleared, Open;
    }

    public struct Line
    {
        public string Text;
        public float Wait, X, Y;
        public bool Typed;
        public byte From;
    }

    public struct Spawned
    {
        public string Scene;
        public int Kind, Count;
        public float X, Y;
    }

    public struct Noise
    {
        public string Scene, Name, Variation;
        public float Volume;
    }

    public struct Invite
    {
        public int Id, Theme, Level;
        public string Key;
        public float Toughness;
        public bool Go;
        public byte From;
    }

    public struct Answer
    {
        public int Id;
        public bool Yes;
        public byte To;
        public byte From;
    }

    public struct Record
    {
        public string Boss;
        public int Level;
        public float First, Second, Third;
        public float Run;
    }

    public struct State
    {
        public double Time;
        public float X, Y;
        public string Scene;
        public bool Down;
        public float Head;
        public string Name;
        public Part[] Parts;
        public byte[] Health;
        public float Training;
    }
}
