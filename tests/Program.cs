using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using CoopTool;

int failed = 0;
void Check(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failed++;
}

var random = new Random(1);
bool clear = true;
for (int t = 0; t < 20000; t++)
{
    var boxes = new List<NameLayout.Box>();
    for (int i = random.Next(1, 6); i > 0; i--)
        boxes.Add(new((float)random.NextDouble() * 2, (float)random.NextDouble(), 0.3f + (float)random.NextDouble(), 0.28f));
    NameLayout.Arrange(boxes);
    for (int i = 0; i < boxes.Count; i++)
        for (int j = 0; j < i; j++)
            clear &= Math.Abs(boxes[i].X - boxes[j].X) >= (boxes[i].Width + boxes[j].Width) / 2 ||
                     Math.Abs(boxes[i].Y - boxes[j].Y) >= 0.28f;
}
Check(clear, "name layout");

var dice = new Random(2);
Func<bool> lose = () => dice.Next(5) == 0;
// Steam: two friends and a stranger, with no local network. Sessions must be accepted before anything arrives.
{
    var steam = new FakeSteamNet();
    var a = steam.User(76561198000000001); var b = steam.User(76561198000000002); var c = steam.User(76561198000000003);
    a.Friend(b);
    var owner = Link.Host(0, a, false);
    var friend = Link.Join("", 0, b, false);
    var stranger = Link.Join("76561198000000001", 0, c, false);
    var said = new List<string>();
    friend.LineArrived = l => said.Add(l.Text);
    var every = new[] { owner, friend, stranger };
    for (long t = 10000; t < 16000; t += 100) foreach (var link in every) link.Poll(t);
    Check(friend.Connected && owner.Players.Count == 1, "a Steam friend joins without an address");
    Check(!stranger.Connected, "someone who is not a friend cannot join through Steam");
    owner.Send(new Line { Text = "over steam" });
    for (long t = 16000; t < 17000; t += 100) foreach (var link in every) link.Poll(t);
    Check(said.Count == 1 && said[0] == "over steam", "a message arrives once through Steam");
    owner.Dispose();
    friend.Poll(17100);
    Check(!friend.Connected, "the Steam host leaving is noticed at once");
    friend.Dispose(); stranger.Dispose();
}

// Public and private rooms: a stranger is someone who is not on the other's friends list.
foreach (var (hostOpen, joinOpen, joins) in new[] { (true, true, true), (true, false, false), (false, true, false), (false, false, false) })
{
    var steam = new FakeSteamNet();
    var a = steam.User(76561198000000001); var c = steam.User(76561198000000003);
    var owner = Link.Host(0, a, false, hostOpen);
    var stranger = Link.Join("76561198000000001", 0, c, false, joinOpen);
    for (long t = 10000; t < 16000; t += 100) { owner.Poll(t); stranger.Poll(t); }
    Check(stranger.Connected == joins && owner.Players.Count == (joins ? 1 : 0),
        $"stranger, host {(hostOpen ? "public" : "private")}, joiner {(joinOpen ? "public" : "private")}: {(joins ? "joins" : "stays out")}");
    stranger.Dispose(); owner.Dispose();
    Check(!a.Listening && !c.Listening, "Steam requests are no longer heard after disconnecting");
}

// Going back to private shuts out a stranger whose Steam session was accepted while public.
{
    var steam = new FakeSteamNet();
    var a = steam.User(76561198000000001); var c = steam.User(76561198000000003);
    var owner = Link.Host(0, a, false, true);
    var stranger = Link.Join("76561198000000001", 0, c, false, true);
    for (long t = 10000; t < 13000; t += 100) { owner.Poll(t); stranger.Poll(t); }
    owner.Dispose(); stranger.Poll(13100);
    owner = Link.Host(0, a, false);
    for (long t = 14000; t < 20000; t += 100) { owner.Poll(t); stranger.Poll(t); }
    Check(owner.Players.Count == 0 && !stranger.Connected, "a private room ignores a stranger from an earlier public one");
    stranger.Dispose(); owner.Dispose();
}

