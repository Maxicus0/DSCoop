using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using BossRushTeleporter = NSP.BossRushTeleporter;
using Flag = NSP.BossRushClearTimeFlag;

namespace CoopTool
{
    static class Records
    {
        internal static Action<Record> Share;
        internal static bool Guest;

        static readonly Dictionary<(string, int), GuardedTimes> own = new();
        static readonly Dictionary<(string, int), float[]> hosts = new();
        static readonly ClockGuard clock = new();
        static readonly System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
        static bool running, canSave = true;
        static readonly Dictionary<int, (string, int)> shown = new();
        static readonly HashSet<int> blue = new();
        static readonly List<(BossRushTeleporter Teleporter, Flag Flag)> banners = new();
        static readonly Dictionary<int, Texture2D> painted = new();
        const float Reach = 1.2f, Above = 6;
        static readonly Dictionary<int, Flag> flagOf = new();
        static readonly System.Reflection.PropertyInfo timeFlag =
            Array.Find(typeof(BossRushTeleporter).GetProperties(), p => p.PropertyType == typeof(Flag));
        static BossRushTeleporter drawing;
        static bool loaded;
        static float next;
        static BossRushTeleporter focus;
        static Flag focused;
        static TextMeshPro prompt;
        static string prompted;

        static string File_ => Path.Combine(BepInEx.Paths.ConfigPath, "local.cooptool.records.dat");
        static string OldFile => Path.Combine(BepInEx.Paths.ConfigPath, "local.cooptool.records.txt");

        // Called every frame: checks the clock for as long as a shared run lasts.
        internal static void Watch(bool together)
        {
            if (together && !running) clock.Reset();
            running = together;
            if (together) clock.Tick(timer.Elapsed.TotalSeconds, DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond);
        }

        [HarmonyPatch(typeof(BossRushTeleporter), "SetLv")]
        [HarmonyPrefix]
        static void Choosing(BossRushTeleporter __instance) => drawing = __instance;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetLv")]
        [HarmonyPostfix]
        static void Chosen() { drawing = null; next = 0; }

        [HarmonyPatch(typeof(BossRushTeleporter), "UpdateFlag")]
        [HarmonyPrefix]
        static void Drawing(BossRushTeleporter __instance) => drawing = __instance;

        [HarmonyPatch(typeof(BossRushTeleporter), "UpdateFlag")]
        [HarmonyPostfix]
        static void Drawn() { drawing = null; next = 0; }

        [HarmonyPatch(typeof(CharacterProgress), "GetBossClearTimes")]
        [HarmonyPrefix]
        static void Looked(string __0, int __1)
        {
            if (drawing != null) shown[drawing.GetInstanceID()] = (__0, __1);
        }

        [HarmonyPatch(typeof(CharacterProgress), "SetBossClearTime")]
        [HarmonyPrefix]
        static bool Cleared(string __0, int __1, float __2)
        {
            if (!Rush.Together) return true;
            if (Rush.Leader) Add(__0, __1, __2);
            return false;
        }

        static void Add(string boss, int level, float seconds)
        {
            if (!RecordVault.Plausible(seconds)) return;
            if (clock.Tripped)
            {
                Plugin.Logger.LogWarning($"Co-op record not saved: the game's timer and the system clock disagree ({boss}).");
                SideLog.Add(Phrase.TimeNotRecorded, 10);
                return;
            }
            Load();
            var times = new List<float>();
            var old = Read((boss, level));
            if (old != null) times.AddRange(old);
            times.RemoveAll(t => t <= 0);
            if (times.Contains(seconds)) return;
            times.Add(seconds);
            times.Sort();
            var best = new float[3];
            for (int i = 0; i < 3 && i < times.Count; i++) best[i] = times[i];
            own[(boss, level)] = new GuardedTimes(best);
            Save();
            next = 0;
            var message = Message(boss, level, best);
            message.Run = seconds;
            Share?.Invoke(message);
            Plugin.Logger.LogInfo($"Co-op record: {boss}, level {level}, {Time_(seconds)}");
        }

