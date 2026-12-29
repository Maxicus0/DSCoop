using System;
using System.Collections.Generic;
using System.Diagnostics;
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
Run(1000, () => host.Send(new State { Time = 1, Scene = "here", Name = "Host", Parts = new[] { sent } }));
var got = states.Count > 0 ? states[^1].Parts[0] : default;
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

Console.WriteLine(failed == 0 ? "All passed." : $"{failed} failed.");
return failed;
