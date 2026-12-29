using System;
using System.Collections.Generic;

namespace CoopTool
{
    static class NameLayout
    {
        const float Gap = 0.02f;

        internal struct Box
        {
            public float X, Y, Width, Height;
            public Box(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
        }

        internal static void Arrange(List<Box> boxes)
        {
            for (int i = 1; i < boxes.Count; i++)
            {
                var box = boxes[i];
                bool moved = true;
                while (moved)
                {
                    moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        var other = boxes[j];
                        float apart = (box.Height + other.Height) / 2 + Gap;
                        if (Math.Abs(box.X - other.X) >= (box.Width + other.Width) / 2 + Gap ||
                            Math.Abs(box.Y - other.Y) >= apart - 0.0001f) continue;
                        box.Y = other.Y + apart;
                        moved = true;
                    }
                }
                boxes[i] = box;
            }
        }
    }
}
