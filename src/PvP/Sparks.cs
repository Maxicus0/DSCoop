using System.Collections.Generic;
using UnityEngine;

namespace CoopTool
{
    static class Sparks
    {
        sealed class Spark
        {
            internal SpriteRenderer Picture;
            internal Vector2 Speed;
            internal float Age, Life;
            internal Vector3 Size;
            internal Color Colour;
        }

        static readonly List<Spark> live = new();
        static Sprite square;

        internal static void At(Vector3 where, SpriteRenderer body)
        {
            if (body == null) return;
            if (square == null)
            {
                var white = Texture2D.whiteTexture;
                square = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
            }
            Add(where, body, Vector2.zero, 0.12f, new Vector3(0.5f, 0.5f, 1), Color.white);
            for (int i = 0; i < 16; i++)
            {
                float angle = (i + Random.value) * Mathf.PI * 2 / 16;
                var speed = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(3f, 7f);
                var colour = i % 3 == 0 ? Color.white : i % 3 == 1 ? new Color(1, 0.85f, 0.2f) : new Color(1, 0.45f, 0.1f);
                Add(where, body, speed, Random.Range(0.2f, 0.4f), new Vector3(Random.Range(0.12f, 0.25f), 0.05f, 1), colour);
            }
        }

        static void Add(Vector3 where, SpriteRenderer body, Vector2 speed, float life, Vector3 size, Color colour)
        {
            var picture = new GameObject("CoopTool spark").AddComponent<SpriteRenderer>();
            picture.sprite = square;
            picture.color = colour;
            var group = body.GetComponentInParent<UnityEngine.Rendering.SortingGroup>();
            picture.sortingLayerID = group != null ? group.sortingLayerID : body.sortingLayerID;
            picture.sortingOrder = (group != null ? group.sortingOrder : body.sortingOrder) + 50;
            picture.transform.position = where;
            picture.transform.localScale = size;
            var heading = speed == Vector2.zero ? 45 : Mathf.Atan2(speed.y, speed.x) * Mathf.Rad2Deg;
            picture.transform.rotation = Quaternion.Euler(0, 0, heading);
            live.Add(new Spark { Picture = picture, Speed = speed, Life = life, Size = size, Colour = colour });
        }

        internal static void Update()
        {
            float step = Time.unscaledDeltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var spark = live[i];
                spark.Age += step;
                if (spark.Picture == null) { live.RemoveAt(i); continue; }
                if (spark.Age >= spark.Life)
                {
                    Object.Destroy(spark.Picture.gameObject);
                    live.RemoveAt(i);
                    continue;
                }
                float left = 1 - spark.Age / spark.Life;
                spark.Speed.y -= 9 * step;
                spark.Picture.transform.position += (Vector3)(spark.Speed * step);
                spark.Picture.transform.localScale = spark.Speed.x == 0 ? spark.Size * (2 - left) : spark.Size * left;
                spark.Picture.color = new Color(spark.Colour.r, spark.Colour.g, spark.Colour.b, left);
            }
        }
    }
}
