using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Minimal IMGUI HUD: level name, timer, controls hint, "Checkpoint" toast,
    /// pause menu (Esc) and the win screen. Scales with screen size for phones.
    /// </summary>
    public class Hud2D : MonoBehaviour
    {
        const float ToastSeconds = 1.5f;

        // Pause button rect in IMGUI screen pixels (y down); read by IsOverUi.
        static Rect pauseButtonScreenRect;

        /// <summary>True if a pointer at this screen position (y up) is over a HUD button,
        /// so the player should not walk there.</summary>
        public static bool IsOverUi(Vector2 screenPos)
        {
            return pauseButtonScreenRect.Contains(new Vector2(screenPos.x, Screen.height - screenPos.y));
        }

        LevelBuilder2D level;
        GameManager2D gm;
        float toastUntil;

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
            toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            toastStyle.normal.textColor = new Color(1f, 0.9f, 0.3f);
            caughtStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            caughtStyle.normal.textColor = new Color(1f, 0.35f, 0.3f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22 };
        }

        void OnGUI()
        {
            if (gm == null) gm = GameManager2D.Instance;
            if (gm == null) return;
            BuildStyles();

            // Scale the whole HUD so it stays readable on high-resolution phone screens.
            float scale = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            GUI.Label(new Rect(12, 8, w - 24, 30), LevelMap.Name, titleStyle);
            GUI.Label(new Rect(12, 36, 200, 24), FormatTime(gm.Elapsed), hintStyle);
            GUI.Label(new Rect(12, 60, 260, 24), "Поймали: " + gm.CatchCount, hintStyle);
            GUI.Label(new Rect(12, h - 32, w - 24, 24), "WASD / тап — идти, Shift — бег, Esc или II — пауза", hintStyle);

            string room = CurrentRoomName();
            if (room != null) GUI.Label(new Rect(12, 84, 260, 24), "Где ты: " + room, hintStyle);

            // On-screen pause button for phones (no Esc key there).
            var pauseRect = new Rect(w - 72, 8, 60, 50);
            pauseButtonScreenRect = new Rect(pauseRect.x * scale, pauseRect.y * scale, pauseRect.width * scale, pauseRect.height * scale);
            if (!gm.Won && !gm.Paused && GUI.Button(pauseRect, "II", buttonStyle))
                gm.SetPaused(true);

            if (Time.unscaledTime < toastUntil && !gm.Won)
                GUI.Label(new Rect(0, h * 0.18f, w, 44), "Чекпоинт", toastStyle);

            if (gm.Frozen && !gm.Won)
                GUI.Label(new Rect(0, h * 0.3f, w, 50), gm.CaughtMessage, caughtStyle);

            if (gm.Won) DrawWin(w, h);
            else if (gm.Paused) DrawPause(w, h);
        }

        string CurrentRoomName()
        {
            if (level == null || level.Player == null) return null;
            var cell = level.WorldToCell(level.Player.position);
            foreach (var room in LevelMap.Rooms)
                if (room.Area.Contains(cell)) return room.Text;
            return "Коридор";
        }

        void DrawPause(float w, float h)
        {
            GUI.Box(new Rect(w * 0.5f - 160, h * 0.5f - 130, 320, 260), GUIContent.none);
            GUI.Label(new Rect(w * 0.5f - 160, h * 0.5f - 120, 320, 60), "Пауза", bigStyle);
            if (GUI.Button(new Rect(w * 0.5f - 110, h * 0.5f - 40, 220, 50), "Продолжить", buttonStyle))
                gm.SetPaused(false);
            if (GUI.Button(new Rect(w * 0.5f - 110, h * 0.5f + 25, 220, 50), "Заново", buttonStyle))
                gm.Restart();
        }

        void DrawWin(float w, float h)
        {
            GUI.Box(new Rect(w * 0.5f - 200, h * 0.5f - 140, 400, 280), GUIContent.none);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 130, 400, 60), "Ты сбежал!", bigStyle);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 60, 400, 40), "Время: " + FormatTime(gm.Elapsed), toastStyle);
            if (GUI.Button(new Rect(w * 0.5f - 110, h * 0.5f + 20, 220, 50), "Заново", buttonStyle))
                gm.Restart();
        }

        static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}
