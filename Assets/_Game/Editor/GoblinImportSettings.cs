using UnityEditor;
using UnityEngine;

// Import settings for the evil goblin model (Assets/_Game/Art/Characters/Goblin):
// Humanoid rig, normal / metallic-smoothness texture types, URP Lit skin material.
public class GoblinImportSettings : AssetPostprocessor
{
    const string Folder = "Assets/_Game/Art/Characters/Goblin/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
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

    void OnPostprocessMaterial(Material m)
    {
        if (!assetPath.StartsWith(Folder) || m.name != "M_Goblin_Skin") return;
        var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "T_Goblin_BaseColor.png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "T_Goblin_Normal.png");
        var metal = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "T_Goblin_MetallicSmoothness.png");
        if (baseMap) { m.SetTexture("_BaseMap", baseMap); m.SetColor("_BaseColor", Color.white); }
        if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
        if (metal)
        {
            m.SetTexture("_MetallicGlossMap", metal);
            m.SetFloat("_Smoothness", 1f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
    }
}
