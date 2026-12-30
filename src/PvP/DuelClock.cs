using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopTool
{
    static class DuelClock
    {
        static GameObject root;
        static TextMeshProUGUI label;
        static readonly TextMeshProUGUI[] edges = new TextMeshProUGUI[8];
        const float Edge = 2.5f;
        static int drawn = -1;
        static bool styled;

        internal static void Show(int seconds)
        {
            if (root == null) Build();
            root.SetActive(true);
            if (seconds == drawn) return;
            drawn = seconds;
            Style();
            label.text = $"{seconds / 60}:{seconds % 60:00}";
            foreach (var edge in edges) edge.text = label.text;
            label.color = seconds <= 10 ? new Color(1f, 0.35f, 0.3f) : Color.white;
        }

        static void Style()
        {
            if (styled) return;
            foreach (var viewer in Resources.FindObjectsOfTypeAll<NSP.PCPlayingKeyViewer>())
            {
                if (viewer == null) continue;
                var labels = Controls.Labels(viewer);
                if (labels.Count == 0) continue;
                foreach (var text in edges) Copy(labels[0], text);
                Copy(labels[0], label);
                styled = true;
                return;
            }
        }

        static void Copy(TMP_Text from, TMP_Text to)
        {
            to.font = from.font;
            to.fontSharedMaterial = from.fontSharedMaterial;
            to.fontStyle = from.fontStyle;
        }

        internal static void Hide()
        {
            if (root != null) root.SetActive(false);
            drawn = -1;
        }

        static void Build()
        {
            styled = false;
            root = new GameObject("CoopDuelClock");
            Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29998;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;

            for (int i = 0; i < edges.Length; i++)
            {
                float angle = i * Mathf.PI / 4;
                edges[i] = Make("Edge" + i, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Edge);
                edges[i].color = Color.black;
            }
            label = Make("Time", Vector2.zero);
        }

        static TextMeshProUGUI Make(string name, Vector2 offset)
        {
            var holder = new GameObject(name);
            var rect = holder.AddComponent<RectTransform>();
            rect.SetParent(root.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, -16) + offset;
            rect.sizeDelta = new Vector2(200, 44);
            var text = holder.AddComponent<TextMeshProUGUI>();
            text.fontSize = 34;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }
    }
}
