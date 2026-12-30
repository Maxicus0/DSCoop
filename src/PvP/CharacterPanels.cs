using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoopTool
{
    static class CharacterPanels
    {
        static readonly List<(Transform Part, Vector3 Home)> moved = new();
        static readonly List<UILayoutController> containers = new();
        static GameObject spacer;
        static float next;

        internal static void Below(RectTransform bar, float bottom, float gap, float heart)
        {
            PutBack();
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 1;
                containers.Clear();
                foreach (var found in UnityEngine.Object.FindObjectsOfType<UILayoutController>()) containers.Add(found);
            }
            var hearts = bar.parent;
            var corner = bar.position;
            foreach (var container in containers)
            {
                if (container == null) continue;
                var root = container.transform;
                if (root.IsChildOf(hearts)) continue;
                if (!hearts.IsChildOf(root)) { Lower(root, corner, bottom - gap, heart); continue; }
                var own = hearts;
                while (own.parent != root) own = own.parent;
                if (root.GetComponent<LayoutGroup>() != null) Space(root, own, corner.y - (bottom - gap));
                else
                    for (int i = 0; i < root.childCount; i++)
                        if (root.GetChild(i) != own) Lower(root.GetChild(i), corner, bottom - gap, heart);
            }
        }

        static void Lower(Transform panel, Vector3 corner, float limit, float heart)
        {
            float top = float.MinValue, left = float.MaxValue;
            foreach (var picture in panel.GetComponentsInChildren<Graphic>())
            {
                var rect = picture.rectTransform;
                top = Mathf.Max(top, rect.TransformPoint(new Vector3(rect.rect.center.x, rect.rect.yMax, 0)).y);
                left = Mathf.Min(left, rect.TransformPoint(new Vector3(rect.rect.xMin, rect.rect.center.y, 0)).x);
            }
            if (top <= limit || top > corner.y + heart || left > corner.x + 12 * heart) return;
            moved.Add((panel, panel.localPosition));
            panel.position += new Vector3(0, limit - top, 0);
        }

        static void Space(Transform root, Transform after, float height)
        {
            if (spacer == null)
            {
                spacer = new GameObject("CoopTool spacer");
                spacer.AddComponent<RectTransform>().SetParent(root, false);
                spacer.AddComponent<LayoutElement>();
            }
            float local = Mathf.Abs(root.InverseTransformVector(new Vector3(0, height, 0)).y);
            var element = spacer.GetComponent<LayoutElement>();
            if (Mathf.Abs(element.preferredHeight - local) > 0.5f)
            {
                element.minHeight = element.preferredHeight = local;
                spacer.GetComponent<RectTransform>().sizeDelta = new Vector2(0, local);
            }
            int place = after.GetSiblingIndex() + 1;
            if (spacer.transform.GetSiblingIndex() != place) spacer.transform.SetSiblingIndex(place);
        }

        static void PutBack()
        {
            foreach (var (part, home) in moved)
                if (part != null) part.localPosition = home;
            moved.Clear();
        }

        internal static void Restore()
        {
            PutBack();
            if (spacer != null) UnityEngine.Object.Destroy(spacer);
            spacer = null;
        }
    }
}
