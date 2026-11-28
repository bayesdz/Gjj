using System.Linq;
using UnityEditor;
using UnityEngine;

// Import settings for the evil goblin model (Assets/_Game/Art/Characters/Goblin):
// Humanoid rig, animation clips (names, loops, in-place), normal / metallic-smoothness textures.
public class GoblinImportSettings : AssetPostprocessor
{
    const string Folder = "Assets/_Game/Art/Characters/Goblin/";
    static readonly string[] LoopClips = { "Idle", "Run", "Kneel", "Spared" };

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.importCameras = false;
        mi.importLights = false;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        // Takes are exported only from the armature: "Goblin_Evil|Idle" -> "Idle"; other takes are dropped.
        var keep = clips.Where(c => c.takeName.Contains("|") && c.takeName.StartsWith("Goblin_Evil|")).ToArray();
        foreach (var c in keep)
        {
            c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1);
            c.loopTime = LoopClips.Contains(c.name);
            // Clips are authored in place: keep body motion as keyed, no root motion.
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = keep.Length > 0 ? keep : clips;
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
