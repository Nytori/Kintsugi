using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WeeklyWebGLBuild
{
    const string TriggerName = "webgl-weekly.request";

    [InitializeOnLoadMethod]
    static void WatchTrigger()
    {
        var trigger = Path.Combine(ProjectRoot, "Builds", TriggerName);
        if (!File.Exists(trigger))
            return;

        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        EditorApplication.update -= Poll;

        var trigger = Path.Combine(ProjectRoot, "Builds", TriggerName);
        if (File.Exists(trigger))
            File.Delete(trigger);

        EditorApplication.delayCall += Build;
    }

    [MenuItem("Kintsugi/Build WebGL")]
    public static void Build()
    {
        var root = ProjectRoot;
        var builds = Path.Combine(root, "Builds");
        Directory.CreateDirectory(builds);

        var stamp = DateTime.Now.ToString("yyyy-MM-dd");
        var outDir = Path.Combine(builds, "WebGL-" + stamp);
        var resultPath = Path.Combine(builds, "webgl-build-result.txt");

        try
        {
            if (Directory.Exists(outDir))
                Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            File.WriteAllText(resultPath, "started " + DateTime.Now.ToString("o") + Environment.NewLine +
                "output " + outDir + Environment.NewLine +
                "scenes " + string.Join(", ", scenes) + Environment.NewLine);

            if (scenes.Length == 0)
            {
                File.AppendAllText(resultPath, "FAILED no enabled scenes" + Environment.NewLine);
                return;
            }

            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                subtarget = (int)WebGLTextureSubtarget.DXT,
                options = BuildOptions.None
            };

            Debug.Log("Weekly WebGL build started: " + outDir);
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            File.AppendAllText(resultPath,
                "result " + summary.result + Environment.NewLine +
                "errors " + summary.totalErrors + Environment.NewLine +
                "warnings " + summary.totalWarnings + Environment.NewLine +
                "size " + summary.totalSize + Environment.NewLine +
                "path " + summary.outputPath + Environment.NewLine +
                "finished " + DateTime.Now.ToString("o") + Environment.NewLine);

            if (summary.result != BuildResult.Succeeded)
                Debug.LogError("Weekly WebGL build failed: " + summary.result);
            else
                Debug.Log("Weekly WebGL build succeeded: " + summary.outputPath);
        }
        catch (Exception exception)
        {
            File.AppendAllText(resultPath, "EXCEPTION " + exception + Environment.NewLine);
            Debug.LogException(exception);
        }
    }

    static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
}