// Public and private changed while connected: those already in stay, only newcomers are affected.
{
    var steam = new FakeSteamNet();
    var a = steam.User(76561198000000001); var c = steam.User(76561198000000003); var d = steam.User(76561198000000004);
    var owner = Link.Host(0, a, false, true);
    var stranger = Link.Join("76561198000000001", 0, c, false, true);
    for (long t = 10000; t < 13000; t += 100) { owner.Poll(t); stranger.Poll(t); }
    owner.SetOpen(false);
    var late = Link.Join("76561198000000001", 0, d, false, true);
    for (long t = 13000; t < 40000; t += 100) { owner.Poll(t); stranger.Poll(t); late.Poll(t); }
    Check(stranger.Connected && owner.Players.Count == 1 && !late.Connected,
        "going private keeps a stranger who is in and shuts out a new one");
    owner.SetOpen(true);
    for (long t = 40000; t < 43000; t += 100) { owner.Poll(t); stranger.Poll(t); late.Poll(t); }
    Check(late.Connected && owner.Players.Count == 2, "going public while hosting lets a stranger in");
    late.Dispose(); stranger.Dispose(); owner.Dispose();
}

// Both ways at once: one friend reachable by network and Steam counts as one player.
{
    var steam = new FakeSteamNet();
    var a = steam.User(76561198000000001); var b = steam.User(76561198000000002);
    a.Friend(b);
    var owner = Link.Host(27989, a);
    var friend = Link.Join("127.0.0.1", 27989, b);
    var said = new List<string>();
    friend.LineArrived = l => said.Add(l.Text);
    for (long t = 10000; t < 15000; t += 100) { owner.Poll(t); friend.Poll(t); System.Threading.Thread.Sleep(2); }
    owner.Send(new Line { Text = "once" });
    for (long t = 15000; t < 17000; t += 100) { owner.Poll(t); friend.Poll(t); System.Threading.Thread.Sleep(2); }
    Check(friend.Connected && owner.Players.Count == 1 && said.Count == 1, "network and Steam together make one player");
    owner.Dispose(); friend.Dispose();
}

var host = Link.Host(27991);
var first = Link.Join("127.0.0.1", 27991);
var second = Link.Join("127.0.0.1", 27991);
var all = new[] { host, first, second };
var states = new List<State>();
var lines = new List<string>();
var errors = new List<Exception>();
foreach (var link in all) { link.Lose = lose; link.Failed = errors.Add; }
second.StateArrived = (id, s) => { if (id == 0) states.Add(s); };
second.LineArrived = line => lines.Add(line.Text);

void Run(int milliseconds, Action each = null)
{
    var watch = Stopwatch.StartNew();
    while (watch.ElapsedMilliseconds < milliseconds)
    {
        each?.Invoke();
        foreach (var link in all) link.Poll(Environment.TickCount64);
        Thread.Sleep(10);
    }
}

Run(5000);
Check(host.Players.Count == 2 && first.Players.Count == 2 && second.Players.Count == 2, "three players see each other");

var sent = new Part
{
    Key = -5, Frame = long.MaxValue, X = 1.5f, Y = -2.25f, ScaleX = -1, ScaleY = 1, Angle = 270,
    FlipX = true, Layer = -123456, Order = -300, Group = 31, R = 1, G = 0.5f, B = 0, A = 0.25f
};
Run(1000, () => host.Send(new State { Time = 1, Scene = "here", Name = "Host", Health = new byte[] { 2, 0, 60, 0, 1, 255 }, Parts = new[] { sent } }));
var got = states.Count > 0 ? states[^1].Parts[0] : default;
Check(states.Count > 0 && states[^1].Health.AsSpan().SequenceEqual(new byte[] { 2, 0, 60, 0, 1, 255 }), "health arrives");
Check(got.Key == sent.Key && got.Frame == sent.Frame && got.X == sent.X && got.Y == sent.Y &&
    got.ScaleX == sent.ScaleX && Math.Abs(got.Angle - sent.Angle) < 0.01f && got.FlipX && !got.FlipY &&
    got.Layer == sent.Layer && got.Order == sent.Order && got.Group == sent.Group &&
    Math.Abs(got.G - sent.G) < 0.005f && Math.Abs(got.A - sent.A) < 0.005f, "a sprite arrives as sent");

first.Send(new Line { Text = "hello" });
Run(2000);
Check(lines.Count == 1 && lines[0] == "hello", "a message arrives once, through the host, despite losses");

