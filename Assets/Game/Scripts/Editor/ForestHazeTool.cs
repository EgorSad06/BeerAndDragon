using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Синяя дымка на уровне «Лес» (Tools/BeerAndDragon/Forest Blue Haze): в открытую сцену ставится глобальный Volume
// «Forest Blue Haze» с профилем Assets/Game/Settings/ForestHazeProfile. Профиль перекрывает только дымку
// RetroColorVolume (цвет, дальность, плотность, небо) -- пикселизация, уровни цвета и дизеринг остаются из
// DefaultVolumeProfile, а в остальных сценах дымка прежняя, рыжая. Править -- в инспекторе профиля.
public static class ForestHazeTool
{
    public const string ProfilePath = "Assets/Game/Settings/ForestHazeProfile.asset";
    public const string ObjectName = "Forest Blue Haze";

    public static readonly Color Blue = new Color(0.32f, 0.46f, 0.78f);
    public const float Start = 4f, End = 38f, Max = 0.88f, Sky = 0.45f;
    public const int Steps = 8;

    [MenuItem("Tools/BeerAndDragon/Forest Blue Haze")]
    public static void Add()
    {
        VolumeProfile profile = MakeProfile();
        GameObject go = GameObject.Find(ObjectName);
        if (go == null)
        {
            go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Синяя дымка");
        }
        Volume v = go.GetComponent<Volume>();
        if (v == null) v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 10f;      // выше профиля по умолчанию; ускорение (SpeedMotionBlur, 100) -- своё, дымку не трогает
        v.weight = 1f;
        v.sharedProfile = profile;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[BeerAndDragon] Синяя дымка: «{ObjectName}» в сцене {go.scene.name}, профиль {ProfilePath}. Сохрани сцену.");
    }

    public static VolumeProfile MakeProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }
        if (!profile.TryGet(out RetroColorVolume fog))
        {
            fog = profile.Add<RetroColorVolume>(false);     // false: остальные параметры не перекрываются
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, profile);
        }
        fog.fogColor.Override(Blue);
        fog.fogStart.Override(Start);
        fog.fogEnd.Override(End);
        fog.fogMax.Override(Max);
        fog.skyFog.Override(Sky);
        fog.fogSteps.Override(Steps);
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }
}
