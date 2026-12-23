using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Minimal IMGUI HUD: level name, goal, timer, controls hint, "Checkpoint" toast, messages of the level,
    /// the partner (where, caught, being freed), pause menu (Esc) and the win screen; action and crouch buttons, two item slots,
    /// hints above the player and the peek vignette inside a hiding spot. Scales with screen size for phones.
    /// </summary>
    public class Hud2D : MonoBehaviour
    {
        const float ToastSeconds = 1.5f;

        const float ActionSize = 100f;
        const float CrouchSize = 66f;
        const float SlotSize = 72f;

        // Rects of the buttons drawn last frame, in IMGUI screen pixels (y down); read by IsOverUi.
        static readonly List<Rect> buttonRects = new List<Rect>();

        /// <summary>True if a pointer at this screen position (y up) is over a HUD button,
        /// so the player should not walk there.</summary>
        public static bool IsOverUi(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var rect in buttonRects)
                if (rect.Contains(p)) return true;
            return false;
        }

        LevelBuilder2D level;
        GameManager2D gm;
        float toastUntil;
        float scale = 1f;
        Texture2D circleTexture, vignetteTexture;
        GUIStyle roundStyle, slotStyle, messageStyle;

        GUIStyle titleStyle, hintStyle, bigStyle, toastStyle, buttonStyle, caughtStyle;

        public void Init(LevelBuilder2D builder)
        {
            level = builder;
            gm = GameManager2D.Instance;
            if (gm != null) gm.CheckpointReached += OnCheckpoint;
        }

        void OnDestroy()
        {
            if (gm != null) gm.CheckpointReached -= OnCheckpoint;
            if (circleTexture != null) Destroy(circleTexture);
            if (vignetteTexture != null) Destroy(vignetteTexture);
            buttonRects.Clear();
        }

        void OnCheckpoint()
        {
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        void BuildStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = Color.white;
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bigStyle.normal.textColor = Color.white;
            toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            toastStyle.normal.textColor = new Color(1f, 0.9f, 0.3f);
            caughtStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            caughtStyle.normal.textColor = new Color(1f, 0.35f, 0.3f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            roundStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            roundStyle.normal.textColor = Color.white;
            slotStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            messageStyle = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            messageStyle.normal.textColor = Color.white;
            circleTexture = MakeRadialTexture(64, d => d > 1f ? 0f : d > 0.9f ? 1f : 0.75f);
            // clear in the middle, dark towards the edge
            vignetteTexture = MakeRadialTexture(128, d => Mathf.SmoothStep(0f, VignetteAlpha, Mathf.InverseLerp(0.3f, 0.95f, d)));
        }

        void OnGUI()
        {
            if (gm == null) gm = GameManager2D.Instance;
            if (gm == null) return;
            BuildStyles();

            // Scale the whole HUD so it stays readable on high-resolution phone screens.
            scale = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 540f);
            buttonRects.Clear();
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            var player = PlayerController2D.Local;
            PlayerInteraction interaction = player != null ? player.Interaction : null;
            if (interaction != null && interaction.Hiding != null && interaction.Hiding.Spot != null) DrawVignette(w, h);

            GUI.Label(new Rect(12, 8, w - 24, 30), LevelMap.Name, titleStyle);
            GUI.Label(new Rect(12, 36, 200, 24), FormatTime(gm.Elapsed), hintStyle);
            GUI.Label(new Rect(12, 60, 260, 24), "Поймали: " + gm.CatchCount, hintStyle);
            var objective = LevelMap.Current.Objective;
            string goal = objective == null ? LevelMap.Current.Goal : gm.ObjectiveDone ? objective.Done : objective.Todo;
            GUI.Label(new Rect(12, 156, w * 0.6f, 24), "Цель: " + goal, hintStyle);
            GUI.Label(new Rect(12, 108, w - 24, 24), "WASD / тап — идти, Shift — бег, C — пригнуться, E — действие", hintStyle);
            var tricks = TrickSystem.Instance;
            if (tricks != null)
                GUI.Label(new Rect(12, 132, 320, 24), "Ловушки: " + tricks.TrapCount + "/" + TrickSystem.MaxTraps +
                    (gm.ComboCount > 0 ? "   Комбо: " + gm.ComboCount : ""), hintStyle);

            string room = CurrentRoomName();
            if (room != null) GUI.Label(new Rect(12, 84, 260, 24), "Где ты: " + room, hintStyle);

            // On-screen pause button for phones (no Esc key there).
            var pauseRect = new Rect(w - 72, 8, 60, 50);
            if (!gm.Won && !gm.MenuOpen)
            {
                Block(pauseRect);
                if (GUI.Button(pauseRect, "II", buttonStyle)) gm.SetMenuOpen(true);
                if (interaction != null && !player.IsDetained) DrawControls(w, h, interaction);
            }

            if (Time.unscaledTime < toastUntil && !gm.Won)
                GUI.Label(new Rect(0, h * 0.18f, w, 44), "Чекпоинт", toastStyle);

            if (Time.unscaledTime < gm.LastComboAt + ToastSeconds && !gm.Won)
                GUI.Label(new Rect(0, h * 0.24f, w, 44), "Комбо!", toastStyle);

            if (!gm.Won && player != null) DrawPartner(w, h, player);
            if (!gm.Won && gm.Banner != null)
                GUI.Label(new Rect(20, h * 0.3f, w - 40, 80), gm.Banner, gm.Frozen ? caughtStyle : toastStyle);

            if (gm.Won) DrawWin(w, h);
            else if (gm.MenuOpen) DrawPause(w, h);
        }

        // ---------------------------------------------------------------- two players

        void DrawPartner(float w, float h, PlayerController2D player)
        {
            if (player.IsDetained)
                GUI.Label(new Rect(20, h * 0.45f, w - 40, 80), "Тебя поймали. Напарник может выручить, иначе выйдешь сам через " +
                    SecondsLeft(player) + " с", caughtStyle);
            if (player.Interaction != null) DrawProgress(w, h, player.Interaction.RescueProgress, "Выручаешь…");
            DrawProgress(w, h, gm.ExitProgress, "Дверь открывается…");

            foreach (var partner in PlayerController2D.All)
            {
                if (partner == player) continue;
                string line = GameManager2D.HeroName(partner.Hero) + ": " +
                    (partner.IsDetained ? "сидит в классе, " + SecondsLeft(partner) + " с" : RoomName(partner.Position));
                GUI.Label(new Rect(12, 180, 360, 24), line, hintStyle);
                DrawArrow(w, h, partner);
            }
        }

        void DrawProgress(float w, float h, float progress, string text)
        {
            if (progress <= 0f) return;
            var bar = new Rect(w * 0.5f - 90, h * 0.62f, 180, 14);
            GUI.Label(new Rect(bar.x, bar.y - 26, bar.width, 24), text, roundStyle);
            GUI.DrawTexture(bar, Texture2D.blackTexture);
            GUI.DrawTexture(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * Mathf.Clamp01(progress), bar.height - 4), Texture2D.whiteTexture);
        }

        int SecondsLeft(PlayerController2D player) => Mathf.Max(0, Mathf.CeilToInt(player.DetainedUntil - gm.Elapsed));

        // When the partner is off the screen, their name stands at the edge on their side.
        void DrawArrow(float w, float h, PlayerController2D partner)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 s = cam.WorldToScreenPoint(partner.Position);
            var p = new Vector2(s.x / scale, (Screen.height - s.y) / scale);
            if (p.x >= 0f && p.x <= w && p.y >= 0f && p.y <= h) return;
            const float margin = 34f;
            var centre = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 d = p - centre;
            float fit = Mathf.Min((w * 0.5f - margin) / Mathf.Max(0.01f, Mathf.Abs(d.x)), (h * 0.5f - margin) / Mathf.Max(0.01f, Mathf.Abs(d.y)));
            Vector2 at = centre + d * fit;
            var rect = new Rect(at.x - 26, at.y - 26, 52, 52);
            var old = GUI.color;
            GUI.color = partner.IsDetained ? new Color(0.85f, 0.2f, 0.2f, 0.75f) : new Color(0.2f, 0.55f, 0.35f, 0.75f);
            GUI.DrawTexture(rect, circleTexture);
            GUI.color = old;
            GUI.Label(rect, GameManager2D.HeroName(partner.Hero), roundStyle);
        }

        // ---------------------------------------------------------------- stage 3 controls

        const float VignetteAlpha = 0.88f;

        void Block(Rect r) => buttonRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));

        static Texture2D MakeRadialTexture(int size, System.Func<float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(alpha(d))));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        // Player position in scaled HUD coordinates.
        bool PlayerOnScreen(float worldYOffset, out Vector2 point)
        {
            point = default;
            var cam = Camera.main;
            if (cam == null || level == null || level.Player == null) return false;
            Vector3 s = cam.WorldToScreenPoint(level.Player.position + Vector3.up * worldYOffset);
            point = new Vector2(s.x / scale, (Screen.height - s.y) / scale);
            return true;
        }

        // Peeking out of a locker: only a few cells around stay visible.
        void DrawVignette(float w, float h)
        {
            var cam = Camera.main;
            if (cam == null || !PlayerOnScreen(0f, out Vector2 p)) return;
            float cell = Screen.height / (cam.orthographicSize * 2f) / scale;
            float half = cell * 3.5f;
            var hole = new Rect(p.x - half, p.y - half, half * 2f, half * 2f);

            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 1f);
            GUI.DrawTexture(hole, vignetteTexture);
            GUI.color = new Color(0f, 0f, 0f, VignetteAlpha);
            float top = Mathf.Clamp(hole.yMin, 0f, h), bottom = Mathf.Clamp(hole.yMax, 0f, h);
            GUI.DrawTexture(new Rect(0, 0, w, top), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, bottom, w, h - bottom), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, top, Mathf.Max(0f, hole.xMin), bottom - top), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(hole.xMax, top, Mathf.Max(0f, w - hole.xMax), bottom - top), Texture2D.whiteTexture);
            GUI.color = old;
        }

        bool RoundButton(Rect r, string text, Color color)
        {
            Block(r);
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, circleTexture);
            GUI.color = old;
            GUI.Label(r, text, roundStyle);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawControls(float w, float h, PlayerInteraction interaction)
        {
            var player = interaction.Player;
            var items = interaction.Items;
            var actionRect = new Rect(w - ActionSize - 16, h - ActionSize - 16, ActionSize, ActionSize);
            var crouchRect = new Rect(actionRect.x - CrouchSize - 10, h - CrouchSize - 16, CrouchSize, CrouchSize);

            string label = interaction.ActionLabel;
            if (label != null && RoundButton(actionRect, label + "\n[E]", new Color(0.93f, 0.55f, 0.15f, 0.9f)))
                interaction.DoAction();
            if (RoundButton(crouchRect, player.IsCrouching ? "Встать\n[C]" : "Присесть\n[C]",
                    player.IsCrouching ? new Color(0.2f, 0.6f, 0.35f, 0.95f) : new Color(0.25f, 0.2f, 0.38f, 0.8f)))
                player.ToggleCrouch();

            // two item slots, bottom centre
            for (int i = 0; i < PlayerItems.SlotCount; i++)
            {
                var r = new Rect(w * 0.5f - SlotSize - 4 + i * (SlotSize + 8), h - SlotSize - 16, SlotSize, SlotSize);
                Block(r);
                ItemKind? kind = items.Slot(i);
                var old = GUI.backgroundColor;
                if (items.Armed == i) GUI.backgroundColor = new Color(1f, 0.85f, 0.2f);
                string text = kind.HasValue ? "" : (i + 1) + "\n—";
                if (GUI.Button(r, text, slotStyle)) items.ToggleArm(i);
                GUI.backgroundColor = old;
                if (kind.HasValue)
                {
                    GUI.DrawTexture(new Rect(r.x + r.width * 0.5f - 20, r.y + 6, 40, 40), TrickSprites.Icon(kind.Value).texture);
                    GUI.Label(new Rect(r.x, r.yMax - 26, r.width, 22), ItemDefinition.Get(kind.Value).Name, roundStyle);
                    GUI.Label(new Rect(r.x + 5, r.y + 2, 20, 20), (i + 1).ToString(), hintStyle);
                }
            }

            // hero trick: from level 3 on
            var tricks = TrickSystem.Instance;
            if (LevelMap.Current.HeroTricks && tricks != null)
            {
                float cooldown = tricks.AbilityCooldown(player.Slot);
                string trick = player.Hero == Hero.Zoe ? "Голос" : "Машинка";
                var trickRect = new Rect(actionRect.x, actionRect.y - CrouchSize - 10, CrouchSize, CrouchSize);
                string trickText = cooldown > 0f ? Mathf.CeilToInt(cooldown) + " с" : trick + "\n[V]";
                if (RoundButton(trickRect, trickText, new Color(0.55f, 0.25f, 0.6f, 0.9f))) tricks.UseLocalAbility();
            }

            if (GameFlow.Coop && tricks != null)
            {
                var whistleRect = new Rect(crouchRect.x, crouchRect.y - CrouchSize - 10, CrouchSize, CrouchSize);
                if (RoundButton(whistleRect, "Свист\n[T]", new Color(0.2f, 0.45f, 0.65f, 0.9f))) tricks.WhistleLocal();
            }

            string message = interaction.Message;
            if (message != null && PlayerOnScreen(1.5f, out Vector2 p))
            {
                const float width = 280f;
                float height = messageStyle.CalcHeight(new GUIContent(message), width);
                float x = Mathf.Clamp(p.x - width * 0.5f, 4f, Mathf.Max(4f, w - width - 4f));
                GUI.Box(new Rect(x, Mathf.Max(4f, p.y - height), width, height), message, messageStyle);
            }
        }

        string CurrentRoomName() => level == null || level.Player == null ? null : RoomName(level.Player.position);

        string RoomName(Vector2 position)
        {
            var cell = level.WorldToCell(position);
            foreach (var room in LevelMap.Rooms)
                if (room.Area.Contains(cell)) return room.Text;
            return "Коридор";
        }

        void DrawPause(float w, float h)
        {
            GUI.Box(new Rect(w * 0.5f - 200, h * 0.5f - 160, 400, 320), GUIContent.none);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 150, 400, 60), NetSession.Active ? "Меню" : "Пауза", bigStyle);
            string note = NetSession.Active ? "Игра идёт дальше: напарник не ждёт"
                : NetSession.Code != null ? "Код для напарника: " + NetSession.Code : "";
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 95, 400, 30), note, roundStyle);
            float y = h * 0.5f - 60;
            if (GUI.Button(new Rect(w * 0.5f - 110, y, 220, 46), "Продолжить", buttonStyle)) gm.SetMenuOpen(false);
            y += 56;
            if (!NetSession.IsClient)
            {
                if (GUI.Button(new Rect(w * 0.5f - 110, y, 220, 46), "Заново", buttonStyle)) GameFlow.Restart();
                y += 56;
            }
            MenuButton(new Rect(w * 0.5f - 110, y, 220, 46));
        }

        // The host takes the partner along to the menu, the client leaves the game.
        void MenuButton(Rect rect)
        {
            if (!GUI.Button(rect, NetSession.IsClient ? "Выйти из игры" : "В меню", buttonStyle)) return;
            if (NetSession.IsClient) NetSession.Stop();
            GameFlow.ToMenu();
        }

        void DrawWin(float w, float h)
        {
            GUI.Box(new Rect(w * 0.5f - 200, h * 0.5f - 160, 400, 330), GUIContent.none);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 150, 400, 60), GameFlow.Coop ? "Вы сбежали!" : "Ты сбежал!", bigStyle);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 90, 400, 40), "Время: " + FormatTime(gm.Elapsed) + "   Поймали: " + gm.CatchCount, toastStyle);
            float y = h * 0.5f - 35;
            if (NetSession.IsClient)
            {
                GUI.Label(new Rect(w * 0.5f - 200, y, 400, 46), "Дальше выбирает хост", roundStyle);
                y += 56;
            }
            else
            {
                if (GameFlow.HasNextLevel)
                {
                    if (GUI.Button(new Rect(w * 0.5f - 130, y, 260, 46), "Следующий уровень", buttonStyle)) GameFlow.StartLevel(GameFlow.LevelIndex + 1);
                    y += 56;
                }
                if (GUI.Button(new Rect(w * 0.5f - 130, y, 260, 46), "Заново", buttonStyle)) GameFlow.Restart();
                y += 56;
            }
            MenuButton(new Rect(w * 0.5f - 130, y, 260, 46));
        }

        static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}
