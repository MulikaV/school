using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public enum GameState { Menu, Playing, Paused, Won, Lost }

    public class FeedPost
    {
        public string text;
        public int likes;
    }

    /// <summary>
    /// Rules of the day: coach's nerves, chains, getting caught, win/lose, messages for the HUD.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public const int MaxCaught = 3;
        public const float ChainWindow = 30f;

        public GameState State { get; private set; } = GameState.Menu;
        public PlayerController Player { get; set; }
        public CoachAI Coach { get; set; }
        public ThirdPersonCamera Cam { get; set; }
        public LevelBuilder Builder { get; set; }

        public float Nerves { get; private set; } = 100f;
        public int Caught { get; private set; }
        public int Score { get; private set; }
        public int ChainCount { get; private set; }
        public float ChainTimeLeft => Mathf.Max(0f, ChainWindow - (Time.time - lastPrankTime));
        public string EndTitle { get; private set; }
        public string EndReason { get; private set; }
        public int Stars { get; private set; }
        public bool ShowHelp { get; set; }
        public float Fade { get; private set; }
        public readonly List<FeedPost> Feed = new List<FeedPost>();

        public string ToastText { get; private set; }
        public float ToastTimer { get; private set; }
        public string BigText { get; private set; }
        public float BigTimer { get; private set; }

        float lastPrankTime = -999f;
        bool respawning;

        void Awake()
        {
            I = this;
            Time.timeScale = 1f;
        }

        void Start()
        {
            if (GameClock.I != null) GameClock.I.OnPeriodChanged += OnPeriodChanged;
            SetCursor(false);
        }

        void OnDestroy()
        {
            if (GameClock.I != null) GameClock.I.OnPeriodChanged -= OnPeriodChanged;
            if (I == this) I = null;
            Time.timeScale = 1f;
        }

        public void StartGame(Hero hero)
        {
            if (State != GameState.Menu) return;
            Player.SetHero(hero);
            State = GameState.Playing;
            GameClock.I.Running = true;
            SetCursor(true);
            ShowBig("День 1. Цель: тренер Хэммонд", 3.5f);
            Toast("Найди предметы, расставь 5 ловушек на пути тренера и доведи его до срыва. H — подсказки.", 8f);
            Post("Говорят, в Helmsworth вернулся Призрак... #HellSchool", 12);
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (ToastTimer > 0f) ToastTimer -= udt;
            if (BigTimer > 0f) BigTimer -= udt;

            switch (State)
            {
                case GameState.Menu:
                    if (GameInput.ChooseLeo) StartGame(Hero.Leo);
                    else if (GameInput.ChooseZoe) StartGame(Hero.Zoe);
                    break;
                case GameState.Playing:
                    if (GameInput.Pause) { SetPaused(true); break; }
                    if (GameInput.Help) ShowHelp = !ShowHelp;
                    Time.timeScale = GameInput.FastForward && !respawning ? 4f : 1f;
                    break;
                case GameState.Paused:
                    if (GameInput.Pause) SetPaused(false);
                    else if (GameInput.Restart) Restart();
                    break;
                case GameState.Won:
                case GameState.Lost:
                    if (GameInput.Restart) Restart();
                    break;
            }
        }

        public void SetPaused(bool paused)
        {
            if (paused && State != GameState.Playing) return;
            if (!paused && State != GameState.Paused) return;
            State = paused ? GameState.Paused : GameState.Playing;
            Time.timeScale = paused ? 0f : 1f;
            SetCursor(!paused);
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            if (Builder != null) Builder.Restart();
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ---------------- events ----------------

        void OnPeriodChanged(Period p)
        {
            if (State != GameState.Playing) return;
            if (GameClock.I.CurrentIndex > 0)
            {
                Sfx.Bell();
                ShowBig($"ЗВОНОК — {p.name}", 2.5f);
            }
            switch (p.kind)
            {
                case PeriodKind.Class:
                    Toast("Урок! Будь в классе 108 (твой класс) или возьми пропуск со стола учителя.", 6f);
                    break;
                case PeriodKind.Passing:
                    Toast("Перемена: в толпе тебя не замечают. Тренер проверяет зеркало, фонтанчик и кубок.", 6f);
                    break;
                case PeriodKind.AfterSchool:
                    Lose("Уроки кончились, а тренер так и не сломался.");
                    break;
            }
        }

        public void ApplyPrank(PrankSpot spot)
        {
            if (State != GameState.Playing) return;
            bool chain = Time.time - lastPrankTime <= ChainWindow;
            ChainCount = chain ? ChainCount + 1 : 1;
            float mult = 1f + 0.5f * (ChainCount - 1);
            Nerves = Mathf.Max(0f, Nerves - spot.damage * mult);
            int pts = Mathf.RoundToInt(100f * mult);
            Score += pts;
            lastPrankTime = Time.time;
            Post(spot.feedText, Mathf.RoundToInt(Random.Range(150, 420) * mult));
            ShowBig(chain ? $"ЦЕПОЧКА ×{mult:0.#}!  «{spot.title}»  +{pts}" : $"«{spot.title}»  +{pts}", 3f);
            if (Nerves <= 0f) Win();
        }

        public void PlayerCaught(string reason)
        {
            if (State != GameState.Playing || respawning) return;
            Caught++;
            Sfx.Caught();
            if (Caught >= MaxCaught)
            {
                Lose($"{reason}\nТебя поймали {MaxCaught} раза: оставлен после уроков (detention).");
                return;
            }
            StartCoroutine(Respawn(reason));
        }

        IEnumerator Respawn(string reason)
        {
            respawning = true;
            Time.timeScale = 1f;
            Player.Frozen = true;
            ShowBig($"ПОПАЛСЯ!  {Caught}/{MaxCaught}", 2.5f);
            Toast(reason, 5f);
            yield return new WaitForSeconds(1.0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f) { Fade = t; yield return null; }
            Fade = 1f;
            Player.SendToDesk();
            if (Cam != null) { Cam.yaw = 0f; Cam.pitch = 22f; }
            yield return new WaitForSeconds(0.3f);
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.5f) { Fade = t; yield return null; }
            Fade = 0f;
            if (State == GameState.Playing) Player.Frozen = false;
            respawning = false;
        }

        void Win()
        {
            State = GameState.Won;
            GameClock.I.Running = false;
            Time.timeScale = 1f;
            if (Coach != null) Coach.Breakdown();
            Sfx.Win();
            Stars = Mathf.Clamp(MaxCaught - Caught, 1, 3);
            EndTitle = "ТРЕНЕР СЛОМАЛСЯ!";
            EndReason = "Тренер Хэммонд сел на пол и рассказывает фикусу про кубок 1998 года.\nПризрак Helmsworth вернулся.";
            Post("Тренер Хэммонд ушёл на больничный. Кто ты, Призрак?! #HellSchool", 2400 + Score);
            SetCursor(false);
        }

        void Lose(string reason)
        {
            if (State == GameState.Won || State == GameState.Lost) return;
            State = GameState.Lost;
            GameClock.I.Running = false;
            Time.timeScale = 1f;
            Stars = 0;
            EndTitle = "ДЕНЬ ПРОВАЛЕН";
            EndReason = reason;
            if (Player != null) Player.Frozen = true;
            SetCursor(false);
        }

        // ---------------- messages ----------------

        public void Toast(string text, float seconds = 4f)
        {
            ToastText = text;
            ToastTimer = seconds;
        }

        public void ShowBig(string text, float seconds)
        {
            BigText = text;
            BigTimer = seconds;
        }

        void Post(string text, int likes)
        {
            Feed.Insert(0, new FeedPost { text = text, likes = likes });
            while (Feed.Count > 4) Feed.RemoveAt(Feed.Count - 1);
        }
    }
}
