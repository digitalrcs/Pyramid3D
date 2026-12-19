// ExplorerMaterials.cs
// Version 2.15: makes the HDRP material assets for the realistic Oklahoma Smith
// (anim_explorer.fbx, built by ArtSource/explorer/export_explorer.py) from the maps
// in Resources/Textures/Explorer, and saves them in Resources/Materials/Explorer.
// The game's Art.Named() hands these to the model by name (explorer_skin, ...).
//
// Run from the menu (Pyramid > Build explorer materials) or in batch mode:
//   Unity -batchmode -quit -projectPath Game3D -executeMethod ExplorerMaterials.Build
//
// Being saved assets (not made at run time), the shader variants they need
// (subsurface skin, alpha-clipped two-sided hair) are kept in the build.

using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

public static class ExplorerMaterials
{
    const string TextureFolder = "Assets/Resources/Textures/Explorer/";
    const string MaterialFolder = "Assets/Resources/Materials/Explorer/";
    const string SkinProfile = "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/SkinDiffusionProfile.asset";

    // name, smoothness, alpha-clipped hair or lashes, subsurface skin
    static readonly (string name, float smooth, bool clipped, bool skin)[] Parts =
    {
        ("explorer_skin", 0.42f, false, true),
        ("explorer_clothes", 0.18f, false, false),
        ("explorer_jacket", 0.2f, false, false),
        ("explorer_hat", 0.12f, false, false),
        ("explorer_boots", 0.45f, false, false),
        ("explorer_satchel", 0.4f, false, false),
        ("explorer_hair", 0.35f, true, false),
        ("explorer_brows", 0.2f, true, false),
        ("explorer_lashes", 0.2f, true, false),
        // The MPFB high-poly eye has an outer shell mapped to the clear
        // corner of the texture. Drawing that shell opaque hides the iris.
        ("explorer_eyes", 0.7f, true, false),
        ("explorer_teeth", 0.6f, false, false),
        ("explorer_tongue", 0.5f, false, true),
    };

    [MenuItem("Pyramid/Build explorer materials")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials/Explorer"))
            AssetDatabase.CreateFolder("Assets/Resources/Materials", "Explorer");
        DiffusionProfileSettings skin = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(SkinProfile);
        foreach (var part in Parts)
        {
            Texture2D colour = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + part.name + "_albedo.png");
            if (colour == null) continue;     // This outfit has no such part (the jacket, say).
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + part.name + "_normal.png");

            string path = MaterialFolder + part.name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit")) { name = part.name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseColorMap", colour);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_NormalMap", normal);
            material.SetFloat("_NormalScale", 1f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", part.smooth);
            material.SetFloat("_AlphaCutoffEnable", part.clipped ? 1f : 0f);
            material.SetFloat("_AlphaCutoff", 0.4f);
            bool bothFaces = part.name == "explorer_hat" || (part.clipped && part.name != "explorer_eyes");
            material.SetFloat("_DoubleSidedEnable", bothFaces ? 1f : 0f);
            if (part.skin && skin != null)
            {
                material.SetMaterialType(MaterialId.LitSSS);
                HDMaterial.SetDiffusionProfile(material, skin);
                material.SetFloat("_SubsurfaceMask", 1f);
            }
            else material.SetMaterialType(MaterialId.LitStandard);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ExplorerMaterials] Explorer materials built.");
    }
}

// Normal maps of the explorer are imported as normal maps; colour maps keep their alpha (hair cards).
public class ExplorerTextureImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("Resources/Textures/Explorer/")) return;
        TextureImporter importer = (TextureImporter)assetImporter;
        importer.maxTextureSize = 2048;
        if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
        else { importer.sRGBTexture = true; importer.alphaIsTransparency = true; }
    }
}
