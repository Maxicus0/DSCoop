using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using PracticeManager = NSP.PracticeManager;

namespace CoopTool
{
    static class Dummies
    {
        internal static Action<Spawned> Changed;
        static bool applying;

        static float since;
        static readonly Dictionary<byte, float> arrived = new();
        static readonly Vector2?[] placed = new Vector2?[3];

        internal static float Stay => since == 0 ? 0 : Time.unscaledTime - since + 0.001f;

        internal static void Update(Link link)
        {
            var room = PracticeManager.Instance;
            if (room == null) { since = 0; arrived.Clear(); placed[1] = placed[2] = null; return; }
            if (since == 0) since = Time.unscaledTime;
            if (link == null) { arrived.Clear(); return; }

            var scene = SceneManager.GetActiveScene().name;
            bool send = false, first = true;
            foreach (var id in link.Players)
            {
                if (!link.TryState(id, out var state) || state.Scene != scene || state.Training <= 0) { arrived.Remove(id); continue; }
                if (state.Training > Stay || (state.Training == Stay && id < link.Me)) first = false;
                if (!arrived.TryGetValue(id, out var due)) arrived[id] = Time.unscaledTime + 1.5f;
                else if (due > 0 && Time.unscaledTime >= due) { arrived[id] = -1; send = true; }
            }
            if (!send || !first) return;
            SendAll(room, scene, 1, room.scarecrow1Count);
            SendAll(room, scene, 2, room.scarecrow2Count);
        }

        static void SendAll(PracticeManager room, string scene, int kind, int count)
        {
            var player = PlayerMovement.Instance;
            if (Changed == null || player == null) return;
            var at = placed[kind] ?? (Vector2)player.transform.position;
            if (placed[kind] != null && count > 0) Changed(new Spawned { Scene = scene, Kind = kind, Count = 0, X = at.x, Y = at.y });
            Changed(new Spawned { Scene = scene, Kind = kind, Count = count, X = at.x, Y = at.y });
        }

        [HarmonyPatch(typeof(PracticeManager), "SetScarecrow1Count")]
        [HarmonyPostfix]
        static void First(PracticeManager __instance) => Report(1, __instance.scarecrow1Count);

        [HarmonyPatch(typeof(PracticeManager), "SetScarecrow2Count")]
        [HarmonyPostfix]
        static void Second(PracticeManager __instance) => Report(2, __instance.scarecrow2Count);

        static void Report(int kind, int count)
        {
            var player = PlayerMovement.Instance;
            if (applying || Changed == null || player == null) return;
            var at = player.transform.position;
            placed[kind] = (Vector2)at;
            Changed(new Spawned { Scene = SceneManager.GetActiveScene().name, Kind = kind, Count = count, X = at.x, Y = at.y });
        }

        internal static void Apply(Spawned change)
        {
            var room = PracticeManager.Instance;
            if (room == null || change.Scene != SceneManager.GetActiveScene().name) return;
            if (change.Count > 0 && change.Kind is 1 or 2) placed[change.Kind] = new Vector2(change.X, change.Y);
            int mine = change.Kind == 1 ? room.scarecrow1Count : room.scarecrow2Count;
            applying = true;
            try
            {
                if (change.Count < mine) Set(room, change.Kind, change.Count - mine);
                for (; mine < change.Count; mine++)
                {
                    var before = Standing();
                    Set(room, change.Kind, 1);
                    foreach (var monster in Resources.FindObjectsOfTypeAll<Monster>())
                        if (monster != null && monster.gameObject.activeInHierarchy && !before.Contains(monster.GetInstanceID()))
                        {
                            var p = monster.transform.position;
                            monster.transform.position = new Vector3(change.X, change.Y, p.z);
                        }
                }
            }
            finally { applying = false; }
        }

        static void Set(PracticeManager room, int kind, int amount)
        {
            if (kind == 1) room.SetScarecrow1Count(amount);
            else room.SetScarecrow2Count(amount);
        }

        static HashSet<int> Standing()
        {
            var ids = new HashSet<int>();
            foreach (var monster in Resources.FindObjectsOfTypeAll<Monster>())
                if (monster != null && monster.gameObject.activeInHierarchy) ids.Add(monster.GetInstanceID());
            return ids;
        }
    }
}
