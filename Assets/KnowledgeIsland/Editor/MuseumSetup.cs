using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KnowledgeIsland.Editor
{
    // Creates the Museum scene, the two museum materials (kept in Resources so their shaders ship
    // in the Android build) and registers both scenes in the build settings.
    public static class MuseumSetup
    {
        private const string ScenePath = "Assets/Scenes/Museum.unity";
        private const string GamePath = "Assets/Scenes/ForestBridge.unity";
        private const string MaterialDir = "Assets/KnowledgeIsland/Resources/Museum";

        [MenuItem("Knowledge Island/Create Museum Scene")]
        public static void CreateMuseum()
        {
            Directory.CreateDirectory(MaterialDir);
            EnsureMaterial(MaterialDir + "/CreatureLit.mat", "Standard", m => { m.SetFloat("_Glossiness", .25f); m.color = Color.white; });
            EnsureMaterial(MaterialDir + "/Silhouette.mat", "Unlit/Color", m => m.color = new Color(.05f, .07f, .06f));

            var active = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Museum Camera", typeof(Camera), typeof(AudioListener));
            camera.tag = "MainCamera";
            camera.AddComponent<OrbitCamera>();
            new GameObject("Museum Screen", typeof(MuseumScreen));
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            RegisterScenes();
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;   // local/LAN server over http (see Docs)
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(active) && File.Exists(active)) EditorSceneManager.OpenScene(active);
            Debug.Log("MUSEUM_SETUP_OK");
        }

        private static void EnsureMaterial(string path, string shader, System.Action<Material> init)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return;
            mat = new Material(Shader.Find(shader));
            init(mat);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
        }

        public static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes.Where(s => s.path != GamePath && s.path != ScenePath));
            list.Insert(0, new EditorBuildSettingsScene(GamePath, true));
            list.Insert(1, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