var sights = new List<Sight>();
second.SightArrived = sights.Add;
host.Send(new Sight { Seed = 9, Name = "laser", Number = 2, Step = 1, X = 3, Y = 4 });
Run(2000);
Check(sights.Count == 1 && sights[0].Seed == 9 && sights[0].Number == 2 && sights[0].Y == 4, "what the host saw arrives once");

var chases = new List<Chase>();
second.ChaseArrived = chases.Add;
Run(1000, () => host.Send(new Chase { Seed = 9, Kind = 1, Index = 3, Time = 2, X = 5, Y = 6, Angle = 90 }));
Check(chases.Count > 0 && chases[^1].Index == 3 && chases[^1].Y == 6 && chases[^1].Angle == 90, "a chasing bomb's place arrives");

var attacks = new List<Attack>();
second.AttackArrived = attacks.Add;
host.Send(new Attack { Scene = "a", Tree = "t", Name = "n", Index = 7, Target = 2, Platform = 3, Flames = 5 });
Run(2000);
Check(attacks.Count == 1 && attacks[0].Target == 2 && attacks[0].Platform == 3 && attacks[0].Flames == 5, "a boss attack brings the platform and flames");

second.LineArrived = line => { lines.Add(line.Text); if (line.Text == "bad") throw new InvalidOperationException(); };
first.Send(new Line { Text = "bad" });
first.Send(new Line { Text = "good" });
Run(2000);
Check(lines.Contains("good") && errors.Count == 1, "a failing message is reported and the rest are read");

var cues = new List<byte>();
host.CueArrived = cue => cues.Add(cue.Kind);
second.CueArrived = cue => cues.Add(cue.Kind);
first.Send(new Cue { Scene = "a", Kind = 3 });
Run(2000);
Check(cues.Count == 2 && cues.TrueForAll(k => k == 3), "a boss cue reaches every other player once");

var casts = new List<Cast>();
host.CastArrived = casts.Add;
second.CastArrived = casts.Add;
first.Send(new Cast { Scene = "a", Kind = 4, What = 2, Id = -7, X = 1, Y = 2, A = 3, B = 4 });
Run(2000);
Check(casts.Count == 2 && casts.TrueForAll(c => c.Kind == 4 && c.What == 2 && c.Id == -7 && c.X == 1 && c.B == 4), "a boss cast reaches every other player once");

var pops = new List<byte>();
host.PopArrived = pop => pops.Add(pop.Kind);
second.PopArrived = pop => pops.Add(pop.Kind);
first.Send(new Pop { Scene = "a", Kind = 2, X = 1, Y = 2 });
Run(2000);
Check(pops.Count == 2 && pops.TrueForAll(k => k == 2), "a broken orb reaches every other player once, despite losses");

foreach (var link in all) link.Lose = null;
first.Dispose();
all = new[] { host, second };
Run(1000);
Check(host.Players.Count == 1 && second.Players.Count == 1, "leaving is noticed at once");
host.Dispose();
all = new[] { second };
Run(1000);
Check(!second.Connected, "the host leaving is noticed at once");
second.Dispose();

var motion = new Motion();
for (int i = 0; i < 10; i++) motion.Add(new State { Time = i * 0.033, X = i * 0.1f, Scene = "a" }, 5 + i * 0.033);
Check(motion.At(5.3, out var from, out var to, out var between) && from.X <= to.X && between is >= 0 and <= 1, "motion");

Check(Translator.Read("[[[\"Hello. \",\"Привет. \"],[\"Let's go\",\"Пошли\"]],null,\"ru\"]", "Привет. Пошли", "en")
    == "Hello. Let's go", "a translation of several sentences is read");
Check(Translator.Read("[[[\"hello\",\"helo\"]],null,\"en\"]", "helo", "en-GB") == null, "words already in the target language are left alone");
Check(Translator.Read("[[[\"學\",\"学\"]],null,\"zh-CN\"]", "学", "zh-TW") == "學", "the Chinese scripts are told apart");

Check(Translator.Target("ar", false) == "en" && Translator.Target("ar", true) == "ar" && Translator.Target(" ", true) == "en"
    && Translator.Target("de", false) == "de", "Arabic is used only when it can be shown");
Check(Translator.Read("[null,null,\"en\"]", "🙂", "ru") == null, "an answer without text is not an error");

