using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace IoTLab.Editor
{
    /// <summary>
    /// Builds the lab for the browser (WebGL) from the menu "IoT Lab / Build WebGL" or from the command line:
    /// Unity -batchmode -quit -projectPath [project] -executeMethod IoTLab.Editor.WebGLBuilder.Build
    /// The result goes to the Build/WebGL folder of the project (ignored by Git).
    /// </summary>
    public static class WebGLBuilder
    {
        public const string OutputFolder = "Build/WebGL";

        [MenuItem("IoT Lab/Build WebGL")]
        public static void Build()
        {
            string[] scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
            if (scenes.Length == 0)
                throw new InvalidOperationException("No enabled scene in the Build Settings.");

            ShaderAnchors.Ensure();
            KeepEditorOnlyPackagesOutOfThePlayer();

            // The page template of the project: the canvas fills the window and renders at the screen's pixel ratio.
            PlayerSettings.WebGL.template = "PROJECT:IoTLab";

            // No compression: a plain static server (and the file system) can serve the files as they are.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputFolder,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"WebGL build {summary.result}: {summary.totalErrors} errors, {summary.totalWarnings} warnings, " +
                      $"{summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalTime.TotalSeconds:F0} s -> {Path.GetFullPath(OutputFolder)}");

            if (summary.result != BuildResult.Succeeded)
                throw new Exception("WebGL build failed: " + summary.result);
        }

        /// <summary>
        /// The App UI package (a dependency of the AI Assistant editor tool) ships a native WebGL library that does not
        /// link in this project. The lab does not use it. App UI leaves its runtime out of a player when this define is
        /// set, but it only sets the define for the platform that was selected when the project was opened (Standalone).
        /// </summary>
        private static void KeepEditorOnlyPackagesOutOfThePlayer()
        {
            const string define = "APP_UI_EDITOR_ONLY";
            NamedBuildTarget target = NamedBuildTarget.WebGL;
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
            if (Array.IndexOf(defines, define) >= 0) return;

            var updated = new string[defines.Length + 1];
            defines.CopyTo(updated, 0);
            updated[defines.Length] = define;
            PlayerSettings.SetScriptingDefineSymbols(target, updated);
        }
    }
}