        // The times for one boss, or null. If they were changed in memory, everything is read from the file again.
        static float[] Read((string, int) key)
        {
            if (!own.TryGetValue(key, out var kept)) return null;
            if (kept.TryRead(out var times)) return times;
            Plugin.Logger.LogWarning("Co-op records were changed in memory: reading the file again.");
            SideLog.Add(Phrase.RecordsRejected, 10);
            own.Clear();
            loaded = false;
            Load();
            return own.TryGetValue(key, out kept) && kept.TryRead(out times) ? times : null;
        }

        static Record Message(string boss, int level, float[] t) =>
            new() { Boss = boss, Level = level, First = t[0], Second = t[1], Third = t[2] };

        internal static void SendAll()
        {
            Load();
            foreach (var key in new List<(string, int)>(own.Keys))
            {
                var times = Read(key);
                if (times != null) Share?.Invoke(Message(key.Item1, key.Item2, times));
            }
        }

        internal static void Arrived(Record r)
        {
            hosts[(r.Boss, r.Level)] = new[] { r.First, r.Second, r.Third };
            next = 0;
            if (r.Run > 0) Add(r.Boss, r.Level, r.Run);
        }

        internal static void Forget() => hosts.Clear();

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            canSave = true;
            try
            {
                if (File.Exists(File_))
                {
                    var text = RecordVault.Open(File.ReadAllBytes(File_));
                    if (text != null) Keep(text);
                    else
                    {
                        // Kept aside, not deleted: it may only be damaged.
                        File.Move(File_, File_ + ".rejected", true);
                        Plugin.Logger.LogWarning("Co-op records file was changed or damaged; moved to " + File_ + ".rejected");
                        SideLog.Add(Phrase.RecordsRejected, 10);
                    }
                }
                else if (File.Exists(OldFile))
                {
                    // The plain-text file of 0.2 and earlier is taken over once.
                    Keep(File.ReadAllText(OldFile));
                    if (Save()) File.Delete(OldFile);
                }
            }
            catch (Exception e)
            {
                // Saving now could replace records that are only unreadable for the moment.
                canSave = false;
                Plugin.Logger.LogError("Reading co-op records: " + e.Message);
            }
        }

        static void Keep(string text)
        {
            foreach (var (boss, level, best) in RecordVault.Parse(text)) own[(boss, level)] = new GuardedTimes(best);
        }

        static bool Save()
        {
            if (!canSave) return false;
            try
            {
                var lines = new List<string>();
                foreach (var entry in own)
                    if (entry.Value.TryRead(out var times)) lines.Add(RecordVault.Line(entry.Key.Item1, entry.Key.Item2, times));
                // Written beside and then renamed, so that a crash cannot leave half a file.
                File.WriteAllBytes(File_ + ".tmp", RecordVault.Seal(string.Join("\n", lines)));
                File.Move(File_ + ".tmp", File_, true);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Saving co-op records: " + e.Message);
                return false;
            }
        }

        static string Time_(float seconds)
        {
            if (seconds <= 0) return "--:--:--";
            var t = TimeSpan.FromSeconds(seconds);
            return $"{t.Hours:D2}:{t.Minutes:D2}:{t.Seconds:D2}";
        }

        internal static void Update()
        {
            if (SceneManager.GetActiveScene().name != "BossRushRoom") { Unfocus(); return; }
            try
            {
                if (Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + 0.5f;
                    Show();
                }
                Reaching();
            }
            catch (Exception e)
            {
                Unfocus();
                next = Time.unscaledTime + 30;
                Plugin.Logger.LogWarning("Co-op banner: " + e);
            }
        }