var shown = new List<string>();
var failures = 0;
Translator.Fetch = url => url.EndsWith("q=hola")
    ? System.Threading.Tasks.Task.FromResult("[[[\"hello\",\"hola\"]],null,\"es\"]")
    : System.Threading.Tasks.Task.FromException<string>(new TimeoutException());
Translator.Ask("hola", "en", shown.Add, _ => failures++);
Translator.Ask("adios", "en", shown.Add, _ => failures++);
Thread.Sleep(500);
Check(shown.Count == 0 && failures == 0, "answers wait for the game's thread");
Translator.Update();
Check(shown.Count == 1 && shown[0] == "hello" && failures == 1, "a translation and a failure both come back");

static string Here([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
var source = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Here()), "..", "src");
var reserved = new System.Text.RegularExpressions.Regex(@"\bstatic\s+[\w<>\[\]?]+\s+(Prepare|Cleanup|TargetMethods?)\s*\(([^)]*)\)");
var clashes = new List<string>();
foreach (var file in System.IO.Directory.GetFiles(source, "*.cs", System.IO.SearchOption.AllDirectories))
{
    var code = System.IO.File.ReadAllText(file);
    if (!code.Contains("[HarmonyPatch")) continue;
    foreach (System.Text.RegularExpressions.Match match in reserved.Matches(code))
        if (match.Groups[2].Value.Trim().Length > 0) clashes.Add($"{System.IO.Path.GetFileName(file)}: {match.Groups[1].Value}");
}
Check(clashes.Count == 0, "no method takes a name Harmony reserves " + string.Join(", ", clashes));

var share = new DamageShare();
Check(share.Percent(null) == 0, "no damage yet is 0%");
share.Add(1, 30, 0);
share.Add(1, 0, 70);
share.Add(2, 100, -5);
Check(share.Percent(1) == 30 && share.Percent(2) == 100, "share of one boss");
Check(share.Percent(null) == 65, "share of all bosses together");
share.Clear();
Check(share.Percent(1) == 0, "share forgotten");

var votes = new SkipTally();
var both = new byte[] { 0, 1 };
votes.Press("boss", 1, 1);
Check(votes.Asked("boss", 1) && votes.Ready("boss", 1, both) == 1, "skip vote waits for the second player");
votes.Press("boss", 1, 1);
Check(votes.Ready("boss", 1, both) == 1, "skip vote counts a player once");
votes.Press("boss", 1, 0);
Check(votes.Ready("boss", 1, both) == 2, "skip vote passes when all agree");
votes.Cancel("boss", 1);
Check(!votes.Asked("boss", 1) && votes.Ready("boss", 1, both) == 0, "a declined skip is forgotten");
votes.Finish("boss", 2, 0);
Check(!votes.Asked("boss", 2) && votes.Ready("boss", 2, both) == 1, "an ended cutscene does not ask to skip");
Check(votes.Ready("other", 1, both) == 0, "skip votes stay with their scene");
votes.Clear();
Check(votes.Ready("boss", 1, both) == 0, "skip votes cleared for a new run");

var duels = new DuelRules[3];
var mail = new Queue<(byte From, byte Kind, byte Number)>();
for (byte i = 0; i < 3; i++) { byte me = i; duels[i] = new DuelRules((kind, number) => mail.Enqueue((me, kind, number))); }
void Deliver()
{
    while (mail.Count > 0)
    {
        var (from, kind, number) = mail.Dequeue();
        for (byte i = 0; i < 3; i++) if (i != from) duels[i].Receive(i, from, kind, number);
    }
}
bool All(params DuelRules.Phase[] phases) => duels[0].Now == phases[0] && duels[1].Now == phases[1] && duels[2].Now == phases[2];
var (idle, fighting) = (DuelRules.Phase.Idle, DuelRules.Phase.Duelling);

