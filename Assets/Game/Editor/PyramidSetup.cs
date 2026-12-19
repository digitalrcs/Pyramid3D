// PyramidSetup.cs (editor only)
// One-click project setup and Windows build. Also usable from the command line:
//   Unity.exe -batchmode -quit -projectPath Game3D -executeMethod PyramidSetup.BuildWindows
//
// Setup creates the HDRP render pipeline asset, the base materials, the
// single game scene (one object with GameController plus the lighting
// "volume" that sets exposure, fog and colour grading; everything else is
// built in code) and the player settings.

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class PyramidSetup
{
    const string ScenePath = "Assets/Scenes/Pyramid.unity";
    const string MaterialPath = "Assets/Resources/Materials/BaseLit.mat";
    const string BuildPath = "Builds/Windows/Pyramid3D.exe";
    const string SteamBuildPath = "Builds/Steam/Pyramid3D.exe";

    [MenuItem("Pyramid/Set Up Project")]
    public static void SetUp()
    {
        ConfigureRenderPipeline();
        CreateBaseMaterial();
        CreateScene();
        ConfigurePlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("Pyramid setup complete.");
    }

    // The normal build: installer and GitHub self-updater.
    [MenuItem("Pyramid/Build Windows")]
    public static void BuildWindows()
    {
        bool qa = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-qaChecks") >= 0;
        Build(BuildPath, qa ? new[] { "PYRAMID_QA" } : new string[0]);
    }

    // The Steam build: same game, but STEAM_BUILD turns off the self-updater
    // (Steam installs and updates the game). Output goes to Builds/Steam,
    // the folder the Steam depot uploads.
    // Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod PyramidSetup.BuildSteam
    [MenuItem("Pyramid/Build Windows (Steam)")]
    public static void BuildSteam()
    {
        Build(SteamBuildPath, new[] { "STEAM_BUILD" });
    }

    // Sets up the project and builds the Windows player to "path" with the
    // given extra scripting symbols (used only for this build, not saved).
    static void Build(string path, string[] defines)
    {
        SetUp();
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = BuildTarget.StandaloneWindows64,
            // SetUp regenerates the scene. Do not reuse serialized level data
            // from a previous player after its scripts or resources change.
            options = BuildOptions.CleanBuildCache,
            extraScriptingDefines = defines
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

    const string SettingsFolder = "Assets/Settings/HDRP";
    const string PipelinePath = SettingsFolder + "/PyramidHDRP.asset";
    const string ProfilePath = SettingsFolder + "/PyramidLook.asset";

    // Small helper textures saved as assets, so the base material's features stay switched on.
    static Texture2D SavedTexture(string name, Color colour, bool normalMap)
    {
        string path = "Assets/Resources/Materials/" + name + ".png";
        if (!File.Exists(path))
        {
            Texture2D texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour;
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap && name != "WhiteMask";
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void CreateBaseMaterial()
    {
        Directory.CreateDirectory("Assets/Resources/Materials");
        Texture2D flatNormal = SavedTexture("FlatNormal", new Color(0.5f, 0.5f, 1f, 1f), true);
        Texture2D whiteMask = SavedTexture("WhiteMask", Color.white, false);
        Texture2D white = SavedTexture("White", Color.white, false);

        // HDRP Lit with normal, mask and emissive maps switched on, so every
        // material copied from it at run time has those shader versions built.
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = material == null;
        if (isNew) material = new Material(Shader.Find("HDRP/Lit"));
        else material.shader = Shader.Find("HDRP/Lit");
        material.SetTexture("_NormalMap", flatNormal);
        material.SetTexture("_MaskMap", whiteMask);
        material.SetTexture("_EmissiveColorMap", white);
        material.SetColor("_EmissiveColor", Color.black);
        HDMaterial.ValidateMaterial(material);
        if (isNew) AssetDatabase.CreateAsset(material, MaterialPath);
        else EditorUtility.SetDirty(material);

        // An unlit material for the lamp and weapons held in front of the camera.
        const string unlitPath = "Assets/Resources/Materials/BaseUnlit.mat";
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(unlitPath);
        if (unlit == null) { unlit = new Material(Shader.Find("HDRP/Unlit")); AssetDatabase.CreateAsset(unlit, unlitPath); }
        else { unlit.shader = Shader.Find("HDRP/Unlit"); EditorUtility.SetDirty(unlit); }
        HDMaterial.ValidateMaterial(unlit);

        // A decal material for blood and ichor splashes (Carnage.cs tints copies of it).
        // It colours the surface and makes it look wet, without changing its bumps.
        const string decalPath = "Assets/Resources/Materials/BaseDecal.mat";
        Material decal = AssetDatabase.LoadAssetAtPath<Material>(decalPath);
        if (decal == null) { decal = new Material(Shader.Find("HDRP/Decal")); AssetDatabase.CreateAsset(decal, decalPath); }
        else decal.shader = Shader.Find("HDRP/Decal");
        decal.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/blood_splat_1.png"));
        if (decal.HasProperty("_AffectAlbedo")) decal.SetFloat("_AffectAlbedo", 1f);
        if (decal.HasProperty("_AffectNormal")) decal.SetFloat("_AffectNormal", 0f);
        if (decal.HasProperty("_AffectSmoothness")) decal.SetFloat("_AffectSmoothness", 1f);
        if (decal.HasProperty("_SmoothnessRemapMax")) decal.SetFloat("_SmoothnessRemapMax", 0.85f);
        if (decal.HasProperty("_SmoothnessRemapMin")) decal.SetFloat("_SmoothnessRemapMin", 0.6f);
        // A solid default mask makes a glossy square even where the splatter is clear.
        decal.SetFloat("_MaskBlendSrc", 0f);
        decal.SetFloat("_Smoothness", .66f);
        HDMaterial.ValidateMaterial(decal);
        EditorUtility.SetDirty(decal);
    }

    static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject game = new GameObject("Game");
        var controller = game.AddComponent<GameController>();
        // A short Windows project path can leave the script reference transient.
        // A build can still report success but start with no controller.
        var script = MonoScript.FromMonoBehaviour(controller);
        if (!script || !AssetDatabase.Contains(script) || script.GetClass() != typeof(GameController))
            throw new InvalidDataException("GameController has no script asset. Reopen Unity with the full project path.");
        GameObject look = new GameObject("Look and fog");
        Volume volume = look.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = CreateLookProfile();
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidDataException("Could not save " + ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    // The tomb's look: fixed exposure for dark interiors, dusty volumetric fog
    // that lights catch as shafts, warm colour grading, bloom on flames and gold,
    // ambient occlusion in the crevices, and a little film grain and vignette.
    static VolumeProfile CreateLookProfile()
    {
        Directory.CreateDirectory(SettingsFolder);
        AssetDatabase.DeleteAsset(ProfilePath);
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);

        Exposure exposure = profile.Add<Exposure>(true);
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(3.5f);

        VisualEnvironment environment = profile.Add<VisualEnvironment>(true);
        environment.skyType.Override((int)SkyType.Gradient);
        GradientSky sky = profile.Add<GradientSky>(true);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        sky.top.Override(new Color(0.41f, 0.6f, 0.78f));
        sky.middle.Override(new Color(0.3f, 0.39f, 0.46f));
        sky.bottom.Override(new Color(0.23f, 0.17f, 0.13f));

        Fog fog = profile.Add<Fog>(true);
        fog.enabled.Override(true);
        fog.meanFreePath.Override(48f);
        fog.albedo.Override(new Color(0.7f, 0.79f, 0.85f));
        fog.baseHeight.Override(-20f);
        fog.maximumHeight.Override(60f);
        fog.enableVolumetricFog.Override(true);
        fog.depthExtent.Override(45f);
        fog.anisotropy.Override(0.35f);

        Tonemapping tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(0.15f);
        bloom.threshold.Override(0.9f);
        bloom.scatter.Override(0.7f);
        ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
        colour.contrast.Override(6f);
        colour.saturation.Override(-3f);
        colour.colorFilter.Override(new Color(1f, 0.99f, 0.97f));
        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.23f);
        vignette.smoothness.Override(0.45f);
        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.08f);
        ScreenSpaceAmbientOcclusion occlusion = profile.Add<ScreenSpaceAmbientOcclusion>(true);
        occlusion.intensity.Override(1.2f);
        ContactShadows contact = profile.Add<ContactShadows>(true);
        contact.enable.Override(true);

        // Ray tracing (RTX cards): true reflections on water, gold, mirrors and
        // polished stone, and ray-traced ambient occlusion. HDRP falls back to the
        // screen-space versions on cards without ray tracing.
        ScreenSpaceReflection reflection = profile.Add<ScreenSpaceReflection>(true);
        reflection.enabled.Override(true);
        reflection.tracing.Override(RayCastingMode.RayTracing);
        reflection.minSmoothness = 0.55f;
        reflection.smoothnessFadeStart = 0.6f;
        occlusion.rayTracing.Override(true);
        RayTracingSettings tracingSettings = profile.Add<RayTracingSettings>(true);
        tracingSettings.rayBias.Override(0.002f);

        foreach (VolumeComponent component in profile.components)
        {
            component.name = component.GetType().Name;
            AssetDatabase.AddObjectToAsset(component, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // Creates the HDRP asset (with volumetrics, screen-space effects and ray
    // tracing support) and makes it the active render pipeline.
    static void ConfigureRenderPipeline()
    {
        Directory.CreateDirectory(SettingsFolder);
        HDRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            pipeline = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }
        SerializedObject settings = new SerializedObject(pipeline);
        SetBool(settings, "m_RenderPipelineSettings.supportVolumetrics", true);
        SetBool(settings, "m_RenderPipelineSettings.increaseResolutionOfVolumetrics", true);
        SetBool(settings, "m_RenderPipelineSettings.supportSSAO", true);
        SetBool(settings, "m_RenderPipelineSettings.supportSSR", true);
        SetBool(settings, "m_RenderPipelineSettings.supportContactShadows", true);
        SetBool(settings, "m_RenderPipelineSettings.supportRayTracing", true);
        // Version 2.7: light layers, so the lamp can light the weapons in the hands more gently than the world.
        SetBool(settings, "m_RenderPipelineSettings.supportLightLayers", true);
        // Render scale and NVIDIA DLSS (set from the settings screen; 100% keeps full resolution).
        SetBool(settings, "m_RenderPipelineSettings.dynamicResolutionSettings.enabled", true);
        SetBool(settings, "m_RenderPipelineSettings.dynamicResolutionSettings.enableDLSS", true);
        SetInt(settings, "m_RenderPipelineSettings.dynamicResolutionSettings.dynResType", 1);   // Hardware.
        SetFloat(settings, "m_RenderPipelineSettings.dynamicResolutionSettings.minPercentage", 50f);
        SetFloat(settings, "m_RenderPipelineSettings.dynamicResolutionSettings.maxPercentage", 100f);
        // Upscaler order: DLSS on NVIDIA cards, otherwise Unity's STP.
        var upscalers = settings.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.advancedUpscalersByPriority");
        if (upscalers != null && upscalers.isArray)
        {
            upscalers.arraySize = 2;
            upscalers.GetArrayElementAtIndex(0).intValue = 0;   // DLSS
            upscalers.GetArrayElementAtIndex(1).intValue = 2;   // STP
        }
        // Version 2.15: HDRP now reads the upscalers by name (the list above is its old form, and
        // on its own left only STP, so DLSS never ran). FSR 2 is the choice on AMD and Intel cards.
        var upscalerNames = settings.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.advancedUpscalerNames");
        if (upscalerNames != null && upscalerNames.isArray)
        {
            string[] order = { "DLSS", "FSR2", "STP" };
            upscalerNames.arraySize = order.Length;
            for (int i = 0; i < order.Length; i++) upscalerNames.GetArrayElementAtIndex(i).stringValue = order[i];
        }
        SetBool(settings, "m_RenderPipelineSettings.dynamicResolutionSettings.useMipBias", true);   // Textures stay sharp when the 3D view is drawn smaller.
        SetInt(settings, "m_RenderPipelineSettings.hdShadowInitParams.maxShadowRequests", 256);
        SetInt(settings, "m_RenderPipelineSettings.hdShadowInitParams.punctualLightShadowAtlas.shadowAtlasResolution", 8192);
        SetInt(settings, "m_RenderPipelineSettings.lightLoopSettings.maxPunctualLightsOnScreen", 256);
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);

        GraphicsSettings.defaultRenderPipeline = pipeline;
        for (int level = 0; level < QualitySettings.names.Length; level++)
        {
            QualitySettings.SetQualityLevel(level, false);
            QualitySettings.renderPipeline = pipeline;
        }
        // HDRP keeps project-wide defaults in a global settings asset; make sure it exists.
        var ensure = System.Type.GetType("UnityEngine.Rendering.HighDefinition.HDRenderPipelineGlobalSettings, Unity.RenderPipelines.HighDefinition.Runtime")?.GetMethod("Ensure", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (ensure != null) ensure.Invoke(null, new object[] { true });
        AssetDatabase.SaveAssets();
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
        // HDRP validates its ray-tracing assets against the first API. The
        // Windows shortcuts select D3D11 for fast starts or D3D12 for DXR.
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D12, UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.enableFrameTimingStats = true;     // Version 2.15: graphics card frame times for "Hold frame rate" (Smoothness.cs).
        PlayerSettings.companyName = "DigitalRCS";
        PlayerSettings.productName = "Pyramid 3D";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
    }
}

// Keep material names for Art.Named and retain the rigs used for motion.
public class ModelImporterSettings : AssetPostprocessor
{
    public override uint GetVersion() => 4;

    void OnPreprocessModel()
    {
        if (!assetPath.Contains("Resources/Models")) return;
        ModelImporter importer = (ModelImporter)assetImporter;
        importer.importCameras = false;
        importer.importLights = false;
        // Rigged characters (anim_*.fbx) keep their keyframed clips for the legacy Animation component.
        // The cobra uses runtime poses. None would bake its weighted coil into a rigid mesh.
        string file = System.IO.Path.GetFileName(assetPath);
        bool animated = file.StartsWith("anim_") || file == "enemy_cobra.fbx";
        importer.importAnimation = animated;
        importer.animationType = animated ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
        if (animated)
        {
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        }
        importer.addCollider = false;
        importer.isReadable = System.IO.Path.GetFileName(assetPath).StartsWith("intro_dunes") || System.IO.Path.GetFileName(assetPath).StartsWith("intro_pyramid");   // The intro walks on the dunes; the ending climbs down the pyramid.
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }
}

// Keeps the gold pixel-art reliefs crisp.
public class RoomArtImporter : AssetPostprocessor
{
    public override uint GetVersion() => 2;   // Bump when these settings change, so Unity re-imports.

    void OnPreprocessTexture()
    {
        TextureImporter importer = (TextureImporter)assetImporter;
        if (assetPath.Contains("Resources/Textures"))
        {
            // Object photographs retain their source coordinates through
            // normalised UVs. POT imports allow desktop block compression.
            if (assetPath.Contains("/Textures/Pottery/")) importer.npotScale = TextureImporterNPOTScale.ToNearest;
            // Scanned textures: mark normal maps, keep good quality at a sensible size.
            if (assetPath.Contains("_nor.")) importer.textureType = TextureImporterType.NormalMap;
            if (assetPath.Contains("_ao.") || assetPath.Contains("_mask.")) importer.sRGBTexture = false;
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
