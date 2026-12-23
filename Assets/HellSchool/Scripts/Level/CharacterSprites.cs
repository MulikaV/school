using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public enum HairStyle { Short, Long, Ponytail, Bald, Bun }

    [Flags]
    public enum Accessory
    {
        None = 0,
        Backpack = 1,
        Glasses = 2,
        Tie = 4,
        Whistle = 8,
        Cap = 16,
        Clipboard = 32,
        Beard = 64,
    }

    /// <summary>Directions a person can be drawn in. Left is the mirrored Right sprite.</summary>
    public enum CharacterFacing { Down, Up, Right, Left }

    /// <summary>How one person looks. Plain data, see <see cref="CharacterSprites"/>.</summary>
    [Serializable]
    public struct CharacterLook
    {
        public Color32 skin;
        public Color32 hair;
        public HairStyle hairStyle;
        public Color32 shirt;
        /// <summary>Trousers, or the skirt / dress when <see cref="skirt"/> is set.</summary>
        public Color32 trousers;
        public bool skirt;
        public Accessory accessory;
        /// <summary>Backpack or cap colour.</summary>
        public Color32 accent;
        /// <summary>About 0.8 for children, 1 for adults.</summary>
        public float bodyScale;
        /// <summary>One pixel wider shoulders.</summary>
        public bool wide;

        public bool Has(Accessory a) => (accessory & a) != 0;

        /// <summary>The hero Лео: brown hair, red hoodie, jeans, backpack.</summary>
        public static CharacterLook Leo => new CharacterLook
        {
            skin = new Color32(244, 200, 160, 255),
            hair = new Color32(128, 76, 40, 255),
            hairStyle = HairStyle.Short,
            shirt = new Color32(222, 52, 48, 255),
            trousers = new Color32(62, 100, 170, 255),
            accessory = Accessory.Backpack,
            accent = new Color32(52, 62, 84, 255),
            bodyScale = 0.85f,
        };

        public static CharacterLook Zoe => new CharacterLook
        {
            skin = new Color32(236, 184, 140, 255),
            hair = new Color32(58, 36, 52, 255),
            hairStyle = HairStyle.Ponytail,
            shirt = new Color32(250, 190, 40, 255),
            trousers = new Color32(70, 60, 110, 255),
            accessory = Accessory.Backpack,
            accent = new Color32(30, 130, 130, 255),
            bodyScale = 0.85f,
        };
    }

    /// <summary>
    /// Draws top-down (slightly 3/4) pixel-art people from code. Frames are 32x34 pixels,
    /// light comes from the top left, every figure has a dark 1px outline. Sprites are cached per look.
    /// </summary>
    public static class CharacterSprites
    {
        public const int FrameWidth = 32;
        public const int FrameHeight = 34;
        public const float PixelsPerUnit = 28f;
        /// <summary>Pivot height above the bottom of the frame: the transform position of a person.</summary>
        const int PivotPixels = 9;

        public const int FrameIdle = 0;
        public const int FrameStepA = 1;
        public const int FrameStepB = 2;
        public const int FrameSit = 3;
        const int FrameCount = 4;

        /// <summary>Local offset of the shadow sprite below a person's position, in world units.</summary>
        public const float ShadowOffsetY = -0.22f;

        const int FootRow = 31; // last shoe row, counted from the top

        static readonly Color32 Outline = new Color32(42, 28, 40, 255);
        static readonly Color32 Shoe = new Color32(58, 44, 48, 255);
        static readonly Color32 White = new Color32(245, 245, 240, 255);
        static readonly Color32 Gold = new Color32(250, 206, 60, 255);
        static readonly Color32 Silver = new Color32(205, 212, 224, 255);
        static readonly Color32 TieRed = new Color32(196, 42, 52, 255);
        static readonly Color32 Board = new Color32(176, 120, 66, 255);
        static readonly Color32 Lens = new Color32(188, 226, 240, 255);

        static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();
        static Sprite shadow;

        /// <summary>Sprite of a person. For <see cref="CharacterFacing.Left"/> returns the Right one (use flipX).</summary>
        public static Sprite Get(CharacterLook look, CharacterFacing facing, int frame) =>
            Get(GetSet(look), facing, frame);

        /// <summary>Picks a frame from a set returned by <see cref="GetSet"/> (no allocation).</summary>
        public static Sprite Get(Sprite[] sprites, CharacterFacing facing, int frame)
        {
            if (facing == CharacterFacing.Left) facing = CharacterFacing.Right;
            return sprites[(int)facing * FrameCount + Mathf.Clamp(frame, 0, FrameCount - 1)];
        }

        /// <summary>All frames of one look, generated once and cached. Fetch once per character, not per frame.</summary>
        public static Sprite[] GetSet(CharacterLook look)
        {
            string key = Key(look);
            if (!Cache.TryGetValue(key, out var sprites) || sprites[0] == null)
            {
                sprites = new Sprite[3 * FrameCount];
                for (int f = 0; f < 3; f++)
                    for (int i = 0; i < FrameCount; i++)
                        sprites[f * FrameCount + i] = ToSprite(new Painter(look, i).Draw((CharacterFacing)f));
                Cache[key] = sprites;
            }
            return sprites;
        }

        /// <summary>Soft ellipse drawn under every person.</summary>
        public static Sprite Shadow
        {
            get
            {
                if (shadow != null) return shadow;
                const int w = 20, h = 9;
                var pixels = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x - (w - 1) * 0.5f) / (w * 0.5f);
                        float dy = (y - (h - 1) * 0.5f) / (h * 0.5f);
                        float d = dx * dx + dy * dy;
                        byte a = d > 1f ? (byte)0 : d > 0.55f ? (byte)45 : (byte)80;
                        pixels[y * w + x] = new Color32(20, 10, 30, a);
                    }
                var tex = NewTexture(w, h, pixels);
                shadow = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit);
                shadow.hideFlags = HideFlags.HideAndDontSave;
                return shadow;
            }
        }

        static string Key(CharacterLook l) =>
            string.Concat(l.skin.ToString(), l.hair.ToString(), ((int)l.hairStyle).ToString(), l.shirt.ToString(),
                l.trousers.ToString(), l.skirt ? "s" : "t", ((int)l.accessory).ToString(), l.accent.ToString(),
                l.bodyScale.ToString("F2"), l.wide ? "w" : "n");

        static Texture2D NewTexture(int w, int h, Color32[] pixels)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        // pixels are stored top row first; textures want the bottom row first
        static Sprite ToSprite(Color32[] topDown)
        {
            var flipped = new Color32[topDown.Length];
            for (int y = 0; y < FrameHeight; y++)
                Array.Copy(topDown, y * FrameWidth, flipped, (FrameHeight - 1 - y) * FrameWidth, FrameWidth);
            var tex = NewTexture(FrameWidth, FrameHeight, flipped);
            var sprite = Sprite.Create(tex, new Rect(0, 0, FrameWidth, FrameHeight),
                new Vector2(0.5f, (float)PivotPixels / FrameHeight), PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static Color32 Mul(Color32 c, float f) => new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * f), 0, 255), 255);

        /// <summary>Draws one frame. Coordinates: x to the right, y DOWN from the top of the frame.</summary>
        sealed class Painter
        {
            const float Cx = 15.5f;

            readonly CharacterLook look;
            readonly Color32[] px = new Color32[FrameWidth * FrameHeight];
            readonly bool sitting;
            readonly int step;      // 0 idle, 1 step A, 2 step B
            readonly bool small;
            readonly int legTop;    // first leg row
            readonly int torsoTop;  // first torso row (already includes the walking bob)
            readonly int halfW;     // half of the torso width
            readonly float rx, ry, headCy;

            public Painter(CharacterLook look, int frame)
            {
                this.look = look;
                sitting = frame == FrameSit;
                step = sitting ? 0 : frame;
                float s = look.bodyScale > 0f ? look.bodyScale : 1f;
                small = s < 0.9f;
                int torsoH = Mathf.RoundToInt(9f * s);
                int legH = Mathf.RoundToInt(6f * s);
                rx = 7f * (1f + s) * 0.5f;
                ry = rx * 0.95f;
                halfW = Mathf.RoundToInt(6f * s) + (look.wide ? 1 : 0);
                legTop = FootRow - legH + 1;
                int bob = step != 0 ? 1 : 0;
                torsoTop = legTop - torsoH - bob;
                headCy = torsoTop - rx + 2.5f;
            }

            public Color32[] Draw(CharacterFacing facing)
            {
                if (facing == CharacterFacing.Right) DrawSide();
                else DrawFrontOrBack(facing == CharacterFacing.Down);
                AddOutline();
                return px;
            }

            // ------------------------------------------------------------ primitives

            void Set(int x, int y, Color32 c)
            {
                if (x < 0 || y < 0 || x >= FrameWidth || y >= FrameHeight) return;
                px[y * FrameWidth + x] = c;
            }

            void Fill(int x0, int y0, int x1, int y1, Color32 c)
            {
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        Set(x, y, c);
            }

            /// <summary>Fills a mask: lit top-left edge, shaded bottom-right edge.</summary>
            void Part(Func<int, int, bool> mask, Color32 color)
            {
                for (int y = 0; y < FrameHeight; y++)
                    for (int x = 0; x < FrameWidth; x++)
                    {
                        if (!mask(x, y)) continue;
                        float f = 1f;
                        if (!mask(x + 1, y) || !mask(x, y + 1)) f = 0.74f;
                        else if (!mask(x - 1, y) || !mask(x, y - 1)) f = 1.18f;
                        Set(x, y, Mul(color, f));
                    }
            }

            /// <summary>Box with cut corners.</summary>
            void Block(int x0, int y0, int x1, int y1, Color32 color)
            {
                if (x1 < x0 || y1 < y0) return;
                bool round = x1 - x0 > 2 && y1 - y0 > 2;
                Part((x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1
                               && !(round && (x == x0 || x == x1) && (y == y0 || y == y1)), color);
            }

            static bool InEllipse(int x, int y, float cx, float cy, float ex, float ey)
            {
                float dx = (x - cx) / ex, dy = (y - cy) / ey;
                return dx * dx + dy * dy <= 1f;
            }

            void Ellipse(float cx, float cy, float ex, float ey, Color32 color) =>
                Part((x, y) => InEllipse(x, y, cx, cy, ex, ey), color);

            bool InHead(int x, int y) => InEllipse(x, y, Cx, headCy, rx, ry);

            void AddOutline()
            {
                var source = (Color32[])px.Clone();
                bool Opaque(int x, int y) =>
                    x >= 0 && y >= 0 && x < FrameWidth && y < FrameHeight && source[y * FrameWidth + x].a != 0;
                for (int y = 0; y < FrameHeight; y++)
                    for (int x = 0; x < FrameWidth; x++)
                        if (!Opaque(x, y) && (Opaque(x - 1, y) || Opaque(x + 1, y) || Opaque(x, y - 1) || Opaque(x, y + 1)))
                            Set(x, y, Outline);
            }

            // ------------------------------------------------------------ front / back

            void DrawFrontOrBack(bool front)
            {
                int tx0 = 16 - halfW, tx1 = 15 + halfW;
                int torsoBottom = legTop - 1;
                int armW = small ? 2 : 3;

                // peeking sides of the backpack, behind everything
                if (front && look.Has(Accessory.Backpack))
                    Block(tx0 - armW - 1, torsoTop + 2, tx1 + armW + 1, torsoBottom - 2, look.accent);
                if (look.hairStyle == HairStyle.Ponytail && front)
                    Ellipse(Cx + rx - 0.5f, headCy + 3f, 2.2f, 3.8f, look.hair);

                if (!sitting)
                {
                    int legW = small ? 3 : 4;
                    for (int side = 0; side < 2; side++)
                    {
                        int ext = 0;
                        if (step != 0) ext = (step == 1) == (side == 0) ? 1 : -2;
                        int x0 = side == 0 ? 15 - legW : 17;
                        int foot = FootRow + ext;
                        Block(x0, legTop - 1, x0 + legW - 1, foot - 2, look.skirt ? look.skin : look.trousers);
                        Fill(x0, foot - 1, x0 + legW - 1, foot, Shoe);
                    }
                }

                // arms swing opposite to each other
                for (int side = 0; side < 2; side++)
                {
                    int swing = step == 0 ? 0 : (step == 1) == (side == 0) ? -1 : 1;
                    int x0 = side == 0 ? tx0 - armW : tx1 + 1;
                    int bottom = torsoBottom + swing;
                    Block(x0, torsoTop + 1, x0 + armW - 1, bottom, Mul(look.shirt, 0.92f));
                    Fill(x0, bottom - 1, x0 + armW - 1, bottom, look.skin);
                }

                Block(tx0, torsoTop, tx1, torsoBottom, look.shirt);
                if (look.skirt && !sitting) Skirt(tx0, tx1, torsoBottom);

                int chin = Mathf.FloorToInt(headCy + ry) + 1; // first row visible below the head

                if (front)
                {
                    if (look.Has(Accessory.Tie))
                    {
                        Fill(13, chin, 18, chin, White);
                        Fill(15, chin, 16, torsoBottom - 1, TieRed);
                    }
                    if (look.Has(Accessory.Whistle))
                    {
                        Set(12, chin, White); Set(13, chin + 1, White); Set(14, chin + 2, White);
                        Set(19, chin, White); Set(18, chin + 1, White); Set(17, chin + 2, White);
                        Fill(15, chin + 2, 16, chin + 3, Silver);
                    }
                    if (look.Has(Accessory.Backpack))
                    {
                        Fill(tx0 + 2, torsoTop, tx0 + 2, torsoBottom - 2, Mul(look.accent, 0.9f));
                        Fill(tx1 - 2, torsoTop, tx1 - 2, torsoBottom - 2, Mul(look.accent, 0.9f));
                    }
                }
                else if (look.Has(Accessory.Backpack))
                {
                    Block(tx0 + 1, torsoTop + 1, tx1 - 1, torsoBottom, look.accent);
                    Fill(tx0 + 2, torsoBottom - 3, tx1 - 2, torsoBottom - 3, Mul(look.accent, 0.65f));
                    Fill(15, torsoBottom - 2, 16, torsoBottom - 2, Silver);
                }

                if (front) HeadFront(); else HeadBack();

                if (front && look.Has(Accessory.Clipboard))
                {
                    int x0 = tx1 - 1;
                    Block(x0, chin, x0 + 5, torsoBottom + 2, Board);
                    Fill(x0 + 1, chin + 2, x0 + 4, torsoBottom + 1, White);
                    Fill(x0 + 2, chin, x0 + 3, chin, Silver);
                    Fill(x0 + 2, chin + 3, x0 + 3, chin + 3, Mul(Silver, 0.7f));
                }
            }

            void Skirt(int tx0, int tx1, int torsoBottom)
            {
                int top = torsoBottom - 1;
                int bottom = legTop + Mathf.Max(1, (FootRow - legTop) / 2);
                Part((x, y) => y >= top && y <= bottom && x >= tx0 - (y - top) / 2 && x <= tx1 + (y - top) / 2,
                    look.trousers);
            }

            void Hair(Func<float, float, bool> region)
            {
                Part((x, y) => InHead(x, y) && region(x - Cx, y - headCy), look.hair);
                // highlight arc on the lit side
                for (int y = 0; y < FrameHeight; y++)
                    for (int x = 0; x < FrameWidth; x++)
                    {
                        float dx = x - Cx, dy = y - headCy;
                        if (!InHead(x, y) || !region(dx, dy) || dx > -1f || dy > -1f) continue;
                        float d = dx * dx / (rx * rx) + dy * dy / (ry * ry);
                        if (d > 0.3f && d < 0.6f) Set(x, y, Mul(look.hair, 1.4f));
                    }
            }

            void ScalpShine()
            {
                int x = Mathf.RoundToInt(Cx - rx * 0.4f), y = Mathf.RoundToInt(headCy - ry * 0.5f);
                Fill(x, y, x + 1, y, Mul(look.skin, 1.15f));
                Set(x, y + 1, Mul(look.skin, 1.15f));
            }

            void HeadFront()
            {
                Ellipse(Cx, headCy, rx, ry, look.skin);
                int eyeY = Mathf.RoundToInt(headCy + 2f);

                switch (look.hairStyle)
                {
                    case HairStyle.Bald:
                        ScalpShine();
                        Hair((dx, dy) => Mathf.Abs(dx) > rx - 2f && dy > -2f && dy < 3f);
                        break;
                    case HairStyle.Long:
                        Hair((dx, dy) => dy < -0.5f || Mathf.Abs(dx) > rx - 2f);
                        Block(Mathf.RoundToInt(Cx - rx - 0.5f), eyeY - 2, Mathf.RoundToInt(Cx - rx + 1.5f),
                            Mathf.RoundToInt(headCy + ry) + 3, look.hair);
                        Block(Mathf.RoundToInt(Cx + rx - 1.5f), eyeY - 2, Mathf.RoundToInt(Cx + rx + 0.5f),
                            Mathf.RoundToInt(headCy + ry) + 3, look.hair);
                        break;
                    case HairStyle.Bun:
                        Hair((dx, dy) => dy < -0.5f || (Mathf.Abs(dx) > rx - 1.8f && dy < 2f));
                        Ellipse(Cx, headCy - ry + 0.5f, 3.2f, 2.8f, Mul(look.hair, 1.08f));
                        break;
                    default: // short and ponytail, with a slightly slanted fringe
                        Hair((dx, dy) => dy < -0.5f + (dx > 1f ? 1f : 0f) || (Mathf.Abs(dx) > rx - 1.6f && dy < 2f));
                        break;
                }

                var eye = new Color32(48, 30, 36, 255);
                if (look.Has(Accessory.Glasses))
                {
                    var frame = new Color32(40, 34, 50, 255);
                    foreach (int x0 in new[] { 10, 18 })
                    {
                        Fill(x0, eyeY - 1, x0 + 3, eyeY + 2, frame);
                        Fill(x0 + 1, eyeY, x0 + 2, eyeY + 1, Lens);
                    }
                    Fill(14, eyeY, 17, eyeY, frame);
                    Fill(12, eyeY, 12, eyeY + 1, eye);
                    Fill(19, eyeY, 19, eyeY + 1, eye);
                }
                else
                {
                    Fill(12, eyeY, 12, eyeY + 1, eye);
                    Fill(19, eyeY, 19, eyeY + 1, eye);
                }

                int mouthY = eyeY + 3;
                if (look.Has(Accessory.Beard))
                {
                    Part((x, y) => InHead(x, y) && y >= mouthY - 1 && Mathf.Abs(x - Cx) < rx - 1.5f, look.hair);
                    Fill(15, mouthY, 16, mouthY, Mul(look.skin, 0.7f));
                }
                else
                {
                    Fill(15, mouthY, 16, mouthY, Mul(look.skin, 0.68f));
                }

                if (look.Has(Accessory.Cap))
                {
                    Part((x, y) => InEllipse(x, y, Cx, headCy - 1f, rx + 0.5f, ry) && y < headCy - 1f, look.accent);
                    int brim = Mathf.RoundToInt(headCy - 1f);
                    Fill(Mathf.RoundToInt(Cx - rx + 0.5f), brim, Mathf.RoundToInt(Cx + rx - 0.5f), brim + 1,
                        Mul(look.accent, 0.55f));
                    Fill(15, brim - 3, 16, brim - 2, Gold);
                }
            }

            void HeadBack()
            {
                Ellipse(Cx, headCy, rx, ry, look.skin);
                switch (look.hairStyle)
                {
                    case HairStyle.Bald:
                        ScalpShine();
                        Hair((dx, dy) => dy > 0f && dy < ry - 1.5f && (Mathf.Abs(dx) > rx - 4f || dy > 2f));
                        break;
                    case HairStyle.Long:
                        Hair((dx, dy) => true);
                        Block(Mathf.RoundToInt(Cx - rx + 0.5f), Mathf.RoundToInt(headCy),
                            Mathf.RoundToInt(Cx + rx - 0.5f), Mathf.RoundToInt(headCy + ry) + 3, look.hair);
                        break;
                    case HairStyle.Bun:
                        Hair((dx, dy) => dy < ry - 2f);
                        Ellipse(Cx, headCy - 1f, 3.4f, 3f, Mul(look.hair, 1.08f));
                        break;
                    case HairStyle.Ponytail:
                        Hair((dx, dy) => dy < ry - 2f);
                        Ellipse(Cx, headCy + 5f, 2.6f, 5f, look.hair);
                        Fill(14, Mathf.RoundToInt(headCy + 1f), 17, Mathf.RoundToInt(headCy + 1f), TieRed);
                        break;
                    default:
                        Hair((dx, dy) => dy < ry - 2f);
                        break;
                }

                if (look.Has(Accessory.Cap))
                {
                    Part((x, y) => InEllipse(x, y, Cx, headCy - 1f, rx + 0.5f, ry) && y < headCy + 1f, look.accent);
                    int band = Mathf.RoundToInt(headCy);
                    Fill(14, band, 17, band, Mul(look.accent, 0.55f));
                }
            }

            // ------------------------------------------------------------ profile (facing right)

            void DrawSide()
            {
                int hs = Mathf.Max(3, halfW - 2);
                int tx0 = 16 - hs, tx1 = 15 + hs;
                int torsoBottom = legTop - 1;

                if (look.Has(Accessory.Backpack))
                    Block(tx0 - 4, torsoTop + 1, tx0 + 1, torsoBottom - 1, look.accent);

                if (!sitting)
                {
                    int stride = step == 0 ? 0 : 3;
                    // far leg first (darker), then the near one
                    for (int leg = 0; leg < 2; leg++)
                    {
                        bool near = leg == 1;
                        int dir = (step == 1) == near ? 1 : -1;
                        int x0 = 14 + dir * stride;
                        int foot = FootRow - (step != 0 && dir < 0 ? 1 : 0);
                        Color32 cloth = look.skirt ? look.skin : look.trousers;
                        Block(x0, legTop - 1, x0 + 3, foot - 2, near ? cloth : Mul(cloth, 0.75f));
                        Fill(x0, foot - 1, x0 + 4, foot, near ? Shoe : Mul(Shoe, 0.75f));
                    }
                }

                Block(tx0, torsoTop, tx1, torsoBottom, look.shirt);
                if (look.skirt && !sitting) Skirt(tx0, tx1, torsoBottom);

                int chin = Mathf.FloorToInt(headCy + ry) + 1;
                if (look.Has(Accessory.Tie)) Fill(tx1 - 1, chin, tx1 - 1, torsoBottom - 1, TieRed);
                if (look.Has(Accessory.Whistle))
                {
                    Set(tx1 - 2, chin, White); Set(tx1 - 1, chin + 1, White);
                    Fill(tx1, chin + 2, tx1 + 1, chin + 3, Silver);
                }

                int swing = step == 0 ? 0 : step == 1 ? -2 : 2;
                int ax = 14 + swing;
                Block(ax, torsoTop + 1, ax + 2, torsoBottom, Mul(look.shirt, 0.86f));
                Fill(ax, torsoBottom - 1, ax + 2, torsoBottom, look.skin);

                HeadSide();

                if (look.Has(Accessory.Clipboard))
                {
                    Block(tx1, chin, tx1 + 4, torsoBottom + 2, Board);
                    Fill(tx1 + 1, chin + 2, tx1 + 3, torsoBottom + 1, White);
                }
            }

            void HeadSide()
            {
                Ellipse(Cx, headCy, rx, ry, look.skin);
                int eyeY = Mathf.RoundToInt(headCy + 2f);
                int eyeX = Mathf.RoundToInt(Cx + rx - 3f);
                // nose: one pixel past the head outline on its row
                int noseX = FrameWidth - 1;
                while (noseX > 0 && !InHead(noseX, eyeY + 1)) noseX--;
                Set(noseX + 1, eyeY + 1, look.skin);

                switch (look.hairStyle)
                {
                    case HairStyle.Bald:
                        ScalpShine();
                        Hair((dx, dy) => dx < 0f && dy > -1f && dy < 3f);
                        break;
                    case HairStyle.Long:
                        Hair((dx, dy) => dy < -0.5f || dx < 0.5f);
                        Block(Mathf.RoundToInt(Cx - rx + 0.5f), Mathf.RoundToInt(headCy), 15,
                            Mathf.RoundToInt(headCy + ry) + 3, look.hair);
                        break;
                    case HairStyle.Ponytail:
                        Hair((dx, dy) => dy < -0.5f || (dx < -0.5f && dy < ry - 2f));
                        Ellipse(Cx - rx - 0.5f, headCy + 3f, 2.6f, 4.2f, look.hair);
                        Fill(Mathf.RoundToInt(Cx - rx), eyeY - 2, Mathf.RoundToInt(Cx - rx) + 1, eyeY - 2, TieRed);
                        break;
                    case HairStyle.Bun:
                        Hair((dx, dy) => dy < -0.5f || (dx < -0.5f && dy < ry - 2f));
                        Ellipse(Cx - rx + 1f, headCy - 3f, 3f, 3f, Mul(look.hair, 1.08f));
                        break;
                    default:
                        Hair((dx, dy) => dy < -0.5f || (dx < -0.5f && dy < ry - 2f));
                        break;
                }

                var eye = new Color32(48, 30, 36, 255);
                if (look.Has(Accessory.Glasses))
                {
                    var frame = new Color32(40, 34, 50, 255);
                    Fill(eyeX - 1, eyeY - 1, eyeX + 2, eyeY + 2, frame);
                    Fill(eyeX, eyeY, eyeX + 1, eyeY + 1, Lens);
                    Fill(eyeX - 5, eyeY, eyeX - 2, eyeY, frame);
                }
                Fill(eyeX, eyeY, eyeX, eyeY + 1, eye);

                int mouthY = eyeY + 3;
                if (look.Has(Accessory.Beard))
                    Part((x, y) => InHead(x, y) && y >= mouthY - 1 && x > Cx - 1f, look.hair);
                else
                    Fill(eyeX, mouthY, eyeX + 1, mouthY, Mul(look.skin, 0.68f));

                if (look.Has(Accessory.Cap))
                {
                    Part((x, y) => InEllipse(x, y, Cx, headCy - 1f, rx + 0.5f, ry) && y < headCy - 1f, look.accent);
                    int brim = Mathf.RoundToInt(headCy - 1f);
                    Fill(Mathf.RoundToInt(Cx + 1f), brim, Mathf.RoundToInt(Cx + rx + 3f), brim + 1,
                        Mul(look.accent, 0.55f));
                    Fill(Mathf.RoundToInt(Cx + 3f), brim - 3, Mathf.RoundToInt(Cx + 3f) + 1, brim - 2, Gold);
                }
            }
        }
    }
}
