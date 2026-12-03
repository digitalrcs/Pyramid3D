// IntroFilm.cs
// The opening film, played when a new expedition begins (skip with any key, a click or
// Start). Five shots, about a minute, with captions:
//   1. Sunset over the Great Sand Sea: the camera rises over a dune and finds the pyramid.
//   2. Oklahoma Smith's camp at dusk: the map, the lamp, the fire.
//   3. At the pyramid's foot, the sealed entrance free of the sand.
//   4. Torchlight on the pharaoh's treasure... and green eyes opening in the dark.
//   5. The title, over the pyramid in the last light.
// The set is built far from the tomb levels (at X = 5000) from Blender models made by
// ArtSource/build_intro.py.
//
// Version 2.10 makes it look real, to match the game for Steam screenshots and trailers:
//   - a physically based sky (real sunlight through the air, red at sunset, dusty near
//     the ground) with drifting volumetric clouds (not on the Low preset)
//   - the sun at real strength with a large soft disc and long shadows, and the camera
//     exposed like a real camera for each shot
//   - weathered limestone casing blocks on the pyramid (ArtSource/make_limestone.py)
//   - film lens: ACES colour, bloom, depth of field, motion blur, a light vignette and grain
//   - smooth curved camera paths through several points, with a little hand-held sway
//   - reflections of the torchlight in the treasure (a reflection probe in the chamber)
//
// Testing and trailer aids (command line):
//   -captureintro <folder>   saves two stills from every shot, then quits
//   -recordintro <folder>    saves every frame at a steady 60 a second (-fps N to change),
//                            then quits; Tools/record-intro.ps1 makes the video from them
//   -nocaptions              no captions and no "Press any key to skip" (clean footage)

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
    const float SunLux = 110000f;          // Real sunlight; the sky's air dims and reddens it near the horizon.

    // Testing and trailer aids (see the top of the file).
    string captureFolder, recordFolder;
    bool noCaptions;
    int recordedFrames;
    string stillRequest;

    Transform set;
    Camera filmCamera;
    Light sun;
    HDAdditionalLightData sunData;
    Volume look;
    Exposure exposure;
    Fog fog;
    DepthOfField focus;
    VolumetricClouds clouds;
    HDAdditionalReflectionData treasureReflections;
    AudioSource music;
    Action finished;
    string caption = "";
    float captionAlpha, fade = 1f, titleAlpha, dim;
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
        int fps = 60;
        for (int i = 0; i < args.Length; i++)
        {
            string next = i + 1 < args.Length ? args[i + 1] : null;
            if (args[i] == "-captureintro" && next != null) captureFolder = next;
            if (args[i] == "-recordintro" && next != null) recordFolder = next;
            if (args[i] == "-fps" && next != null) int.TryParse(next, out fps);
            if (args[i] == "-nocaptions") noCaptions = true;
        }
        if (captureFolder != null) System.IO.Directory.CreateDirectory(captureFolder);
        if (recordFolder != null)
        {
            System.IO.Directory.CreateDirectory(recordFolder);
            Time.captureFramerate = Mathf.Clamp(fps, 24, 120);   // Game time steps exactly one frame, however long saving takes.
        }
        if (captureFolder != null || recordFolder != null) StartCoroutine(SaveFrames());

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

        yield return Shot1Desert();
        if (!skipped) yield return Shot2Camp();
        if (!skipped) yield return Shot3Entrance();
        if (!skipped) yield return Shot4Treasure();
        if (!skipped) yield return Shot5Title();

        if (captureFolder != null || recordFolder != null)
        {
            Debug.Log("[Intro] finished; frames saved " + recordedFrames);
            Time.captureFramerate = 0;
            Application.Quit();
            yield break;
        }

        // Fade the music, tidy up and hand over to the game.
        for (float t = 0; t < 1f && music.isPlaying; t += Time.unscaledDeltaTime) { music.volume *= 0.95f; yield return null; }
        if (playerCamera != null) playerCamera.enabled = true;
        if (playerEar != null) playerEar.enabled = true;
        Destroy(set.gameObject);
        Playing = false;
        finished?.Invoke();
        Destroy(this);
    }

    void Update()
    {
        if (!Playing || skipped || Time.time - started < 1f) return;   // Ignore the click that started the film.
        if (recordFolder != null || captureFolder != null) return;      // Recording: play it all.
        bool pressed = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                       || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                       || (Gamepad.current != null && (Gamepad.current.startButton.wasPressedThisFrame || Gamepad.current.buttonSouth.wasPressedThisFrame));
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

        // The film camera: a 35 mm lens look, smoothed edges, the player's quality settings.
        GameObject cameraObject = new GameObject("Film camera");
        cameraObject.transform.SetParent(set, false);
        filmCamera = cameraObject.AddComponent<Camera>();
        filmCamera.fieldOfView = 42f;
        filmCamera.nearClipPlane = 0.1f;
        filmCamera.farClipPlane = 4000f;
        HDAdditionalCameraData data = cameraObject.AddComponent<HDAdditionalCameraData>();
        data.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        Settings.ApplyToCamera(filmCamera);
        cameraObject.AddComponent<AudioListener>();

        // The sun: real strength, a large soft disc, and sharp long shadows over the whole set.
        GameObject sunObject = new GameObject("Sun");
        sunObject.transform.SetParent(set, false);
        sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.lightUnit = LightUnit.Lux;
        sun.color = new Color(1f, 0.96f, 0.9f);
        sun.intensity = SunLux;
        sun.shadows = LightShadows.Soft;
        sunData = sunObject.AddComponent<HDAdditionalLightData>();
        sunData.affectsVolumetric = true;
        sunData.interactsWithSky = true;
        sunData.angularDiameter = 1.1f;          // Bigger than the real sun, as a long lens shows it.
        sunData.SetShadowResolutionOverride(true);
        sunData.SetShadowResolution(4096);
        SetSun(4f, 20f);

        // The look of the outdoor shots: sky, clouds, haze, exposure and the film lens.
        GameObject volumeObject = new GameObject("Film look");
        volumeObject.transform.SetParent(set, false);
        look = volumeObject.AddComponent<Volume>();
        look.isGlobal = true;
        look.priority = 100f;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        look.profile = profile;

        exposure = profile.Add<Exposure>(true);
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(13f);

        VisualEnvironment environment = profile.Add<VisualEnvironment>(true);
        environment.skyType.Override((int)SkyType.PhysicallyBased);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        PhysicallyBasedSky sky = profile.Add<PhysicallyBasedSky>(true);
        sky.aerosolDensity.Override(0.09f);                         // Fine desert dust in the air...
        sky.aerosolTint.Override(new Color(0.95f, 0.8f, 0.62f));    // ...which is sand-coloured.
        sky.aerosolAnisotropy.Override(0.85f);                      // A bright glow around the sun.
        sky.groundTint.Override(new Color(0.55f, 0.4f, 0.27f));     // Light bounced up from the sand.

        clouds = profile.Add<VolumetricClouds>(true);
        clouds.enable.Override(Settings.Current.preset != 0);       // Real clouds cost time: not on Low.
        clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
        clouds.bottomAltitude.Override(2200f);
        clouds.globalWindSpeed.Override(new WindParameter.WindParamaterValue { mode = WindParameter.WindOverrideMode.Custom, customValue = 30f });

        fog = profile.Add<Fog>(true);
        fog.enabled.Override(true);
        fog.meanFreePath.Override(900f);
        fog.baseHeight.Override(0f);
        fog.maximumHeight.Override(60f);
        fog.albedo.Override(new Color(1f, 0.82f, 0.62f));
        fog.enableVolumetricFog.Override(Settings.Current.volumetricFog);
        fog.depthExtent.Override(500f);
        fog.anisotropy.Override(0.75f);

        HDShadowSettings shadows = profile.Add<HDShadowSettings>(true);
        shadows.maxShadowDistance.Override(700f);                   // The pyramid's shadow reaches far at sunset.

        // The film lens.
        Tonemapping tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(0.22f);
        bloom.scatter.Override(0.75f);
        ColorAdjustments grade = profile.Add<ColorAdjustments>(true);
        grade.contrast.Override(8f);
        grade.saturation.Override(6f);
        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.5f);
        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.18f);
        MotionBlur blur = profile.Add<MotionBlur>(true);
        blur.intensity.Override(0.35f);
        focus = profile.Add<DepthOfField>(true);
        focus.focusMode.Override(DepthOfFieldMode.Off);
    }

    // Puts the sun at a height above the horizon (degrees) and a compass turn (degrees).
    void SetSun(float elevation, float turn)
    {
        sun.transform.rotation = Quaternion.Euler(elevation, turn, 0f);
    }

    // A soft background blur beyond "from" metres, fully soft at "to" (or off when from is 0).
    void FarBlur(float from, float to)
    {
        if (from <= 0f) { focus.focusMode.Override(DepthOfFieldMode.Off); return; }
        focus.focusMode.Override(DepthOfFieldMode.Manual);
        focus.nearFocusStart.Override(0f);
        focus.nearFocusEnd.Override(0f);
        focus.farFocusStart.Override(from);
        focus.farFocusEnd.Override(to);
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

    // A point "height" metres above the sand at (x, z), relative to the set.
    Vector3 Above(float x, float z, float height) => new Vector3(x, GroundY(new Vector3(x, 0, z)) + height, z);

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
        // The treasure faces +Z, so the guardian waits in a back corner, facing the camera.
        GameObject mummy = Models.Spawn("anim_mummy", room, new Vector3(-4.3f, 0, -4.3f), 1f, 20f) ?? Models.Spawn("mummy", room, new Vector3(-4.3f, 0, -4.3f), 1f, 20f);
        if (mummy != null) { mummy.name = "Waiting mummy"; CharacterAnimation.Attach(mummy)?.Loop("idle"); }

        // Version 2.10: a reflection probe, so the gold mirrors the torchlit chamber instead of
        // a black void. It is drawn once the torches are lit (Shot4Treasure).
        GameObject probeObject = new GameObject("Treasure reflections");
        probeObject.transform.SetParent(room, false);
        probeObject.transform.localPosition = new Vector3(0, 2.2f, 0);
        probeObject.AddComponent<ReflectionProbe>();
        treasureReflections = probeObject.GetComponent<HDAdditionalReflectionData>();
        if (treasureReflections == null) treasureReflections = probeObject.AddComponent<HDAdditionalReflectionData>();
        treasureReflections.mode = ProbeSettings.Mode.Realtime;
        treasureReflections.realtimeMode = ProbeSettings.RealtimeMode.OnDemand;
        treasureReflections.influenceVolume.shape = InfluenceShape.Box;
        treasureReflections.influenceVolume.boxSize = new Vector3(13f, 6.5f, 13f);
    }

    // ----- Camera work and captions -----

    // Flies the camera along a smooth curve through the given points (relative to the set),
    // looking along a second curve of points, over "seconds". "sway" adds a little hand-held
    // movement, in degrees. The camera never dips below 1.2 m above the sand.
    IEnumerator Fly(Vector3[] path, Vector3[] looks, float seconds, float sway, string shot, Action<float> during = null)
    {
        bool stillA = false, stillB = false;
        for (float t = 0; t < seconds && !skipped; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            Vector3 position = Curve(path, k);
            if (position.y > -20f) position.y = Mathf.Max(position.y, GroundY(position) + 1.2f);   // Outdoors only.
            Vector3 target = Curve(looks, k);
            filmCamera.transform.position = set.TransformPoint(position);
            Quaternion aim = Quaternion.LookRotation(set.TransformPoint(target) - filmCamera.transform.position);
            float sx = (Mathf.PerlinNoise(t * 0.35f, 1.7f) - 0.5f) * 2f * sway;
            float sy = (Mathf.PerlinNoise(4.2f, t * 0.3f) - 0.5f) * 2f * sway;
            filmCamera.transform.rotation = aim * Quaternion.Euler(sx, sy, sx * 0.3f);
            fade = Mathf.Clamp01(1f - Mathf.Min(t, seconds - t) / 0.9f);     // Fade in and out of each shot.
            during?.Invoke(t);
            if (!stillA && t > seconds * 0.3f) { stillA = true; stillRequest = shot + "-a"; }
            if (!stillB && t > seconds * 0.75f) { stillB = true; stillRequest = shot + "-b"; }
            yield return null;
        }
    }

    // A point on a smooth curve (Catmull-Rom) through all the points, k from 0 to 1.
    static Vector3 Curve(Vector3[] points, float k)
    {
        if (points.Length == 1) return points[0];
        float f = Mathf.Clamp01(k) * (points.Length - 1);
        int i = Mathf.Min(Mathf.FloorToInt(f), points.Length - 2);
        float u = f - i;
        Vector3 p0 = points[Mathf.Max(i - 1, 0)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(i + 2, points.Length - 1)];
        return 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (3f * p1 - p0 - 3f * p2 + p3) * u * u * u);
    }

    void Caption(float t, float start, float end, string text)
    {
        if (t < start || t > end) return;
        caption = text;
        captionAlpha = Mathf.Clamp01(Mathf.Min(t - start, end - t) / 0.6f);
    }

    IEnumerator Shot1Desert()
    {
        // Low over the sand at sunset; the camera rises over the dunes and finds the pyramid,
        // dark against the sun.
        SetSun(4f, 20f);
        exposure.fixedExposure.Override(13.5f);
        FarBlur(0f, 0f);
        Vector3[] path = { Above(70, 270, 1.5f), Above(56, 228, 5f), Above(34, 160, 16f), Above(14, 80, 22f) };
        Vector3[] looks = { Above(58, 236, 0.8f), new Vector3(30, 18, 60), new Vector3(0, 40, -150), new Vector3(0, 42, -150) };
        yield return Fly(path, looks, 18f, 0.15f, "1-desert", t =>
        {
            Caption(t, 1.2f, 5.2f, "EGYPT, 1936");
            Caption(t, 6f, 17f, "For eleven years, Oklahoma Smith chased a legend: a pyramid swallowed by the Great Sand Sea, raised for a pharaoh whose name was cut from every monument.");
        });
    }

    IEnumerator Shot2Camp()
    {
        // Dusk at the camp: the explorer studies his map by lamplight; the pyramid stands
        // black against the afterglow beyond.
        SetSun(1.2f, 20f);
        exposure.fixedExposure.Override(10.6f);
        FarBlur(14f, 70f);
        float ground = GroundY(new Vector3(1.5f, 0, 1.5f));
        GameObject smith = Models.Spawn("anim_oklahoma", set, new Vector3(1.5f, ground, 1.5f), 1f, 200f) ?? Models.Spawn("player_oklahoma", set, new Vector3(1.5f, ground, 1.5f), 1f, 200f);
        CharacterAnimation.Attach(smith)?.Loop("idle");
        GameObject fire = Shapes.Root("Campfire light", set, new Vector3(-2.5f, ground + 0.8f, 3f));
        Atmosphere.PointLight(fire, new Color(1f, 0.55f, 0.25f), 18f, 250f, true);
        GameObject lampGlow = Shapes.Root("Table lamp light", set, new Vector3(0.5f, ground + 1.4f, 0.5f));
        Atmosphere.PointLight(lampGlow, new Color(1f, 0.75f, 0.45f), 8f, 60f, false);
        fire.AddComponent<Flicker>();
        Vector3[] path = { Above(10, 9, 2.6f), Above(7, 6.5f, 2.1f), Above(4.6f, 5.2f, 1.75f) };
        // Start looking up into the palms, then come down to the explorer at his map.
        Vector3[] looks = { new Vector3(2.5f, ground + 7.5f, 3f), new Vector3(1.4f, ground + 2.2f, 1.4f), new Vector3(0.6f, ground + 1.4f, 0.4f) };
        yield return Fly(path, looks, 10f, 0.25f, "2-camp", t =>
        {
            // The palms are sharp while the camera looks up at them; the focus pulls in to the
            // explorer as it comes down.
            float pull = Mathf.SmoothStep(0f, 1f, (t - 2.5f) / 4f);
            FarBlur(Mathf.Lerp(120f, 14f, pull), Mathf.Lerp(400f, 70f, pull));
            Caption(t, 1.2f, 9f, "Then the dunes shifted.");
        });
        Destroy(smith);
        Destroy(fire);
        Destroy(lampGlow);
    }

    IEnumerator Shot3Entrance()
    {
        // At the foot of the pyramid: the explorer walks toward the uncovered entrance, and the
        // camera rises up the weathered casing. Low sun across the face picks out every block.
        SetSun(16f, 215f);
        exposure.fixedExposure.Override(14.3f);
        FarBlur(0f, 0f);
        float ground = GroundY(new Vector3(-2, 0, -55));
        GameObject smith = Models.Spawn("anim_oklahoma", set, new Vector3(-2, ground, -55), 1f, 180f) ?? Models.Spawn("player_oklahoma", set, new Vector3(-2, ground, -55), 1f, 180f);
        CharacterAnimation.Attach(smith)?.Loop("walk");
        Vector3 walkFrom = new Vector3(-2, ground, -55), walkTo = new Vector3(-2, ground, -68);
        Vector3[] path = { new Vector3(6, ground + 1.3f, -47), new Vector3(5, ground + 3.5f, -44), new Vector3(3, ground + 9f, -41) };
        Vector3[] looks = { new Vector3(-2, ground + 1.6f, -57), new Vector3(-1.5f, ground + 4f, -66), new Vector3(0, 18f, -92) };
        yield return Fly(path, looks, 14f, 0.2f, "3-entrance", t =>
        {
            if (smith != null) smith.transform.position = set.TransformPoint(Vector3.Lerp(walkFrom, walkTo, t / 14f));
            Caption(t, 1f, 13.2f, "Its gold still lies within. So do its guardians. The priests of Anubis bound the dead to the treasure, and broke the order of the five gods to seal it.");
        });
        Destroy(smith);
    }

    IEnumerator Shot4Treasure()
    {
        // Torchlight sliding across the pharaoh's gold... then eyes in the dark.
        exposure.fixedExposure.Override(5.5f);
        sun.enabled = false;
        clouds.enable.Override(false);
        fog.enabled.Override(false);
        FarBlur(9f, 22f);
        Vector3 c = new Vector3(0, -60, -150);
        // Warm torchlight raking across the gold.
        foreach (Vector3 spot in new[] { new Vector3(-3.5f, 3.5f, 1.5f), new Vector3(3.5f, 3f, -1f), new Vector3(0f, 4.5f, -4f) })
        {
            GameObject glow = Shapes.Root("Treasure light", set, c + spot);
            Atmosphere.PointLight(glow, new Color(1f, 0.62f, 0.3f), 12f, 12f, true);
            glow.AddComponent<Flicker>();
        }
        treasureReflections.RequestRenderNextUpdate();
        Vector3[] path = { c + new Vector3(3.5f, 1.3f, 5f), c + new Vector3(1.6f, 1.5f, 4.2f), c + new Vector3(-0.5f, 1.7f, 3f) };
        Vector3[] looks = { c + new Vector3(0, 0.8f, -0.5f), c + new Vector3(-1.5f, 1.1f, -2f), c + new Vector3(-4.3f, 1.8f, -4.3f) };
        yield return Fly(path, looks, 12f, 0.15f, "4-treasure", t =>
        {
            Caption(t, 0.8f, 11.5f, "Whoever enters must restore that order before dawn... or join the dead who guard it.");
        });
    }

    IEnumerator Shot5Title()
    {
        // The title over the pyramid in the last light of the day.
        caption = "";
        sun.enabled = true;
        SetSun(0.6f, 24f);
        exposure.fixedExposure.Override(10.2f);
        clouds.enable.Override(Settings.Current.preset != 0);
        fog.enabled.Override(true);
        FarBlur(0f, 0f);
        Vector3[] path = { Above(-60, 250, 3f), Above(-50, 215, 4.5f) };
        Vector3[] looks = { new Vector3(0, 38, -150), new Vector3(0, 40, -150) };
        yield return Fly(path, looks, 9f, 0.08f, "5-title", t =>
        {
            titleAlpha = Mathf.Clamp01(Mathf.Min(t - 1f, 8.5f - t) / 1.2f);
            dim = titleAlpha * 0.35f;
        });
    }

    // Testing and trailer aids: saves stills (-captureintro) or every frame (-recordintro)
    // once the frame is fully drawn.
    IEnumerator SaveFrames()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            if (recordFolder != null && Playing)
            {
                Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(recordFolder, "frame_" + recordedFrames.ToString("00000") + ".png"), frame.EncodeToPNG());
                Destroy(frame);
                recordedFrames++;
            }
            if (captureFolder != null && stillRequest != null)
            {
                Debug.Log("[Intro] still " + stillRequest);
                Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(captureFolder, "intro-" + stillRequest + ".png"), image.EncodeToPNG());
                Destroy(image);
                stillRequest = null;
            }
        }
    }

    // Black bars, captions and the title.
    void OnGUI()
    {
        if (!Playing) return;
        float bar = Screen.height * 0.11f;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, bar), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
        GUI.color = new Color(0, 0, 0, Mathf.Max(fade, dim));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);

        float scale = Screen.height / 1080f;
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Italic };
        if (!noCaptions && !string.IsNullOrEmpty(caption) && captionAlpha > 0f)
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
        if (noCaptions || recordFolder != null) return;
        GUIStyle hint = new GUIStyle(style) { fontSize = Mathf.RoundToInt(18 * scale), fontStyle = FontStyle.Normal, alignment = TextAnchor.LowerRight };
        hint.normal.textColor = new Color(1, 1, 1, 0.5f);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, Screen.height - 40 * scale, Screen.width - 30 * scale, 34 * scale), "Press any key to skip", hint);
    }
}
