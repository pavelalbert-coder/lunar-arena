using System;
using System.Reflection;
using Lunar.Transport;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Dedicated Hub run only. Never change the user's Play Mode preferences.
#if UNITY_6000_7_OR_NEWER
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
public static class ReleaseValidation
{
    private static int starts;
    private static double deadline, nextStart;
    private static bool waiting;
    private static bool failed;

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-silentTest") < 0 || Array.IndexOf(args, "-noaudio") < 0 ||
            Array.IndexOf(args, "-quit") >= 0 || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Run with -noaudio -silentTest in a fresh editor without -quit.");
        if (!EditorSettings.enterPlayModeOptionsEnabled ||
            (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
            throw new InvalidOperationException("This check requires domain reload to be disabled.");
        const string scenePath = "Assets/LunarArena.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (UnityEngine.SceneManagement.SceneManager.sceneCount != 1 || scene.isDirty ||
            (!string.IsNullOrEmpty(scene.path) && scene.path != scenePath))
            throw new InvalidOperationException("Keep edits safe. Open only the saved " + scenePath + " before validation.");
        if (string.IsNullOrEmpty(scene.path))
            scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath);
        if (!scene.isLoaded || scene.path != scenePath)
            throw new InvalidOperationException("Cannot validate scene " + scenePath);
        Debug.Log("VALIDATION SCENE " + scene.path);
        starts = 0;
        failed = false;
        deadline = EditorApplication.timeSinceStartup + 100;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += Watchdog;
        ScheduleStart();
    }

    private static void ScheduleStart()
    {
        waiting = true;
        nextStart = EditorApplication.timeSinceStartup + 2;
    }

    private static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup > deadline)
        {
            Debug.LogError("PLAY RESET TIMEOUT");
            EditorApplication.Exit(1);
            return;
        }
        // Unity may drop a Play request during the initial import and layout restore.
        if (waiting && EditorApplication.timeSinceStartup >= nextStart &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            nextStart = EditorApplication.timeSinceStartup + 5;
            Begin();
        }
    }

    private static void Begin()
    {
        // A leftover subscriber must be cleared during SubsystemRegistration.
        LanWire.Diagnostic -= Sentinel;
        LanWire.Diagnostic += Sentinel;
        Debug.Log($"VALIDATION PLAY REQUEST {starts + 1}");
        EditorApplication.EnterPlaymode();
    }

    private static void Sentinel(Exception error) => failed = true;

    private static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            waiting = false;
            starts++;
            try
            {
                var field = typeof(LanWire).GetField("Diagnostic", BindingFlags.NonPublic | BindingFlags.Static);
                var callbacks = (field?.GetValue(null) as Delegate)?.GetInvocationList();
                Action<Exception> expected = Debug.LogWarning;
                if (callbacks == null || callbacks.Length != 1 || !callbacks[0].Equals(expected) ||
                    AudioListener.volume != 0 || UnityEngine.Object.FindAnyObjectByType<LunarArena>() == null)
                    throw new InvalidOperationException("Unexpected LAN subscriber, missing game or unmuted test");
                Debug.Log($"PLAY RESET OK run={starts} listeners=1 silent=true");
            }
            catch (Exception ex) { failed = true; Debug.LogException(ex); }
            EditorApplication.delayCall += EditorApplication.ExitPlaymode;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            LanWire.Diagnostic -= Sentinel;
            if (!failed && starts == 1) ScheduleStart();
            else
            {
                EditorApplication.playModeStateChanged -= OnState;
                EditorApplication.update -= Watchdog;
                EditorApplication.delayCall += Finish;
            }
        }
    }

    private static void Finish()
    {
        int result = 1;
        try
        {
            if (failed || starts != 2) throw new InvalidOperationException("Play Mode reset failed");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LUNAR_PLAYER_DIR")))
                throw new InvalidOperationException("Use separate default output paths for profiling and release");
            var previous = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                LocalWinBuild.Build($"../../work/Diagnostics/{stamp}/LunarArena.exe",
                    BuildOptions.Development | BuildOptions.CleanBuildCache);
            }
            finally { PlayerSettings.enableFrameTimingStats = previous; }
            LocalWinBuild.CleanWindows();
            Debug.Log("RELEASE VALIDATION OK");
            result = 0;
        }
        catch (Exception ex) { Debug.LogException(ex); }
        EditorApplication.Exit(result);
    }
}
