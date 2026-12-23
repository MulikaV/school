using UnityEngine;

namespace HellSchool
{
    /// <summary>Generated sprites of the hiding and item objects (no binary assets).</summary>
    public static class StealthSprites
    {
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static Sprite box, eye;

        public static Sprite Box
        {
            get
            {
                if (box == null)
                    box = ProceduralSprites.Make(16, (x, y) =>
                    {
                        if (x < 1 || x > 14 || y < 1 || y > 14) return Clear;
                        if (x == 1 || x == 14 || y == 1 || y == 14) return new Color32(92, 62, 34, 255);
                        if (y == 8 && x >= 5 && x <= 10) return new Color32(40, 28, 24, 255); // peephole
                        if (x == 7 || x == 8) return new Color32(228, 196, 130, 255);         // tape
                        return y > 10 ? new Color32(214, 168, 108, 255) : new Color32(188, 142, 88, 255);
                    });
                return box;
            }
        }

        public static Sprite CrossedEye
        {
            get
            {
                if (eye == null)
                {
                    // 32 px texture scaled down to 1 unit; the drawing itself is about half a cell
                    eye = ProceduralSprites.Make(32, (x, y) =>
                    {
                        float dx = x - 15.5f, dy = y - 15.5f;
                        if (Mathf.Abs(dx) <= 9f && Mathf.Abs(dx - dy) <= 1.5f) return new Color32(230, 70, 70, 255);
                        float outline = (dx * dx) / 81f + (dy * dy) / 30f;
                        if (outline > 1f) return Clear;
                        if (outline > 0.6f || dx * dx + dy * dy <= 8f) return new Color32(40, 34, 58, 255);
                        return new Color32(255, 255, 255, 255);
                    });
                }
                return eye;
            }
        }

        public static Sprite Dot(Color32 color) =>
            ProceduralSprites.Make(16, (x, y) =>
            {
                float d = (x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f);
                return d > 22f ? Clear : d > 14f ? new Color32(42, 28, 40, 255) : color;
            });
    }
}
