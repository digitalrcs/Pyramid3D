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
        if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
        Directory.CreateDirectory("Assets/Resources/Materials");
        Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(material, MaterialPath);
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
        if (!assetPath.Contains("Resources/RoomArt")) return;
        TextureImporter importer = (TextureImporter)assetImporter;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Repeat;
    }
}