        static void Show()
        {
            Load();
            banners.Clear();
            var flags = Resources.FindObjectsOfTypeAll<Flag>();
            foreach (var flag in flags)
                if (flag != null && flag.gameObject.activeInHierarchy) Tuck(flag);
            foreach (var teleporter in Resources.FindObjectsOfTypeAll<BossRushTeleporter>())
            {
                if (teleporter == null) continue;
                int id = teleporter.GetInstanceID();
                if (!teleporter.gameObject.activeInHierarchy || !shown.TryGetValue(id, out var boss)) continue;
                float centre = teleporter.transform.position.x;
                if (!flagOf.TryGetValue(id, out var banner) || banner == null || !banner.gameObject.activeInHierarchy)
                {
                    banner = timeFlag?.GetValue(teleporter) as Flag;
                    if (banner == null || !banner.gameObject.activeInHierarchy)
                    {
                        banner = null;
                        float nearest = float.MaxValue;
                        foreach (var flag in flags)
                        {
                            if (flag == null || !flag.gameObject.activeInHierarchy) continue;
                            float gap = Mathf.Abs(flag.transform.position.x - centre);
                            if (gap < nearest) { banner = flag; nearest = gap; }
                        }
                    }
                    if (banner == null) continue;
                    flagOf[id] = banner;
                }
                banners.Add((teleporter, banner));
                if (!blue.Contains(banner.GetInstanceID())) continue;
                Paint(banner, true);
                float[] t;
                if (Guest) hosts.TryGetValue(boss, out t);
                else t = Read(boss);
                banner.Set(new[] { Time_(t?[0] ?? 0), Time_(t?[1] ?? 0), Time_(t?[2] ?? 0) });
            }
        }

        static void Reaching()
        {
            var player = PlayerMovement.Instance;
            var key = Controls.Interact;
            if (player == null || player.sr == null || key == null || Chat.Open || Time.timeScale == 0) { Unfocus(); return; }
            var at = player.sr.transform.position;
            float nearest = Reach;
            focus = null;
            focused = null;
            foreach (var (teleporter, flag) in banners)
            {
                if (teleporter == null || flag == null) continue;
                var place = flag.transform.position;
                float away = Mathf.Abs(place.x - at.x);
                if (away <= nearest && Mathf.Abs(place.y - at.y) <= Above) { focus = teleporter; focused = flag; nearest = away; }
            }
            var active = NSP.PlayerInteractor.Instance != null ? NSP.PlayerInteractor.Instance.ActiveInteractable : null;
            var other = active?.InteractionAnchor;
            if (other != null && Mathf.Abs(other.position.x - at.x) <= nearest) { focus = null; focused = null; }
            if (focus == null) { Unfocus(); return; }

            int id = focused.GetInstanceID();
            if (key.WasPressedThisFrame())
            {
                if (blue.Add(id)) next = 0;
                else
                {
                    blue.Remove(id);
                    Paint(focused, false);
                    foreach (var (teleporter, flag) in banners)
                        if (teleporter != null && flag != null && flag.GetInstanceID() == id) teleporter.UpdateFlag();
                }
            }
            Prompt(player, focused, key, blue.Contains(id));
        }

        static void Unfocus()
        {
            focus = null;
            focused = null;
            if (prompt != null) prompt.gameObject.SetActive(false);
        }

        static void Prompt(PlayerMovement player, Flag flag, UnityEngine.InputSystem.InputAction key, bool shared)
        {
            if (prompt == null)
            {
                var made = new GameObject("CoopBannerPrompt");
                prompt = made.AddComponent<TextMeshPro>();
                var font = Window.GameFont();
                if (font != null) prompt.font = font;
                prompt.enableWordWrapping = false;
                prompt.alignment = TextAlignmentOptions.Center;
                prompt.fontSize = 2.5f;
                prompt.rectTransform.sizeDelta = new Vector2(6, 0.4f);
                prompted = null;
            }
            if (prompt.spriteAsset == null)
                foreach (var viewer in Resources.FindObjectsOfTypeAll<NSP.PCPlayingKeyViewer>())
                {
                    if (viewer == null) continue;
                    var labels = Controls.Labels(viewer);
                    if (labels.Count == 0 || labels[0].spriteAsset == null) continue;
                    prompt.spriteAsset = labels[0].spriteAsset;
                    prompted = null;
                    break;
                }
            prompt.gameObject.SetActive(true);
            var icon = InputManager.Instance != null
                ? NSP.PCPlayingKeyViewer.BuildActionKeyText(key, InputManager.Instance.InputType) : "";
            var words = icon + " " + Loc.T(shared ? Phrase.SoloTimes : Phrase.CoopTimes);
            if (words != prompted)
            {
                prompted = words;
                Window.LoadFontsFor(words);
                prompt.text = words;
            }
            prompt.transform.position = Over(flag);
            var mesh = prompt.GetComponent<MeshRenderer>();
            mesh.sortingLayerID = player.sr.sortingLayerID;
            mesh.sortingOrder = 30000;
            foreach (var part in prompt.GetComponentsInChildren<MeshRenderer>())
            {
                part.sortingLayerID = mesh.sortingLayerID;
                part.sortingOrder = mesh.sortingOrder;
            }
        }

