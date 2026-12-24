using System;
using System.IO;
using Munchkin.Infrastructure.Networking;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap.Editor
{
    public static class NetworkLobbyBuilder
    {
        private const string ScenePath = "Assets/Scenes/NetworkLobby.unity";
        private const string PrefabPath = "Assets/Prefabs/Networking/MatchGateway.prefab";
        private const string PanelPath = "Assets/Scripts/Presentation/Lobby/LobbyPanelSettings.asset";

        public static void GenerateAndBuild()
        {
            Generate();
            Build();
        }

        public static void Generate()
        {
            // The generator only creates a fresh scene. Existing authored scenes are preserved.
            if (File.Exists(ScenePath) || File.Exists(PrefabPath))
                throw new InvalidOperationException("Lobby assets already exist. Build the saved scene or edit it directly.");
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Prefabs/Networking");
            AssetDatabase.Refresh();
            var gateway = new GameObject("MatchGateway");
            gateway.AddComponent<NetworkObject>();
            gateway.AddComponent<NgoMatchCommandGateway>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(gateway, PrefabPath);
            UnityEngine.Object.DestroyImmediate(gateway);
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Scripts/Presentation/Lobby/LobbyTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 0.5f;
            AssetDatabase.CreateAsset(panel, PanelPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Munchkin Bootstrap");
            var bootstrap = root.AddComponent<NetworkLobbyBootstrap>();
            root.AddComponent<NetworkSessionProbe>();
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("gatewayPrefab").objectReferenceValue = prefab;
            serialized.FindProperty("lobbyStyle").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Scripts/Presentation/Lobby/NetworkLobby.uss");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.GetComponent<UIDocument>().panelSettings = panel;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        public static void Build() => BuildWithOptions(BuildOptions.None);

        public static void BuildDevelopment() => BuildWithOptions(BuildOptions.Development);

        private static void BuildWithOptions(BuildOptions options)
        {
            if (!File.Exists(ScenePath) || !File.Exists(PrefabPath) ||
                AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath) == null)
                throw new InvalidOperationException("Missing saved lobby scene, gateway prefab or panel settings.");
            var target = NamedBuildTarget.Standalone;
            ScriptingImplementation previous = PlayerSettings.GetScriptingBackend(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = "Builds/NetworkLobby/MunchkinPC.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = options
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Network lobby build failed: " + report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(target, previous); }
        }
    }
}
