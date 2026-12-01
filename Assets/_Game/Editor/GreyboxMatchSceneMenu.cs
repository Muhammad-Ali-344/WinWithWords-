using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using WinWithWords.App;

namespace WinWithWords.Editor
{
    /// <summary>
    /// Editor helper to create or open the playable greybox 1v1 match scene safely.
    /// </summary>
    public static class GreyboxMatchSceneMenu
    {
        public const string ScenePath = "Assets/_Game/Scenes/MatchGreybox.unity";

        [MenuItem("Win With Words/Create or Rebuild Playable Greybox Scene")]
        public static void CreateOrRebuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera (2D orthographic, aviation dark navy clear color)
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.11f, 0.18f, 1f);
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cameraGo.AddComponent<AudioListener>();

            // 2. EventSystem configured for New Input System (activeInputHandler == 1)
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            var uiInput = eventSystemGo.AddComponent<InputSystemUIInputModule>();
            uiInput.AssignDefaultActions();

            // 3. MatchBootstrap Composition Root
            var bootstrapGo = new GameObject("MatchBootstrap");
            MatchBootstrap bootstrap = bootstrapGo.AddComponent<MatchBootstrap>();

            // Wire default sample question bank TextAsset so Android/iOS builds load it without File.ReadAllText
            TextAsset sampleBank = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Game/Data/questions_sample_v1.json");
            if (sampleBank != null)
            {
                var so = new SerializedObject(bootstrap);
                SerializedProperty bankProp = so.FindProperty("_questionBankOverride");
                if (bankProp != null)
                {
                    bankProp.objectReferenceValue = sampleBank;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings(ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[WinWithWords] Saved playable greybox scene at {ScenePath} and registered in Build Settings.");
        }

        [MenuItem("Win With Words/Sync Scenes to Build Settings")]
        public static void SyncAllScenesToBuildSettings()
        {
            EnsureSceneInBuildSettings(ScenePath);
            Debug.Log("[WinWithWords] Build Settings scene list updated.");
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool exists = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    exists = true;
                    break;
                }
            }

            if (!exists)
                scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Win With Words/Open Playable Greybox Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath))
            {
                CreateOrRebuildScene();
                return;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }
}
