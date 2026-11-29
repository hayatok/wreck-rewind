using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace WreckRewind.Editor
{
    public static class BuildPrototype
    {
        private const string ScenePath = "Assets/Scenes/Arcade.unity";

        [MenuItem("Wreck Rewind/Build Windows Prototype")]
        public static void Windows()
        {
            if (!File.Exists(ScenePath))
            {
                var empty = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(empty, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Wreck Rewind";
            PlayerSettings.companyName = "Wreck Rewind";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = UnityEngine.FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();

            string output = OutputPath("../out/Product/Wreck Rewind.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            Build(BuildTarget.StandaloneWindows64, output);
        }

        [MenuItem("Wreck Rewind/Build Web for GitHub Pages")]
        public static void Web()
        {
            string output = OutputPath("../out/WebGame");
            string template = PlayerSettings.WebGL.template;
            WebGLCompressionFormat compression = PlayerSettings.WebGL.compressionFormat;
            bool fallback = PlayerSettings.WebGL.decompressionFallback;
            var exceptions = PlayerSettings.WebGL.exceptionSupport;
            try
            {
                PlayerSettings.WebGL.template = "PROJECT:WreckRewind";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                Build(BuildTarget.WebGL, output);
                File.WriteAllText(Path.Combine(output, ".nojekyll"), "");
                string licenses = Path.Combine(output, "Licenses");
                Directory.CreateDirectory(licenses);
                foreach (string font in Directory.GetFiles("Assets/Resources/Fonts", "OFL-*.txt"))
                    File.Copy(font, Path.Combine(licenses, Path.GetFileName(font)), true);
                File.Copy("Assets/Resources/Maps/Attribution.txt", Path.Combine(licenses, "OpenStreetMap.txt"), true);
                string mapData = Path.Combine(output, "MapData");
                Directory.CreateDirectory(mapData);
                foreach (string map in Directory.GetFiles("Assets/Resources/Maps", "*.json"))
                    File.Copy(map, Path.Combine(mapData, Path.GetFileName(map)), true);
                foreach (string map in Directory.GetFiles("Assets/Resources/RealCities", "*.xml"))
                    File.Copy(map, Path.Combine(mapData, Path.GetFileName(map)), true);
            }
            finally
            {
                PlayerSettings.WebGL.template = template;
                PlayerSettings.WebGL.compressionFormat = compression;
                PlayerSettings.WebGL.decompressionFallback = fallback;
                PlayerSettings.WebGL.exceptionSupport = exceptions;
                AssetDatabase.SaveAssets();
            }
        }

        private static string OutputPath(string fallback)
        {
            string[] args=Environment.GetCommandLineArgs();
            int outputIndex=Array.IndexOf(args,"-wreck-build-output");
            return Path.GetFullPath(outputIndex>=0&&outputIndex+1<args.Length?args[outputIndex+1]:fallback);
        }

        private static void Build(BuildTarget target, string output)
        {
            BuildReport report = BuildPipeline.BuildPlayer(
                new[] { ScenePath }, output, target, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"{target} build failed: {report.summary.result}");
            Debug.Log("WRECK REWIND BUILD OK: " + output);
        }
    }
}
