// IntroFilm.cs
// The opening film, played when a new expedition begins (skip with any key or
// a click). Five shots, about forty seconds, with captions:
//   1. Sunset over the Great Sand Sea; the buried pyramid on the horizon.
//   2. Oklahoma Smith's camp at dusk: the map, the lamp, the fire.
//   3. At the pyramid's foot, the sealed entrance free of the sand.
//   4. Torchlight on the pharaoh's treasure... and green eyes opening in the dark.
//   5. The title.
// The set is built far from the tomb levels (at X = 5000) from Blender models
// made by ArtSource/build_intro.py, with its own sky, sun, fog and exposure.

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public class IntroFilm : MonoBehaviour
{
    public static bool Playing { get; private set; }

    static readonly Vector3 SetOrigin = new Vector3(5000f, 0f, 0f);
    const float SkyBrightness = 1600f;     // HDRP sky brightness for the sunset.
    string captureFolder;                 // Testing aid: "-captureintro <folder>" saves a frame from each shot.

    Transform set;
    Camera filmCamera;
    Light sun;
    Volume look;
    Exposure exposure;
    GradientSky sky;
    Fog fog;
    AudioSource music;
    Action finished;
    string caption = "", subCaption = "";
    float captionAlpha, fade = 1f, titleAlpha;
    bool skipped;

    public static void Play(GameObject host, Action onFinished)
    {
        IntroFilm film = host.AddComponent<IntroFilm>();
        film.finished = onFinished;
        film.StartCoroutine(film.Run());
    }

    float started;

    IEnumerator Run()
    {
        Playing = true;
        started = Time.time;
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-captureintro") captureFolder = args[i + 1];
        if (captureFolder != null) { System.IO.Directory.CreateDirectory(captureFolder); StartCoroutine(CaptureFrames()); }
        BuildSet();
        Debug.Log("[Intro] set built");
        Camera playerCamera = GameController.Instance.Player != null ? GameController.Instance.Player.view : null;
        if (playerCamera != null) playerCamera.enabled = false;

        // The score: its own 2D source at full volume, heard through the film camera
        // (the player's ear is switched off while the film runs, so only one listens).
        AudioListener playerEar = playerCamera != null ? playerCamera.GetComponent<AudioListener>() : null;
        if (playerEar != null) playerEar.enabled = false;
        GameObject musicHolder = new GameObject("Intro score");
        musicHolder.transform.SetParent(set, false);
        music = musicHolder.AddComponent<AudioSource>();
        music.clip = Resources.Load<AudioClip>("Music/music_intro");
        music.spatialBlend = 0f;
        music.priority = 0;
        music.volume = Mathf.Clamp(Music.Volume * 1.4f, 0.5f, 1f);
        if (music.clip != null) { music.clip.LoadAudioData(); music.Play(); }
        if (captureFolder != null) Debug.Log("[Intro] score " + (music.clip != null ? music.clip.name + " " + music.clip.length + "s playing " + music.isPlaying : "missing"));

        yield return Shot1Desert();
        if (!skipped) yield return Shot2Camp();
        if (!skipped) yield return Shot3Entrance();
        if (!skipped) yield return Shot4Treasure();
        if (!skipped) yield return Shot5Title();

        // Fade the music, tidy up and hand over to the game.
        for (float t = 0; t < 1f && music.isPlaying; t += Time.unscaledDeltaTime) { music.volume *= 0.95f; yield return null; }
        if (playerCamera != null) playerCamera.enabled = true;
        if (playerEar != null) playerEar.enabled = true;
        Destroy(set.gameObject);
        Playing = false;
        finished?.Invoke();
        Destroy(this);
    }

    float nextReport;

    void Update()
    {
        if (captureFolder != null && Time.realtimeSinceStartup > nextReport)
        {
            nextReport = Time.realtimeSinceStartup + 3f;
            Debug.Log("[Intro] frame " + Time.frameCount + " level time " + Time.timeSinceLevelLoad + " timescale " + Time.timeScale + " caption " + caption);
        }
        if (!Playing || skipped || Time.time - started < 1f) return;   // Ignore the click that started the film.
        bool pressed = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                       || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                       || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        if (pressed) skipped = true;
    }

    // ----- The set -----

    void BuildSet()
    {
        set = new GameObject("Intro set").transform;
        set.position = SetOrigin;

        GameObject dunes = Models.Spawn("intro_dunes", set, Vector3.zero);
        if (dunes != null)
            foreach (MeshFilter part in dunes.GetComponentsInChildren<MeshFilter>())
                part.gameObject.AddComponent<MeshCollider>().sharedMesh = part.sharedMesh;
        else
            Shapes.Part(PrimitiveType.Cube, "Sand", set, new Vector3(0, -0.5f, 0), new Vector3(600, 1, 600), Art.Sand(new Vector2(60, 60)), true);

        // The dunes leave a flat site for the pyramid 150 m away, its entrance facing the camp.
        Models.Spawn("intro_pyramid", set, new Vector3(0, 0, -150), 1f, 0f);
        Place("intro_camp", new Vector3(0, 0, 0), 0f);
        Models.Spawn("intro_treasure", set, new Vector3(0, -60, -150), 1f, 0f);   // Underground, in its own dark chamber.
        BuildTreasureRoom(new Vector3(0, -60, -150));

        // Sky, sun, fog and exposure for the outdoor shots.
        GameObject cameraObject = new GameObject("Film camera");
        cameraObject.transform.SetParent(set, false);
        filmCamera = cameraObject.AddComponent<Camera>();
        filmCamera.fieldOfView = 50f;
        filmCamera.nearClipPlane = 0.1f;
        filmCamera.farClipPlane = 3000f;
        HDAdditionalCameraData data = cameraObject.AddComponent<HDAdditionalCameraData>();
        data.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        Settings.ApplyToCamera(filmCamera);
        cameraObject.AddComponent<AudioListener>();

        GameObject sunObject = new GameObject("Sun");
        sunObject.transform.SetParent(set, false);
        sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.lightUnit = LightUnit.Lux;
        sun.color = new Color(1f, 0.62f, 0.35f);
        sun.intensity = 9000f;
        sun.shadows = LightShadows.Soft;
        sunObject.transform.rotation = Quaternion.Euler(8f, 20f, 0f);      // Low, behind the pyramid.
        HDAdditionalLightData sunData = sunObject.AddComponent<HDAdditionalLightData>();
        sunData.affectsVolumetric = true;

        GameObject volumeObject = new GameObject("Film look");
        volumeObject.transform.SetParent(set, false);
        look = volumeObject.AddComponent<Volume>();
        look.isGlobal = true;
        look.priority = 100f;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        look.profile = profile;
        exposure = profile.Add<Exposure>(true);
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(10.5f);
        VisualEnvironment environment = profile.Add<VisualEnvironment>(true);
        environment.skyType.Override((int)SkyType.Gradient);
        sky = profile.Add<GradientSky>(true);
        sky.top.Override(new Color(0.25f, 0.18f, 0.45f));
        sky.middle.Override(new Color(1f, 0.55f, 0.25f));
        sky.bottom.Override(new Color(0.6f, 0.35f, 0.2f));
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
        sky.multiplier.Override(SkyBrightness);
        fog = profile.Add<Fog>(true);
        fog.enabled.Override(true);
        fog.meanFreePath.Override(500f);
        fog.albedo.Override(new Color(1f, 0.75f, 0.5f));
        fog.enableVolumetricFog.Override(true);
        fog.maximumHeight.Override(80f);
        fog.depthExtent.Override(400f);
        fog.anisotropy.Override(0.7f);
    }

    // Puts a model on the sand surface below a point (relative to the set).
    GameObject Place(string model, Vector3 local, float yaw)
    {
        Vector3 world = set.TransformPoint(local);
        if (Physics.Raycast(world + Vector3.up * 200f, Vector3.down, out RaycastHit ground, 400f)) world.y = ground.point.y;
        GameObject placed = Models.Spawn(model, set, Vector3.zero, 1f, yaw);
        if (placed != null) placed.transform.position = world;
        return placed;
    }

    float GroundY(Vector3 local)
    {
        Vector3 world = set.TransformPoint(local);
        return Physics.Raycast(world + Vector3.up * 200f, Vector3.down, out RaycastHit ground, 400f) ? ground.point.y - set.position.y : local.y;
    }

    // A closed, dark stone chamber around the treasure, lit by two torches.
    void BuildTreasureRoom(Vector3 centre)
    {
        Transform room = Shapes.Root("Treasure room", set, centre).transform;
        Material walls = Art.Carving("glyphs_painted", new Vector2(3, 1));
        Shapes.Part(PrimitiveType.Cube, "Floor", room, new Vector3(0, -0.25f, 0), new Vector3(14, 0.5f, 14), Art.Floor(new Vector2(3, 3)), true);
        Shapes.Part(PrimitiveType.Cube, "Roof", room, new Vector3(0, 6.25f, 0), new Vector3(14, 0.5f, 14), Art.Ceiling(new Vector2(3, 3)), true);
        Shapes.Part(PrimitiveType.Cube, "Back", room, new Vector3(0, 3, 6.5f), new Vector3(14, 6, 1), walls, true);
        Shapes.Part(PrimitiveType.Cube, "Front", room, new Vector3(0, 3, -6.5f), new Vector3(14, 6, 1), walls, true);
        Shapes.Part(PrimitiveType.Cube, "Left", room, new Vector3(-6.5f, 3, 0), new Vector3(1, 6, 14), walls, true);
        Shapes.Part(PrimitiveType.Cube, "Right", room, new Vector3(6.5f, 3, 0), new Vector3(1, 6, 14), walls, true);
        Shapes.Brazier(room, new Vector3(-4, 0, 3), 12f);
        Shapes.Brazier(room, new Vector3(4, 0, 3), 12f);
        // The guardian waiting in the far corner.
        // The treasure faces +Z, so the guardian waits in a back corner, facing the camera.
        GameObject mummy = Models.Spawn("anim_mummy", room, new Vector3(-4.3f, 0, -4.3f), 1f, 20f) ?? Models.Spawn("mummy", room, new Vector3(-4.3f, 0, -4.3f), 1f, 20f);
        if (mummy != null) { mummy.name = "Waiting mummy"; CharacterAnimation.Attach(mummy)?.Loop("idle"); }
    }

    // ----- Camera work and captions -----

    // Moves the camera from one framing to another over "seconds", with smooth easing.
    IEnumerator Move(Vector3 fromPos, Vector3 fromLook, Vector3 toPos, Vector3 toLook, float seconds, Action<float> during = null)
    {
        for (float t = 0; t < seconds && !skipped; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            Vector3 position = Vector3.Lerp(fromPos, toPos, k);
            Vector3 target = Vector3.Lerp(fromLook, toLook, k);
            filmCamera.transform.position = set.TransformPoint(position);
            filmCamera.transform.rotation = Quaternion.LookRotation(set.TransformPoint(target) - filmCamera.transform.position);
            fade = Mathf.Clamp01(1f - Mathf.Min(t, seconds - t) / 0.8f);     // Fade in and out of each shot.
            during?.Invoke(t);
            yield return null;
        }
    }

    void Caption(float t, float start, float end, string text)
    {
        if (t < start || t > end) return;
        caption = text;
        captionAlpha = Mathf.Clamp01(Mathf.Min(t - start, end - t) / 0.6f);
    }

    IEnumerator Shot1Desert()
    {
        // A low flight over the dunes toward the pyramid at sunset.
        float y0 = GroundY(new Vector3(30, 0, 230)) + 22f;
        yield return Move(new Vector3(40, y0, 240), new Vector3(0, 40, -150), new Vector3(10, y0 - 6f, 60), new Vector3(0, 45, -150), 15f, t =>
        {
            Caption(t, 0.8f, 4.6f, "EGYPT, 1936");
            Caption(t, 5f, 14.4f, "For eleven years, Oklahoma Smith chased a legend: a pyramid swallowed by the Great Sand Sea, raised for a pharaoh whose name was cut from every monument.");
        });
    }

    IEnumerator Shot2Camp()
    {
        // Dusk at the camp: the explorer studies his map by lamplight.
        exposure.fixedExposure.Override(8.6f);
        sky.multiplier.Override(SkyBrightness * 0.3f);
        sun.intensity = 2500f;
        sun.transform.rotation = Quaternion.Euler(3f, 20f, 0f);
        float ground = GroundY(new Vector3(1.5f, 0, 1.5f));
        GameObject smith = Models.Spawn("anim_oklahoma", set, new Vector3(1.5f, ground, 1.5f), 1f, 200f) ?? Models.Spawn("player_oklahoma", set, new Vector3(1.5f, ground, 1.5f), 1f, 200f);
        CharacterAnimation acting = CharacterAnimation.Attach(smith);
        acting?.Loop("idle");
        GameObject fire = Shapes.Root("Campfire light", set, new Vector3(-2.5f, ground + 0.8f, 3f));
        Atmosphere.PointLight(fire, new Color(1f, 0.55f, 0.25f), 18f, 250f, true);
        GameObject lampGlow = Shapes.Root("Table lamp light", set, new Vector3(0.5f, ground + 1.4f, 0.5f));
        Atmosphere.PointLight(lampGlow, new Color(1f, 0.75f, 0.45f), 8f, 60f, false);
        fire.AddComponent<Flicker>();
        yield return Move(new Vector3(9, ground + 3f, 9), new Vector3(1, ground + 1.2f, 1), new Vector3(5, ground + 1.9f, 5.5f), new Vector3(1, ground + 1.4f, 1), 8f, t =>
        {
            Caption(t, 1f, 7.4f, "Then the dunes shifted.");
        });
        Destroy(smith);
    }

    IEnumerator Shot3Entrance()
    {
        // At the foot of the pyramid: the explorer walks toward the uncovered entrance.
        exposure.fixedExposure.Override(10f);
        sky.multiplier.Override(SkyBrightness);
        sun.intensity = 6000f;
        sun.transform.rotation = Quaternion.Euler(10f, 205f, 0f);         // Lighting the entrance face.
        float ground = GroundY(new Vector3(-2, 0, -55));
        GameObject smith = Models.Spawn("anim_oklahoma", set, new Vector3(-2, ground, -55), 1f, 180f) ?? Models.Spawn("player_oklahoma", set, new Vector3(-2, ground, -55), 1f, 180f);
        CharacterAnimation acting = CharacterAnimation.Attach(smith);
        acting?.Loop("walk");
        Vector3 walkFrom = new Vector3(-2, ground, -55), walkTo = new Vector3(-2, ground, -68);
        yield return Move(new Vector3(6, ground + 1.2f, -48), new Vector3(-2, ground + 1.6f, -57), new Vector3(3, ground + 9f, -42), new Vector3(0, 18f, -92), 13f, t =>
        {
            if (smith != null) smith.transform.position = set.TransformPoint(Vector3.Lerp(walkFrom, walkTo, t / 13f));
            Caption(t, 0.8f, 12.5f, "Its gold still lies within. So do its guardians. The priests of Anubis bound the dead to the treasure, and broke the order of the five gods to seal it.");
        });
        Destroy(smith);
    }

    IEnumerator Shot4Treasure()
    {
        // Torchlight sliding across the pharaoh's gold... then eyes in the dark.
        exposure.fixedExposure.Override(5.5f);
        sun.enabled = false;
        sky.multiplier.Override(0f);
        fog.meanFreePath.Override(80f);
        fog.albedo.Override(new Color(0.6f, 0.45f, 0.3f));
        Vector3 c = new Vector3(0, -60, -150);
        // Warm torchlight raking across the gold.
        foreach (Vector3 spot in new[] { new Vector3(-3.5f, 3.5f, 1.5f), new Vector3(3.5f, 3f, -1f), new Vector3(0f, 4.5f, -4f) })
        {
            GameObject glow = Shapes.Root("Treasure light", set, c + spot);
            Atmosphere.PointLight(glow, new Color(1f, 0.62f, 0.3f), 12f, 12f, true);
            glow.AddComponent<Flicker>();
        }
        fog.enabled.Override(false);
        yield return Move(c + new Vector3(3.5f, 1.3f, 5f), c + new Vector3(0, 0.8f, -0.5f), c + new Vector3(-0.5f, 1.7f, 3f), c + new Vector3(-4.3f, 1.8f, -4.3f), 12f, t =>
        {
            Caption(t, 0.8f, 11.5f, "Whoever enters must restore that order before dawn... or join the dead who guard it.");
        });
    }

    IEnumerator Shot5Title()
    {
        caption = "";
        for (float t = 0; t < 6f && !skipped; t += Time.deltaTime)
        {
            fade = 1f;
            titleAlpha = Mathf.Clamp01(Mathf.Min(t, 6f - t) / 1.2f);
            yield return null;
        }
    }

    IEnumerator CaptureFrames()
    {
        foreach (float time in new[] { 3f, 10f, 19f, 30f, 42f, 52f })
        {
            yield return new WaitForSeconds(time - Time.timeSinceLevelLoad > 0 ? 0 : 0);
            while (Time.timeSinceLevelLoad < time) yield return null;
            yield return new WaitForEndOfFrame();
            Debug.Log("[Intro] capturing frame at " + time);
            Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(captureFolder, "intro-" + time.ToString("00") + ".png"), image.EncodeToPNG());
            Destroy(image);
        }
        Application.Quit();
    }

    // Black bars, captions and the title.
    void OnGUI()
    {
        if (!Playing) return;
        float bar = Screen.height * 0.11f;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, bar), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
        GUI.color = new Color(0, 0, 0, fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);

        float scale = Screen.height / 1080f;
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Italic };
        if (!string.IsNullOrEmpty(caption) && captionAlpha > 0f)
        {
            style.normal.textColor = new Color(1f, 0.92f, 0.75f, captionAlpha);
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width * 0.12f, Screen.height - bar, Screen.width * 0.76f, bar), caption, style);
        }
        if (titleAlpha > 0f)
        {
            GUI.color = Color.white;
            GUIStyle title = new GUIStyle(style) { fontSize = Mathf.RoundToInt(110 * scale), fontStyle = FontStyle.Bold };
            title.normal.textColor = new Color(0.95f, 0.72f, 0.3f, titleAlpha);
            GUI.Label(new Rect(0, Screen.height * 0.32f, Screen.width, 140 * scale), "PYRAMID", title);
            style.normal.textColor = new Color(1f, 0.92f, 0.75f, titleAlpha);
            GUI.Label(new Rect(0, Screen.height * 0.32f + 140 * scale, Screen.width, 60 * scale), "The Chamber of the Gods", style);
        }
        GUIStyle hint = new GUIStyle(style) { fontSize = Mathf.RoundToInt(18 * scale), fontStyle = FontStyle.Normal, alignment = TextAnchor.LowerRight };
        hint.normal.textColor = new Color(1, 1, 1, 0.5f);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, Screen.height - 40 * scale, Screen.width - 30 * scale, 34 * scale), "Press any key to skip", hint);
    }
}
