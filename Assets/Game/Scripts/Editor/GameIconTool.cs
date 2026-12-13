using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Иконка игры (рыцарь и дракон с пивом; tools/sprites/game_icon.py): Assets/Game/Assets/Icon/game_icon.png --
// иконка по умолчанию в Player Settings (её берут .exe на Windows и окно игры на Windows и Linux).
// Tools/BeerAndDragon/Build/Apply Game Icon; BuildTool ставит её сам перед каждой сборкой.
public static class GameIconTool
{
    public const string IconPath = "Assets/Game/Assets/Icon/game_icon.png";

    [MenuItem("Tools/BeerAndDragon/Build/Apply Game Icon")]
    public static bool Apply()
    {
        var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет иконки " + IconPath);
            return false;
        }
        bool changed = importer.textureType != TextureImporterType.Default || importer.mipmapEnabled
            || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.maxTextureSize != 1024;
        if (changed)
        {
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (icon == null) return false;
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);   // иконка по умолчанию
        Texture2D[] current = PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Any);
        if (current != null && current.Length > 0)                                          // свои у Standalone -- тоже эта
        {
            for (int i = 0; i < current.Length; i++) current[i] = icon;
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, current, IconKind.Any);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[BeerAndDragon] Иконка игры: " + IconPath);
        return true;
    }
}