duels[0].Ask(0, new byte[] { 1, 2 }); Deliver();
duels[2].Answer(true); duels[1].Answer(true); Deliver();
Check(All(fighting, idle, fighting) && duels[0].Other == 2 && duels[2].Other == 0, "the first to accept is the opponent");
duels[2].Stop(2); Deliver();
{
    int lost = 0, expired = 0;
    duels[0].Ask(0, new byte[] { 1, 2 }); Deliver();
    duels[2].Answer(true); Deliver();
    duels[0].Lost = () => lost++;
    duels[2].Expired = () => expired++;
    Check(duels[0].Referee(0) && !duels[2].Referee(2), "one side referees");
    duels[0].Expire(); Deliver();
    duels[2].Overrule(); Deliver();
    Check(expired == 1 && lost == 1, "time up reaches the opponent and the answer comes back");
    duels[2].Tie(); Deliver();
    Check(All(idle, idle, idle) && duels[0].Tied && duels[2].Tied && !duels[0].Won, "level health is a draw");
}
Check(All(idle, idle, idle), "either duellist can end it");
duels[0].Ask(0, new byte[] { 1, 2 }); Deliver();
duels[1].Answer(false); Deliver();
Check(duels[0].Now == DuelRules.Phase.Asking, "one decline leaves the others asked");
duels[2].Answer(false); Deliver();
Check(All(idle, idle, idle), "all declining ends a challenge");
duels[1].Ask(1, new byte[] { 0, 2 }); Deliver();
duels[1].Stop(1); Deliver();
Check(All(idle, idle, idle), "a challenge can be withdrawn");
duels[1].Ask(1, new byte[] { 0, 2 }); duels[0].Ask(0, new byte[] { 1, 2 }); Deliver();
Check(duels[0].Now == DuelRules.Phase.Asking && duels[1].Now == DuelRules.Phase.Asked && duels[1].Other == 0, "of two challenges the lower player's stands");

foreach (var duel in duels) duel.Clear();
mail.Clear();
int hurts = 0;
duels[1].Hurt = () => hurts++;
duels[2].Hurt = () => hurts += 100;
duels[0].Ask(0, new byte[] { 1, 2 }); Deliver();
duels[1].Answer(true); Deliver();
duels[0].Strike(); Deliver();
Check(hurts == 1, "a strike hurts the opponent only");
int landed = 0;
duels[0].Hit = () => landed++;
duels[2].Hit = () => landed += 100;
duels[1].Took(); Deliver();
Check(landed == 1, "a hit that hurt is shown to the attacker only");
duels[2].Strike(); duels[2].Fall(); Deliver();
Check(hurts == 1 && duels[0].Now == fighting && duels[1].Now == fighting, "a third player cannot strike or end a duel");
duels[1].Fall(); Deliver();
Check(All(idle, idle, idle) && duels[0].Won && !duels[1].Won, "a fall ends the duel and the other wins");
duels[0].Strike(); Deliver();
Check(hurts == 1, "no damage after the duel");


foreach (var (phrase, words) in Loc.Table)
{
    static string Holes(string text) => string.Join("", System.Text.RegularExpressions.Regex.Matches(text, @"\{\d\}").Select(m => m.Value).OrderBy(v => v));
    Check(words.Length >= 3 && words.All(w => w.Length > 0 && Holes(w) == Holes(words[0])), $"{phrase} is worded in all three languages");
}
Check(Loc.Table.Count == Enum.GetValues<Phrase>().Length, "every phrase is in the table");
Check(Loc.Column("Русский") == 1 && Loc.Column("Russian") == 1 && Loc.Column("Spanish") == 0 && Loc.Column(null) == 0, "language names");
Check(Loc.Resolve("", "العربية", true) == "Arabic" && Loc.Resolve("", "العربية", false) == "English"
    && Loc.Resolve("ru", "Русский", true) == "Russian" && Loc.Resolve("ko", "Korean", false) == "Korean",
    "Arabic only with DSTranslator");
var who = Names.Later(1);
Loc.Language = "Arabic";
Check(Loc.T(Phrase.HasJoined, who) == "انضم اللاعب 2", "a kept message turns Arabic");
Loc.Language = "Russian";
Check(Loc.T(Phrase.HasJoined, who) == "Игрок 2 теперь в игре", "a kept message follows the language");
Loc.Language = "English";
Check(Loc.T(Phrase.HasJoined, who) == "Player 2 has joined", "and switches back");
Check(LaunchName.From("\"C:\\Games\\DUNGEON SLASHER\\game.exe\" -coopnick \"Second Player\"") == "Second Player"
    && LaunchName.From("game.exe -coopnick Second Player -other") == "Second Player"
    && LaunchName.From("game.exe -coopnick=Боб") == "Боб"
    && LaunchName.From("game.exe") == "" && LaunchName.From("game.exe -coopnick") == "", "the nickname in the launch arguments");

