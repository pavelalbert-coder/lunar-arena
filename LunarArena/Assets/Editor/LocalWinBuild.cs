using UnityEditor;
using UnityEngine;
using System.IO;

public static class LocalWinBuild
{
    [MenuItem("Lunar Arena/Build Windows LAN")]
    public static void Run() => Build($"../../work/PublicWindows/LunarArena-{PlayerSettings.bundleVersion}/LunarArena.exe");

    [MenuItem("Lunar Arena/Build Windows Preview")]
    public static void Preview() => Build("../../work/Preview/LunarArena.exe");

    [MenuItem("Lunar Arena/Clean Windows Build")]
    public static void CleanWindows()
    {
        string stamp = System.DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        Build($"../../work/CleanWindows/{stamp}/LunarArena.exe", BuildOptions.CleanBuildCache);
    }

    internal static void Build(string relativePath, BuildOptions options = BuildOptions.None)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(PlayerSettings.bundleVersion, @"\A[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new System.InvalidOperationException("Set a numeric major.minor.patch version in Player Settings.");
        if (!(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset))
            throw new System.InvalidOperationException("Lunar Arena requires URP.");
        foreach (var name in new[] { "StandardGlow", "StandardHull" })
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/" + name + ".mat");
            if (!material || material.shader.name != "Universal Render Pipeline/Lit" ||
                material.IsKeywordEnabled("_EMISSION") != (name == "StandardGlow"))
                throw new System.InvalidOperationException("Missing URP material " + name);
        }

        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BastionIcon.png");
        if (!icon) throw new FileNotFoundException("Missing BastionIcon.png");
        foreach (var target in new[]{UnityEditor.Build.NamedBuildTarget.Unknown, UnityEditor.Build.NamedBuildTarget.Standalone})
        {
            var sizes = PlayerSettings.GetIconSizes(target, IconKind.Application);
            if (sizes.Length == 0) continue;
            var icons = System.Array.ConvertAll(sizes, _ => icon);
            PlayerSettings.SetIcons(target, icons, IconKind.Application);
        }
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.show = false;
        AssetDatabase.SaveAssets();
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.runInBackground = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.forceSingleInstance = false;
        string output = System.Environment.GetEnvironmentVariable("LUNAR_PLAYER_DIR");
        string file;
        if (string.IsNullOrWhiteSpace(output))
            file = Path.GetFullPath(Path.Combine(Application.dataPath, relativePath));
        else
        {
            if (!Path.IsPathFullyQualified(output))
                throw new System.ArgumentException("LUNAR_PLAYER_DIR requires an absolute path.");
            file = Path.Combine(output, "LunarArena.exe");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var result = BuildPipeline.BuildPlayer(new[] { "Assets/LunarArena.unity" }, file, BuildTarget.StandaloneWindows64, options);
        if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception(result.summary.result.ToString());
        Debug.Log("LAN BUILD OK " + file);
    }
}
