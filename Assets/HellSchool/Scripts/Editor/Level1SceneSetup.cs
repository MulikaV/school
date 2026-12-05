#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HellSchool.EditorTools
{
    /// <summary>
    /// Creates Assets/Scenes/Level1.unity (a camera and one GameObject with LevelBuilder2D),
    /// adds it to Build Settings and opens it the first time the project is loaded.
    /// Menu: HellSchool → ...
    /// </summary>
    [InitializeOnLoad]
    public static class Level1SceneSetup
    {
        const string ScenePath = "Assets/Scenes/Level1.unity";
        const string FirstRunKey = "HellSchool.Level1SceneOpened";

        static Level1SceneSetup()
        {
            EditorApplication.delayCall += FirstRun;
        }

        static void FirstRun()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath)) CreateScene(open: true);
            else if (!SessionState.GetBool(FirstRunKey, false) && !EditorPrefs.GetBool(Application.dataPath + FirstRunKey, false))
            {
                // first time on this machine: open the level scene for convenience
                if (EditorSceneManager.GetActiveScene().path != ScenePath && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(ScenePath);
            }
            SessionState.SetBool(FirstRunKey, true);
            EditorPrefs.SetBool(Application.dataPath + FirstRunKey, true);
            EnsureInBuildSettings();
        }

        [MenuItem("HellSchool/Open Level 1 Scene", priority = 1)]
        static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { CreateScene(open: true); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("HellSchool/Play Level 1", priority = 2)]
        static void Play()
        {
            OpenScene();
            if (EditorSceneManager.GetActiveScene().path == ScenePath) EditorApplication.isPlaying = true;
        }

        static void CreateScene(bool open)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Default scene = camera + light. Make the camera 2D, drop the light.
            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 6f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(40, 34, 58, 255);
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                Object.DestroyImmediate(light.gameObject);

            var go = new GameObject("HellSchool");
            go.AddComponent<LevelBuilder2D>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EnsureInBuildSettings();
            Debug.Log("HellSchool: создана сцена " + ScenePath + ". Нажми Play.");
        }

        static void EnsureInBuildSettings()
        {
            if (!File.Exists(ScenePath)) return;
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
