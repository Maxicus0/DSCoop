using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class Status
    {
        const float Every = 0.2f;

        sealed class View
        {
            public Monster Monster;
            public readonly List<GameObject> Parts = new();
            public readonly HashSet<int> Forced = new();
            public readonly List<GameObject> Woken = new();
            public readonly Dictionary<int, bool> Masked = new();
            public SpriteMask Mask;
        }

        static readonly Dictionary<IntPtr, View> views = new();
        static readonly Dictionary<byte, (Ails Ails, float At)> theirs = new();
        static float nextSend;
        static PropertyInfo box, holder;
        static PropertyInfo[] fields;
        static bool missing;

        static PropertyInfo[] Own(Type type) => type.GetProperties(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        static void Add(View view, object value)
        {
            var part = value as GameObject;
            if (part == null && value is Component component && component != null) part = component.gameObject;
            if (part != null && view.Monster.transform.IsChildOf(part.transform)) part = null;
            view.Parts.Add(part);
        }

        static View Look(Monster monster)
        {
            if (views.TryGetValue(monster.Pointer, out var view) && view.Monster != null && view.Parts.Count > 0) return view;
            box ??= Own(typeof(Monster)).FirstOrDefault(p => p.PropertyType == typeof(Effector));
            holder ??= Own(typeof(Effector)).FirstOrDefault(p => p.PropertyType == typeof(StatusEffects));
            if (box == null || holder == null)
            {
                if (!missing) Plugin.Logger.LogWarning("Status effects: the monster's effect display was not found");
                missing = true;
                return null;
            }
            var shownIn = (Effector)box.GetValue(monster);
            if (shownIn == null) return null;
            var effects = (StatusEffects)holder.GetValue(shownIn);
            if (effects == null) return null;

            fields ??= Own(typeof(StatusEffects)).Where(p =>
                    p.PropertyType == typeof(GameObject) || p.PropertyType == typeof(Animator) ||
                    p.PropertyType == typeof(SpriteRenderer) || typeof(TMP_Text).IsAssignableFrom(p.PropertyType) ||
                    p.PropertyType == typeof(Il2CppSystem.Collections.Generic.List<GameObject>))
                .OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
            view = new View { Monster = monster };
            foreach (var field in fields)
            {
                var value = field.GetValue(effects);
                if (value is Il2CppSystem.Collections.Generic.List<GameObject> list)
                    for (int i = 0; i < list.Count; i++) Add(view, list[i]);
                else Add(view, value);
            }
            views[monster.Pointer] = view;
            return view;
        }

        internal static void Update(Link link)
        {
            try
            {
                Show();
                if (Time.unscaledTime < nextSend) return;
                nextSend = Time.unscaledTime + Every;
                Tell(link);
            }
            catch (Exception e)
            {
                nextSend = Time.unscaledTime + 5;
                Plugin.Logger.LogWarning("Status effects: " + e.Message);
            }
        }

        static void Tell(Link link)
        {
            var list = new List<Ail>();
            foreach (var monster in Monsters.All())
            {
                if (list.Count >= Link.MostMobs) break;
                if (monster == null || !monster.gameObject.activeInHierarchy || monster.currentHp <= 0) continue;
                int id = Mobs.IdOf(monster);
                if (id == 0) continue;
                var view = Look(monster);
                if (view == null) continue;
                var shown = new List<byte>();
                var texts = new List<(byte, string)>();
                for (int i = 0; i < view.Parts.Count && i < 255; i++)
                {
                    var part = view.Parts[i];
                    if (part == null || !part.activeSelf || view.Forced.Contains(i)) continue;
                    shown.Add((byte)i);
                    var label = part.GetComponent<TMP_Text>();
                    if (label != null && !string.IsNullOrEmpty(label.text)) texts.Add(((byte)i, label.text));
                }
                if (shown.Count > 0) list.Add(new Ail { Id = id, Shown = shown.ToArray(), Texts = texts.ToArray() });
            }
            link.Send(new Ails { Scene = SceneManager.GetActiveScene().name, List = list.ToArray() });
        }

        static bool Masked(GameObject part)
        {
            foreach (var renderer in part.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.maskInteraction == SpriteMaskInteraction.VisibleInsideMask) return true;
            return false;
        }

        static void Cut(View view)
        {
            bool theirsNeed = false, ownNeed = false;
            for (int i = 0; i < view.Parts.Count; i++)
            {
                var part = view.Parts[i];
                if (part == null || !part.activeSelf) continue;
                if (!view.Masked.TryGetValue(i, out var masked)) view.Masked[i] = masked = Masked(part);
                if (!masked) continue;
                if (view.Forced.Contains(i)) theirsNeed = true;
                else ownNeed = true;
            }
            if (theirsNeed)
            {
                var setter = view.Monster.GetComponentInChildren<SpriteMaskSetter>(true);
                var mask = setter != null ? setter.SM : null;
                if (mask == null || mask.enabled) return;
                mask.enabled = true;
                view.Mask = mask;
            }
            else if (view.Mask != null)
            {
                if (!ownNeed) view.Mask.enabled = false;
                view.Mask = null;
            }
        }

        static void Sleep(View view)
        {
            foreach (var parent in view.Woken)
                if (parent != null) parent.SetActive(false);
            view.Woken.Clear();
        }

        internal static void Arrived(Ails ails)
        {
            theirs[ails.From] = (ails, Time.unscaledTime);
        }

        static bool Forcing()
        {
            foreach (var view in views.Values)
                if (view.Forced.Count > 0) return true;
            return false;
        }

        static void Show()
        {
            if (theirs.Count == 0 && !Forcing()) return;
            var wanted = new Dictionary<IntPtr, (HashSet<byte> Shown, List<(byte At, string Text)> Texts)>();
            foreach (var (ails, at) in theirs.Values)
            {
                if (Time.unscaledTime - at >= 1 || ails.Scene != SceneManager.GetActiveScene().name) continue;
                foreach (var ail in ails.List)
                {
                    var monster = Mobs.Find(ail.Id);
                    if (monster == null || !monster.gameObject.activeInHierarchy || Look(monster) == null) continue;
                    if (!wanted.TryGetValue(monster.Pointer, out var sum)) wanted[monster.Pointer] = sum = (new(), new());
                    sum.Shown.UnionWith(ail.Shown);
                    sum.Texts.AddRange(ail.Texts);
                }
            }
            foreach (var pair in views)
            {
                var view = pair.Value;
                if (view.Monster == null) continue;
                bool any = wanted.TryGetValue(pair.Key, out var ail);
                if (!any && view.Forced.Count == 0) continue;
                var on = new HashSet<int>();
                if (any) foreach (var number in ail.Shown) on.Add(number);
                for (int i = 0; i < view.Parts.Count; i++)
                {
                    var part = view.Parts[i];
                    if (part == null) continue;
                    if (on.Contains(i))
                    {
                        if (!part.activeSelf) { part.SetActive(true); view.Forced.Add(i); }
                    }
                    else if (view.Forced.Remove(i)) part.SetActive(false);
                }
                if (view.Forced.Count > 0)
                    foreach (int i in view.Forced)
                    {
                        if (view.Parts[i] == null) continue;
                        for (var t = view.Parts[i].transform.parent; t != null && t != view.Monster.transform; t = t.parent)
                            if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); view.Woken.Add(t.gameObject); }
                    }
                else Sleep(view);
                Cut(view);
                if (!any) continue;
                foreach (var (at, text) in ail.Texts)
                {
                    if (!view.Forced.Contains(at)) continue;
                    var label = view.Parts[at] != null ? view.Parts[at].GetComponent<TMP_Text>() : null;
                    if (label != null) label.text = text;
                }
            }
        }

        internal static void Left(byte id) => theirs.Remove(id);

        internal static void Clear()
        {
            foreach (var view in views.Values)
                foreach (int i in view.Forced)
                    if (view.Monster != null && view.Parts[i] != null) view.Parts[i].SetActive(false);
            foreach (var view in views.Values)
            {
                Sleep(view);
                if (view.Monster == null) continue;
                view.Forced.Clear();
                Cut(view);
            }
            views.Clear();
            theirs.Clear();
        }
    }
}
