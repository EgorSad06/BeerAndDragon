using UnityEditor;
using UnityEngine;

// Картинки портрета рыцаря (Resources/UI/Portrait, их грузит PlayerPortrait):
//  - Portrait* (рамка, кровь, череп) -- спрайты UI с прозрачностью; мип-карты (Kaiser, трилинейно, со сдвигом к
//    чёткости), иначе тонкий узор рамки при уменьшении рассыпается в кашу;
//  - KnightHelmet_0..4 -- стадии повреждений шлема (tools/blender/helmet_damage.py), обычные текстуры 1024.
// Картинки экрана смерти (Resources/UI/Death, их грузит DeathScreen):
//  - DeathCard -- карта таро: без сжатия и без подгонки к степени двойки, иначе тонкие линии гравюры плывут;
//  - DeathFog -- дымка, тайлится (шейдер её прокручивает).
// Картинки главного меню (Resources/UI/Menu, их грузит MainMenu): спрайты UI без сжатия -- фоны 1920x1080
// и рамки кнопок; мип-карты, чтобы уменьшенные рамки не рябили.
// Картинки HUD (Resources/UI/Hud: колесо предметов, рамка оружия -- tools/sprites/hud_wheel.py) -- так же: спрайты
// без сжатия и без подгонки к степени двойки (иначе кольцо и диск колеса сплющивает). Так же -- картинки UI третьего
// уровня (Resources/UI/Levels/Lvl3: черепа, смерть со свитком, граната, лента, ящики -- tools/sprites/lvl3_ui.py).
// Картинки финала (Resources/UI/Ending, их грузит EndingScreen; tools/sprites/ending_pictures.py): ending_* --
// пиксель-арт маленького размера, без сглаживания (Point) и без сжатия, иначе квадраты расплываются; lemon -- с
// прозрачностью, обычное сглаживание.
public class PortraitTextureImporter : AssetPostprocessor
{
    private const string EndingFolder = "Assets/Game/Resources/UI/Ending/";
    private const string Folder = "Assets/Game/Resources/UI/Portrait/";
    private const string DeathFolder = "Assets/Game/Resources/UI/Death/";
    private const string MenuFolder = "Assets/Game/Resources/UI/Menu/";
    private const string HudFolder = "Assets/Game/Resources/UI/Hud/";
    private const string Lvl3Folder = "Assets/Game/Resources/UI/Levels/Lvl3/";

    void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (path.StartsWith(EndingFolder))
        {
            TextureImporter e = (TextureImporter)assetImporter;
            bool pixel = System.IO.Path.GetFileName(path).StartsWith("ending_");
            e.textureType = TextureImporterType.Default;
            e.alphaIsTransparency = !pixel;
            e.mipmapEnabled = false;
            e.npotScale = TextureImporterNPOTScale.None;
            e.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;
            e.wrapMode = TextureWrapMode.Clamp;
            e.maxTextureSize = 2048;
            e.textureCompression = TextureImporterCompression.Uncompressed;
            return;
        }
        if (path.StartsWith(MenuFolder) || path.StartsWith(HudFolder) || path.StartsWith(Lvl3Folder))
        {
            TextureImporter m = (TextureImporter)assetImporter;
            m.textureType = TextureImporterType.Sprite;
            m.spriteImportMode = SpriteImportMode.Single;
            m.alphaIsTransparency = true;
            m.mipmapEnabled = true;
            m.filterMode = FilterMode.Trilinear;
            m.wrapMode = TextureWrapMode.Clamp;
            m.maxTextureSize = 2048;
            m.textureCompression = TextureImporterCompression.Uncompressed;
            // рамку с руками растягиваем по 9-slice в панель настроек: руки в верхних углах не тянутся
            if (System.IO.Path.GetFileName(path).StartsWith("FrameHands")) m.spriteBorder = new Vector4(95f, 20f, 95f, 125f);
            return;
        }
        if (path.StartsWith(DeathFolder))
        {
            TextureImporter d = (TextureImporter)assetImporter;
            d.textureType = TextureImporterType.Default;
            d.npotScale = TextureImporterNPOTScale.None;
            d.mipmapEnabled = true;
            d.filterMode = FilterMode.Trilinear;
            d.textureCompression = TextureImporterCompression.Uncompressed;
            bool fog = System.IO.Path.GetFileName(path).StartsWith("DeathFog");
            d.wrapMode = fog ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            d.alphaIsTransparency = !fog;
            return;
        }
        if (!path.StartsWith(Folder)) return;
        TextureImporter t = (TextureImporter)assetImporter;
        t.wrapMode = TextureWrapMode.Clamp;
        if (System.IO.Path.GetFileName(assetPath).StartsWith("Portrait"))
        {
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.alphaIsTransparency = true;
            t.mipmapEnabled = true;
            t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.mipMapBias = -0.5f;
            t.filterMode = FilterMode.Trilinear;
            t.textureCompression = TextureImporterCompression.Uncompressed;
        }
        else
        {
            t.mipmapEnabled = false;
            t.textureType = TextureImporterType.Default;
            t.maxTextureSize = 1024;
            t.filterMode = FilterMode.Bilinear;
        }
    }
}
