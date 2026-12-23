using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HellSchool.EditorTools
{
    /// <summary>
    /// Creates Assets/Scenes/Prototype.unity (an empty scene with a LevelBuilder),
    /// adds it to Build Settings and opens it the first time the project is loaded.
    /// Menu: HellSchool → ...
    /// </summary>
    [InitializeOnLoad]
    public static class PrototypeSceneSetup
    {
        const string ScenePath = "Assets/Scenes/Prototype.unity";
        const string FirstRunKey = "HellSchool.PrototypeSceneOpened";

        static PrototypeSceneSetup()
        {
            EditorApplication.delayCall += FirstRun;
        }

        static void FirstRun()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool exists = File.Exists(ScenePath);
            if (!exists) CreateScene(open: true);
            else if (!SessionState.GetBool(FirstRunKey, false) && !EditorPrefs.GetBool(Application.dataPath + FirstRunKey, false))
            {
                // first time on this machine: open the prototype scene for convenience
                if (EditorSceneManager.GetActiveScene().path != ScenePath && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(ScenePath);
            }
            SessionState.SetBool(FirstRunKey, true);
            EditorPrefs.SetBool(Application.dataPath + FirstRunKey, true);
            EnsureInBuildSettings();
        }

        [MenuItem("HellSchool/Open Prototype Scene", priority = 1)]
        static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { CreateScene(open: true); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("HellSchool/Recreate Prototype Scene", priority = 2)]
        static void Recreate()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("HellSchool", "Пересоздать Assets/Scenes/Prototype.unity? Ручные правки в этой сцене пропадут.", "Да", "Отмена"))
                return;
            CreateScene(open: true);
        }

        [MenuItem("HellSchool/Play Prototype", priority = 3)]
        static void Play()
        {
            OpenScene();
            if (EditorSceneManager.GetActiveScene().path == ScenePath) EditorApplication.isPlaying = true;
        }

        static void CreateScene(bool open)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("HellSchool");
            go.AddComponent<LevelBuilder>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EnsureInBuildSettings();
            if (!open) EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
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
