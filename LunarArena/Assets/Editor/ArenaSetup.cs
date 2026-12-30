using Lunar.Simulation;
using Lunar.Graphics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The lock belongs to the editor and must survive until the matching unlock.
#if UNITY_6000_7_OR_NEWER
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
[InitializeOnLoad]
public static class ArenaSetup
{
    private const string path = "Assets/LunarArena.unity";
    static ArenaSetup()
    {
        EditorApplication.delayCall += Prepare;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.quitting += ReleaseReloadLock;
    }

    // A domain reload drops the non-serialized match, audio and UI services.
    // Keep the running game intact and apply script changes after leaving Play.
    private static bool ownsReloadLock;

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && !ownsReloadLock &&
            SceneManager.GetActiveScene().path == path)
        {
            EditorApplication.LockReloadAssemblies();
            ownsReloadLock = true;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode ||
                 state == PlayModeStateChange.EnteredEditMode)
        {
            ReleaseReloadLock();
        }
    }

    private static void ReleaseReloadLock()
    {
        if (!ownsReloadLock)
            return;

        ownsReloadLock = false;
        EditorApplication.UnlockReloadAssemblies();
    }

    [MenuItem("Lunar Arena/Kestrel")]
    private static void Kestrel() => Choose(0);
    [MenuItem("Lunar Arena/Orion")]
    private static void Orion() => Choose(1);
    [MenuItem("Lunar Arena/Bastion")]
    private static void Bastion() => Choose(2);
    [MenuItem("Lunar Arena/Swift")]
    private static void Swift() => Choose(3);
    [MenuItem("Lunar Arena/Titan")]
    private static void Titan() => Choose(4);
    private static void Choose(int i)
    {
        Selection.activeObject = Profile(i);
        EditorApplication.ExecuteMenuItem("Window/General/Inspector");
    }

    private static TankProfile Profile(int i)
    {
        string file = "Assets/Resources/" + Duel.Names[i] + "Config.asset";
        var p = AssetDatabase.LoadAssetAtPath<TankProfile>(file);
        if (!p)
        {
            p = ScriptableObject.CreateInstance<TankProfile>();
            p.model = i;
            p.Restore();
            AssetDatabase.CreateAsset(p, file);
        }

        return p;
    }

    private static void Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        for (int i = 0; i < Duel.Names.Length; i++)
            Profile(i);
        if (EditorBuildSettings.scenes.Length == 0)
            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(path, true)};
        var current = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(current.path) && !current.isDirty && SceneManager.sceneCount == 1)
            EditorSceneManager.OpenScene(path);
    }
}

[CustomEditor(typeof(TankProfile))]
public class TankInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var p = (TankProfile)target;
        serializedObject.Update();
        EditorGUILayout.LabelField("TYCHO   /   " + Duel.Names[p.model].ToUpper(), EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Changes take effect the next time you enter Play mode. Times are in seconds. Each tile spans 2 units.", MessageType.Info);
        Group("Drive", "size:Size|mass:Mass|forward:Forward speed|reverse:Reverse speed|acceleration:Acceleration|braking:Braking|turn:Turn rate °/s|movingTurn:Moving turn rate|grip:Grip|mud:Mud speed|suspension:Suspension");
        Group("Cannon", "power:Impact force|minimum:Min range|maximum:Max range|chargeTime:Automatic fire delay|reload:Reload time|shellSpeed:Shell speed|spread:Spread radius|blast:Blast radius|falloff:Damage falloff|recoil:Recoil|pitRadius:Crater radius|structureDamage:Obstacle damage");
        Group("Armor and tracks   /   resistance 0–1", "hp:Health|front:Front armor|side:Side armor|rear:Rear armor|splashArmor:Splash resistance|trackResistance:Track resistance");
        Group("Appearance and sound", "turret:Turret 0 to 4|barrelLength:Barrel length|trackWidth:Track width|blue:Blue player|red:Red player|pattern:Pattern 0 / 1 / 2|stripe:Armor stripe|lights:Lights|smoke:Smoke|tracks:Track lifetime|tilt:Tilt|enginePitch:Engine pitch|shotPitch:Gun pitch");
        serializedObject.ApplyModifiedProperties();
        if (GUILayout.Button("Restore defaults"))
        {
            Undo.RecordObject(p, "Default tank");
            p.Restore();
            EditorUtility.SetDirty(p);
        }
    }

    private void Group(string title, string entries)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        foreach (string entry in entries.Split('|'))
        {
            var kv = entry.Split(':');
            var prop = serializedObject.FindProperty("settings." + kv[0]);
            if (prop.propertyType == SerializedPropertyType.String)
            {
                var c = Workshop.Hex(prop.stringValue);
                prop.stringValue = ColorUtility.ToHtmlStringRGB(EditorGUILayout.ColorField(kv[1], c));
            }
            else
                EditorGUILayout.PropertyField(prop, new GUIContent(kv[1]));
        }
    }
}
