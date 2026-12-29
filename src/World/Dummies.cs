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
            Changed(new Spawned { Scene = SceneManager.GetActiveScene().name, Kind = kind, Count = count, X = at.x, Y = at.y });
        }

        internal static void Apply(Spawned change)
        {
            var room = PracticeManager.Instance;
            if (room == null || change.Scene != SceneManager.GetActiveScene().name) return;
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
