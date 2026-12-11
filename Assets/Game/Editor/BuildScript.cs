using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AshenOath.EditorTools
{
    /// <summary>Command-line and menu builds. Output goes to Builds/ (git-ignored).</summary>
    public static class BuildScript
    {
        [MenuItem("Ashen Oath/Build/Windows x64")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/AshenOath.exe");

        /// <summary>Same game in its own folder, used to record reel footage without touching Builds/Windows.</summary>
        public static void BuildWindowsReelRecorder() => Build(BuildTarget.StandaloneWindows64, "Builds/ReelRecorder/AshenOath.exe");

        [MenuItem("Ashen Oath/Build/Android APK")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/AshenOath.apk");
        }

        static void Build(BuildTarget target, string output)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[Build] {target}: {s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalSize / (1024 * 1024)} MB, {s.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
