using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CoopTool
{
    sealed class Frames
    {
        readonly Dictionary<int, (long Id, float Until)> ours = new();
        readonly Dictionary<long, byte[]> outgoing = new();
        readonly Dictionary<long, Sprite> theirs = new();
        readonly Dictionary<long, float> asked = new();

        readonly System.Diagnostics.Stopwatch packing = new();
        public void NewSnapshot() => packing.Reset();

        RenderTexture copied;
        IntPtr copiedFrom;

        public void EndSnapshot()
        {
            if (copied != null) RenderTexture.ReleaseTemporary(copied);
            copied = null;
        }

        public long Of(Sprite sprite)
        {
            if (sprite == null) return 0;
            int key = sprite.GetInstanceID();
            if (ours.TryGetValue(key, out var known) && Time.unscaledTime < known.Until) return known.Id;
            if (packing.ElapsedMilliseconds >= 3) return known.Id;
            packing.Start();
            long id = 0;
            try
            {
                var bytes = Pack(sprite);
                if (bytes.Length > Link.Largest) throw new InvalidOperationException("too large to send");
                id = Hash(bytes);
                outgoing[id] = bytes;
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Frame " + sprite.name + ": " + e.Message); }
            packing.Stop();
            ours[key] = (id, Time.unscaledTime + 60 + (uint)key % 30);
            return id;
        }

        public byte[] Bytes(long id) => outgoing.GetValueOrDefault(id);

        public Sprite Get(long id, Link link, byte owner)
        {
            if (id == 0) return null;
            if (theirs.TryGetValue(id, out var sprite) && sprite != null) return sprite;
            if (!asked.TryGetValue(id, out var when) || Time.unscaledTime - when > 0.2f)
            {
                asked[id] = Time.unscaledTime;
                link.Ask(id, owner);
            }
            return null;
        }

        byte[] Pack(Sprite sprite)
        {
            var sheet = sprite.texture;
            bool atlas = sheet.name.StartsWith("sactx");
            var r = atlas ? sprite.textureRect : sprite.rect;
            var pivot = atlas ? sprite.pivot - sprite.textureRectOffset : sprite.pivot;

            var before = RenderTexture.active;
            if (copied == null || copiedFrom != sheet.Pointer)
            {
                EndSnapshot();
                copied = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32);
                copiedFrom = sheet.Pointer;
                Graphics.Blit(sheet, copied);
            }
            var copy = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = copied;
                copy.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
                copy.Apply();
                byte[] png = ImageConversion.EncodeToPNG(copy);
                float perUnit = sprite.pixelsPerUnit;
                while (png.Length + 12 > Link.Largest && copy.width > 1 && copy.height > 1)
                {
                    int width = copy.width;
                    var half = Halve(copy);
                    UnityEngine.Object.Destroy(copy);
                    copy = half;
                    perUnit *= copy.width / (float)width;
                    png = ImageConversion.EncodeToPNG(copy);
                }
                var stream = new MemoryStream();
                var w = new BinaryWriter(stream);
                w.Write(pivot.x / r.width);
                w.Write(pivot.y / r.height);
                w.Write(perUnit);
                w.Write(png);
                return stream.ToArray();
            }
            finally
            {
                RenderTexture.active = before;
                UnityEngine.Object.Destroy(copy);
            }
        }

        static Texture2D Halve(Texture2D full)
        {
            int width = full.width / 2, height = full.height / 2;
            full.filterMode = FilterMode.Point;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(full, target);
            RenderTexture.active = target;
            var half = new Texture2D(width, height, TextureFormat.RGBA32, false);
            half.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            half.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            return half;
        }

        public void Add(long id, byte[] bytes)
        {
            if (theirs.ContainsKey(id) || bytes.Length <= 12) return;
            var pivot = new Vector2(BitConverter.ToSingle(bytes, 0), BitConverter.ToSingle(bytes, 4));
            float perUnit = BitConverter.ToSingle(bytes, 8);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.name = "CoopFrame";
            texture.hideFlags = HideFlags.HideAndDontSave;
            byte[] png = bytes.AsSpan(12).ToArray();
            if (!ImageConversion.LoadImage(texture, png)) { UnityEngine.Object.Destroy(texture); return; }
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot, perUnit,
                0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            theirs[id] = sprite;
        }

        static long Hash(byte[] bytes)
        {
            ulong hash = 14695981039346656037;
            foreach (var b in bytes) hash = (hash ^ b) * 1099511628211;
            return (long)hash;
        }

        public void Clear()
        {
            foreach (var sprite in theirs.Values)
            {
                if (sprite == null) continue;
                UnityEngine.Object.Destroy(sprite.texture);
                UnityEngine.Object.Destroy(sprite);
            }
            theirs.Clear(); asked.Clear(); ours.Clear(); outgoing.Clear();
        }
    }
}