const string table = "B001\t2\t61.5\t70\t0";
var sealedFile = RecordVault.Seal(table);
Check(RecordVault.Open(sealedFile) == table && !System.Text.Encoding.UTF8.GetString(sealedFile).Contains("B001"), "records are encrypted and read back");
bool caught = true;
for (int i = 0; i < sealedFile.Length; i++)
{
    var changed = (byte[])sealedFile.Clone();
    changed[i] ^= 1;
    caught &= RecordVault.Open(changed) == null;
}
Check(caught && RecordVault.Open(sealedFile[..^1]) == null && RecordVault.Open(System.Text.Encoding.UTF8.GetBytes(table)) == null,
    "any changed, cut or plain file is rejected");
var parsed = RecordVault.Parse("B001\t2\t-5\tNaN\t70\nbroken").ToList();
Check(parsed.Count == 1 && parsed[0].Best.SequenceEqual(new float[] { 0, 0, 70 }), "impossible times are dropped");
var guarded = new GuardedTimes(new[] { 61.5f, 70f, 0f });
Check(guarded.TryRead(out var kept) && kept[0] == 61.5f, "guarded times read back");
var cells = (int[])typeof(GuardedTimes).GetField("masked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(guarded);
Check(cells[0] != BitConverter.SingleToInt32Bits(61.5f), "times are not in memory as numbers");
cells[0] ^= 4;
Check(!guarded.TryRead(out _), "a change in memory is noticed");
var guard = new ClockGuard();
for (int i = 0; i <= 100; i++) guard.Tick(i * 0.1, 1000 + i * 0.1);
Check(!guard.Tripped, "a normal clock passes");
for (int i = 0; i <= 100; i++) guard.Tick(10 + i * 0.05, 1010 + i * 0.1);
Check(guard.Tripped, "a slowed timer is noticed");
guard.Reset();
for (int i = 0; i <= 100; i++) guard.Tick(i * 0.2, 2000 + i * 0.1);
Check(guard.Tripped, "a fast timer is noticed");
guard.Reset();
guard.Tick(0, 0); guard.Tick(60, 60); guard.Tick(61, 3661); guard.Tick(62, 3662);
Check(!guard.Tripped, "sleep or a clock change is not cheating");

Console.WriteLine(failed == 0 ? "All passed." : $"{failed} failed.");
return failed;

sealed class FakeSteamNet
{
    readonly Dictionary<ulong, FakeSteam> users = new();
    public FakeSteam User(ulong id) => users[id] = new FakeSteam(this, id);

    public sealed class FakeSteam : ISteam
    {
        readonly FakeSteamNet net;
        readonly HashSet<ulong> friends = new(), accepted = new();
        readonly Queue<(ulong, byte[])> inbox = new(), waiting = new();
        public ulong Me { get; }
        public FakeSteam(FakeSteamNet net, ulong me) { this.net = net; Me = me; }
        public void Friend(FakeSteam other) { friends.Add(other.Me); other.friends.Add(Me); }
        public IEnumerable<ulong> Friends() => friends;
        public bool IsFriend(ulong id) => friends.Contains(id);
        public bool PlaysThisGame(ulong id) => true;
        public bool Listening { get; private set; }
        readonly Queue<ulong> requests = new();
        public void Listen(bool anyone) { Listening = anyone; requests.Clear(); }
        public bool TryRequest(out ulong from) => requests.TryDequeue(out from);
        public void Accept(ulong id)
        {
            for (int i = waiting.Count; i > 0; i--)
            {
                var one = waiting.Dequeue();
                if (one.Item1 == id) { accepted.Add(id); inbox.Enqueue(one); }
                else waiting.Enqueue(one);
            }
        }
        public void Send(ulong to, byte[] packet)
        {
            accepted.Add(to);
            var other = net.users[to];
            if (!other.accepted.Contains(Me) && other.Listening) other.requests.Enqueue(Me);
            (other.accepted.Contains(Me) ? other.inbox : other.waiting).Enqueue((Me, (byte[])packet.Clone()));
        }
        public bool TryReceive(out ulong from, out byte[] packet)
        {
            from = 0; packet = null;
            if (inbox.Count == 0) return false;
            (from, packet) = inbox.Dequeue();
            return true;
        }
    }
}
