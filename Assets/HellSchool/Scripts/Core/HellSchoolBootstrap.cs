using UnityEngine;
using UnityEngine.SceneManagement;

namespace HellSchool
{
    /// <summary>
    /// Safety net: if you press Play in an empty/sample scene without a LevelBuilder2D,
    /// level 1 is created automatically.
    /// </summary>
    public static class HellSchoolBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // AfterSceneLoad runs once per play session, so also check every later scene load
            // (e.g. "Заново" reloading a bootstrapped SampleScene).
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureLevel();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureLevel();

        static void EnsureLevel()
        {
            if (Object.FindFirstObjectByType<LevelBuilder2D>() != null) return;
            string n = SceneManager.GetActiveScene().name;
            if (n == "Level1" || n == "SampleScene" || n == "Untitled" || string.IsNullOrEmpty(n))
                new GameObject("HellSchool").AddComponent<LevelBuilder2D>();
        }
    }
}
