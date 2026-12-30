using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoopTool
{
    static class Health
    {
        const byte Hidden = byte.MaxValue;

        static UIHealthBarPack pack;
        static PlayerHPIcon[][] rows;
        static float next;
        static readonly List<byte> read = new();
        static bool broken;
        static byte[] temporary = Array.Empty<byte>();
        static bool borrowed;

        static bool Find()
        {
            if (pack != null) return true;
            if (Time.unscaledTime < next) return false;
            next = Time.unscaledTime + 1;
            var screen = UnityEngine.Object.FindObjectOfType<Play_UI>();
            pack = screen != null ? screen.HealthBarPack : null;
            if (pack == null || pack.RealHP == null || pack.TempHP == null || pack.SpecialHP == null) { pack = null; return false; }
            rows = new PlayerHPIcon[][]
            {
                Both(pack.RealHP.Board1, pack.RealHP.Board2),
                pack.TempHP.GetComponentsInChildren<PlayerHPIcon>(true),
                pack.SpecialHP.GetComponentsInChildren<PlayerHPIcon>(true)
            };
            return true;
        }

        static PlayerHPIcon[] Both(Transform first, Transform second)
        {
            var both = new List<PlayerHPIcon>();
            foreach (var board in new[] { first, second })
                foreach (var icon in board.GetComponentsInChildren<PlayerHPIcon>(true)) both.Add(icon);
            return both.ToArray();
        }

        internal static byte[] Read()
        {
            try
            {
                if (!Find()) return Array.Empty<byte>();
                read.Clear();
                foreach (var row in rows)
                {
                    int count = Math.Min(row.Length, 64);
                    read.Add((byte)count);
                    for (int i = 0; i < count; i++)
                        read.Add(row[i] != null && row[i].gameObject.activeSelf ? (byte)row[i].HpType : Hidden);
                }
                return read.ToArray();
            }
            catch (Exception e) { Broke(e); return Array.Empty<byte>(); }
        }

        internal static void Show(byte[] health)
        {
            try
            {
                if (health == null || health.Length == 0 || !Find()) return;
                Borrow(health);
                bool changed = false;
                int at = 0;
                foreach (var row in rows)
                {
                    int count = at < health.Length ? health[at++] : 0;
                    for (int i = 0; i < row.Length; i++)
                    {
                        var icon = row[i];
                        if (icon == null) continue;
                        byte want = i < count && at + i < health.Length ? health[at + i] : Hidden;
                        var body = icon.gameObject;
                        if (want == Hidden)
                        {
                            if (body.activeSelf) { body.SetActive(false); changed = true; }
                            continue;
                        }
                        bool shown = body.activeSelf;
                        if (!shown) body.SetActive(true);
                        if (shown && (byte)icon.HpType == want) continue;
                        icon.Set((HPType)want);
                        changed = true;
                    }
                    at += count;
                }
                if (changed) pack.RefreshHealthLayers(false);
                Reveal(rows[2], pack.transform);
            }
            catch (Exception e) { Broke(e); }
        }

        static void Borrow(byte[] health)
        {
            int at = 1 + health[0];
            int count = at < health.Length ? health[at++] : 0;
            var shown = new List<byte>();
            for (int i = 0; i < count && at + i < health.Length; i++)
                if (health[at + i] != Hidden) shown.Add(health[at + i]);
            var now = shown.ToArray();
            if (now.AsSpan().SequenceEqual(temporary)) return;
            temporary = now;
            borrowed = true;
            var list = new Il2CppSystem.Collections.Generic.List<HPType>();
            foreach (var type in now) list.Add((HPType)type);
            pack.TempHP.UpdateView(list);
        }

        static void Reveal(PlayerHPIcon[] row, Transform top)
        {
            foreach (var icon in row)
            {
                if (icon == null || !icon.gameObject.activeSelf) continue;
                for (var at = icon.transform.parent; at != null && at != top; at = at.parent)
                {
                    var faded = at.GetComponent<CanvasGroup>();
                    if (faded != null) faded.alpha = 1;
                }
                return;
            }
        }

        internal static bool Anchor(out PlayerHPIcon template, out Transform panel, out Vector3 corner, out float step)
        {
            template = null; panel = null; corner = default; step = 0;
            if (!Find() || rows[0].Length == 0) return false;
            template = rows[0][0];
            panel = pack.transform;
            var size = template.GetComponent<RectTransform>();
            step = size.rect.width;
            if (rows[0].Length > 1 && rows[0][1].gameObject.activeInHierarchy)
            {
                float apart = Mathf.Abs(size.parent.InverseTransformPoint(rows[0][1].transform.position).x - size.localPosition.x);
                if (apart > 1) step = apart;
            }
            float left = float.MaxValue, bottom = float.MaxValue;
            foreach (var row in rows)
                foreach (var icon in row)
                {
                    if (icon == null || !icon.gameObject.activeInHierarchy) continue;
                    var rect = icon.GetComponent<RectTransform>();
                    var low = rect.TransformPoint(new Vector3(rect.rect.xMin, rect.rect.yMin, 0));
                    left = Mathf.Min(left, low.x);
                    bottom = Mathf.Min(bottom, low.y);
                }
            if (left == float.MaxValue) return false;
            corner = new Vector3(left, bottom, pack.transform.position.z);
            return true;
        }

        internal static PlayerHPIcon Template(int row)
        {
            if (!Find() || row < 0 || row >= rows.Length) return null;
            foreach (var icon in rows[row])
                if (icon != null) return icon;
            return null;
        }

        internal static void Restore()
        {
            try
            {
                if (pack == null) return;
                if (borrowed) pack.TempHP.UpdateView(new Il2CppSystem.Collections.Generic.List<HPType>());
                borrowed = false;
                temporary = Array.Empty<byte>();
                pack.RealHP.SetHPView();
                pack.TempHP.RefreshView();
                pack.SpecialHP.UpdateView();
                pack.RefreshHealthLayers(false);
            }
            catch (Exception e) { Broke(e); }
        }

        static void Broke(Exception e)
        {
            if (!broken) Plugin.Logger.LogWarning("Health display: " + e.Message);
            broken = true;
        }

        internal static void Forget()
        {
            pack = null;
            rows = null;
            next = 0;
            temporary = Array.Empty<byte>();
            borrowed = false;
        }
    }
}
