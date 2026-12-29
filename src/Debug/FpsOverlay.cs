using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoopTool
{
    public class FpsOverlay : MonoBehaviour
    {
        const float Window10 = 10;
        const int Most = 8192;

        readonly float[] frames = new float[Most], sorted = new float[Most];
        int newest = -1, held;
        float shortTime, nextShort, nextLong;
        int shortFrames;
        float now, one, ten, low, worst;
        double runTime;
        long runFrames;
        string scene;
        GameObject root;
        TextMeshProUGUI label;
        bool hidden = true, hasFont;

        public FpsOverlay(IntPtr pointer) : base(pointer) { }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
            {
                hidden = !hidden;
                if (root != null) root.SetActive(!hidden);
            }

            float delta = Time.unscaledDeltaTime;
            if (delta <= 0) return;
            newest = (newest + 1) % Most;
            frames[newest] = delta;
            if (held < Most) held++;
            shortTime += delta;
            shortFrames++;
            runTime += delta;
            runFrames++;
            if (hidden) return;

            float time = Time.unscaledTime;
            if (time < nextShort) return;
            nextShort = time + 0.1f;
            now = shortFrames / shortTime;
            shortTime = 0;
            shortFrames = 0;
            if (time >= nextLong)
            {
                nextLong = time + 0.5f;
                Measure();
            }
            Show();
        }

        void Measure()
        {
            float total = 0, second = 0;
            int count = 0, inSecond = 0;
            worst = 0;
            while (count < held && total < Window10)
            {
                float frame = frames[(newest - count + Most) % Most];
                sorted[count++] = frame;
                total += frame;
                if (second < 1) { second += frame; inSecond++; }
                if (frame > worst) worst = frame;
            }
            if (count == 0) return;
            one = inSecond / second;
            ten = count / total;
            Array.Sort(sorted, 0, count);
            int slowest = Math.Max(1, count / 100);
            float sum = 0;
            for (int i = count - slowest; i < count; i++) sum += sorted[i];
            low = slowest / sum;

            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (active != scene) { scene = active; runTime = 0; runFrames = 0; }
        }

        void Show()
        {
            if (label == null) Make();
            if (!hasFont)
            {
                var font = Window.GameFont();
                if (font != null) { label.font = font; hasFont = true; }
            }
            double average = runTime > 0 ? runFrames / runTime : now;
            label.text = $"FPS {now:0}\n1 s {one:0}\n10 s {ten:0}\nscene {average:0}\n1% low {low:0}\nworst {worst * 1000:0.0} ms";
        }

        void Make()
        {
            root = new GameObject("CoopFps");
            DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;

            var made = new GameObject("Text");
            var rect = made.AddComponent<RectTransform>();
            rect.SetParent(root.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-8, -8);
            rect.sizeDelta = new Vector2(180, 130);
            label = made.AddComponent<TextMeshProUGUI>();
            label.fontSize = 16;
            label.color = new Color(0.6f, 1f, 0.6f, 1f);
            label.alignment = TextAlignmentOptions.TopRight;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            hasFont = false;
        }
    }
}
