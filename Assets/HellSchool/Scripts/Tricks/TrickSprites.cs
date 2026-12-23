using UnityEngine;

namespace HellSchool
{
    /// <summary>Generated 16x16 sprites of items, traps and props of part B (cached, no binary assets).</summary>
    public static class TrickSprites
    {
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 Edge = new Color32(42, 28, 40, 255);
        static readonly Sprite[] icons = new Sprite[7];
        static Sprite puddle, tray, water, alarm, car;

        static Color32 Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static float Ellipse(int x, int y, float cx, float cy, float rx, float ry) =>
            (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry);

        static bool Inside(int x, int y, int x0, int y0, int x1, int y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        /// <summary>Icon of an item kind: inventory slot, pickup on the floor, placed object.</summary>
        public static Sprite Icon(ItemKind kind)
        {
            int i = (int)kind;
            if (icons[i] == null) icons[i] = ProceduralSprites.Make(16, (x, y) => Paint(kind, x, y));
            return icons[i];
        }

        static Color32 Paint(ItemKind kind, int x, int y)
        {
            Color32 main = ItemDefinition.Get(kind).Color;
            switch (kind)
            {
                case ItemKind.Ball:
                case ItemKind.Coin:
                {
                    float d = Ellipse(x, y, 7.5f, 7.5f, 6.5f, 6.5f);
                    if (d > 1f) return Clear;
                    if (d > 0.72f) return Edge;
                    bool mark = kind == ItemKind.Ball ? x == y || x + y == 15 : Inside(x, y, 7, 4, 8, 11);
                    return mark ? Rgb(120, 70, 30) : main;
                }
                case ItemKind.Phone:
                    if (!Inside(x, y, 4, 1, 11, 14)) return Clear;
                    if (x == 4 || x == 11 || y == 1 || y == 14) return Edge;
                    return Inside(x, y, 5, 4, 10, 12) ? Rgb(150, 220, 250) : main;
                case ItemKind.Soap:
                {
                    float d = Ellipse(x, y, 7.5f, 6.5f, 7f, 4.5f);
                    if (Ellipse(x, y, 11f, 12f, 2f, 2f) <= 1f) return Rgb(255, 255, 255);
                    return d > 1f ? Clear : d > 0.7f ? Edge : main;
                }
                case ItemKind.Glue:
                    if (Inside(x, y, 6, 12, 9, 14)) return Rgb(220, 70, 60);
                    if (!Inside(x, y, 4, 1, 11, 11)) return Clear;
                    if (x == 4 || x == 11 || y == 1 || y == 11) return Edge;
                    return y >= 4 && y <= 7 ? Rgb(240, 150, 60) : main;
                case ItemKind.Duck:
                    if (Inside(x, y, 12, 9, 14, 10)) return Rgb(240, 130, 40);
                    if (x == 10 && y == 11) return Edge;
                    if (Ellipse(x, y, 9.5f, 10f, 3f, 3f) <= 1f) return main;
                    return Ellipse(x, y, 7f, 5f, 6f, 4f) <= 1f ? main : Clear;
                default: // bucket
                    if (y >= 11 && y <= 14 && Ellipse(x, y, 7.5f, 10f, 5.5f, 4.5f) <= 1f &&
                        Ellipse(x, y, 7.5f, 10f, 4.3f, 3.3f) > 1f) return Edge;
                    if (!Inside(x, y, 3, 1, 12, 10)) return Clear;
                    return x == 3 || x == 12 || y == 1 || y == 10 ? Edge : main;
            }
        }

        public static Sprite Puddle
        {
            get
            {
                if (puddle == null)
                    puddle = ProceduralSprites.Make(16, (x, y) =>
                    {
                        float d = Mathf.Min(Ellipse(x, y, 7f, 7f, 7f, 5f), Ellipse(x, y, 10f, 10f, 5f, 4f));
                        if (d > 1f) return Clear;
                        return d > 0.6f ? new Color32(90, 160, 220, 220) : new Color32(150, 210, 250, 200);
                    });
                return puddle;
            }
        }

        public static Sprite Tray
        {
            get
            {
                if (tray == null)
                    tray = ProceduralSprites.Make(16, (x, y) =>
                    {
                        if (!Inside(x, y, 1, 3, 14, 12)) return Clear;
                        if (x == 1 || x == 14 || y == 3 || y == 12) return Edge;
                        if (Ellipse(x, y, 5.5f, 7.5f, 2.8f, 2.8f) <= 1f) return Rgb(250, 250, 250);
                        if (Inside(x, y, 10, 6, 12, 9)) return Rgb(220, 70, 60);
                        return Rgb(150, 100, 70);
                    });
                return tray;
            }
        }

        /// <summary>Running water over a sink.</summary>
        public static Sprite Water
        {
            get
            {
                if (water == null)
                    water = ProceduralSprites.Make(16, (x, y) =>
                    {
                        if (x >= 7 && x <= 8 && y >= 5 && y <= 14) return Rgb(40, 130, 230);
                        float d = Ellipse(x, y, 7.5f, 4f, 6f, 3f);
                        return d <= 1f && d > 0.45f ? Rgb(90, 180, 250) : Clear;
                    });
                return water;
            }
        }

        /// <summary>Leo's radio-controlled car, driving to the right.</summary>
        public static Sprite Car
        {
            get
            {
                if (car == null)
                    car = ProceduralSprites.Make(16, (x, y) =>
                    {
                        if ((x >= 2 && x <= 4 || x >= 11 && x <= 13) && (y == 3 || y == 12)) return Edge; // wheels
                        if (!Inside(x, y, 1, 4, 14, 11)) return Clear;
                        if (x == 1 || x == 14 || y == 4 || y == 11) return Edge;
                        if (Inside(x, y, 8, 6, 10, 9)) return Rgb(150, 215, 245);
                        return y == 7 || y == 8 ? Rgb(255, 255, 255) : Rgb(226, 50, 46);
                    });
                return car;
            }
        }

        public static Sprite Alarm
        {
            get
            {
                if (alarm == null)
                    alarm = ProceduralSprites.Make(16, (x, y) =>
                    {
                        if (!Inside(x, y, 3, 3, 12, 12)) return Clear;
                        if (x == 3 || x == 12 || y == 3 || y == 12) return Edge;
                        return Ellipse(x, y, 7.5f, 7.5f, 3f, 3f) <= 1f ? Rgb(255, 255, 255) : Rgb(220, 40, 40);
                    });
                return alarm;
            }
        }
    }
}
