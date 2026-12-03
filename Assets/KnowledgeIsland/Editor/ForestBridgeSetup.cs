using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KnowledgeIsland.Editor
{
    public static class ForestBridgeSetup
    {
        [MenuItem("Knowledge Island/Create Forest Bridge Scene")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera));
            camera.tag = "MainCamera";
            camera.GetComponent<Camera>().orthographic = true;
            camera.transform.position = new Vector3(0, 0, -10);
            new GameObject("Forest Bridge Screen", typeof(ForestBridgeScreen));
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/ForestBridge.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/ForestBridge.unity", true) };
            PlayerSettings.companyName = "KnowledgeIsland";
            PlayerSettings.productName = "Đảo Tri Thức";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
            AssetDatabase.SaveAssets();
            Debug.Log("FOREST_BRIDGE_SETUP_OK");
        }
    }
}
