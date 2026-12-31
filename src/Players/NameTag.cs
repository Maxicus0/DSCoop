using TMPro;
using UnityEngine;

namespace CoopTool
{
    sealed class NameTag
    {
        internal const float Height = 0.28f;
        internal const float Lift = 0.39f;
        const float Edge = 0.02f;
        static readonly Color Outline = new(0.06f, 0.06f, 0.06f, 1f);

        GameObject root;
        readonly TextMeshPro[] texts = new TextMeshPro[9];
        readonly MeshRenderer[] meshes = new MeshRenderer[9];
        string shown;
        float width;

        public float Prepare(Transform parent, string name, Color colour)
        {
            if (root == null) Make(parent);
            root.SetActive(true);
            texts[0].color = colour;
            if (shown != name)
            {
                shown = name;
                Window.LoadFontsFor(name);
                foreach (var text in texts) text.text = name;
                width = texts[0].GetPreferredValues(texts[0].text).x + 2 * Edge;
            }
            return width;
        }

        public void Place(Vector3 middle, int layer, int order)
        {
            root.transform.position = middle;
            for (int i = 0; i < texts.Length; i++)
            {
                int level = i == 0 ? order + 1 : order;
                Sort(meshes[i], layer, level);
                var text = texts[i].transform;
                for (int c = 0; c < text.childCount; c++) Sort(text.GetChild(c).GetComponent<MeshRenderer>(), layer, level);
            }
        }

        static void Sort(MeshRenderer mesh, int layer, int order)
        {
            if (mesh == null) return;
            mesh.sortingLayerID = layer;
            mesh.sortingOrder = order;
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        void Make(Transform parent)
        {
            root = new GameObject("CoopName");
            if (parent != null) root.transform.SetParent(parent, false);
            shown = null;

            var font = Window.GameFont();
            int i = 0;
            Add(font, i++, 0, 0, Color.white);
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    if (x != 0 || y != 0) Add(font, i++, x * Edge, y * Edge, Outline);
        }

        void Add(TMP_FontAsset font, int at, float x, float y, Color colour)
        {
            var made = new GameObject("CoopNameText");
            made.transform.SetParent(root.transform, false);
            made.transform.localPosition = new Vector3(x, y, 0);
            var label = texts[at] = made.AddComponent<TextMeshPro>();
            if (font != null) label.font = font;
            meshes[at] = made.GetComponent<MeshRenderer>();
            label.color = colour;
            label.richText = false;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 2.5f;
            label.rectTransform.sizeDelta = new Vector2(6, Height);
        }
    }
}
