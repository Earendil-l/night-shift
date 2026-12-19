using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nobet.EditorTools
{
    /// <summary>Menu: Night Shift → ... One-click scene setup and Windows build.</summary>
    public static class NobetSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string ProductName = "Night Shift";
        public const string BuildPath = "Builds/Windows/NightShift.exe";

        [MenuItem("Night Shift/Ana sahneyi oluştur")]
        public static void CreateScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            ApplyPlayerSettings();
            Debug.Log("[Night Shift] Sahne hazır: " + ScenePath);
        }

        /// <summary>Window title, product name and window size of the built game.</summary>
        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Night Shift";
            PlayerSettings.productName = ProductName;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Night Shift/Windows için derle")]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            ApplyPlayerSettings();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log("[Night Shift] Build sonucu: " + report.summary.result);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
