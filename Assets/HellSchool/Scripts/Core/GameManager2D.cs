using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// State of the running level: timer, pause and win, checkpoint, objective, catches and, for two players,
    /// who sits in detention. Created by LevelBuilder2D. In a network game the host decides everything here;
    /// the client only shows what <see cref="ApplyNet"/> brings.
    /// </summary>
    public class GameManager2D : MonoBehaviour
    {
        public static GameManager2D Instance { get; private set; }

        public float Elapsed { get; private set; }
        public bool Won { get; private set; }
        /// <summary>The menu is open. Alone it stops the game, in a network game it only stops this player.</summary>
        public bool MenuOpen { get; private set; }
        public Vector2 LastCheckpoint { get; private set; }
        /// <summary>Order number of the last checkpoint along the route (0 = none yet).</summary>
        public int LastCheckpointOrder { get; private set; }
        public bool ObjectiveDone { get; private set; }
        /// <summary>0..1 while the exit door is being opened.</summary>
        public float ExitProgress { get; private set; }

        /// <summary>Fired when a checkpoint is reached for the first time.</summary>
        public event Action CheckpointReached;

        /// <summary>Seconds nobody can move after everybody was caught.</summary>
        public const float CaughtFreezeSeconds = 1.2f;
        /// <summary>Seconds at level start (and after a respawn) in which suspicion does not grow.</summary>
        public const float StartGraceSeconds = 2f;
        const float RespawnGraceSeconds = 1.5f;
        /// <summary>A caught player gets out of detention alone after this, but at the last checkpoint.</summary>
        public const float DetentionSeconds = 20f;
        /// <summary>The partner stands next to a caught player this long to get them out.</summary>
        public const float RescueSeconds = 2f;
        public const float RescueRange = 1.6f;
        const float RescueGraceSeconds = 2f;
        /// <summary>The heavy front door opens this long, and only while nobody is chasing: a plain sprint
        /// through the whole school does not count as an escape.</summary>
        const float ExitSeconds = 1.5f;

        /// <summary>How many times somebody was caught.</summary>
        public int CatchCount { get; private set; }
        /// <summary>True once any teacher switched to "!" (for the stage-4 stars).</summary>
        public bool EverSpotted { get; private set; }
        /// <summary>Teachers trapped while walking to a distraction (for the future stars).</summary>
        public int ComboCount { get; private set; }
        /// <summary>Unscaled time of the last combo, for the HUD toast.</summary>
        public float LastComboAt { get; private set; } = -10f;

        /// <summary>A short message for both players.</summary>
        public string Banner => Time.unscaledTime < bannerUntil ? bannerText : null;
        string bannerText;
        float bannerUntil;

        /// <summary>Everybody was caught: traps and distractions disappear, teachers return to their places.</summary>
        public event Action LevelReset;

        LevelBuilder2D level;
        float frozenUntil = -1f;
        bool frozenByHost;
        float graceUntil = StartGraceSeconds;
        float exitHintAt;

        /// <summary>True during the short freeze after a catch (game time, so pausing pauses it).</summary>
        public bool Frozen => NetSession.IsClient ? frozenByHost : Time.time < frozenUntil;
        /// <summary>True while teachers must not gain suspicion (level start, just after a respawn).</summary>
        public bool SuspicionGrace => Elapsed < graceUntil;
        /// <summary>Nothing moves in the level.</summary>
        public bool WorldStopped => Won || Frozen || (MenuOpen && !NetSession.Active);
        /// <summary>A catch is only possible while the game is running normally.</summary>
        public bool CanCatch => !WorldStopped;
        /// <summary>True while the player of this device should not be controlled.</summary>
        public bool InputBlocked => WorldStopped || MenuOpen;

        static IReadOnlyList<PlayerController2D> Players => PlayerController2D.All;

        void Awake()
        {
            Instance = this;
        }

        public void Init(LevelBuilder2D builder)
        {
            level = builder;
            LastCheckpoint = builder.StartPosition;
            if (LevelMap.Current.Tip != null) ShowLocalBanner(LevelMap.Current.Tip, 6f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (GameInput.Pause && !Won) SetMenuOpen(!MenuOpen);
            if (!Won && (!MenuOpen || NetSession.Active)) Elapsed += Time.deltaTime;
            if (level == null || NetSession.IsClient || WorldStopped) return;
            UpdateDetention();
            CheckZones();
        }

        public void SetMenuOpen(bool open)
        {
            MenuOpen = open;
            Time.timeScale = open && !NetSession.Active ? 0f : 1f;
        }

        // ---------------------------------------------------------------- checkpoints, objective, exit

        void CheckZones()
        {
            int atExit = 0;
            foreach (var player in Players)
            {
                if (player.IsDetained) continue;
                var cell = level.WorldToCell(player.Position);
                if (level.IsExit(cell)) atExit++;
                else if (level.TryGetCheckpoint(cell, out int order, out Vector2 checkpoint)) SetCheckpoint(order, checkpoint);
            }
            if (atExit == 0)
            {
                ExitProgress = 0f;
                return;
            }

            if (LevelMap.Current.Objective != null && !ObjectiveDone) ExitHint(LevelMap.Current.Objective.Todo);
            else if (atExit < Players.Count) ExitHint("Выходите вместе: подожди напарника");
            else if (SomebodyChases()) ExitHint("Сначала оторвись от погони!");
            else
            {
                ExitProgress += Time.deltaTime / ExitSeconds;
                if (ExitProgress >= 1f) Win();
                return;
            }
            ExitProgress = 0f;
        }

        static bool SomebodyChases()
        {
            foreach (var teacher in TeacherAI.All)
                if (teacher.CurrentState == TeacherAI.State.Chase) return true;
            return false;
        }

        void ExitHint(string text)
        {
            if (Time.time < exitHintAt) return;
            exitHintAt = Time.time + 4f;
            ShowBanner(text, 2.5f);
        }

        /// <summary>
        /// Remembers a checkpoint; returns true if it is a new one. Only a higher order number than the
        /// current one counts: walking back never moves the respawn point backwards or repeats the toast.
        /// </summary>
        public bool SetCheckpoint(int order, Vector2 position)
        {
            if (order <= LastCheckpointOrder) return false;
            LastCheckpointOrder = order;
            LastCheckpoint = position;
            CheckpointReached?.Invoke();
            return true;
        }

        public void CompleteObjective(Vector2 position)
        {
            if (ObjectiveDone) return;
            ObjectiveDone = true;
            SetCheckpoint(LevelMap.Current.Objective.CheckpointOrder, position);
            ShowBanner(LevelMap.Current.Objective.Done, 3f);
        }

        void Win()
        {
            Won = true;
            GameFlow.MarkDone();
        }

        // ---------------------------------------------------------------- messages

        /// <summary>Shows a message here and, when hosting, on the partner's screen.</summary>
        public void ShowBanner(string text, float seconds)
        {
            ShowLocalBanner(text, seconds);
            NetSession.SendBanner(text, seconds);
        }

        public void ShowLocalBanner(string text, float seconds)
        {
            bannerText = text;
            bannerUntil = Time.unscaledTime + seconds;
        }

        public void AddCombo()
        {
            ComboCount++;
            LastComboAt = Time.unscaledTime;
        }

        public void NotifySpotted()
        {
            EverSpotted = true;
        }

        // ---------------------------------------------------------------- catches and detention

        /// <summary>
        /// A teacher caught a player. Alone: back to the last checkpoint and everything is reset. With a partner:
        /// the caught one waits in the nearest classroom; when both are caught, the same reset. No game over.
        /// </summary>
        public void Caught(string teacherName, PlayerController2D caught)
        {
            if (!CanCatch || caught == null || caught.IsDetained) return;
            CatchCount++;

            bool partnerFree = false;
            foreach (var player in Players)
                if (player != caught && !player.IsDetained) partnerFree = true;

            if (!partnerFree)
            {
                ShowBanner(Players.Count > 1 ? "Поймали обоих! Возвращаемся к чекпоинту"
                    : "Попался! " + teacherName + " отводит тебя назад", 1.6f);
                ResetEverybody();
                return;
            }

            caught.Detain(level.CellToWorld(DetentionCell(caught.Position)), Elapsed + DetentionSeconds);
            foreach (var teacher in TeacherAI.All) teacher.Forget(caught);
            ShowBanner(teacherName + ": «" + HeroName(caught.Hero) + ", посиди в классе!» Напарник может выручить", 3f);
        }

        public static string HeroName(Hero hero) => hero == Hero.Leo ? "Лео" : "Зои";

        void ResetEverybody()
        {
            frozenUntil = Time.time + CaughtFreezeSeconds;
            graceUntil = Elapsed + CaughtFreezeSeconds + RespawnGraceSeconds;
            foreach (var player in Players) player.Respawn(LastCheckpoint);
            LevelReset?.Invoke();
        }

        Vector2Int DetentionCell(Vector2 from)
        {
            var cells = LevelMap.Current.DetentionCells;
            Vector2Int best = cells[0];
            foreach (var cell in cells)
                if ((level.CellToWorld(cell) - from).sqrMagnitude < (level.CellToWorld(best) - from).sqrMagnitude) best = cell;
            return best;
        }

        void UpdateDetention()
        {
            foreach (var player in Players)
                if (player.IsDetained && Elapsed >= player.DetainedUntil)
                {
                    player.Respawn(LastCheckpoint);
                    player.SafeUntil = Elapsed + RescueGraceSeconds;
                }
        }

        /// <summary>A free player next to a caught one gets them out on the spot.</summary>
        public void Rescue(PlayerController2D rescuer)
        {
            if (WorldStopped || rescuer == null || rescuer.IsDetained) return;
            foreach (var player in Players)
            {
                // a bit of slack for the way the message took
                if (!player.IsDetained || Vector2.Distance(player.Position, rescuer.Position) > RescueRange + 0.8f) continue;
                player.Release();
                player.SafeUntil = Elapsed + RescueGraceSeconds;
                ShowBanner(HeroName(player.Hero) + " на свободе!", 2f);
            }
        }

        /// <summary>The partner left the network game: nobody is left to help out of detention.</summary>
        public void PartnerLeft()
        {
            foreach (var player in Players)
                if (player.IsDetained)
                {
                    player.Respawn(LastCheckpoint);
                    player.SafeUntil = Elapsed + RescueGraceSeconds;
                }
        }

        // ---------------------------------------------------------------- network

        public void WriteNet(LevelSnapshot s)
        {
            s.Elapsed = Elapsed;
            s.Won = Won;
            s.Frozen = Frozen;
            s.ObjectiveDone = ObjectiveDone;
            s.ExitProgress = ExitProgress;
            s.CheckpointOrder = (byte)LastCheckpointOrder;
            s.CatchCount = (ushort)Mathf.Min(CatchCount, ushort.MaxValue);
            s.ComboCount = (ushort)Mathf.Min(ComboCount, ushort.MaxValue);
        }

        public void ApplyNet(LevelSnapshot s)
        {
            Elapsed = s.Elapsed;
            frozenByHost = s.Frozen;
            ObjectiveDone = s.ObjectiveDone;
            ExitProgress = s.ExitProgress;
            CatchCount = s.CatchCount;
            if (s.ComboCount > ComboCount) LastComboAt = Time.unscaledTime;
            ComboCount = s.ComboCount;
            if (s.CheckpointOrder > LastCheckpointOrder)
            {
                LastCheckpointOrder = s.CheckpointOrder;
                CheckpointReached?.Invoke();
            }
            if (s.Won && !Won)
            {
                MenuOpen = false;
                Win();
            }
        }
    }
}
