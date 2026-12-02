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
        data.affectsVolumetric = true;      // Light shafts through the dusty air.
        data.volumetricDimmer = 1f;
        if (shadows) data.SetShadowResolution(1024);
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
