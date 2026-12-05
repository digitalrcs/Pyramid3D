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
//
// Version 2.13: the same set also plays the ending film, after the five gods are invoked
// (PlayEnding). Five shots, about a minute:
//   1. Dawn: Oklahoma Smith steps out of the pyramid's entrance into the first light.
//   2. He climbs down the broken steps of the north face to the sand.
//   3. Evening at the camp: he walks back to his tent.
//   4. The flight home: a little aeroplane crosses an old chart from Cairo to Oklahoma,
//      leaving a dotted trail (the chart is drawn by ArtSource/make_ending_map.py).
//   5. The pyramid at sunrise, and THE END. Then the victory screen.
//   -captureending <folder>  saves two stills from every shot of the ending (run it with
//                            -run "ending"), then quits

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

    // Version 2.13: the ending film.
    public static void PlayEnding(GameObject host, Action onFinished)
    {
        if (Playing) return;
        IntroFilm film = host.AddComponent<IntroFilm>();
        film.ending = true;
        film.finished = onFinished;
        film.StartCoroutine(film.Run());
    }

    bool ending;
    string titleText = "PYRAMID", subtitleText = "The Chamber of the Gods";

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
            if (args[i] == (ending ? "-captureending" : "-captureintro") && next != null) captureFolder = next;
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

        if (ending)
        {
            yield return EndShot1Dawn();
            if (!skipped) yield return EndShot2Descent();
            if (!skipped) yield return EndShot3Camp();
            if (!skipped) yield return EndShot4Flight();
            if (!skipped) yield return EndShot5TheEnd();
        }
        else
        {
            yield return Shot1Desert();
            if (!skipped) yield return Shot2Camp();
            if (!skipped) yield return Shot3Entrance();
            if (!skipped) yield return Shot4Treasure();
            if (!skipped) yield return Shot5Title();
        }

        if (captureFolder != null || recordFolder != null)
        {
            Debug.Log("[Intro] finished; frames saved " + recordedFrames);
            yield return null;      // Let the last still be saved.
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
        GameObject pyramid = Models.Spawn("intro_pyramid", set, new Vector3(0, 0, -150), 1f, 0f);
        if (ending && pyramid != null)          // The ending walks the explorer down its steps.
            foreach (MeshFilter part in pyramid.GetComponentsInChildren<MeshFilter>())
                part.gameObject.AddComponent<MeshCollider>().sharedMesh = part.sharedMesh;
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
        GameObject smith = (ExplorerModel.Spawn(set, new Vector3(1.5f, ground, 1.5f), 1f, 200f) ?? Models.Spawn("player_oklahoma", set, new Vector3(1.5f, ground, 1.5f), 1f, 200f));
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
        GameObject smith = (ExplorerModel.Spawn(set, new Vector3(-2, ground, -55), 1f, 180f) ?? Models.Spawn("player_oklahoma", set, new Vector3(-2, ground, -55), 1f, 180f));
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

    // ----- Version 2.13: the ending -----

    // The explorer, animated, standing at a point of the set facing along a direction.
    GameObject Explorer(Vector3 local, float yaw, string clip)
    {
        GameObject smith = (ExplorerModel.Spawn(set, local, 1f, yaw) ?? Models.Spawn("player_oklahoma", set, local, 1f, yaw));
        CharacterAnimation.Attach(smith)?.Loop(clip);
        return smith;
    }

    // The height of the first solid surface below a point (the pyramid's steps, or the sand).
    float SurfaceY(float x, float z, float from)
    {
        Vector3 world = set.TransformPoint(new Vector3(x, from, z));
        return Physics.Raycast(world, Vector3.down, out RaycastHit hit, from + 50f) ? hit.point.y - set.position.y : GroundY(new Vector3(x, 0, z));
    }

    IEnumerator EndShot1Dawn()
    {
        // First light on the north face. The explorer steps out of the dark doorway onto the
        // sill, 15 m up, and looks out over the desert toward his camp.
        SetSun(7f, 235f);
        exposure.fixedExposure.Override(13.8f);
        FarBlur(0f, 0f);
        Vector3 inside = new Vector3(0f, 15f, -93.2f), sill = new Vector3(0f, 15f, -89.9f);
        GameObject smith = Explorer(inside, 0f, "walk");
        CharacterAnimation acting = smith != null ? smith.GetComponent<CharacterAnimation>() : null;
        Vector3[] path = { new Vector3(4.5f, 14.2f, -80f), new Vector3(3.2f, 15.2f, -82.5f), new Vector3(2.2f, 15.9f, -84.5f) };
        Vector3[] looks = { new Vector3(0f, 16.4f, -92f), new Vector3(0f, 16.4f, -91f), new Vector3(0f, 16.6f, -90.2f) };
        bool stopped = false;
        yield return Fly(path, looks, 10f, 0.12f, "e1-dawn", t =>
        {
            if (smith != null) smith.transform.position = set.TransformPoint(Vector3.Lerp(inside, sill, Mathf.Clamp01(t / 4.5f)));
            if (!stopped && t > 4.5f) { stopped = true; acting?.Loop("idle", 0.4f); }
            Caption(t, 1f, 9.4f, "At dawn the five names became one, and the pyramid let its explorer go.");
        });
        Destroy(smith);
    }

    IEnumerator EndShot2Descent()
    {
        // A wide view across the face: a small figure climbs down the broken courses of the
        // core, step by step, to the sand. His path follows the stone (found by looking down).
        SetSun(11f, 235f);
        exposure.fixedExposure.Override(14.1f);
        FarBlur(0f, 0f);
        const int samples = 40;
        Vector3[] route = new Vector3[samples];
        for (int i = 0; i < samples; i++)
        {
            float k = i / (samples - 1f);
            float x = Mathf.Lerp(-3f, -5f, k), z = Mathf.Lerp(-88.4f, -75f, k);
            route[i] = new Vector3(x, SurfaceY(x, z, 14.5f), z);
        }
        Debug.Log("[Intro] descent from " + route[0] + " through " + route[samples / 4] + ", " + route[samples / 2] + " to " + route[samples - 1]);
        GameObject smith = Explorer(route[0], 0f, "walk");
        float seconds = 14f;
        Vector3[] path = { new Vector3(9f, 10f, -64f), new Vector3(7f, 7.5f, -65f), new Vector3(5f, 5f, -66f) };
        Vector3[] looks = { route[0] + Vector3.up, route[samples / 2] + Vector3.up, route[samples - 1] + Vector3.up };
        float shownY = route[0].y;
        bool climbing = false;
        CharacterAnimation acting = smith != null ? smith.GetComponent<CharacterAnimation>() : null;
        yield return Fly(path, looks, seconds, 0.18f, "e2-descent", t =>
        {
            if (smith == null) return;
            float f = Mathf.Clamp01((t - 0.6f) / (seconds - 1.6f)) * (samples - 1);
            int i = Mathf.Min((int)f, samples - 2);
            Vector3 here = Vector3.Lerp(route[i], route[i + 1], f - i);
            // On each course he turns to face the stone and lowers himself to the next one;
            // on the sand he turns round and walks on.
            bool lowering = shownY - here.y > 0.12f;
            shownY = Mathf.MoveTowards(shownY, here.y, Time.deltaTime * 1.7f);
            smith.transform.position = set.TransformPoint(new Vector3(here.x, shownY, here.z));
            Vector3 heading = route[i + 1] - route[i];
            heading.y = 0;
            if (lowering) heading = -heading;
            if (lowering != climbing) { climbing = lowering; acting?.Loop(climbing ? (acting.Has("use") ? "use" : "idle") : "walk", 0.2f); }
            if (heading.sqrMagnitude > 0.001f)
                smith.transform.rotation = Quaternion.Slerp(smith.transform.rotation, set.rotation * Quaternion.LookRotation(heading), Time.deltaTime * 6f);
            Caption(t, 1f, 13f, "He climbed down the broken courses of the north face, with nothing in his pack but the dust of three thousand years.");
        });
        Destroy(smith);
    }

    IEnumerator EndShot3Camp()
    {
        // Golden evening light at the camp. He walks in past the palms and back to his tent.
        SetSun(2.4f, 300f);
        exposure.fixedExposure.Override(11.4f);
        FarBlur(16f, 80f);
        Vector3 from = Above(9f, 13f, 0f), to = Above(-1.8f, -1.2f, 0f);
        Vector3 heading = to - from;
        heading.y = 0;
        GameObject smith = Explorer(from, Quaternion.LookRotation(heading).eulerAngles.y, "walk");
        GameObject fire = Shapes.Root("Campfire light", set, Above(-2.5f, 3f, 0.8f));
        Atmosphere.PointLight(fire, new Color(1f, 0.55f, 0.25f), 18f, 250f, true);
        fire.AddComponent<Flicker>();
        float seconds = 12f;
        Vector3[] path = { Above(15f, 6f, 2.2f), Above(12f, 3f, 2f), Above(8f, 1.5f, 1.8f) };
        Vector3[] looks = { from + Vector3.up * 1.4f, Vector3.Lerp(from, to, 0.5f) + Vector3.up * 1.4f, to + Vector3.up * 1.2f };
        yield return Fly(path, looks, seconds, 0.2f, "e3-camp", t =>
        {
            float k = Mathf.Clamp01(t / (seconds - 1.5f));
            if (smith != null)
            {
                Vector3 here = Vector3.Lerp(from, to, k);
                here.y = GroundY(here);
                smith.transform.position = set.TransformPoint(here);
            }
            Caption(t, 1f, 11f, "By evening he was back at his camp. The lamp was lit, the tent was where he had left it, and the gold still lay where it belonged.");
        });
        Destroy(smith);
        Destroy(fire);
    }

    // The old chart lies flat, far below the set, out of the sun (it is drawn unlit).
    static readonly Vector3 MapCentre = new Vector3(0f, -300f, 0f);
    const float MapWidth = 32f, MapHeight = 16f;

    // A place on the chart from its longitude and latitude (the chart covers -115..45, 5..65).
    static Vector3 MapPoint(float longitude, float latitude) =>
        MapCentre + new Vector3(((longitude + 115f) / 160f - 0.5f) * MapWidth, 0f, ((latitude - 5f) / 60f - 0.5f) * MapHeight);

    static Material Unlit(Color colour, Texture2D picture = null)
    {
        Material source = Resources.Load<Material>("Materials/BaseUnlit");
        Material material = source != null ? new Material(source) : new Material(Shader.Find("HDRP/Unlit"));
        material.SetColor("_UnlitColor", colour);
        if (picture != null) material.SetTexture("_UnlitColorMap", picture);
        return material;
    }

    IEnumerator EndShot4Flight()
    {
        // The flight home across the old chart: Cairo, Gibraltar, the Azores, Bermuda and on to
        // Oklahoma, a dotted line drawn behind the little aeroplane.
        sun.enabled = false;
        clouds.enable.Override(false);
        fog.enabled.Override(false);
        exposure.fixedExposure.Override(0f);
        FarBlur(0f, 0f);
        Transform chart = Shapes.Root("Old chart", set, MapCentre).transform;
        Shapes.Part(PrimitiveType.Quad, "Chart", chart, Vector3.zero, new Vector3(MapWidth, MapHeight, 1f), Unlit(Color.white, Resources.Load<Texture2D>("Textures/ending_map")), false, new Vector3(90, 0, 0));
        Shapes.Part(PrimitiveType.Quad, "Table", chart, new Vector3(0, -0.05f, 0), new Vector3(MapWidth * 3f, MapHeight * 4f, 1f), Unlit(new Color(0.09f, 0.05f, 0.03f)), false, new Vector3(90, 0, 0));

        // The way home (longitude, latitude), with a curve through every stop.
        Vector2[] stops = { new Vector2(31.2f, 30.05f), new Vector2(24f, 33.6f), new Vector2(14.5f, 36f), new Vector2(3f, 37.4f), new Vector2(-5.4f, 36.1f),
                            new Vector2(-16f, 37.4f), new Vector2(-25.7f, 37.8f), new Vector2(-45f, 36f), new Vector2(-64.7f, 32.4f),
                            new Vector2(-79.9f, 32.8f), new Vector2(-89f, 34.6f), new Vector2(-97.5f, 35.5f) };
        Vector3[] route = new Vector3[stops.Length];
        for (int i = 0; i < stops.Length; i++) route[i] = MapPoint(stops[i].x, stops[i].y);

        // The trail: ink dots, each shown once the aeroplane has passed it.
        Material ink = Unlit(new Color(0.55f, 0.1f, 0.06f));
        const int dotCount = 150;
        GameObject[] dots = new GameObject[dotCount];
        for (int i = 0; i < dotCount; i++)
        {
            dots[i] = Shapes.Part(PrimitiveType.Cylinder, "Trail", set, Curve(route, i / (dotCount - 1f)) + Vector3.up * 0.01f, new Vector3(0.09f, 0.004f, 0.09f), ink);
            dots[i].SetActive(false);
        }
        Transform plane = Aeroplane();
        float seconds = 15f;
        float Progress(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1f) / (seconds - 2.5f)));

        bool stillA = false, stillB = false;
        for (float t = 0; t < seconds && !skipped; t += Time.deltaTime)
        {
            float k = Progress(t);
            Vector3 at = Curve(route, k), ahead = Curve(route, Mathf.Min(1f, k + 0.01f));
            Vector3 heading = ahead - at;
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.left;
            float bank = Mathf.Clamp(Vector3.SignedAngle(heading, Curve(route, Mathf.Min(1f, k + 0.03f)) - at, Vector3.up) * 2f, -25f, 25f);
            plane.position = set.TransformPoint(at + Vector3.up * (0.35f + 0.25f * Mathf.Sin(k * Mathf.PI)));
            plane.rotation = set.rotation * Quaternion.LookRotation(heading) * Quaternion.Euler(0, 0, -bank);
            for (int i = 0; i < dotCount; i++) if (!dots[i].activeSelf && i / (dotCount - 1f) < k - 0.008f) dots[i].SetActive(true);

            // The camera starts over the whole chart, then follows the aeroplane, looking down.
            float near = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 3.5f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - seconds + 3.5f) / 3f)) * 0.5f);
            Vector3 overview = MapCentre + new Vector3(0, 17f, -9f);
            Vector3 follow = at + new Vector3(0, 7f, -4.5f);
            filmCamera.transform.position = set.TransformPoint(Vector3.Lerp(overview, follow, near));
            Vector3 lookAt = Vector3.Lerp(MapCentre, at, near);
            filmCamera.transform.rotation = Quaternion.LookRotation(set.TransformPoint(lookAt) - filmCamera.transform.position);
            fade = Mathf.Clamp01(1f - Mathf.Min(t, seconds - t) / 0.9f);
            Caption(t, 1f, 14f, "Then home: by Gibraltar, the Azores and Bermuda, to Oklahoma. Eleven years of searching, and one long flight.");
            if (!stillA && t > seconds * 0.3f) { stillA = true; stillRequest = "e4-flight-a"; }
            if (!stillB && t > seconds * 0.75f) { stillB = true; stillRequest = "e4-flight-b"; }
            yield return null;
        }
        Destroy(chart.gameObject);
        Destroy(plane.gameObject);
        foreach (GameObject dot in dots) Destroy(dot);
    }

    // A small 1930s biplane made of simple shapes, nose along +Z (about 1 m across on the chart).
    Transform Aeroplane()
    {
        Transform plane = Shapes.Root("Aeroplane", set, MapCentre).transform;
        Material body = Unlit(new Color(0.75f, 0.12f, 0.08f)), wing = Unlit(new Color(0.92f, 0.86f, 0.7f)), dark = Unlit(new Color(0.15f, 0.12f, 0.1f));
        Shapes.Part(PrimitiveType.Capsule, "Fuselage", plane, Vector3.zero, new Vector3(0.16f, 0.42f, 0.16f), body, false, new Vector3(90, 0, 0));
        Shapes.Part(PrimitiveType.Cube, "Upper wing", plane, new Vector3(0, 0.12f, 0.12f), new Vector3(1.05f, 0.025f, 0.2f), wing);
        Shapes.Part(PrimitiveType.Cube, "Lower wing", plane, new Vector3(0, -0.05f, 0.12f), new Vector3(0.95f, 0.025f, 0.18f), wing);
        Shapes.Part(PrimitiveType.Cube, "Tailplane", plane, new Vector3(0, 0.02f, -0.36f), new Vector3(0.38f, 0.02f, 0.1f), wing);
        Shapes.Part(PrimitiveType.Cube, "Fin", plane, new Vector3(0, 0.1f, -0.37f), new Vector3(0.02f, 0.16f, 0.1f), body);
        Shapes.Part(PrimitiveType.Cylinder, "Propeller", plane, new Vector3(0, 0, 0.44f), new Vector3(0.28f, 0.005f, 0.28f), dark, false, new Vector3(90, 0, 0));
        foreach (float side in new[] { -0.3f, 0.3f })
            Shapes.Part(PrimitiveType.Cube, "Strut", plane, new Vector3(side, 0.035f, 0.12f), new Vector3(0.015f, 0.17f, 0.015f), dark);
        return plane;
    }

    IEnumerator EndShot5TheEnd()
    {
        // The pyramid again, at sunrise, quiet under the sky. THE END.
        caption = "";
        sun.enabled = true;
        SetSun(3f, 235f);
        exposure.fixedExposure.Override(11.5f);
        clouds.enable.Override(Settings.Current.preset != 0);
        fog.enabled.Override(true);
        FarBlur(0f, 0f);
        titleText = "THE END";
        subtitleText = "The pyramid sleeps again. Oklahoma Smith will return.";
        Vector3[] path = { Above(70, 120, 3f), Above(62, 100, 5f) };
        Vector3[] looks = { new Vector3(0, 34, -150), new Vector3(0, 36, -150) };
        yield return Fly(path, looks, 10f, 0.08f, "e5-end", t =>
        {
            titleAlpha = Mathf.Clamp01(Mathf.Min(t - 1.5f, 9.5f - t) / 1.2f);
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
            // Version 2.15: the title in the Egyptian title font with a warm glow (TitleText.cs).
            // The ankhs only go beside the game's name, not beside "THE END".
            TitleText.Glowing(new Rect(0, Screen.height * 0.32f, Screen.width, 140 * scale), titleText, 110 * scale,
                new Color(0.95f, 0.72f, 0.3f, titleAlpha), titleText == "PYRAMID");
            style.normal.textColor = new Color(1f, 0.92f, 0.75f, titleAlpha);
            GUI.Label(new Rect(0, Screen.height * 0.32f + 140 * scale, Screen.width, 60 * scale), subtitleText, style);
        }
        if (noCaptions || recordFolder != null) return;
        GUIStyle hint = new GUIStyle(style) { fontSize = Mathf.RoundToInt(18 * scale), fontStyle = FontStyle.Normal, alignment = TextAnchor.LowerRight };
        hint.normal.textColor = new Color(1, 1, 1, 0.5f);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, Screen.height - 40 * scale, Screen.width - 30 * scale, 34 * scale), "Press any key to skip", hint);
    }
}
