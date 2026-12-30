using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CoopTool
{
    sealed class Looks
    {
        readonly List<Transform> roots = new();
        readonly List<SpriteRenderer> mine = new();
        readonly List<SpriteRenderer> effects = new();
        readonly List<Transform> pools = new();
        static readonly List<Transform> bursts = new();
        float nextScan;
        readonly List<Transform> systemPools = new(), playerPools = new();
        float nextPools;
        int poolScene;
        readonly HashSet<IntPtr> seen = new();
        readonly List<Part> parts = new();

        void FindPools()
        {
            int here = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (here == poolScene && Time.unscaledTime < nextPools && playerPools.Count > 0 &&
                !systemPools.Exists(t => t == null) && !playerPools.Exists(t => t == null)) return;
            poolScene = here;
            nextPools = Time.unscaledTime + 3;
            systemPools.Clear();
            playerPools.Clear();
            foreach (var pool in Resources.FindObjectsOfTypeAll<SystemObjectPoolManager>())
                if (pool != null && pool.gameObject.scene.IsValid()) systemPools.Add(pool.transform);
            foreach (var pool in Resources.FindObjectsOfTypeAll<PlayerObjectPoolManager>())
                if (pool != null && pool.gameObject.scene.IsValid()) playerPools.Add(pool.transform);
        }

        [HarmonyPatch(typeof(SystemObjectPoolManager), "MakeElementalHitEffect")]
        [HarmonyPostfix]
        static void Burst(GameObject __result)
        {
            if (__result == null) return;
            bursts.RemoveAll(t => t == null);
            var made = __result.transform;
            if (!bursts.Exists(t => t.Pointer == made.Pointer)) bursts.Add(made);
        }

        void Scan(SpriteRenderer body)
        {
            roots.Clear();
            mine.Clear();
            effects.Clear();
            pools.Clear();
            FindPools();
            if (!Rush.Together) pools.AddRange(systemPools);
            pools.AddRange(playerPools);
            if (Rush.Together)
                foreach (var burst in bursts)
                    if (burst != null) pools.Add(burst);
            var player = PlayerMovement.Instance;
            if (player != null) roots.Add(player.transform);
            foreach (var weapon in Resources.FindObjectsOfTypeAll<PlayerWeaponScript>())
                if (weapon != null && weapon.gameObject.activeInHierarchy) roots.Add(weapon.transform);
            foreach (var pet in Resources.FindObjectsOfTypeAll<PlayerPet>())
                if (pet != null && pet.gameObject.activeInHierarchy) roots.Add(pet.transform);

            mine.Add(body);
            seen.Clear();
            seen.Add(body.Pointer);
            foreach (var root in roots) Collect(root, mine, seen, false);
            foreach (var pool in pools) Collect(pool, effects, seen, true);
        }

        static void Collect(Transform at, List<SpriteRenderer> into, HashSet<IntPtr> seen, bool skipMonsters)
        {
            if (at == null || (skipMonsters && at.GetComponent<Monster>() != null)) return;
            var renderer = at.GetComponent<SpriteRenderer>();
            if (renderer != null && seen.Add(renderer.Pointer)) into.Add(renderer);
            for (int i = 0; i < at.childCount; i++) Collect(at.GetChild(i), into, seen, skipMonsters);
        }

        public int Lowest(SpriteRenderer body)
        {
            int lowest = body.sortingOrder;
            foreach (var r in mine)
                if (Visible(r) && r.sortingLayerID == body.sortingLayerID && r.sortingOrder >= body.sortingOrder - 20)
                    lowest = Math.Min(lowest, r.sortingOrder);
            return lowest;
        }

        static bool Under(SpriteRenderer renderer, List<Transform> roots)
        {
            foreach (var root in roots)
                if (root != null && renderer.transform.IsChildOf(root)) return true;
            return false;
        }

        static bool Visible(SpriteRenderer r) =>
            r != null && r.enabled && r.gameObject.activeInHierarchy && r.sprite != null && r.color.a > 0.01f;

        public Part[] Parts(SpriteRenderer body, Frames frames)
        {
            if (Time.unscaledTime >= nextScan || mine.Count == 0 || mine[0] == null || mine[0].Pointer != body.Pointer)
            {
                nextScan = Time.unscaledTime + 0.5f;
                Scan(body);
            }
            var origin = body.transform.position;
            parts.Clear();
            frames.NewSnapshot();
            try
            {
                Add(parts, mine, origin, body, frames);
                Add(parts, effects, origin, body, frames);
            }
            finally { frames.EndSnapshot(); }
            return parts.ToArray();
        }

        static void Add(List<Part> parts, List<SpriteRenderer> from, Vector3 origin, SpriteRenderer body, Frames frames)
        {
            foreach (var r in from)
            {
                if (parts.Count >= Link.MostParts) break;
                if (!Visible(r)) continue;
                var t = r.transform;
                var at = t.position;
                var scale = t.lossyScale;
                var color = r.color;
                if (r != body && body.sprite != null && r.sharedMaterial != body.sharedMaterial &&
                    r.sprite.texture == body.sprite.texture)
                    color.a *= 0.3f;
                parts.Add(new Part
                {
                    Key = r.GetInstanceID(),
                    Frame = frames.Of(r.sprite),
                    X = at.x - origin.x, Y = at.y - origin.y,
                    ScaleX = scale.x, ScaleY = scale.y, Angle = t.eulerAngles.z,
                    FlipX = r.flipX, FlipY = r.flipY,
                    Group = r.gameObject.layer, Layer = r.sortingLayerID, Order = r.sortingOrder - body.sortingOrder,
                    R = color.r, G = color.g, B = color.b, A = color.a
                });
            }
        }

        public void List()
        {
            var player = PlayerMovement.Instance;
            if (player == null || player.sr == null) return;
            Scan(player.sr);
            var origin = player.transform.position;
            Plugin.Logger.LogInfo("--- sprites near the player");
            foreach (var r in Resources.FindObjectsOfTypeAll<SpriteRenderer>())
            {
                if (!Visible(r) || !r.gameObject.scene.IsValid()) continue;
                if (Vector2.Distance(r.transform.position, origin) > 4) continue;
                var path = r.name;
                for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                Plugin.Logger.LogInfo((Under(r, roots) || Under(r, pools) ? "sent     " : "NOT sent ") + path + "  [" + r.sprite.name + "]");
            }
        }
    }
}
