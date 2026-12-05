using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Prototype HUD drawn with IMGUI (no Canvas or fonts to set up).
    /// Replace with uGUI / UI Toolkit in the vertical slice.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const float RefHeight = 1080f;
        Texture2D white;
        GUIStyle label, small, big, title, bubble, box, button, center;
        float scale, vw, vh;
        Camera cam;

        static readonly Color Panel = new Color(0.06f, 0.05f, 0.1f, 0.78f);
        static readonly Color Accent = new Color(1f, 0.78f, 0.2f);
        static readonly Color Danger = new Color(0.95f, 0.3f, 0.25f);
        static readonly Color Good = new Color(0.45f, 0.9f, 0.5f);

        void Awake()
        {
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
        }

        void Styles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true, richText = true };
            label.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = 18 };
            center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title = new GUIStyle(label) { fontSize = 96, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bubble = new GUIStyle(label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bubble.normal.textColor = new Color(0.1f, 0.08f, 0.12f);
            box = new GUIStyle(label) { fontSize = 20 };
            button = new GUIStyle(GUI.skin.button) { fontSize = 26, wordWrap = true, richText = true, padding = new RectOffset(16, 16, 12, 12) };
        }

        void Rect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Shadowed(Rect r, string text, GUIStyle style, Color? color = null)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = color ?? old;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            Styles();
            scale = Screen.height / RefHeight;
            vw = Screen.width / scale;
            vh = RefHeight;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (cam == null) cam = Camera.main;

            switch (gm.State)
            {
                case GameState.Menu: DrawMenu(gm); break;
                case GameState.Playing: DrawWorldLabels(gm); DrawHud(gm); break;
                case GameState.Paused: DrawHud(gm); DrawPause(); break;
                case GameState.Won:
                case GameState.Lost: DrawWorldLabels(gm); DrawEnd(gm); break;
            }

            if (gm.Fade > 0f) Rect(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, gm.Fade));
        }

        // ---------------- menu ----------------

        void DrawMenu(GameManager gm)
        {
            Rect(new Rect(0, 0, vw, vh), new Color(0.05f, 0.03f, 0.08f, 0.82f));
            Shadowed(new Rect(0, 90, vw, 120), "HELLSCHOOL", title, Accent);
            Shadowed(new Rect(0, 200, vw, 40), "Helmsworth High. Политика «Ноль веселья». Школе нужен Призрак.", center);
            Shadowed(new Rect(0, 240, vw, 40), "Прототип, фаза 1: коридор, два класса и тренер Хэммонд", center, new Color(0.8f, 0.8f, 0.9f));

            float cw = 460f, ch = 330f, gap = 60f;
            float x0 = vw / 2f - cw - gap / 2f, y0 = 320f;
            if (HeroCard(new Rect(x0, y0, cw, ch), "1 — ЛЕО МОРАЛЕС",
                    "14 лет, скейтер и любитель гаджетов. Тихий, сухие шутки.\n\n<b>Трюк (Q):</b> радиомашинка жужжит и уезжает. Тренер идёт посмотреть на шум.",
                    new Color(0.2f, 0.45f, 0.85f)))
                gm.StartGame(Hero.Leo);
            if (HeroCard(new Rect(x0 + cw + gap, y0, cw, ch), "2 — ЗОИ КАРТЕР",
                    "14 лет, театральный кружок, мастер голосов. Комментирует всё вслух.\n\n<b>Трюк (Q):</b> «голос директора» зовёт тренера в учительскую в конце коридора.",
                    new Color(0.62f, 0.3f, 0.78f)))
                gm.StartGame(Hero.Zoe);

            string controls =
                "<b>Управление</b>   WASD — идти · мышь — камера · Shift — бег (шумно) · C/Ctrl — присесть\n" +
                "E — взять / поставить ловушку / спрятаться в шкафчик · Q — трюк героя · T (удерживать) — ускорить время\n" +
                "H — подсказки · Esc — пауза";
            GUI.Label(new Rect(vw / 2f - 620f, y0 + ch + 50f, 1240f, 120f), controls, new GUIStyle(small) { alignment = TextAnchor.UpperCenter, fontSize = 20 });
        }

        bool HeroCard(Rect r, string name, string desc, Color c)
        {
            Rect(r, Panel);
            Rect(new Rect(r.x, r.y, r.width, 8f), c);
            Shadowed(new Rect(r.x + 24, r.y + 24, r.width - 48, 40), $"<b>{name}</b>", new GUIStyle(label) { fontSize = 28 }, Color.white);
            GUI.Label(new Rect(r.x + 24, r.y + 78, r.width - 48, 170), desc, small);
            return GUI.Button(new Rect(r.x + 24, r.yMax - 76, r.width - 48, 56), "Играть", button);
        }

        // ---------------- in-game ----------------

        void DrawHud(GameManager gm)
        {
            var clock = GameClock.I;
            var p = gm.Player;

            // clock & rules, top-left
            Rect(new Rect(20, 20, 520, 128), Panel);
            if (clock != null && clock.Current != null)
            {
                Shadowed(new Rect(36, 28, 500, 40), $"<b>{clock.TimeString}</b>   {clock.Current.name}", new GUIStyle(label) { fontSize = 28 });
                float s = clock.SecondsToBell;
                if (clock.Current.kind != PeriodKind.AfterSchool)
                    GUI.Label(new Rect(36, 66, 500, 30), $"До звонка: {Mathf.FloorToInt(s / 60f)}:{Mathf.FloorToInt(s % 60f):00}", small);
                string rule = clock.IsClassTime
                    ? (p != null && p.HasHallPass ? $"<color=#7CE38B>Пропуск: {Mathf.CeilToInt(p.HallPassLeft)} с</color>" :
                        p != null && p.InRoomB ? "Урок: ты в классе 108, всё чисто" : "<color=#FF6B5A>Урок! Вне класса без пропуска — опасно</color>")
                    : "Перемена: в коридоре тебя не замечают";
                GUI.Label(new Rect(36, 96, 500, 40), rule, small);
            }

            // nerves & pranks, top-right
            float rx = vw - 460f;
            Rect(new Rect(rx, 20, 440, 300), Panel);
            Shadowed(new Rect(rx + 16, 26, 410, 30), "<b>Нервы тренера Хэммонда</b>", label);
            Rect(new Rect(rx + 16, 62, 408, 22), new Color(0f, 0f, 0f, 0.6f));
            float n = Mathf.Clamp01(gm.Nerves / 100f);
            Rect(new Rect(rx + 18, 64, 404 * n, 18), Color.Lerp(Danger, Good, n));
            float y = 94f;
            foreach (var s in PrankSpot.Spots)
            {
                string mark = s.Used ? "<color=#7CE38B>[готово]</color>" : s.Armed ? "<color=#FFC733>[ловушка]</color>" : "<color=#9A96A8>[  ]</color>";
                GUI.Label(new Rect(rx + 16, y, 420, 28), $"{mark} {s.title} <color=#9A96A8>· {Items.Name(s.required)}</color>", small);
                y += 28f;
            }
            string caught = "";
            for (int i = 0; i < GameManager.MaxCaught; i++) caught += i < gm.Caught ? "<color=#FF6B5A>●</color> " : "<color=#5A5668>●</color> ";
            GUI.Label(new Rect(rx + 16, y + 6, 420, 30), $"Попался: {caught}   Очки: <b>{gm.Score}</b>", small);
            if (gm.ChainCount > 0 && gm.ChainTimeLeft > 0f)
                GUI.Label(new Rect(rx + 16, y + 36, 420, 30), $"<color=#FFC733>Цепочка ×{1f + 0.5f * gm.ChainCount:0.#} ещё {Mathf.CeilToInt(gm.ChainTimeLeft)} с</color>", small);

            // feed, bottom-left
            if (gm.Feed.Count > 0)
            {
                float fh = 40f + gm.Feed.Count * 54f;
                Rect(new Rect(20, vh - fh - 20, 480, fh), Panel);
                GUI.Label(new Rect(36, vh - fh - 14, 450, 30), "<b>@helmsworth.ghost</b>  <color=#9A96A8>анонимный аккаунт школы</color>", small);
                float fy = vh - fh + 18;
                foreach (var post in gm.Feed)
                {
                    GUI.Label(new Rect(36, fy, 450, 52), $"{post.text}  <color=#FF7A9A>♥ {post.likes}</color>", new GUIStyle(small) { fontSize = 17 });
                    fy += 54f;
                }
            }

            // bottom-center: prompt, held item, ability
            if (p != null)
            {
                float by = vh - 150f;
                if (p.Focus != null)
                {
                    string prompt = p.Focus.GetPrompt(p);
                    if (!string.IsNullOrEmpty(prompt))
                    {
                        Rect(new Rect(vw / 2f - 380, by - 60, 760, 48), new Color(0f, 0f, 0f, 0.65f));
                        Shadowed(new Rect(vw / 2f - 380, by - 60, 760, 48), prompt, new GUIStyle(center) { fontSize = 22 }, p.Focus.CanInteract(p) ? Accent : Color.white);
                    }
                }
                string held = p.Held != ItemType.None ? $"В руках: <b>{Items.Name(p.Held)}</b>" : "В руках: ничего";
                string stance = p.Hidden ? "в шкафчике" : p.Crouching ? "присел (тише, ниже)" : p.Running ? "бежишь (шумно!)" : "";
                string ability = p.Ability != null ? (p.Ability.Ready ? $"Q — {p.Ability.Title}" : $"{p.Ability.Title}: {Mathf.CeilToInt(p.Ability.CooldownLeft)} с") : "";
                Rect(new Rect(vw / 2f - 380, by, 760, 80), Panel);
                GUI.Label(new Rect(vw / 2f - 364, by + 8, 730, 30), held + (stance != "" ? $"   ·   <color=#9A96A8>{stance}</color>" : ""), center);
                GUI.Label(new Rect(vw / 2f - 364, by + 42, 730, 30), ability, new GUIStyle(center) { fontSize = 20 });
            }

            // center messages
            if (gm.BigTimer > 0f && !string.IsNullOrEmpty(gm.BigText))
                Shadowed(new Rect(0, vh * 0.2f, vw, 70), gm.BigText, big, Accent);
            if (gm.ToastTimer > 0f && !string.IsNullOrEmpty(gm.ToastText))
            {
                Rect(new Rect(vw / 2f - 520, vh * 0.2f + 80, 1040, 64), new Color(0f, 0f, 0f, 0.55f));
                GUI.Label(new Rect(vw / 2f - 510, vh * 0.2f + 82, 1020, 60), gm.ToastText, new GUIStyle(center) { fontSize = 21 });
            }

            if (gm.ShowHelp) DrawHelp();
            else GUI.Label(new Rect(560, 24, 300, 30), "<color=#9A96A8>H — подсказки</color>", small);
        }

        void DrawHelp()
        {
            var r = new Rect(560, 20, 640, 360);
            Rect(r, Panel);
            GUI.Label(new Rect(r.x + 16, r.y + 10, r.width - 32, r.height - 20),
                "<b>Как играть</b>\n" +
                "• Тренер живёт по звонку: на уроке он в классе 104 (доска, стул, шейкер, дверь, зеркало), на перемене обходит зеркало → фонтанчик → кубок.\n" +
                "• Возьми предмет (E), подойди к месту ловушки и поставь её (E). Сработает, когда тренер придёт туда сам.\n" +
                "• Две ловушки подряд за 30 с = цепочка ×1.5. Острый соус гонит тренера к фонтанчику!\n" +
                "• На уроке будь в классе 108 или возьми пропуск со стола учителя. В класс 104 заходить нельзя никогда.\n" +
                "• Бег шумит. Присядь (C), чтобы тебя было хуже видно. Шкафчики со звездой прячут полностью.\n" +
                "• Не попадись 3 раза. Тренер должен сломаться до конца 3-го урока.",
                small);
        }

        void DrawWorldLabels(GameManager gm)
        {
            if (cam == null) return;
            var coach = gm.Coach;
            if (coach != null)
            {
                Vector3 head = coach.transform.position + Vector3.up * 2.55f;
                if (ToGui(head, out Vector2 g))
                {
                    if (!string.IsNullOrEmpty(coach.Bubble))
                    {
                        float w = Mathf.Clamp(coach.Bubble.Length * 11f, 160f, 460f);
                        var br = new Rect(g.x - w / 2f, g.y - 70f, w, 58f);
                        Rect(new Rect(br.x - 3, br.y - 3, br.width + 6, br.height + 6), CharacterVisuals.Ink);
                        Rect(br, new Color(1f, 0.98f, 0.92f));
                        GUI.Label(new Rect(br.x + 6, br.y, br.width - 12, br.height), coach.Bubble, bubble);
                    }
                    if (coach.Suspicion > 0.02f && gm.State == GameState.Playing)
                    {
                        Color c = coach.Suspicion > 0.66f ? Danger : Accent;
                        Rect(new Rect(g.x - 40, g.y - 6, 80, 10), new Color(0f, 0f, 0f, 0.7f));
                        Rect(new Rect(g.x - 39, g.y - 5, 78 * coach.Suspicion, 8), c);
                        Shadowed(new Rect(g.x - 20, g.y - 4, 40, 50), coach.Suspicion > 0.66f ? "!" : "?", new GUIStyle(big) { fontSize = 40 }, c);
                    }
                }
            }

            // item labels for nearby pickups
            var p = gm.Player;
            if (p == null || gm.State != GameState.Playing) return;
            foreach (var it in Interactable.All)
            {
                if (!(it is ItemPickup pick) || !pick.isActiveAndEnabled) continue;
                float d = Vector3.Distance(p.transform.position, pick.transform.position);
                if (d > 7f) continue;
                if (ToGui(pick.transform.position + Vector3.up * 0.45f, out Vector2 g))
                {
                    float a = Mathf.Clamp01((7f - d) / 3f);
                    Shadowed(new Rect(g.x - 120, g.y - 14, 240, 28), Items.Name(pick.type), new GUIStyle(center) { fontSize = 18 }, new Color(1f, 0.9f, 0.5f, a));
                }
            }
        }

        bool ToGui(Vector3 world, out Vector2 gui)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            gui = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
            return sp.z > 0.1f;
        }

        void DrawPause()
        {
            Rect(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, 0.6f));
            Shadowed(new Rect(0, vh / 2f - 80, vw, 80), "ПАУЗА", big, Accent);
            GUI.Label(new Rect(0, vh / 2f, vw, 40), "Esc — продолжить   ·   R — начать день заново", center);
        }

        void DrawEnd(GameManager gm)
        {
            bool won = gm.State == GameState.Won;
            Rect(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, 0.55f));
            Shadowed(new Rect(0, vh / 2f - 200, vw, 90), gm.EndTitle, new GUIStyle(big) { fontSize = 72 }, won ? Accent : Danger);
            if (won)
            {
                string stars = "";
                for (int i = 0; i < 3; i++) stars += i < gm.Stars ? "★ " : "☆ ";
                Shadowed(new Rect(0, vh / 2f - 100, vw, 70), stars, new GUIStyle(big) { fontSize = 60 }, Accent);
            }
            GUI.Label(new Rect(vw / 2f - 500, vh / 2f - 20, 1000, 110), gm.EndReason, new GUIStyle(center) { fontSize = 24 });
            GUI.Label(new Rect(0, vh / 2f + 100, vw, 40), $"Очки: {gm.Score}   ·   Пранков: {PrankSpot.UsedCount}/5   ·   Попался: {gm.Caught}/{GameManager.MaxCaught}", center);
            GUI.Label(new Rect(0, vh / 2f + 150, vw, 40), "R — сыграть день ещё раз", new GUIStyle(center) { fontSize = 26 });
            if (GUI.Button(new Rect(vw / 2f - 160, vh / 2f + 200, 320, 60), "Ещё раз", button)) gm.Restart();
        }
    }
}
