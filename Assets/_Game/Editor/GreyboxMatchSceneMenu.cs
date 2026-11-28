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
            bootstrapGo.AddComponent<MatchBootstrap>();

            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[WinWithWords] Saved playable greybox scene at {ScenePath}. Press Play to run a full 8-question [MOCK] match!");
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
