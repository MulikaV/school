using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Start screen (IMGUI): hero, level, and the network game: create one and dictate the code, or type
    /// the partner's code. The host picks the level for both.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        const string CodeKey = "HellSchool.LastCode";
        const float RowHeight = 46f;
        const float Gap = 6f;

        string typedCode = "";
        string problem = "";
        GUIStyle title, text, button, small, field, codeStyle;

        void Awake() => typedCode = PlayerPrefs.GetString(CodeKey, "");

        void BuildStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Color.white;
            text = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            text.normal.textColor = Color.white;
            button = new GUIStyle(GUI.skin.button) { fontSize = 18, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            small.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
            field = new GUIStyle(GUI.skin.textField) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            codeStyle = new GUIStyle(title) { fontSize = 30 };
            codeStyle.normal.textColor = new Color(1f, 0.9f, 0.3f);
        }

        void OnGUI()
        {
            BuildStyles();
            float scale = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale, screenHeight = Screen.height / scale;

            var old = GUI.color;
            GUI.color = new Color(0.08f, 0.05f, 0.14f, 0.82f);
            GUI.DrawTexture(new Rect(0, 0, screenWidth, screenHeight), Texture2D.whiteTexture);
            GUI.color = old;

            float width = Mathf.Min(screenWidth - 24f, 620f);
            float x = (screenWidth - width) * 0.5f;
            float y = Mathf.Max(6f, (screenHeight - 530f) * 0.4f);

            GUI.Label(new Rect(x, y, width, 46), "HellSchool: Побег", title);
            y += 48;
            string message = problem.Length > 0 ? problem : GameFlow.MenuMessage;
            GUI.Label(new Rect(x, y, width, 26), message, text);
            y += 28;

            if (NetSession.IsClient || NetSession.IsConnecting) DrawWaiting(x, y, width);
            else
            {
                y = DrawHeroes(x, y, width);
                y = DrawLevels(x, y, width);
                DrawNetwork(x, y, width);
            }
        }

        // The client has nothing to choose.
        void DrawWaiting(float x, float y, float width)
        {
            GUI.Label(new Rect(x, y + 40, width, 60), NetSession.IsConnecting ? "Подключаюсь…" : "Жди: уровень запускает хост", text);
            if (!GUI.Button(new Rect(x + width * 0.5f - 110, y + 120, 220, 50), "Выйти", button)) return;
            NetSession.Stop();
            GameFlow.ToMenu();
        }

        float DrawHeroes(float x, float y, float width)
        {
            float half = (width - Gap) * 0.5f;
            DrawHero(new Rect(x, y, half, RowHeight), Hero.Leo, "Лео · машинка");
            DrawHero(new Rect(x + half + Gap, y, half, RowHeight), Hero.Zoe, "Зои · голос директора");
            return y + RowHeight + Gap;
        }

        void DrawHero(Rect rect, Hero hero, string label)
        {
            bool chosen = GameFlow.FirstHero == hero;
            var old = GUI.backgroundColor;
            if (chosen) GUI.backgroundColor = new Color(1f, 0.85f, 0.2f);
            if (GUI.Button(rect, (chosen ? "● " : "") + label, button)) GameFlow.FirstHero = hero;
            GUI.backgroundColor = old;
        }

        float DrawLevels(float x, float y, float width)
        {
            for (int i = 0; i < Levels.All.Count; i++)
            {
                var level = Levels.All[i];
                if (GUI.Button(new Rect(x, y, width, RowHeight), (GameFlow.IsDone(i) ? "✓ " : "") + level.Name, button)) GameFlow.StartLevel(i);
                y += RowHeight;
                GUI.Label(new Rect(x + 8, y - 1, width - 16, 20), level.Goal, small);
                y += 20 + Gap;
            }
            return y;
        }

        void DrawNetwork(float x, float y, float width)
        {
            if (NetSession.IsHost)
            {
                if (NetSession.HasPartner) GUI.Label(new Rect(x, y, width, 40), "Напарник здесь! Выбирай уровень", codeStyle);
                else
                {
                    GUI.Label(new Rect(x, y, width, 36), "Код: " + NetSession.Code, codeStyle);
                    GUI.Label(new Rect(x, y + 34, width, 24), "Напарник вводит его у себя. Вы должны быть в одной сети Wi-Fi", text);
                }
                if (GUI.Button(new Rect(x + width * 0.5f - 110, y + 60, 220, 38), "Закрыть игру", button)) NetSession.Stop();
                return;
            }

            GUI.Label(new Rect(x, y, width, 24), "Вдвоём по сети", text);
            y += 26;
            float part = (width - 2 * Gap) / 3f;
            if (GUI.Button(new Rect(x, y, part, RowHeight), "Создать игру", button))
            {
                problem = NetSession.StartHost() ?? "";
                GameFlow.MenuMessage = "";
            }
            typedCode = GUI.TextField(new Rect(x + part + Gap, y, part, RowHeight), typedCode, 15, field);
            if (GUI.Button(new Rect(x + 2 * (part + Gap), y, part, RowHeight), "Войти по коду", button))
            {
                problem = NetSession.Join(typedCode) ?? "";
                GameFlow.MenuMessage = "";
                if (problem.Length == 0) PlayerPrefs.SetString(CodeKey, typedCode);
            }
        }
    }
}
