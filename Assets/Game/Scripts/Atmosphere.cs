// Atmosphere.cs
// One place for lights and the camera's look. Every light in the game is
// made here, so brightness can be tuned in a single spot.
//
// The game describes brightness with a simple "strength" number: about 1 for
// a faint glow, 3 for a torch, 11 for the lamp, 60 for daylight through a
// hole in the roof. HDRP measures lights in lumens, so Brightness() converts.
// Exposure, fog and colour grading live in the HDRP volume profile made by
// Editor/PyramidSetup.cs.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class Atmosphere
{
    public const float LampStrength = 11f;

    // Version 2.7: light layers. The world is drawn on layer 1 and the weapons in the
    // player's hands on layer 2. Every light reaches both, except the lamp, which is
    // so close to the hands that it would glare off the weapons: it lights only the
    // world, and a second, gentler copy of it lights the hands (see PlayerController).
    public const uint WorldLayer = 1u, HeldLayer = 2u;
    public const float HeldLampShare = 0.12f;       // How bright the lamp is on the hands, compared with the world (0.3 before 2.17: the blades glared).
    const float LumensPerStrength = 150f;

    public static float Brightness(float strength) => strength * LumensPerStrength;

    public static Light PointLight(GameObject holder, Color colour, float range, float strength, bool shadows)
    {
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        Setup(light, colour, range, strength, shadows);
        return light;
    }

    public static Light SpotLight(GameObject holder, Color colour, float range, float angle, float strength, bool shadows)
    {
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.6f;
        Setup(light, colour, range, strength, shadows);
        return light;
    }

    static void Setup(Light light, Color colour, float range, float strength, bool shadows)
    {
        light.color = colour;
        light.range = range;
        light.lightUnit = LightUnit.Lumen;
        light.intensity = Brightness(strength);
        shadows = shadows && Settings.AllowShadows(light.type != LightType.Point || range >= 20f);   // Torches only cast shadows on Medium and above.
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        HDAdditionalLightData data = light.GetComponent<HDAdditionalLightData>();
        if (data == null) data = light.gameObject.AddComponent<HDAdditionalLightData>();
        LightLayers(light, WorldLayer | HeldLayer);
        data.affectsVolumetric = true;      // Light shafts through the dusty air.
        data.volumetricDimmer = 1f;
        if (shadows) data.SetShadowResolution(1024);
        // Version 2.15: lights far from the camera fade out and stop costing anything; their
        // shadows fade sooner (lost in the dusty dark anyway). HDRP's default is 10 km, so every
        // torch in view, even behind several walls, was being lit and its shadow drawn.
        int quality = Mathf.Clamp(Settings.Current.shadows, 0, 3);
        data.fadeDistance = quality <= 1 ? 45f : 70f;
        data.shadowFadeDistance = new[] { 15f, 15f, 25f, 40f }[quality];
        data.volumetricFadeDistance = data.fadeDistance;
    }

    // Version 2.17: a light that does not glow in the dusty air. The lamp is so close to the
    // eye that its glow hung a bright orange haze over the whole view.
    public static void NoHaze(Light light)
    {
        HDAdditionalLightData data = light.GetComponent<HDAdditionalLightData>();
        if (data != null) { data.affectsVolumetric = false; data.volumetricDimmer = 0f; }
    }

    // Which layers (WorldLayer, HeldLayer) a light shines on.
    public static void LightLayers(Light light, uint layers)
    {
        HDAdditionalLightData data = light.GetComponent<HDAdditionalLightData>();
        if (data == null) data = light.gameObject.AddComponent<HDAdditionalLightData>();
        light.renderingLayerMask = (int)layers;
        data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)layers;
    }

    // Anti-aliasing and a black background for the player's camera.
    public static void SetUpCamera(Camera camera)
    {
        HDAdditionalCameraData data = camera.GetComponent<HDAdditionalCameraData>();
        if (data == null) data = camera.gameObject.AddComponent<HDAdditionalCameraData>();
        data.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        data.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
        data.backgroundColorHDR = Color.black;
    }
}
