using System;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Builds tiny sprites from generated textures (no binary assets in the repo).
    /// pixelsPerUnit equals the texture size, so every sprite is exactly 1x1 world units.
    /// </summary>
    public static class ProceduralSprites
    {
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        /// <summary>Creates a size x size sprite; paint(x, y) returns the colour of pixel (x, y), y = 0 is the bottom.</summary>
        public static Sprite Make(int size, Func<int, int, Color32> paint)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = paint(x, y);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>Flat colour with a slightly darker 1px border so neighbouring tiles read as a grid.</summary>
        public static Sprite Solid(int size, Color32 fill, Color32 border)
        {
            return Make(size, (x, y) =>
                x == 0 || y == 0 || x == size - 1 || y == size - 1 ? border : fill);
        }

        /// <summary>Filled circle with a small "nose" on the right (+X) side showing facing direction.</summary>
        public static Sprite CircleWithNose(int size, Color32 body, Color32 outline, Color32 nose)
        {
            float c = (size - 1) * 0.5f;
            float r = size * 0.5f - 1.5f;
            return Make(size, (x, y) =>
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // nose: small disc near the right edge
                float nx = x - (c + r * 0.6f);
                if (nx * nx + dy * dy <= size * size * 0.018f) return nose;
                if (d <= r - 1.2f) return body;
                if (d <= r) return outline;
                return Clear;
            });
        }

        /// <summary>Hollow ring, used as the "tapped here" marker.</summary>
        public static Sprite Ring(int size, Color32 color)
        {
            float c = (size - 1) * 0.5f;
            float r = size * 0.5f - 1f;
            return Make(size, (x, y) =>
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                return d <= r && d >= r - 2f ? color : Clear;
            });
        }
    }
}
