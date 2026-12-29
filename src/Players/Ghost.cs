using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoopTool
{
    sealed class Ghost
    {
        sealed class Piece
        {
            public SpriteRenderer Renderer;
            public Transform At;
            public bool On, InUnit;
            public int Drawn;
        }

        public readonly NameTag Tag = new();
        public readonly Motion Motion = new();
        public float Head;

        public GameObject Body { get; private set; }
        public bool Visible => Body != null && Body.activeSelf;

        Transform root, unit;
        SortingGroup group;
        readonly Dictionary<int, Piece> pieces = new();
        List<Piece> shown = new(), showing = new();
        int frame;

        public void Show(byte id, int layer, int order, Vector3 at)
        {
            if (Body == null)
            {
                Body = new GameObject("CoopGhost" + id);
                root = Body.transform;
                pieces.Clear();
                shown.Clear();
                var made = new GameObject("CoopUnit");
                made.transform.SetParent(root, false);
                unit = made.transform;
                group = made.AddComponent<SortingGroup>();
            }
            Body.SetActive(true);
            group.sortingLayerID = layer;
            group.sortingOrder = order;
            root.position = at;
        }

        public void Hide()
        {
            if (Body != null) Body.SetActive(false);
        }

        public void Destroy()
        {
            if (Body != null) Object.Destroy(Body);
            Body = null;
        }

        public void Draw(byte owner, State from, State to, float between, SpriteRenderer body, Frames frames, Link link)
        {
            frame++;
            showing.Clear();
            float opacity = 1 - Mathf.Clamp01(Plugin.Transparency.Value);
            var view = Camera.main;
            int mask = view == null ? -1 : view.cullingMask;
            float depth = root.position.z;
            var material = body.sharedMaterial;
            int bodyLayer = body.sortingLayerID, bodyOrder = body.sortingOrder;
            int index = 0;
            foreach (var part in from.Parts)
            {
                index++;
                var piece = PieceFor(part.Key);
                var renderer = piece.Renderer;
                var picture = frames.Get(part.Frame, link, owner);
                if (picture != null) renderer.sprite = picture;
                else if (renderer.sprite == null) continue;

                var next = part;
                if (to.Parts != null)
                    foreach (var other in to.Parts)
                        if (other.Key == part.Key) { next = other; break; }
                float x = from.X + part.X, y = from.Y + part.Y;
                float nextX = to.X + next.X, nextY = to.Y + next.Y;
                if (Mathf.Abs(nextX - x) < 2 && Mathf.Abs(nextY - y) < 2)
                {
                    x = Mathf.Lerp(x, nextX, between);
                    y = Mathf.Lerp(y, nextY, between);
                }
                if (!piece.On) renderer.enabled = piece.On = true;
                piece.Drawn = frame;
                showing.Add(piece);
                bool inUnit = part.Layer == bodyLayer;
                if (piece.InUnit != inUnit)
                {
                    piece.InUnit = inUnit;
                    piece.At.SetParent(inUnit ? unit : root, false);
                }
                piece.At.position = new Vector3(x, y, depth - index * 0.0001f);
                piece.At.localScale = new Vector3(part.ScaleX, part.ScaleY, 1);
                piece.At.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(part.Angle, next.Angle, between));
                renderer.flipX = part.FlipX;
                renderer.flipY = part.FlipY;
                renderer.sharedMaterial = material;
                renderer.gameObject.layer = part.Group;
                renderer.sortingLayerID = part.Layer;
                renderer.sortingOrder = bodyOrder + part.Order;
                bool seen = (mask & (1 << part.Group)) != 0;
                renderer.color = new Color(part.R, part.G, part.B, seen ? part.A * opacity : part.A);
            }
            foreach (var piece in shown)
                if (piece.Drawn != frame && piece.On) piece.Renderer.enabled = piece.On = false;
            (shown, showing) = (showing, shown);
        }

        Piece PieceFor(int key)
        {
            if (pieces.TryGetValue(key, out var piece)) return piece;
            if (pieces.Count >= 8 * Link.MostParts) Forget();
            var made = new GameObject("CoopPart");
            made.transform.SetParent(root, false);
            var renderer = made.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
            return pieces[key] = new Piece { Renderer = renderer, At = made.transform };
        }

        void Forget()
        {
            var old = new List<int>();
            foreach (var pair in pieces)
                if (pair.Value.Drawn != frame) old.Add(pair.Key);
            foreach (var key in old)
            {
                shown.Remove(pieces[key]);
                Object.Destroy(pieces[key].Renderer.gameObject);
                pieces.Remove(key);
            }
        }
    }
}
