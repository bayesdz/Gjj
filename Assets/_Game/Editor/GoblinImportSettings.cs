using UnityEditor;
using UnityEngine;

// Import settings for the evil goblin model (Assets/_Game/Art/Characters/Goblin):
// Humanoid rig and texture types. Clip settings live in GoblinAnimator (saved to .meta).
public class GoblinImportSettings : AssetPostprocessor
{
    const string Folder = "Assets/_Game/Art/Characters/Goblin/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        // Клипы Mixamo (Goblin/Mixamo) — только скелет и анимация; модель — без анимаций.
        // Материалы модели назначает Zone1Builder.ApplyGoblinMaterials.
        mi.importAnimation = assetPath.Contains("/Mixamo/");
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = 2048;
        if (assetPath.Contains("_Normal"))
            ti.textureType = TextureImporterType.NormalMap;
        else if (assetPath.Contains("_MetallicSmoothness"))
            ti.sRGBTexture = false;
    }
}
