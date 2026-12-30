using System;
using System.Collections.Generic;
using I2.Loc;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using FontManager = NSP.DS.LanguageFontManager;

namespace CoopTool
{
    static class Window
    {
        static GameObject root;
        static TMP_InputField field;
        static RectTransform panel;
        static TextMeshProUGUI keys;
        static Sprite frame;
        static TextMeshProUGUI message;
        static readonly Image[] icons = new Image[2];
        static readonly TextMeshProUGUI[] words = new TextMeshProUGUI[2];

        internal static string Text => field != null ? field.text : "";

        internal static TMP_FontAsset GameFont()
        {
            foreach (var bubble in Resources.FindObjectsOfTypeAll<ChatBubble_UI>())
            {
                var text = bubble != null ? bubble.GetComponentInChildren<TMP_Text>(true) : null;
                if (text != null) return text.font;
            }
            return null;
        }

        internal static void LoadFontsFor(string words)
        {
            foreach (var letter in words ?? "")
                if (letter > 127) { LoadFonts(); return; }
        }

        internal static void LoadFonts()
        {
            try
            {
                var settings = FontManager.GetSettings();
                if (settings == null) return;
                foreach (Types.AppLanguage language in Enum.GetValues(typeof(Types.AppLanguage)))
                {
                    var reference = settings.GetEntry(language)?.PrimaryFont;
                    if (reference == null || string.IsNullOrEmpty(reference.AssetGUID)) continue;
                    FontManager.EnsureFontLoaded(reference.AssetGUID);
                    var font = FontManager.GetLoadedFont(reference);
                    var fallbacks = TMP_Settings.fallbackFontAssets;
                    if (font != null && fallbacks != null && !fallbacks.Contains(font)) fallbacks.Add(font);
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Fonts for other languages: " + e.Message); }
        }

        internal static void Type()
        {
            Build(true);
            field.gameObject.SetActive(true);
            keys.gameObject.SetActive(true);
            ShowKeys();
            message.gameObject.SetActive(false);
            field.text = "";
        }

        internal static void Show(string words)
        {
            LoadFontsFor(words);
            Build(false);
            field.gameObject.SetActive(false);
            keys.gameObject.SetActive(false);
            ShowIcons(false);
            message.gameObject.SetActive(true);
            message.richText = false;
            message.text = words;
        }

        internal static void Focus()
        {
            if (field == null || field.isFocused) return;
            field.ActivateInputField();
            field.MoveTextEnd(false);
        }

        internal static void Hide()
        {
            if (root == null) return;
            if (field != null) field.DeactivateInputField();
            root.SetActive(false);
        }

        static void Build(bool typing)
        {
            if (root != null) { root.SetActive(true); return; }

            TMP_Text sample = null;
            foreach (var bubble in Resources.FindObjectsOfTypeAll<ChatBubble_UI>())
                if (bubble != null && (sample = bubble.GetComponentInChildren<TMP_Text>(true)) != null) break;

            root = new GameObject("CoopChat");
            UnityEngine.Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;

            panel = Child("Panel", root.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0);
            panel.anchoredPosition = new Vector2(0, 110);
            panel.sizeDelta = new Vector2(620, 60);
            var back = panel.gameObject.AddComponent<Image>();
            back.sprite = Frame();
            back.type = Image.Type.Sliced;

            message = Label("Message", panel, sample);
            message.overflowMode = TextOverflowModes.Ellipsis;

            var box = Child("Field", panel);
            box.gameObject.SetActive(false);
            Fill(box, 18, 8);
            keys = Label("Keys", panel, sample);
            keys.richText = false;
            keys.fontSize = 20;
            keys.alignment = TextAlignmentOptions.Right;
            keys.rectTransform.anchorMin = Vector2.zero;
            keys.rectTransform.anchorMax = new Vector2(1, 0);
            keys.rectTransform.offsetMin = new Vector2(0, -34);
            keys.rectTransform.offsetMax = new Vector2(-4, -2);
            for (int i = 0; i < 2; i++)
            {
                var picture = Child("KeyIcon" + i, panel);
                icons[i] = picture.gameObject.AddComponent<Image>();
                icons[i].preserveAspect = true;
                words[i] = Label("KeyWord" + i, panel, sample);
                words[i].fontSize = 20;
            }
            var view = Child("View", box);
            Fill(view, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            var text = Label("Text", view, sample);
            field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = view;
            field.textComponent = text;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.richText = false;
            field.characterLimit = Link.LongestLine;
            field.customCaretColor = true;
            field.caretColor = Color.white;
            field.caretWidth = 2;
            box.gameObject.SetActive(true);
        }

        internal static Sprite Frame()
        {
            if (frame != null) return frame;
            const int size = 16;
            var edge = new Color(0.10f, 0.11f, 0.10f, 1f);
            var line = new Color(0.51f, 0.55f, 0.56f, 1f);
            var fill = new Color(0.10f, 0.11f, 0.10f, 0.94f);
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            picture.filterMode = FilterMode.Point;
            picture.hideFlags = HideFlags.HideAndDontSave;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    int dx = Math.Min(x, size - 1 - x), dy = Math.Min(y, size - 1 - y), ring = Math.Min(dx, dy);
                    Color color = ring == 0 ? edge : ring == 1 || (dx == 2 && dy == 2) ? line : fill;
                    if (dx + dy == 0) color = new Color(0, 0, 0, 0);
                    picture.SetPixel(x, y, color);
                }
            picture.Apply();
            frame = Sprite.Create(picture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 50, 0,
                SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
            frame.hideFlags = HideFlags.HideAndDontSave;
            return frame;
        }

        static void ShowKeys()
        {
            var language = Plugin.Language;
            var (send, cancel) =
                language.StartsWith("Russian") ? ("Отправить", "Отмена") :
                language.StartsWith("Korean") ? ("보내기", "취소") :
                language.StartsWith("Japanese") ? ("送信", "キャンセル") :
                language.StartsWith("Chinese") ? ("发送", "取消") :
                ("Send", "Cancel");
            var enter = Icon("<Keyboard>/enter");
            var escape = Icon("<Keyboard>/escape");
            bool pictured = enter != null && escape != null;
            ShowIcons(pictured);
            if (!pictured) { keys.text = "Enter " + send + "    Esc " + cancel; return; }
            keys.text = "";
            float x = Right(1, escape, cancel, -4);
            Right(0, enter, send, x - 20);
        }

        static Sprite Icon(string path)
        {
            try { return NSP.KeyboardIconProvider.GetSprite(NSP.KeyboardIconProvider.PathToIconKey(path)); }
            catch (Exception e) { Plugin.Logger.LogWarning("Key pictures: " + e.Message); return null; }
        }

        static void ShowIcons(bool on)
        {
            for (int i = 0; i < 2; i++)
            {
                if (icons[i] != null) icons[i].gameObject.SetActive(on);
                if (words[i] != null) words[i].gameObject.SetActive(on);
            }
        }

        static float Right(int at, Sprite picture, string word, float x)
        {
            const float height = 30;
            words[at].text = word;
            float wide = words[at].preferredWidth;
            Corner(words[at].rectTransform, x, wide, height);
            x -= wide + 6;
            icons[at].sprite = picture;
            float size = height * picture.rect.width / picture.rect.height;
            Corner(icons[at].rectTransform, x, size, height);
            return x - size;
        }

        static void Corner(RectTransform rect, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, 0.5f);
            rect.anchoredPosition = new Vector2(x, -20);
            rect.sizeDelta = new Vector2(width, height);
        }

        static RectTransform Child(string name, Transform parent)
        {
            var child = new GameObject(name);
            var rect = child.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Fill(RectTransform rect, float x, float y)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(x, y);
            rect.offsetMax = new Vector2(-x, -y);
        }

        static TextMeshProUGUI Label(string name, RectTransform parent, TMP_Text sample)
        {
            var rect = Child(name, parent);
            Fill(rect, name == "Message" ? 18 : 0, 0);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (sample != null) label.font = sample.font;
            label.fontSize = 24;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Left;
            label.enableWordWrapping = false;
            label.richText = false;
            return label;
        }
    }
}