        static Vector3 Over(Flag flag)
        {
            var at = flag.transform.position;
            float top = float.MinValue;
            foreach (var sprite in flag.GetComponentsInChildren<SpriteRenderer>())
            {
                var bounds = sprite.bounds;
                if (bounds.max.y <= top) continue;
                top = bounds.max.y;
                at.x = bounds.center.x;
            }
            at.y = (top > float.MinValue ? top : at.y) + 0.3f;
            var camera = Camera.main;
            if (camera != null) at.y = Mathf.Min(at.y, camera.transform.position.y + camera.orthographicSize - 0.3f);
            return at;
        }

        [HarmonyPatch(typeof(NSP.PlayerInteractor), "InteractActive")]
        [HarmonyPrefix]
        static bool Interacting() => focus == null || Controls.Interact == null || !Controls.Interact.WasPressedThisFrame();

        static void Tuck(Flag flag)
        {
            SpriteRenderer top = null;
            foreach (var sprite in flag.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (top == null) { top = sprite; continue; }
                int higher = SortingLayer.GetLayerValueFromID(sprite.sortingLayerID) - SortingLayer.GetLayerValueFromID(top.sortingLayerID);
                if (higher > 0 || (higher == 0 && sprite.sortingOrder > top.sortingOrder)) top = sprite;
            }
            if (top == null) return;
            var player = PlayerMovement.Instance;
            var body = player != null ? player.sr : null;
            int order = top.sortingOrder + 1;
            bool tight = body != null && body.sortingLayerID == top.sortingLayerID && order >= body.sortingOrder - 20 - Link.MaxPlayers;
            if (tight) order = top.sortingOrder;

            foreach (var renderer in flag.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.TryCast<SpriteRenderer>() != null) continue;
                renderer.sortingLayerID = top.sortingLayerID;
                renderer.sortingOrder = order;
                if (!tight) continue;
                var p = renderer.transform.position;
                renderer.transform.position = new Vector3(p.x, p.y, top.transform.position.z - 0.01f);
            }
            foreach (var part in flag.GetComponentsInChildren<CanvasRenderer>(true))
                if (part.GetComponent<Canvas>() == null && part.GetComponentInParent<Canvas>() != null)
                    part.gameObject.AddComponent<Canvas>();
            foreach (var canvas in flag.GetComponentsInChildren<Canvas>(true))
            {
                canvas.overrideSorting = true;
                canvas.sortingLayerID = top.sortingLayerID;
                canvas.sortingOrder = order;
            }
        }

        static void Paint(Flag flag, bool shared)
        {
            foreach (var renderer in flag.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite == null) continue;
                if (!shared) { renderer.SetPropertyBlock(null); continue; }
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetTexture("_MainTex", Blue(renderer.sprite.texture));
                renderer.SetPropertyBlock(block);
            }
        }

        static Texture2D Blue(Texture2D source)
        {
            if (painted.TryGetValue(source.GetInstanceID(), out var done) && done != null) return done;
            var buffer = RenderTexture.GetTemporary(source.width, source.height, 0);
            var before = RenderTexture.active;
            Graphics.Blit(source, buffer);
            RenderTexture.active = buffer;
            var picture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(buffer);
            var pixels = picture.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                if (c.r > c.g * 2) pixels[i] = new Color32(c.g, (byte)Math.Min(255, c.g + c.b / 3), c.r, c.a);
            }
            picture.SetPixels32(pixels);
            picture.Apply();
            picture.filterMode = source.filterMode;
            picture.wrapMode = source.wrapMode;
            picture.hideFlags = HideFlags.HideAndDontSave;
            painted[source.GetInstanceID()] = picture;
            return picture;
        }
    }
}
