using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopTool
{
    static class Prompt
    {
        const float Size = 22;

        static GameObject root;
        static readonly TextMeshProUGUI[] lines = new TextMeshProUGUI[3];
        static readonly Image[] pictures = new Image[2];
        static readonly HashSet<string> missing = new();
        static bool styled;

        internal static void Show(string question, params (string Key, string Word)[] answers)
        {
            try
            {
                Build();
                Style();
                Window.LoadFontsFor(question);
                root.SetActive(true);
                Place(0, question, new Vector2(0.5f, 0.5f), 0, 0.27f);
                for (int i = 0; i < 2; i++)
                {
                    if (i >= answers.Length) { lines[i + 1].gameObject.SetActive(false); continue; }
                    var (key, word) = answers[i];
                    Window.LoadFontsFor(word);
                    bool alone = answers.Length == 1;
                    var pivot = new Vector2(alone ? 0.5f : i == 0 ? 1 : 0, 0.5f);
                    // A key is a name such as "Y", a ready picture tag, or empty when nothing is bound.
                    bool tag = key.StartsWith("<");
                    var picture = tag || key.Length == 0 ? null : Picture(key);
                    var text = picture != null || key.Length == 0 ? word : tag ? $"{key} {word}" : $"[{key}] {word}";
                    Place(i + 1, text, pivot, alone ? 0 : i == 0 ? -20 : 20, 0.21f);
                    Beside(i, picture);
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Prompt: " + e.Message); }
        }

        internal static void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        // The game may use another font in another language.
        internal static void Restyle() => styled = false;

        static Sprite Picture(string key)
        {
            Sprite sprite = null;
            try { sprite = NSP.KeyboardIconProvider.GetSprite(NSP.KeyboardIconProvider.PathToIconKey("<Keyboard>/" + key.ToLowerInvariant())); }
            catch (Exception e) { if (missing.Add(key)) Plugin.Logger.LogWarning($"Prompt: picture of {key}: {e.Message}"); }
            if (sprite == null && missing.Add(key)) Plugin.Logger.LogWarning($"Prompt: the game has no picture of {key} yet");
            return sprite;
        }

        static void Beside(int at, Sprite sprite)
        {
            var image = pictures[at];
            image.gameObject.SetActive(sprite != null);
            var line = lines[at + 1];
            if (sprite == null) return;
            float height = Size * 1.3f, width = height * sprite.rect.width / sprite.rect.height;
            var rect = line.rectTransform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x + width + 6, rect.sizeDelta.y);
            line.alignment = TextAlignmentOptions.Right;
            image.sprite = sprite;
            var box = image.rectTransform;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 0.5f);
            box.anchoredPosition = new Vector2(0, 0);
            box.sizeDelta = new Vector2(width, height);
        }

        static void Build()
        {
            if (root != null) return;
            styled = false;
            root = new GameObject("CoopPrompt");
            UnityEngine.Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30001;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            var font = Window.GameFont();
            for (int i = 0; i < lines.Length; i++)
            {
                var child = new GameObject("Line" + i);
                child.AddComponent<RectTransform>().SetParent(root.transform, false);
                var line = lines[i] = child.AddComponent<TextMeshProUGUI>();
                if (font != null) line.font = font;
                line.fontSize = Size;
                line.color = Color.white;
                line.enableWordWrapping = false;
                line.richText = true;
                line.raycastTarget = false;
            }
            for (int i = 0; i < pictures.Length; i++)
            {
                var child = new GameObject("Key" + i);
                child.AddComponent<RectTransform>().SetParent(lines[i + 1].transform, false);
                pictures[i] = child.AddComponent<Image>();
                pictures[i].raycastTarget = false;
            }
        }

        static void Style()
        {
            if (styled) return;
            foreach (var viewer in Resources.FindObjectsOfTypeAll<NSP.PCPlayingKeyViewer>())
            {
                if (viewer == null) continue;
                var labels = Controls.Labels(viewer);
                if (labels.Count == 0) continue;
                foreach (var line in lines)
                {
                    line.font = labels[0].font;
                    line.fontSharedMaterial = labels[0].fontSharedMaterial;
                    line.spriteAsset = labels[0].spriteAsset;
                }
                styled = true;
                return;
            }
        }

        static void Place(int at, string words, Vector2 pivot, float x, float height)
        {
            var line = lines[at];
            line.gameObject.SetActive(true);
            var rect = line.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, height);
            rect.pivot = pivot;
            rect.anchoredPosition = new Vector2(x, 0);
            line.alignment = pivot.x == 0 ? TextAlignmentOptions.Left : pivot.x == 1 ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
            line.text = words;
            rect.sizeDelta = new Vector2(line.preferredWidth, Size * 1.6f);
        }
    }
}
