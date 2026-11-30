// PyramidSetup.cs (editor only)
// One-click project setup and Windows build. Also usable from the command line:
//   Unity.exe -batchmode -quit -projectPath Game3D -executeMethod PyramidSetup.BuildWindows
//
// Setup creates the base material, the single game scene (one object with
// GameController; everything else is built in code), URP shadow settings
// and player settings.

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class PyramidSetup
{
    const string ScenePath = "Assets/Scenes/Pyramid.unity";
    const string MaterialPath = "Assets/Resources/Materials/BaseLit.mat";
    const string BuildPath = "Builds/Windows/Pyramid3D.exe";

    [MenuItem("Pyramid/Set Up Project")]
    public static void SetUp()
    {
        CreateBaseMaterial();
        CreateScene();
        ConfigureRenderPipeline();
        ConfigurePlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("Pyramid setup complete.");
    }

    [MenuItem("Pyramid/Build Windows")]
    public static void BuildWindows()
    {
        SetUp();
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = BuildPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log("Build result: " + report.summary.result + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // Prints where Blender's "front" and "right" markers land in Unity.
    public static void ReportOrientation()
    {
        AssetDatabase.Refresh();
        GameObject marker = Resources.Load<GameObject>("Models/orientation");
        foreach (Renderer part in marker.GetComponentsInChildren<Renderer>())
            Debug.Log("ORIENT " + part.name + " centre " + part.bounds.center + " rotation " + part.transform.rotation.eulerAngles + " scale " + part.transform.lossyScale);
        GameObject mummy = Resources.Load<GameObject>("Models/mummy");
        foreach (Transform child in mummy.GetComponentsInChildren<Transform>())
            Debug.Log("MUMMY " + child.name + " at " + child.position + " rot " + child.rotation.eulerAngles + " mats " + (child.GetComponent<Renderer>() ? string.Join(",", System.Array.ConvertAll(child.GetComponent<Renderer>().sharedMaterials, m => m.name)) : ""));
    }

    static void CreateBaseMaterial()
    {
        // The saved material carries every shader feature the game switches on at run
        // time (emission, normal maps, occlusion) so those shader versions are built.
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = material == null;
        if (isNew)
        {
            Directory.CreateDirectory("Assets/Resources/Materials");
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        }
        material.EnableKeyword("_EMISSION");
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_OCCLUSIONMAP");
        material.SetTexture("_BumpMap", Texture2D.normalTexture);
        material.SetTexture("_OcclusionMap", Texture2D.whiteTexture);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        if (isNew) AssetDatabase.CreateAsset(material, MaterialPath);
        else EditorUtility.SetDirty(material);

        // An unlit material for the lamp and sword held in front of the camera.
        const string unlitPath = "Assets/Resources/Materials/BaseUnlit.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(unlitPath) == null)
            AssetDatabase.CreateAsset(new Material(Shader.Find("Universal Render Pipeline/Unlit")), unlitPath);
    }

    static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject game = new GameObject("Game");
        game.AddComponent<GameController>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    // Turns on shadows for point and spot lights (the lamp and torches) in every URP asset.
    static void ConfigureRenderPipeline()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
        {
            Object asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            SerializedObject settings = new SerializedObject(asset);
            SetBool(settings, "m_AdditionalLightShadowsSupported", true);
            SetInt(settings, "m_AdditionalLightsRenderingMode", 1);     // Per pixel.
            SetInt(settings, "m_AdditionalLightsPerObjectLimit", 8);
            SetInt(settings, "m_AdditionalLightsShadowmapResolution", 4096);
            SetFloat(settings, "m_ShadowDistance", 40f);
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void SetBool(SerializedObject target, string name, bool value) { var p = target.FindProperty(name); if (p != null) p.boolValue = value; }
    static void SetInt(SerializedObject target, string name, int value) { var p = target.FindProperty(name); if (p != null) p.intValue = value; }
    static void SetFloat(SerializedObject target, string name, float value) { var p = target.FindProperty(name); if (p != null) p.floatValue = value; }

    static void ConfigurePlayer()
    {
        // The version comes from the VERSION file at the project root (also used by the installer).
        if (File.Exists("VERSION")) PlayerSettings.bundleVersion = File.ReadAllText("VERSION").Trim();
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/icon-256.png");
        if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        PlayerSettings.companyName = "DigitalRCS";
        PlayerSettings.productName = "Pyramid 3D";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
    }
}

// Blender models: no cameras, lights or animation; keep material names for Art.Named().
public class ModelImporterSettings : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Contains("Resources/Models")) return;
        ModelImporter importer = (ModelImporter)assetImporter;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.addCollider = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }
}

// Keeps the gold pixel-art reliefs crisp.
public class RoomArtImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        TextureImporter importer = (TextureImporter)assetImporter;
        if (assetPath.Contains("Resources/Textures"))
        {
            // Scanned textures: mark normal maps, keep good quality at a sensible size.
            if (assetPath.EndsWith("_nor.jpg")) importer.textureType = TextureImporterType.NormalMap;
            if (assetPath.EndsWith("_ao.jpg")) importer.sRGBTexture = false;
            importer.maxTextureSize = 2048;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            return;
        }
        if (!assetPath.Contains("Resources/RoomArt")) return;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Repeat;
    }
}
