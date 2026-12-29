using System.Collections.Generic;
using UnityEngine;

namespace CoopTool
{
    static class Monsters
    {
        static List<Monster> found = new();
        static float next;

        static readonly Dictionary<int, string> names = new();
        static readonly Dictionary<int, bool> bosses = new();

        internal static string Name(Monster monster)
        {
            int id = monster.GetInstanceID();
            if (!names.TryGetValue(id, out var name)) names[id] = name = monster.name;
            return name;
        }

        internal static bool IsBoss(Monster monster)
        {
            int id = monster.GetInstanceID();
            if (!bosses.TryGetValue(id, out var boss)) bosses[id] = boss = monster.TryCast<BossMonster>() != null;
            return boss;
        }

        internal static List<Monster> All()
        {
            if (Time.unscaledTime < next) return found;
            next = Time.unscaledTime + 0.5f;
            found = new List<Monster>();
            names.Clear();
            foreach (var monster in Resources.FindObjectsOfTypeAll<Monster>())
                if (monster != null && monster.gameObject.scene.IsValid()) found.Add(monster);
            return found;
        }

        internal static void Forget()
        {
            found = new List<Monster>();
            next = 0;
            names.Clear();
            bosses.Clear();
        }
    }
}
