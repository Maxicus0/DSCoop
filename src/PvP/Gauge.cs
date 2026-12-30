using TMPro;
using UnityEngine;

namespace CoopTool
{
    readonly struct Gauge
    {
        internal readonly byte Count;
        internal readonly byte Fill;

        internal Gauge(byte count, byte fill)
        {
            Count = count;
            Fill = fill;
        }

        internal string Text => $"{Count & 15}/{Count >> 4}";
        internal float Amount => Mathf.Clamp01(Fill / 200f);

        internal static Gauge Of(MonoBehaviour indicator)
        {
            if (indicator == null) return default;
            byte count = 0, fill = 0;
            var shade = OpponentBar.Filled(indicator.gameObject);
            if (shade != null && shade.gameObject.activeInHierarchy) fill = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade.fillAmount) * 200);
            foreach (var text in indicator.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!text.gameObject.activeInHierarchy) continue;
                var halves = (text.text ?? "").Split('/');
                if (halves.Length != 2 || !int.TryParse(halves[0], out var now) || !int.TryParse(halves[1], out var most) || most <= 1) continue;
                count = (byte)(Mathf.Clamp(now, 0, 15) | Mathf.Clamp(most, 0, 15) << 4);
                break;
            }
            return new Gauge(count, fill);
        }
    }
}
