// Atmosphere.cs
// One place for lights and camera look. Every light in the game is made
// here, so its brightness can be tuned (or converted for a different render
// pipeline) in a single spot. "strength" is a relative brightness: about 1
// for a faint glow, 3 for a torch, 11 for the lamp, 60 for daylight.

using UnityEngine;

public static class Atmosphere
{
    public const float LampStrength = 11f;

    public static Light PointLight(GameObject holder, Color colour, float range, float strength, bool shadows)
    {
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = colour;
        light.range = range;
        light.intensity = strength;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return light;
    }

    public static Light SpotLight(GameObject holder, Color colour, float range, float angle, float strength, bool shadows)
    {
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = colour;
        light.range = range;
        light.spotAngle = angle;
        light.intensity = strength;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return light;
    }

    // Post-processing, anti-aliasing and such for the player's camera.
    public static void SetUpCamera(Camera camera)
    {
        var data = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (data == null) data = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
    }
}
