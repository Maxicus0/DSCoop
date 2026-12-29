using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopTool
{
    static class SideLog
    {
        const int Most = 6;
        const float Width = 300, Edge = 12, Top = 34;

        static readonly List<(string Text, float Until)> lines = new();
        static GameObject root;
        static RectTransform panel;
        static TextMeshProUGUI body, title;

        internal static void Add(string words, float seconds)
        {
            if (string.IsNullOrWhiteSpace(words)) return;
            Window.LoadFontsFor(words);
            lines.Add((words.Trim(), Time.unscaledTime + Mathf.Max(seconds, 12)));
            if (lines.Count > Most) lines.RemoveAt(0);
            Draw();
        }

        internal static void Update()
        {
            if (lines.RemoveAll(l => Time.unscaledTime >= l.Until) > 0) Draw();
        }

        static void Draw()
        {
            if (lines.Count == 0)
            {
                if (root != null) root.SetActive(false);
                return;
            }
            Build();
            root.SetActive(true);
            var font = Window.GameFont();
            if (font != null) body.font = title.font = font;
            var text = "";
            foreach (var line in lines) text += (text.Length > 0 ? "\n" : "") + line.Text;
            body.text = text;
            float high = body.GetPreferredValues(text, Width - 2 * Edge, 0).y;
            panel.sizeDelta = new Vector2(Width, high + Top + Edge);
        }

        static void Build()
        {
            if (root != null) return;
            root = new GameObject("CoopMessages");
            Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29999;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;

            var holder = new GameObject("Panel");
            panel = holder.AddComponent<RectTransform>();
            panel.SetParent(root.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, 1);
            panel.anchoredPosition = new Vector2(-10, -190);
            var back = holder.AddComponent<Image>();
            back.sprite = Window.Frame();
            back.type = Image.Type.Sliced;
            back.raycastTarget = false;

            title = Label("Title", 18, new Color(1f, 0.85f, 0.3f));
            title.text = "CoopTool";
            title.rectTransform.offsetMin = new Vector2(Edge, 0);
            title.rectTransform.offsetMax = new Vector2(-Edge, -8);
            body = Label("Lines", 18, Color.white);
            body.rectTransform.offsetMin = new Vector2(Edge, Edge);
            body.rectTransform.offsetMax = new Vector2(-Edge, -Top);
        }

        static TextMeshProUGUI Label(string name, float size, Color color)
        {
            var holder = new GameObject(name);
            var rect = holder.AddComponent<RectTransform>();
            rect.SetParent(panel, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            var label = holder.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.enableWordWrapping = true;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }
    }
}
