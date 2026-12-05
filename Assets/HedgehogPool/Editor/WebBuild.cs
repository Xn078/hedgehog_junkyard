using System.Linq;
using UnityEditor;
using UnityEngine;

// builds the web version into docs/ so github pages can serve it
public static class WebBuild
{
    [MenuItem("Tools/Build Web (docs folder)")]
    public static void Build()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };

        // github pages doesnt send the compression headers, so just dont compress
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;

        var report = BuildPipeline.BuildPlayer(scenes, "docs", BuildTarget.WebGL, BuildOptions.None);
        Debug.Log("web build: " + report.summary.result + "  " + report.summary.totalSize / (1024*1024) + " MB");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
