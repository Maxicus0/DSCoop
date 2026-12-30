using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CoopTool
{
    static class Contribution
    {
        class Panel
        {
            public GameObject Tab, Copy;
            public TMP_Text Label;
            public int? Boss;
            public int Shown = -1;
            public bool Failed;
        }

        static readonly DamageShare share = new();
        static readonly Dictionary<int, Panel> panels = new();
        static Sprite pie;

        internal static void Mine(Monster monster, int hp) => Add(monster, hp, 0);
        internal static void Theirs(Monster monster, int hp) => Add(monster, 0, hp);
        internal static void Forget() => share.Clear();

        static void Add(Monster monster, int mine, int theirs)
        {
            if (monster.TryCast<BossMonster>() != null) share.Add(monster.GetInstanceID(), mine, theirs);
        }

        static Panel Of(UIBossHealthPoint bar)
        {
            int id = bar.GetInstanceID();
            if (!panels.TryGetValue(id, out var panel)) panels[id] = panel = new Panel();
            return panel;
        }

        [HarmonyPatch(typeof(UIBossHealthPoint), "Set")]
        [HarmonyPostfix]
        static void Bound(UIBossHealthPoint __instance, IUIHealthBar __0)
        {
            var boss = __0?.TryCast<BossMonster>();
            Of(__instance).Boss = boss != null ? boss.GetInstanceID() : (int?)null;
        }

        [HarmonyPatch(typeof(UIBossHealthPoint), "LateUpdate")]
        [HarmonyPostfix]
        static void Draw(UIBossHealthPoint __instance)
        {
            var panel = Of(__instance);
            if (panel.Failed) return;
            try
            {
                bool wanted = Rush.Together && Pause.Connected;
                if (panel.Copy == null)
                {
                    if (!wanted) return;
                    Build(__instance, panel);
                    if (panel.Copy == null) return;
                }
                bool show = wanted && panel.Tab != null && panel.Tab.activeSelf;
                if (panel.Copy.activeSelf != show) panel.Copy.SetActive(show);
                if (!show) return;
                int percent = share.Percent(panel.Boss);
                if (percent == panel.Shown) return;
                panel.Shown = percent;
                panel.Label.text = $"<color=#ffd94d>{percent}%</color>";
            }
            catch (Exception e)
            {
                panel.Failed = true;
                Plugin.Logger.LogWarning("Contribution tab: " + e);
            }
        }

        static void Build(UIBossHealthPoint bar, Panel panel)
        {
            TMP_Text label = null;
            foreach (var text in bar.GetComponentsInChildren<TMP_Text>(true))
                if (text.text != null && text.text.EndsWith("%</color>")) { label = text; break; }
            if (label == null) return;

            RectTransform widest = null;
            foreach (var image in bar.GetComponentsInChildren<Image>(true))
                if (widest == null || Width(image.rectTransform) > Width(widest)) widest = image.rectTransform;
            if (widest == null || Width(widest) <= 0) return;

            var tab = label.transform;
            while (tab.parent != null && tab.parent != bar.transform && !widest.IsChildOf(tab.parent))
            {
                var above = tab.parent.TryCast<RectTransform>();
                if (above == null || Width(above) > 0.4f * Width(widest)) break;
                tab = above;
            }
            if (tab == label.transform)
            {
                panel.Failed = true;
                Plugin.Logger.LogWarning("Contribution tab: no tab found around the percent.");
                return;
            }

            var copy = Object.Instantiate(tab.gameObject, tab.parent);
            copy.name = "CoopContribution";
            var rect = copy.transform;
            float middle = tab.parent.InverseTransformPoint(widest.TransformPoint(widest.rect.center)).x;
            var at = rect.localPosition;
            rect.localPosition = new Vector3(2 * middle - at.x, at.y, at.z);
            Flip(rect);
            var layout = copy.GetComponent<LayoutElement>() ?? copy.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            foreach (var text in copy.GetComponentsInChildren<TMP_Text>(true))
            {
                Unflip(text.rectTransform);
                if (text.text != null && text.text.EndsWith("%</color>")) panel.Label = text;
                try
                {
                    if (text.horizontalAlignment == HorizontalAlignmentOptions.Left) text.horizontalAlignment = HorizontalAlignmentOptions.Right;
                    else if (text.horizontalAlignment == HorizontalAlignmentOptions.Right) text.horizontalAlignment = HorizontalAlignmentOptions.Left;
                }
                catch (Exception e) { Plugin.Logger.LogWarning("Contribution tab, alignment: " + e.Message); }
            }
            ChangeIcon(copy);
            panel.Tab = tab.gameObject;
            panel.Copy = copy;
            panel.Shown = -1;
        }

        static void ChangeIcon(GameObject copy)
        {
            var images = copy.GetComponentsInChildren<Image>(false);
            float largest = 0;
            foreach (var image in images) largest = Mathf.Max(largest, Area(image.rectTransform));
            Image icon = null;
            foreach (var image in images)
            {
                var size = image.rectTransform.rect;
                if (image.sprite == null || size.height <= 0 || size.width / size.height < 0.6f || size.width / size.height > 1.6f) continue;
                float area = Area(image.rectTransform);
                if (area < 0.35f * largest && (icon == null || area > Area(icon.rectTransform))) icon = image;
            }
            if (icon == null)
            {
                Plugin.Logger.LogWarning("Contribution tab: no separate icon found, so it keeps the original picture.");
                return;
            }
            Unflip(icon.rectTransform);
            icon.sprite = Pie();
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.color = Color.white;
        }

        static void Flip(Transform what)
        {
            var scale = what.localScale;
            what.localScale = new Vector3(-scale.x, scale.y, scale.z);
        }

        static void Unflip(RectTransform what)
        {
            var before = what.TransformPoint(what.rect.center);
            Flip(what);
            what.position += before - what.TransformPoint(what.rect.center);
        }

        static float Width(RectTransform what) => Vector3.Distance(
            what.TransformPoint(new Vector3(what.rect.xMin, 0, 0)), what.TransformPoint(new Vector3(what.rect.xMax, 0, 0)));

        static float Area(RectTransform what) => what.rect.width * what.rect.height;

        static Sprite Pie()
        {
            if (pie != null) return pie;
            string[] rows =
            {
                "............",
                "...###.##...",
                "..####.###..",
                ".#####.####.",
                "######.#####",
                "######......",
                "############",
                "############",
                ".##########.",
                "..########..",
                "...######...",
                "............",
            };
            int size = rows.Length;
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            picture.filterMode = FilterMode.Point;
            picture.hideFlags = HideFlags.HideAndDontSave;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                    picture.SetPixel(x, y, rows[size - 1 - y][x] == '#' ? Color.white : new Color(0, 0, 0, 0));
            picture.Apply();
            pie = Sprite.Create(picture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
            pie.hideFlags = HideFlags.HideAndDontSave;
            return pie;
        }
    }
}
