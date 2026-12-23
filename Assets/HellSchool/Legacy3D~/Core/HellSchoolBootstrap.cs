using UnityEngine;
using UnityEngine.SceneManagement;

namespace HellSchool
{
    /// <summary>
    /// Safety net: if you press Play in an empty/sample scene without a LevelBuilder,
    /// the prototype level is created automatically.
    /// </summary>
    public static class HellSchoolBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindFirstObjectByType<LevelBuilder>() != null) return;
            string n = SceneManager.GetActiveScene().name;
            if (n == "Prototype" || n == "SampleScene" || n == "Untitled" || string.IsNullOrEmpty(n))
                new GameObject("HellSchool").AddComponent<LevelBuilder>();
        }
    }
}
