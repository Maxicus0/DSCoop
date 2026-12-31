using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoopTool
{
    // F8: the mod's settings. Mouse or keyboard. Each change is saved at once and needs no restart.
    // A connection that has to be made again is made when the menu closes (Session.ApplySettings).
    static class Menu
    {
        const float Wide = 780, RowHigh = 34, Top = 58, Foot = 84, ValueAt = 350, ValueWide = 406, TrackWide = 300;
        const float Size = 20;

        sealed class Row
        {
            internal Phrase Label;
            internal Phrase? Help;
            internal bool Header;
            internal Func<string> Show;
            internal Action<int> Step;       // a choice: one back or one on
            internal Action<string> Type;    // a typed value
            internal Func<string> Typed;     // what the typing field starts with
            internal Func<bool> Locked;
            internal Func<float> Get;        // a slider, 0 to 1
            internal Action<float> Set;
        }

        sealed class Line
        {
            internal RectTransform Back, Box;
            internal Image Mark, Track, Fill, Knob;
            internal TextMeshProUGUI Name, Value;
        }

        static readonly (string Code, string Name)[] targets =
        {
            ("en", "English"), ("es", "Spanish"), ("pt", "Portuguese"), ("fr", "French"), ("de", "German"),
            ("it", "Italian"), ("nl", "Dutch"), ("pl", "Polish"), ("ru", "Russian"), ("uk", "Ukrainian"),
            ("tr", "Turkish"), ("zh-CN", "Chinese, simplified"), ("zh-TW", "Chinese, traditional"), ("ja", "Japanese"),
            ("ko", "Korean"), ("th", "Thai"), ("vi", "Vietnamese"), ("id", "Indonesian"), ("hi", "Hindi"), ("ar", "Arabic"),
        };
        static readonly string[] ways = { "Auto", "Steam", "LAN" };

        static readonly List<Row> rows = new();
        static Line[] lines;      // one for each row
        static GameObject root;
        static TextMeshProUGUI title, foot;
        static TMP_InputField field;
        static int closedFrame = -1, editFrame, selected;
        static Row editing, dragged;
        static bool composing;

        internal static bool Open { get; private set; }
        // Also the frame after closing, so that the game does not act on the Esc that closed the menu.
        internal static bool Blocking => Open || (closedFrame >= 0 && Time.frameCount <= closedFrame + 1);

        internal static void Update(Keyboard keyboard)
        {
            try
            {
                if (keyboard == null) return;
                bool toggle = keyboard.f8Key.wasPressedThisFrame;
                if (!Open)
                {
                    if (!toggle || Chat.Open) return;
                    Build();
                    root.SetActive(true);
                    Open = true;
                }
                else if (toggle || (editing == null && keyboard.escapeKey.wasPressedThisFrame)) { Shut(); return; }
                else if (editing != null) Edit(keyboard);
                else Keys(keyboard);
                Pointer();
                Draw();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Menu: " + e);
                Shut();
            }
        }

        static void Shut()
        {
            if (editing != null) Finish(false);
            dragged = null;
            Open = false;
            closedFrame = Time.frameCount;
            if (root != null) root.SetActive(false);
        }

        // A setting that fails is logged and left alone; the menu stays.
        static void Safely(Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Menu setting: " + e); }
        }

        static bool IsLocked(Row row)
        {
            try { return row.Locked?.Invoke() == true; }
            catch (Exception) { return true; }
        }

        static void Keys(Keyboard keyboard)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame) Move(-1);
            if (keyboard.downArrowKey.wasPressedThisFrame) Move(1);
            var row = rows[selected];
            if (IsLocked(row)) return;
            int by = keyboard.leftArrowKey.wasPressedThisFrame ? -1 : keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0;
            if (by != 0)
            {
                if (row.Set != null) Safely(() => Slide(row, row.Get() + by * 0.05f));
                else if (row.Step != null) Safely(() => row.Step(by));
            }
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                if (row.Type != null) Begin(row);
                else if (row.Step != null) Safely(() => row.Step(1));
            }
        }

        static void Move(int by)
        {
            do selected = Cycle(selected, by, rows.Count); while (rows[selected].Header);
        }

        static void Pointer()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var at = mouse.position.ReadValue();
            if (!mouse.leftButton.isPressed) dragged = null;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (editing != null)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(lines[selected].Box, at)) return;
                    Finish(true);
                }
                for (int i = 0; i < rows.Count; i++)
                {
                    var line = lines[i];
                    if (!RectTransformUtility.RectangleContainsScreenPoint(line.Back, at)) continue;
                    var row = rows[i];
                    if (row.Header) return;
                    selected = i;
                    if (IsLocked(row) || !RectTransformUtility.RectangleContainsScreenPoint(line.Box, at)) return;
                    if (row.Set != null) dragged = row;
                    else if (row.Type != null) Begin(row);
                    else
                    {
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(line.Box, at, null, out var local);
                        Safely(() => row.Step(local.x < ValueWide / 2 ? -1 : 1));
                    }
                    break;
                }
            }
            if (dragged != null)
            {
                int i = rows.IndexOf(dragged);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(lines[i].Box, at, null, out var local);
                Safely(() => Slide(dragged, local.x / TrackWide));
            }
        }

        // Saving writes a file, so only a real change is applied.
        static void Slide(Row row, float value)
        {
            value = Mathf.Round(Mathf.Clamp01(value) * 100) / 100;
            if (Math.Abs(row.Get() - value) > 0.001f) row.Set(value);
        }

        static void Begin(Row row)
        {
            editing = row;
            editFrame = Time.frameCount;
            composing = false;
            var box = field.GetComponent<RectTransform>();
            box.SetParent(lines[selected].Box, false);
            Stretch(box);
            field.characterLimit = row.Label == Phrase.MenuNickname ? 24 : 200;
            field.text = row.Typed();
            field.gameObject.SetActive(true);
            Keyboard.current?.SetIMEEnabled(true);
        }

        static void Edit(Keyboard keyboard)
        {
            // Enter first confirms what an input method is composing.
            bool was = composing;
            composing = !string.IsNullOrEmpty(UnityEngine.EventSystems.EventSystem.current?.currentInputModule?.input?.compositionString);
            if (keyboard.escapeKey.wasPressedThisFrame) Finish(false);
            else if (!was && !composing && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) && Time.frameCount > editFrame)
                Finish(true);
            else
            {
                Window.LoadFontsFor(field.text);
                if (!field.isFocused)
                {
                    field.ActivateInputField();
                    field.MoveTextEnd(false);
                }
            }
        }

        static void Finish(bool keep)
        {
            var row = editing;
            editing = null;
            if (keep) Safely(() => row.Type(field.text.Trim()));
            field.DeactivateInputField();
            field.gameObject.SetActive(false);
            Keyboard.current?.SetIMEEnabled(false);
        }

        static int Cycle(int at, int by, int count) => ((at + by) % count + count) % count;
        static string OnOff(bool on) => Loc.T(on ? Phrase.On : Phrase.Off);
        static bool LanOnly => Plugin.Connection.Value.Trim().Equals("LAN", StringComparison.OrdinalIgnoreCase);

        static void Header(Phrase label) => rows.Add(new Row { Label = label, Header = true });

        static void Choice(Phrase label, Phrase? help, Func<string> show, Action<int> step, Func<bool> locked = null) =>
            rows.Add(new Row { Label = label, Help = help, Show = () => "<   " + show() + "   >", Step = step, Locked = locked });

        static void Slider(Phrase label, Func<float> get, Action<float> set, Func<bool> locked = null) =>
            rows.Add(new Row { Label = label, Get = get, Set = set, Locked = locked, Show = () => Mathf.RoundToInt(get() * 100) + "%" });

        static void Toggle(Phrase label, Phrase? help, BepInEx.Configuration.ConfigEntry<bool> entry) =>
            Choice(label, help, () => OnOff(entry.Value), _ => entry.Value = !entry.Value);

        static void Text(Phrase label, Phrase? help, Func<string> get, Action<string> set, Func<bool> locked = null) =>
            rows.Add(new Row { Label = label, Help = help, Show = () => get().Length > 0 ? get() : "-", Typed = get, Type = set, Locked = locked });

        static void Rows()
        {
            Header(Phrase.MenuCoop);
            Text(Phrase.MenuNickname, Phrase.HelpNickname, () => Plugin.PlayerName, words => Plugin.Nickname.Value = Names.Clean(words),
                () => Plugin.NameFromLaunch);
            Choice(Phrase.MenuVisibility, Phrase.HelpVisibility, () => Loc.T(Plugin.IsPublic && !LanOnly ? Phrase.Public : Phrase.Private),
                _ => Plugin.Visibility.Value = Plugin.IsPublic ? "Private" : "Public", () => LanOnly);
            Toggle(Phrase.MenuTranslate, Phrase.HelpTranslate, Plugin.Translate);
            Choice(Phrase.MenuLanguage, null, () =>
            {
                var code = Plugin.TargetLanguage.Value.Trim();
                foreach (var target in targets)
                    if (target.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) return target.Name;
                return code;
            }, by =>
            {
                int at = Array.FindIndex(targets, t => t.Code.Equals(Plugin.TargetLanguage.Value.Trim(), StringComparison.OrdinalIgnoreCase));
                Plugin.TargetLanguage.Value = targets[Cycle(Math.Max(at, 0), by, targets.Length)].Code;
            });
            Toggle(Phrase.MenuOriginal, null, Plugin.ShowOriginal);
            Choice(Phrase.MenuDistance, null, () => Plugin.DuelDistance.Value.ToString("0.#"),
                by => Plugin.DuelDistance.Value = Mathf.Clamp(Plugin.DuelDistance.Value + by, 4, 30));
            Choice(Phrase.MenuConnection, Phrase.HelpReconnect, () => Plugin.Connection.Value, by =>
            {
                int at = Array.FindIndex(ways, w => w.Equals(Plugin.Connection.Value.Trim(), StringComparison.OrdinalIgnoreCase));
                Plugin.Connection.Value = ways[Cycle(Math.Max(at, 0), by, ways.Length)];
            });
            Text(Phrase.MenuPort, Phrase.HelpReconnect, () => Plugin.Port.Value.ToString(), words =>
            {
                if (int.TryParse(words, out var port) && port > 0 && port <= 65535) Plugin.Port.Value = port;
            });
            Text(Phrase.MenuAddress, Phrase.HelpReconnect, () => Plugin.Address.Value, words => Plugin.Address.Value = words);
            Toggle(Phrase.MenuHitLog, null, Plugin.HitLog);
            Header(Phrase.MenuPlayers);
            Slider(Phrase.MenuTransparency, () => Plugin.Transparency.Value, v => Plugin.Transparency.Value = v);
        }

        static void Draw()
        {
            Write(title, Loc.T(Phrase.MenuTitle));
            for (int i = 0; i < rows.Count; i++)
            {
                var line = lines[i];
                var row = rows[i];
                bool locked = !row.Header && IsLocked(row);
                line.Mark.color = i == selected ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0);
                Write(line.Name, Loc.T(row.Label));
                line.Name.color = row.Header ? new Color(1f, 0.85f, 0.3f, 1f) : Color.white;
                string value = "";
                float share = -1;
                if (!row.Header && row != editing)
                    try
                    {
                        value = locked && row.Set != null ? "-" : row.Show();
                        if (row.Set != null && !locked) share = Mathf.Clamp01(row.Get());
                    }
                    catch (Exception) { value = "?"; }
                Write(line.Value, value);
                line.Value.color = locked ? new Color(1, 1, 1, 0.4f) : Color.white;
                line.Track.gameObject.SetActive(share >= 0);
                line.Fill.gameObject.SetActive(share >= 0);
                line.Knob.gameObject.SetActive(share >= 0);
                if (share < 0) continue;
                line.Fill.rectTransform.sizeDelta = new Vector2(TrackWide * share, 8);
                line.Knob.rectTransform.anchoredPosition = new Vector2(TrackWide * share, 0);
            }
            var help = rows[selected].Help;
            Write(foot, (help != null ? Loc.T(help.Value) + "\n" : "") + Loc.T(Phrase.MenuKeys));
        }

        static void Write(TextMeshProUGUI label, string words)
        {
            if (label.text == words) return;
            Window.LoadFontsFor(words);
            label.text = words;
        }

        static void Build()
        {
            if (root != null) return;
            rows.Clear();
            Rows();
            lines = new Line[rows.Count];
            selected = 1;

            var made = new GameObject("CoopMenu");
            UnityEngine.Object.DontDestroyOnLoad(made);
            var canvas = made.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30002;
            var scaler = made.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;

            float high = Top + rows.Count * RowHigh + Foot;
            var panel = Child("Panel", made.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(Wide, high);
            var back = panel.gameObject.AddComponent<Image>();
            back.sprite = Window.Frame();
            back.type = Image.Type.Sliced;

            var font = Window.GameFont();
            title = Label(panel, font, 0, 12, Wide, 36, 26, TextAlignmentOptions.Center);
            foot = Label(panel, font, 20, high - Foot + 4, Wide - 40, Foot - 14, 16, TextAlignmentOptions.Center);
            foot.enableWordWrapping = true;

            for (int i = 0; i < rows.Count; i++)
            {
                var line = lines[i] = new Line();
                line.Back = Place(Child("Row", panel), 12, Top + i * RowHigh, Wide - 24, RowHigh);
                line.Mark = line.Back.gameObject.AddComponent<Image>();
                line.Name = Label(line.Back, font, 12, 0, ValueAt - 24, RowHigh, Size, TextAlignmentOptions.Left);
                line.Box = Place(Child("Value", line.Back), ValueAt - 12, 0, ValueWide, RowHigh);
                line.Value = Label(line.Box, font, 0, 0, ValueWide - 8, RowHigh, Size, TextAlignmentOptions.Right);
                line.Track = Bar(line.Box, TrackWide, new Color(1, 1, 1, 0.25f));
                line.Fill = Bar(line.Box, 0, new Color(1f, 0.85f, 0.3f, 1f));
                line.Knob = Bar(line.Box, 12, Color.white);
                line.Knob.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                line.Knob.rectTransform.sizeDelta = new Vector2(12, 20);
            }
            Field(panel, font);
            root = made;
        }

        static void Field(RectTransform parent, TMP_FontAsset font)
        {
            var box = Child("Field", parent);
            box.gameObject.SetActive(false);
            var view = Child("View", box);
            Stretch(view);
            view.gameObject.AddComponent<RectMask2D>();
            var text = Label(view, font, 0, 0, ValueWide, RowHigh, Size, TextAlignmentOptions.Left);
            Stretch(text.rectTransform);
            field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = view;
            field.textComponent = text;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.richText = false;
            field.customCaretColor = true;
            field.caretColor = Color.white;
            field.caretWidth = 2;
        }

        static RectTransform Child(string name, Transform parent)
        {
            var child = new GameObject(name);
            var rect = child.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // From the parent's top left corner, downwards.
        static RectTransform Place(RectTransform rect, float x, float down, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -down);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static Image Bar(RectTransform parent, float width, Color colour)
        {
            var rect = Child("Bar", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, 8);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = colour;
            return image;
        }

        static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, float x, float down, float width, float height,
            float size, TextAlignmentOptions alignment)
        {
            var rect = Place(Child("Text", parent), x, down, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            return label;
        }
    }
}
