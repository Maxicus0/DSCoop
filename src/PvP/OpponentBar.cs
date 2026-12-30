using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopTool
{
    static class OpponentBar
    {
        const float Scale = 0.8f, Gap = 4;

        static RectTransform holder;
        static readonly List<PlayerHPIcon>[] icons = { new(), new(), new() };
        static byte[] drawn;
        static Icon dash, skill;
        static int widest, lines;
        static float step;

        internal static void Show(byte[] health)
        {
            if (health == null || health.Length == 0 || !Health.Anchor(out var template, out var pack, out var corner, out var spacing))
            {
                Hide();
                return;
            }
            step = spacing;
            if (holder == null)
            {
                foreach (var made2 in icons) made2.Clear();
                drawn = null;
                var made = new GameObject("CoopTool opponent hearts");
                holder = made.AddComponent<RectTransform>();
                holder.SetParent(pack, false);
                holder.sizeDelta = Vector2.zero;
                holder.pivot = new Vector2(0, 1);
                holder.localScale = new Vector3(Scale, Scale, 1);
            }
            holder.gameObject.SetActive(true);
            holder.position = corner;
            holder.localPosition += new Vector3(0, -Gap, 0);
            if (drawn != null && drawn.AsSpan().SequenceEqual(health)) return;
            drawn = (byte[])health.Clone();

            int line = 0, at = 0, row = 0;
            var used = new int[icons.Length];
            widest = 0;
            while (at < health.Length)
            {
                int count = health[at++], across = 0;
                int kind = Math.Min(row++, icons.Length - 1);
                var own = Health.Template(kind);
                for (int i = 0; i < count && at < health.Length; i++, at++)
                {
                    if (health[at] == byte.MaxValue) continue;
                    if (across == 10) { across = 0; line++; }
                    if (used[kind] == icons[kind].Count) icons[kind].Add(Copy(template, kind == 0 ? null : own));
                    var icon = icons[kind][used[kind]++];
                    icon.gameObject.SetActive(true);
                    icon.Set((HPType)health[at]);
                    var rect = icon.GetComponent<RectTransform>();
                    rect.anchoredPosition = new Vector2((across + 0.5f) * step, -(line + 0.5f) * step);
                    across++;
                    widest = Mathf.Max(widest, across);
                }
                if (across > 0) line++;
            }
            lines = line;
            for (int kind = 0; kind < icons.Length; kind++)
                for (int i = used[kind]; i < icons[kind].Count; i++) icons[kind][i].gameObject.SetActive(false);
        }

        internal static void Cooldowns(Gauge dashState, Gauge skillState, Sprite skillPicture)
        {
            if (holder == null || !holder.gameObject.activeSelf) return;
            float x = widest * step + 60;
            if (dash == null || !dash.Alive)
            {
                var source = UnityEngine.Object.FindObjectOfType<CoolTimeDisplayDash>();
                if (source != null) dash = new Icon(source, null);
            }
            if (skillPicture != null && (skill == null || !skill.Alive || skill.Picture != skillPicture))
            {
                var source = UnityEngine.Object.FindObjectOfType<CoolTimeDisplayWeaponSkill>();
                if (source != null)
                {
                    skill?.Remove();
                    skill = new Icon(source, skillPicture);
                }
            }
            if (skillPicture == null) { skill?.Remove(); skill = null; }
            dash?.Set(x, dashState);
            skill?.Set(x + dash?.Width + 12 ?? x, skillState);
            float tall = Mathf.Max(lines * step, Mathf.Max(dash?.Height ?? 0, skill?.Height ?? 0));
            CharacterPanels.Below(holder, holder.TransformPoint(new Vector3(0, -tall, 0)).y,
                holder.TransformVector(new Vector3(0, Gap, 0)).y, holder.TransformVector(new Vector3(step, 0, 0)).x);
        }

        internal static Image Filled(GameObject indicator)
        {
            foreach (var picture in indicator.GetComponentsInChildren<Image>(true))
                if (picture.type == Image.Type.Filled && picture.gameObject.activeSelf) return picture;
            return null;
        }

        sealed class Icon
        {
            readonly RectTransform rect;
            readonly TMP_Text count;
            readonly Image fill;

            internal readonly Sprite Picture;
            internal bool Alive => rect != null;
            internal float Width => rect.rect.width;
            internal float Height => rect.rect.height;

            internal Icon(MonoBehaviour source, Sprite picture)
            {
                Picture = picture;
                var copy = UnityEngine.Object.Instantiate(source.gameObject, holder);
                var script = copy.GetComponent(source.GetIl2CppType());
                if (script != null)
                {
                    if (picture != null) script.TryCast<CoolTimeDisplayWeaponSkill>()?.SetIcon(picture);
                    UnityEngine.Object.DestroyImmediate(script);
                }
                Strip(copy, picture);
                rect = copy.GetComponent<RectTransform>();
                var size = source.GetComponent<RectTransform>().rect.size;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = size;
                rect.localScale = Vector3.one;
                copy.SetActive(true);
                foreach (var image in copy.GetComponentsInChildren<Image>(true))
                {
                    image.raycastTarget = false;
                    if (image.type == Image.Type.Filled) image.fillAmount = 0;
                }
                fill = Filled(copy);
                foreach (var text in copy.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (count == null) count = text;
                    text.gameObject.SetActive(false);
                }
            }

            static void Strip(GameObject copy, Sprite picture)
            {
                foreach (var added in copy.GetComponentsInChildren<NSP.UIElement>(true))
                {
                    if (added == null || added.gameObject == copy) continue;
                    bool needed = added.GetComponentInChildren<TMP_Text>(true) != null;
                    foreach (var image in added.GetComponentsInChildren<Image>(true))
                        needed |= image.type == Image.Type.Filled || (picture != null && image.sprite == picture);
                    if (needed) continue;
                    UnityEngine.Object.DestroyImmediate(added.gameObject);
                }
            }

            internal void Set(float x, Gauge gauge)
            {
                rect.anchoredPosition = new Vector2(x, 0);
                if (count != null)
                {
                    count.gameObject.SetActive(gauge.Count != 0);
                    if (gauge.Count != 0) count.text = gauge.Text;
                }
                if (fill != null) fill.fillAmount = gauge.Amount;
            }

            internal void Remove()
            {
                if (rect != null) UnityEngine.Object.Destroy(rect.gameObject);
            }
        }

        static PlayerHPIcon Copy(PlayerHPIcon template, PlayerHPIcon look)
        {
            var copy = UnityEngine.Object.Instantiate(template.gameObject, holder);
            var rect = copy.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            if (look != null)
            {
                var from = look.GetComponentsInChildren<Image>(true);
                var to = copy.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < from.Length && i < to.Length; i++)
                {
                    var color = from[i].color;
                    color.a = to[i].color.a;
                    to[i].color = color;
                    to[i].material = from[i].material;
                }
            }
            return copy.GetComponent<PlayerHPIcon>();
        }

        internal static void Hide()
        {
            if (holder != null) holder.gameObject.SetActive(false);
            CharacterPanels.Restore();
        }
    }
}
