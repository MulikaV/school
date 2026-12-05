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

        /// <summary>Fired when the player touches a checkpoint for the first time.</summary>
        public event System.Action CheckpointReached;

        /// <summary>Set by LevelBuilder2D so that Restart can rebuild when the scene cannot be reloaded.</summary>
        public System.Action FallbackRestart;

        /// <summary>True while the player should not be controlled.</summary>
        public bool InputBlocked => Paused || Won;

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
        /// Remembers a checkpoint; returns true if it is a new one. The level runs left to right,
        /// so only a checkpoint further right than the current one counts: walking back never
        /// moves the respawn point backwards or repeats the toast.
        /// </summary>
        public bool SetCheckpoint(Vector2 position)
        {
            if (HasCheckpoint && position.x <= LastCheckpoint.x + 0.01f) return false;
            HasCheckpoint = true;
            LastCheckpoint = position;
            CheckpointReached?.Invoke();
            return true;
        }

        public void Win()
        {
            if (Won) return;
            Won = true;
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
