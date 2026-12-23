using UnityEngine;
using UnityEngine.SceneManagement;

namespace HellSchool
{
    /// <summary>
    /// Tiny game state holder: level timer, pause/win flags and the last checkpoint.
    /// Created by LevelBuilder2D. A singleton is enough for this game.
    /// </summary>
    public class GameManager2D : MonoBehaviour
    {
        public static GameManager2D Instance { get; private set; }

        public float Elapsed { get; private set; }
        public bool Won { get; private set; }
        public bool Paused { get; private set; }
        public bool HasCheckpoint { get; private set; }
        public Vector2 LastCheckpoint { get; private set; }
        /// <summary>Order number of the last checkpoint along the route (0 = none yet).</summary>
        public int LastCheckpointOrder { get; private set; }

        /// <summary>Fired when the player touches a checkpoint for the first time.</summary>
        public event System.Action CheckpointReached;

        /// <summary>Set by LevelBuilder2D so that Restart can rebuild when the scene cannot be reloaded.</summary>
        public System.Action FallbackRestart;

        /// <summary>Seconds the player cannot move after being caught.</summary>
        public const float CaughtFreezeSeconds = 1.2f;
        /// <summary>Seconds at level start (and after a respawn) in which suspicion does not grow.</summary>
        public const float StartGraceSeconds = 2f;
        const float RespawnGraceSeconds = 1.5f;

        /// <summary>How many times a teacher caught the player.</summary>
        public int CatchCount { get; private set; }
        /// <summary>True once any teacher switched to "!" (for the stage-4 stars).</summary>
        public bool EverSpotted { get; private set; }
        /// <summary>Teachers trapped while walking to a distraction (for the future stars).</summary>
        public int ComboCount { get; private set; }
        /// <summary>Unscaled time of the last combo, for the HUD toast.</summary>
        public float LastComboAt { get; private set; } = -10f;
        /// <summary>HUD text for the last catch.</summary>
        public string CaughtMessage { get; private set; } = "";

        /// <summary>Fired after a catch, before the teachers reset: the player leaves hiding and stops aiming.</summary>
        public event System.Action PlayerCaught;

        /// <summary>Fired after a catch: teachers return to their spawn cells, calm.</summary>
        public event System.Action TeachersReset;

        float frozenUntil = -1f;
        float graceUntil = StartGraceSeconds;

        /// <summary>True during the short freeze after a catch (game time, so pausing pauses it).</summary>
        public bool Frozen => Time.time < frozenUntil;
        /// <summary>True while teachers must not gain suspicion (level start, just after a respawn).</summary>
        public bool SuspicionGrace => Elapsed < graceUntil;
        /// <summary>A catch is only possible while the game is running normally.</summary>
        public bool CanCatch => !Won && !Paused && !Frozen;

        /// <summary>True while the player should not be controlled.</summary>
        public bool InputBlocked => Paused || Won || Frozen;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!Won && !Paused) Elapsed += Time.deltaTime;
            if (GameInput.Pause && !Won) SetPaused(!Paused);
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        /// <summary>
        /// Remembers a checkpoint; returns true if it is a new one. Only a higher order number than the
        /// current one counts: walking back never moves the respawn point backwards or repeats the toast.
        /// </summary>
        public bool SetCheckpoint(int order, Vector2 position)
        {
            if (order <= LastCheckpointOrder) return false;
            LastCheckpointOrder = order;
            HasCheckpoint = true;
            LastCheckpoint = position;
            CheckpointReached?.Invoke();
            return true;
        }

        public void Win()
        {
            if (Won || Frozen) return;
            Won = true;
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

        /// <summary>
        /// A teacher caught the player: count it, freeze input briefly, send the player back to the
        /// last checkpoint (or the start) and reset all teachers. No game over.
        /// </summary>
        public void Caught(string teacherName)
        {
            if (!CanCatch) return;
            CatchCount++;
            CaughtMessage = "Попался! " + teacherName + " отводит тебя назад";
            frozenUntil = Time.time + CaughtFreezeSeconds;
            graceUntil = Elapsed + CaughtFreezeSeconds + RespawnGraceSeconds;

            var level = LevelBuilder2D.Instance;
            if (level != null)
            {
                Vector2 target = HasCheckpoint ? LastCheckpoint : level.StartPosition;
                if (level.Player != null)
                {
                    var player = level.Player.GetComponent<PlayerController2D>();
                    if (player != null) player.TeleportTo(target);
                    var cam = Object.FindFirstObjectByType<CameraFollow2D>();
                    if (cam != null) cam.SnapNext();
                }
            }
            PlayerCaught?.Invoke();
            TeachersReset?.Invoke();
        }

        /// <summary>Reloads the scene (or rebuilds the level when the scene is not in Build Settings).</summary>
        public void Restart()
        {
            Time.timeScale = 1f;
            int index = SceneManager.GetActiveScene().buildIndex;
            if (index >= 0) SceneManager.LoadScene(index);
            else if (FallbackRestart != null) FallbackRestart();
        }
    }
}
