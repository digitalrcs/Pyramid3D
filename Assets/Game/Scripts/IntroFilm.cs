// IntroFilm.cs
// The opening film, played when a new expedition begins (skip with any key, a click or
// Start). Five shots, about a minute, with captions:
//   1. Sunset over the Great Sand Sea: the camera rises over a dune and finds the pyramid.
//   2. Oklahoma Smith's camp at dusk: the map, the lamp, the fire.
//   3. At the pyramid's foot, the sealed entrance free of the sand.
//   4. Torchlight on the pharaoh’s gold and the jackal guarding it.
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
//   -playintro              play once with sound, optionally measure each cut with -perfbench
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
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public class IntroFilm : MonoBehaviour
{
    static IntroFilm current;
    // While the final cover fades, the simulation and HUD already belong to
    // the player. Keep ownership of the cover until the fade actually ends.
    public static bool Playing => current != null && !current.revealing;
    internal static string CurrentShot { get; private set; }
    internal static bool PreparingPlayer { get; private set; }
    double nextCut;
    GUIStyle captionStyle, skipStyle;
    Vector3[] flightPath, flightTargets;

    static readonly Vector3 SetOrigin = new Vector3(5000f, 0f, 0f);
    const float SunLux = 110000f;          // Real sunlight; the sky's air dims and reddens it near the horizon.

    // Testing and trailer aids (see the top of the file).
    string captureFolder, recordFolder;
    bool noCaptions, frameReady, captureFailed;
    int recordedFrames, fps;
    string stillRequest;
    Transform camp;
    GameObject campActor, campFire;
    Fingers leftHand, rightHand;
    VistaSet vista;
    AudioSource air;

    Transform set;
    Camera filmCamera;
    Light sun;
    HDAdditionalLightData sunData;
    Volume look;
    VolumeProfile filmLook;
    readonly System.Collections.Generic.List<Material> mapInk = new System.Collections.Generic.List<Material>(6);
    Exposure exposure;
    IndirectLightingController indirect;
    bool returning, revealing;
    Fog fog;
    DepthOfField focus;
    VolumetricClouds clouds;
    HDAdditionalReflectionData treasureReflections;
    AudioSource music;
    Action finished;
    string caption = "";
    float captionAlpha, fade = 1f, titleAlpha, dim;
    bool skipped;
#if PYRAMID_QA
    internal bool ScoreAt(float volume) => music && music.isPlaying && Mathf.Abs(music.volume - volume) < .001f;
    internal bool AirAt(float volume) => air && air.isPlaying && Mathf.Abs(air.volume - volume) < .001f;
    internal void SkipForTest() => skipped = true;
#endif

    public static void Play(GameObject host, Action onFinished)
    {
        if (current) return;
        IntroFilm film = host.AddComponent<IntroFilm>();
        film.finished = onFinished;
        film.StartCoroutine(film.Run());
    }

    // Version 2.13: the ending film.
    public static void PlayEnding(GameObject host, Action onFinished)
    {
        if (current) return;
        IntroFilm film = host.AddComponent<IntroFilm>();
        film.ending = true;
        film.finished = onFinished;
        film.StartCoroutine(film.Run());
    }

    bool ending;
    string titleText = "PYRAMID 3D", subtitleText = "The Chamber of the Gods";

    float started;

    IEnumerator Run()
    {
        CurrentShot = "preparing";
        current = this;
        started = Time.time;
        string[] args = Environment.GetCommandLineArgs();
        fps = 60;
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
            fps = Mathf.Clamp(fps, 6, 120);
            Time.captureFramerate = fps;
        }
        if (captureFolder != null || recordFolder != null) StartCoroutine(SaveFrames());

        BuildSet();
        Debug.Log("[Intro] set built");
        Camera playerCamera = GameController.Instance.Player != null ? GameController.Instance.Player.view : null;
        if (playerCamera != null) playerCamera.enabled = false;  // Restored on skip as well as natural completion.

        AudioListener playerEar = playerCamera != null ? playerCamera.GetComponent<AudioListener>() : null;
        if (playerEar != null) playerEar.enabled = false;
        // A separate stereo bed follows the ambience slider. Load both before
        // starting the shot so the sound of each cut stays on the same beat.
        music = Track("Film score", Sound.Muted ? null : Resources.Load<AudioClip>(
            Settings.Current.classicMusic ? "Music/music_intro" : ending ? "Music/return" : "Music/threshold"), FilmVolume);
        air = Track("Location sound", Sound.Muted ? null : Sound.Clip(ending ? "departure_air" : "arrival_air"), AirVolume);
        if (!ending && !skipped) yield return PrepareOpening(playerCamera);
        float deadline = Time.realtimeSinceStartup + 8;
        while ((Loading(music) || Loading(air)) && !skipped && Time.realtimeSinceStartup < deadline) yield return null;
        if (!Sound.Muted && !skipped)
        {
            double start = AudioSettings.dspTime + .1;
            if (Loaded(music)) music.PlayScheduled(start);
            if (Loaded(air)) air.PlayScheduled(start);
            while (AudioSettings.dspTime < start && !skipped && Time.realtimeSinceStartup < deadline) yield return null;
        }

        nextCut = Time.unscaledTimeAsDouble;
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
            yield return null;
            Time.captureFramerate = 0;
            while (writers.Count > 0)
            {
                if (!writers.Peek().IsCompleted) { yield return null; continue; }
                try { writers.Dequeue().GetAwaiter().GetResult(); }
                catch (Exception e) { CaptureError(e); }
            }
            if (recordFolder != null && recordedFrames != 63 * fps)
            {
                Debug.LogError("[Intro] Incomplete capture. Expected " + 63 * fps + " frames.");
                captureFailed = true;
            }
            Debug.Log("[Intro] finished; frames saved " + recordedFrames);
            Application.Quit(captureFailed ? 3 : 0);
            yield break;
        }

        // Fade the music, tidy up and hand over to the game.
        float tail = skipped ? .16f : 1f;
        fadingScore = true;
        for (float t = 0; t < tail && (music.isPlaying || air.isPlaying); t += Time.unscaledDeltaTime)
        {
            music.volume = FilmVolume * (1f - t / tail);
            air.volume = AirVolume * (1f - t / tail);
            yield return null;
        }
        music.Stop();
        air.Stop();
        // Switch cameras behind black and let HDRP drain the queued frames.
        // The first active tick can initialise controls, AI, HUD and audio.
        // Run it before the reveal instead of on the first uncovered frame.
        CurrentShot = "handoff";
        returning = true;
        fade = 1f;
        if (set) set.gameObject.SetActive(false);
        if (playerCamera != null) playerCamera.enabled = true;
        if (playerEar != null) playerEar.enabled = true;
        yield return null;
        ClearSet();
        yield return null;
        yield return null;
        if (!ending) GameController.Instance.ResumeAfterOpening();
        revealing = true;
        yield return null;
        yield return null;
        CurrentShot = "reveal";
        float reveal = skipped ? .12f : .35f;
        for (float elapsed = 0; elapsed < reveal; elapsed += Time.unscaledDeltaTime)
        {
            fade = 1f - Mathf.SmoothStep(0f,1f,elapsed/reveal);
            yield return null;
        }
        current = null;
        CurrentShot = null;
        finished?.Invoke();
        Destroy(this);
    }

    // Do the one-time camera, font and cubemap work before the score starts.
    // Keep the first gameplay image behind the opaque transition. The treasure
    // chamber needs six views for its reflection probe, never on a camera cut.
    IEnumerator PrepareOpening(Camera playerCamera)
    {
        if (playerCamera && recordFolder == null && captureFolder == null)
        {
            PreparingPlayer = true;
            filmCamera.enabled = look.enabled = sun.enabled = false;
            playerCamera.enabled = true;
            for (int i = 0; i < 3 && !skipped; i++) yield return null;
            playerCamera.enabled = false;
            filmCamera.enabled = look.enabled = true;
            PreparingPlayer = false;
        }
        if (skipped) yield break;
        ChamberLight();
        var c = new Vector3(0, -60, -150);
        filmCamera.transform.localPosition = c + new Vector3(2.64f, 1.15f, 4.05f);
        filmCamera.transform.LookAt(set.TransformPoint(c + new Vector3(.35f, 1.14f, -.7f)));
        treasureReflections.RequestRenderNextUpdate();
        for (int i = 0; i < 3 && !skipped; i++) yield return null;
        if (skipped) yield break;
        // Prime the hero set under cover as well, including the rigged grip
        // and lamp. Keep this actor with the gate until its own shot.
        Evening(true);
        vista.Gate.gameObject.SetActive(true);
        var actor = Explorer(vista.Local(new Vector3(1.85f,.044f,10.09f)),213,"idle");
        if (actor)
        {
            actor.transform.SetParent(vista.Gate, true);
            vista.Carry(actor);
        }
        leftHand = rightHand = null;
        filmCamera.transform.localPosition = vista.Local(new Vector3(-.23f,2.29f,-2.2f));
        filmCamera.transform.LookAt(set.TransformPoint(vista.Local(new Vector3(0,3.8f,110))));
        for (int i = 0; i < 2 && !skipped; i++) yield return null;
        vista.Clear();
        if (skipped) yield break;

        // The first camp view needs the landscape, a skinned character,
        // fire and depth of field together. This is a different shader mix
        // from both the desert and the interior.
        CampLight();
        campActor = Explorer(Above(-.44f,.13f,0), 238f, "idle");
        campFire = FilmSet.CampLight(camp);
        filmCamera.transform.localPosition = Above(3.72f,6.54f,2.15f);
        filmCamera.transform.LookAt(set.TransformPoint(Above(-.67f,.62f,1.64f)));
        for (int i = 0; i < 3 && !skipped; i++) yield return null;
        if (campActor) campActor.SetActive(false);
        campFire.SetActive(false);
        Evening();
        flightPath = new[] { Above(148,76,3.8f), Above(126,57,11f), Above(115,28,25f), Above(123,6,31f) };
        flightTargets = new[] { new Vector3(68,25,-99), new Vector3(35,30,-117), new Vector3(14,34,-150), new Vector3(0,41,-150) };
        // Sample a wide and a low view under black to prepare terrain,
        // foliage, birds and silhouettes before they cross the frame.
        for (int i = 0; i < 8 && !skipped; i++)
        {
            float k = i < 2 ? .8f : i < 4 ? .2f : 0f;
            vista.Glide(0,false);
            filmCamera.transform.localPosition = Curve(flightPath,k);
            filmCamera.transform.LookAt(set.TransformPoint(Curve(flightTargets,k)));
            yield return null;
        }
        // On D3D12 the first moving view queues additional work after the
        // initial static view. Visit the first two seconds under cover too.
        // Cap this short rehearsal for slower machines and offline captures.
        if (skipped || captureFolder != null || recordFolder != null ||
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12) yield break;
        double startedAt = Time.realtimeSinceStartupAsDouble;
        for (int i = 0; i < 60 && !skipped; i++)
        {
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - startedAt);
            if (elapsed >= .58f) break;
            float time = 2f * Mathf.Sin(Mathf.PI * elapsed / .58f);
            vista.Glide(time, false);
            Aim(flightPath, flightTargets, Mathf.SmoothStep(0, 1, time / 18f), time, .15f);
            yield return null;
        }
        vista.Glide(0, false);
        Aim(flightPath, flightTargets, 0f, 0f, .15f);
    }

    void ClearSet()
    {
        if (set) Destroy(set.gameObject);
        set = null;
        // The volume unregisters itself. Its runtime assets and the map's
        // custom materials belong to this screening, including on skip.
        if (filmLook)
        {
            var parts = filmLook.components;
            Destroy(filmLook);
            foreach (var part in parts) if (part) Destroy(part);
            filmLook = null;
        }
        foreach (var material in mapInk) if (material) Destroy(material);
        mapInk.Clear();
    }

    void OnDestroy()
    {
        if (set || filmLook) ClearSet();
        if (current == this)
        {
            current = null;
            CurrentShot = null;
            PreparingPlayer = false;
            if (recordFolder != null) Time.captureFramerate = 0;
        }
    }

    AudioSource Track(string label, AudioClip clip, float volume)
    {
        AudioSource src = Shapes.Root(label, set, Vector3.zero).AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0;
        src.priority = 0;
        src.volume = volume;
        src.clip = clip;
        if (clip && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        return src;
    }

    static bool Loading(AudioSource src) => src.clip && src.clip.loadState == AudioDataLoadState.Loading;
    static bool Loaded(AudioSource src) => src.clip && src.clip.loadState == AudioDataLoadState.Loaded;
    bool fadingScore;
    float FilmVolume => Sound.Muted ? 0f : Music.Volume * (Settings.Current.classicMusic ? .67f : .9f);
    float AirVolume => Sound.Muted ? 0f : Settings.Current.ambience;

    void LateUpdate()
    {
        leftHand?.Close("relax");
        rightHand?.Close("relax");
        vista?.Pose();
    }

    void Update()
    {
        if (music && !fadingScore) music.volume = FilmVolume;
        if (air && !fadingScore) air.volume = AirVolume;
        if (!Playing || skipped || Time.time - started < 1f) return;   // Ignore the click that started the film.
        if (recordFolder != null || captureFolder != null || RunOptions.Benchmark) return;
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
        if (pyramid) FilmSet.Porch(set);
        Physics.SyncTransforms();
        vista = new VistaSet(set, GroundY);
        var site = Place("intro_camp", Vector3.zero, 0f);
        camp = site ? site.transform : set;
        if (!ending)
        {
            Vector3 cellar = new Vector3(0, -60, -150);
            Models.Spawn("intro_treasure", set, cellar);
            BuildTreasureRoom(cellar);
        }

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
        sunData.angularDiameter = .68f;
        sunData.flareSize = .84f;
        sunData.flareMultiplier = .14f;
        sunData.surfaceTint = new Color(.48f,.44f,.39f);
        sunData.volumetricDimmer = .71f;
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
        filmLook = profile;
        look.sharedProfile = profile;

        indirect = profile.Add<IndirectLightingController>(true);
        exposure = profile.Add<Exposure>(true);
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(13f);

        VisualEnvironment environment = profile.Add<VisualEnvironment>(true);
        environment.skyType.Override((int)SkyType.PhysicallyBased);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        PhysicallyBasedSky sky = profile.Add<PhysicallyBasedSky>(true);
        sky.aerosolDensity.Override(.026f);
        sky.aerosolTint.Override(new Color(1f,.81f,.61f));
        sky.aerosolAnisotropy.Override(.55f);
        sky.groundTint.Override(new Color(.65f,.50f,.36f));
        sky.exposure.Override(.39f);
        sky.colorSaturation.Override(1.14f);
        sky.zenithTint.Override(new Color(.39f,.84f,1f));
        sky.horizonTint.Override(new Color(1f,.945f,.84f));
        sky.horizonZenithShift.Override(-.66f);

        clouds = profile.Add<VolumetricClouds>(true);
        clouds.enable.Override(Settings.Current.preset != 0);       // Real clouds cost time: not on Low.
        // Thin, broken streaks catch the last light instead of a field of
        // identical puffs. Keep the sky and the sun disk in the same volume.
        if (Settings.Current.preset >= 2)
            clouds.cloudSimpleMode.Override(VolumetricClouds.CloudSimpleMode.Quality);
        clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
        clouds.cloudPreset = VolumetricClouds.CloudPresets.Custom;
        clouds.bottomAltitude.Override(2970f);
        clouds.altitudeRange.Override(540f);
        clouds.densityMultiplier.Override(.32f);
        clouds.shapeFactor.Override(.845f);
        clouds.shapeScale.Override(8.4f);
        clouds.erosionFactor.Override(.91f);
        clouds.erosionScale.Override(126f);
        clouds.globalWindSpeed.Override(new WindParameter.WindParamaterValue { mode = WindParameter.WindOverrideMode.Custom, customValue = 30f });

        fog = profile.Add<Fog>(true);
        fog.enabled.Override(true);
        fog.meanFreePath.Override(218f);
        fog.baseHeight.Override(0f);
        fog.maximumHeight.Override(51f);
        fog.albedo.Override(new Color(1f,.89f,.76f));
        fog.enableVolumetricFog.Override(Settings.Current.volumetricFog);
        fog.depthExtent.Override(500f);
        fog.anisotropy.Override(.22f);

        HDShadowSettings shadows = profile.Add<HDShadowSettings>(true);
        shadows.maxShadowDistance.Override(700f);                   // The pyramid's shadow reaches far at sunset.

        // The film lens.
        Tonemapping tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(.042f);
        bloom.scatter.Override(.56f);
        ColorAdjustments grade = profile.Add<ColorAdjustments>(true);
        grade.contrast.Override(2f);
        grade.saturation.Override(6f);
        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(.155f);
        vignette.smoothness.Override(0.5f);
        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(.095f);
        MotionBlur blur = profile.Add<MotionBlur>(true);
        blur.intensity.Override(Settings.Current.preset == 0 ? 0f : .14f);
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
        Material walls = Art.Inlay("Weighing");
        Shapes.Part(PrimitiveType.Cube, "Floor", room, new Vector3(0, -.25f, 0), new Vector3(14, .5f, 14), Art.Floor(new Vector2(3, 3)));
        Shapes.Part(PrimitiveType.Cube, "Vault", room, new Vector3(0, 6.25f, 0), new Vector3(14,.5f,14), Art.Inlay("Nut"));
        foreach (int sign in new[] { -1, 1 })
        {
            Shapes.Part(PrimitiveType.Cube, "Chamber", room, new Vector3(0,3,6.5f * sign), new Vector3(14,6,1), walls);
            Shapes.Part(PrimitiveType.Cube, "Procession", room, new Vector3(6.5f * sign,3,0), new Vector3(1,6,14), Art.Inlay("Procession"));
        }
        FilmSet.Treasury(room);
        // The treasure faces +Z, so the guardian waits in a back corner, facing the camera.
        GameObject mummy = Models.Spawn("anim_mummy", room, new Vector3(-4.3f, 0, -4.3f), 1f, 20f) ?? Models.Spawn("mummy", room, new Vector3(-4.3f, 0, -4.3f), 1f, 20f);
        if (mummy != null) { mummy.name = "Waiting mummy"; CharacterAnimation.Attach(mummy)?.Loop("idle"); }

        // Version 2.10: a reflection probe, so the gold mirrors the torchlit chamber instead of
        // a black void. Render the probe once in PrepareOpening, while loading.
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
        CurrentShot = shot;
        if (RunOptions.Automated) Debug.Log("[Intro] Shot " + shot + " at " + Time.realtimeSinceStartupAsDouble);
        bool stillA = false, stillB = false;
        int frame = 0;
        // Live shots share an unscaled timeline. A slow frame cannot shift
        // every subsequent cut relative to the music. Offline rendering uses
        // exact frame indices and is independent of wall-clock speed.
        double start = ending ? Time.unscaledTimeAsDouble : nextCut;
        nextCut = start + seconds;
        for (float t = 0; t < seconds && !skipped;
            t = recordFolder != null ? ++frame / (float)fps : (float)(Time.unscaledTimeAsDouble - start))
        {
            Aim(path, looks, Mathf.SmoothStep(0f, 1f, t / seconds), t, sway);
            // A recording samples [0, seconds). Land exactly on black at both ends.
            float left = recordFolder == null ? seconds - t : (seconds * fps - frame - 1) / fps;
            fade = Mathf.Clamp01(1f - Mathf.Min(t, left) / .9f);
            captionAlpha = 0;
            during?.Invoke(t);
            frameReady = recordFolder != null;
            if (captureFolder != null)
            {
                if (!stillA && t > seconds * .3f) { stillA = true; stillRequest = shot + "-a"; }
                if (!stillB && t > seconds * .75f) { stillB = true; stillRequest = shot + "-b"; }
            }
            yield return null;
        }
    }

    void Aim(Vector3[] path, Vector3[] looks, float k, float t, float sway)
    {
        Vector3 position = Curve(path, k);
        if (position.y > -20f) position.y = Mathf.Max(position.y, GroundY(position) + 1.2f);   // Outdoors only.
        Vector3 target = Curve(looks, k);
        filmCamera.transform.position = set.TransformPoint(position);
        Quaternion aim = Quaternion.LookRotation(set.TransformPoint(target) - filmCamera.transform.position);
        float sx = (Mathf.PerlinNoise(t * .35f, 1.7f) - .5f) * 2f * sway;
        float sy = (Mathf.PerlinNoise(4.2f, t * .3f) - .5f) * 2f * sway;
        filmCamera.transform.rotation = aim * Quaternion.Euler(sx, sy, sx * .3f);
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

    void Evening(bool overlook = false)
    {
        sun.enabled = true;
        // The disk in the sky, light across the dunes and every cast shadow
        // all come from this same transform, including during the title move.
        sun.shadows = LightShadows.Soft;
        sun.intensity = SunLux;
        sunData.angularDiameter = .68f;
        sunData.affectsVolumetric = true;
        SetSun(overlook ? 4.54f : 8.15f, overlook ? 20.7f : -3.7f);
        exposure.fixedExposure.Override(overlook ? 12.33f : 12.88f);
        // Bright sand lifts the unlit masonry, without a second direction of
        // hard light. More dust settles in the valley than on the overlook.
        indirect.indirectDiffuseLightingMultiplier.Override(overlook ? 2.36f : 1.86f);
        indirect.reflectionLightingMultiplier.Override(overlook ? 2.5f : 1.35f);
        fog.meanFreePath.Override(overlook ? 161f : 211f);
        fog.maximumHeight.Override(overlook ? 82f : 56f);
        clouds.enable.Override(Settings.Current.preset != 0);
        fog.enabled.Override(true);
        FarBlur(0f,0f);
    }

    IEnumerator Shot1Desert()
    {
        Evening();
        yield return Fly(flightPath, flightTargets, 18f, 0.15f, "1-desert", t =>
        {
            vista.Glide(t, false);
            Caption(t, 1.2f, 5.2f, "EGYPT, 1936");
            Caption(t, 6f, 11.3f, "For eleven years, Oklahoma Smith searched the Great Sand Sea for a lost pyramid.");
            Caption(t, 11.47f, 17.25f, "Its pharaoh’s name had been chiseled from every monument.");
        });
        vista.Clear();
    }

    void CampLight()
    {
        // The camp is north of the pyramid. Light it across the valley
        // so the monument does not put the entire camp in shadow.
        SetSun(5.6f, -54f);
        exposure.fixedExposure.Override(11.86f);
        indirect.indirectDiffuseLightingMultiplier.Override(1.6f);
        indirect.reflectionLightingMultiplier.Override(1f);
        fog.meanFreePath.Override(230f);
        fog.maximumHeight.Override(56f);
        FarBlur(14f, 70f);
    }

    IEnumerator Shot2Camp()
    {
        CampLight();
        if (campActor) campActor.SetActive(true);
        campFire.SetActive(true);
        float ground = GroundY(new Vector3(-.44f, 0, .13f));
        Vector3[] path = { Above(10, 9, 2.6f), Above(4.34f, 7.33f, 1.97f), Above(1.94f, 7.22f, 1.58f) };
        Vector3[] looks = { new Vector3(2.5f, ground + 3.4f, 2.2f), new Vector3(-.67f, ground + 1.41f, .62f),
            new Vector3(-.91f, ground + .82f, .49f) };
        yield return Fly(path, looks, 10f, 0.25f, "2-camp", t =>
        {
            // The palms are sharp while the camera looks up at them; the focus pulls in to the
            // explorer as it comes down.
            float pull = Mathf.SmoothStep(0f, 1f, (t - 2.5f) / 4f);
            FarBlur(Mathf.Lerp(120f, 14f, pull), Mathf.Lerp(400f, 70f, pull));
            Caption(t, 1.2f, 9f, "Then the dunes shifted.");
        });
        Destroy(campActor);
        Destroy(campFire);
    }

    IEnumerator Shot3Entrance()
    {
        // At the foot of the pyramid: the explorer walks toward the uncovered entrance, and the
        // camera rises up the weathered casing. Low sun across the face picks out every block.
        SetSun(14.2f, 238f);
        exposure.fixedExposure.Override(13.16f);
        indirect.indirectDiffuseLightingMultiplier.Override(1.2f);
        FarBlur(0f, 0f);
        float ground = GroundY(new Vector3(-2, 0, -55));
        GameObject smith = Explorer(new Vector3(-2, ground, -55), 180, "walk");
        Vector3 walkFrom = new Vector3(-2, ground, -55), walkTo = new Vector3(-2, ground, -72);
        Vector3[] path = { new Vector3(2.6f, ground + 1.38f, -49.3f), new Vector3(2f, ground + 3.4f, -57f), new Vector3(.6f, ground + 14f, -70f) };
        Vector3[] looks = { new Vector3(-2, ground + 1.44f, -57), new Vector3(-1.6f, ground + 5.96f, -72), new Vector3(0, 20.42f, -90) };
        yield return Fly(path, looks, 14f, 0.2f, "3-entrance", t =>
        {
            if (smith)
            {
                Vector3 next = Vector3.Lerp(walkFrom, walkTo, t / 14f);
                next.y = GroundY(next);
                smith.transform.position = set.TransformPoint(next);
            }
            Caption(t, 1f, 6f, "The gold still lay within. So did its guardians.");
            Caption(t, 6.24f, 13.24f, "The priests of Anubis bound the dead to the treasure and scattered the names of five gods.");
        });
        Destroy(smith);
    }

    void ChamberLight()
    {
        exposure.fixedExposure.Override(5.13f);
        indirect.indirectDiffuseLightingMultiplier.Override(1f);
        indirect.reflectionLightingMultiplier.Override(1f);
        sun.enabled = false;
        clouds.enable.Override(false);
        fog.enabled.Override(false);
        FarBlur(5f, 14f);
    }

    IEnumerator Shot4Treasure()
    {
        ChamberLight();
        Vector3 c = new Vector3(0, -60, -150);
        Vector3[] path = { c + new Vector3(2.64f, 1.15f, 4.05f), c + new Vector3(.53f, .95f, 3.44f),
            c + new Vector3(-1.31f, 1.68f, 1.39f) };
        Vector3[] looks = { c + new Vector3(.35f, 1.14f, -.7f), c + new Vector3(-.77f, 1.08f, -1.3f),
            c + new Vector3(-2.10f, 1.82f, -1.15f) };
        yield return Fly(path, looks, 12f, 0.15f, "4-treasure", t =>
        {
            Caption(t, .8f, 6.64f, "Set the five names in their sacred order before dawn.");
            Caption(t, 7f, 11.53f, "Or join the dead who guard them.");
        });
    }

    IEnumerator Shot5Title()
    {
        // Recreate the menu composition in the live set. Track past the
        // dark pylon, keeping the lettering off the lit slope and capstone.
        caption = "";
        Evening(true);
        vista.Gate.gameObject.SetActive(true);
        Vector3[] path = { vista.Local(new Vector3(-.23f,2.29f,-2.2f)), vista.Local(new Vector3(.27f,2.37f,.85f)) };
        Vector3[] looks = { vista.Local(new Vector3(0,3.8f,110)), vista.Local(new Vector3(.27f,3.12f,110)) };
        yield return Fly(path, looks, 9f, .04f, "5-title", t =>
        {
            vista.Glide(t,true);
            titleAlpha = Mathf.Clamp01(Mathf.Min(t - .86f, 8.38f - t) / 1.17f);
            dim = 0;
        });
    }

    // ----- Version 2.13: the ending -----

    // The explorer, animated, standing at a point of the set facing along a direction.
    GameObject Explorer(Vector3 local, float yaw, string clip)
    {
        GameObject smith = (ExplorerModel.Spawn(set, local, 1f, yaw) ?? Models.Spawn("player_oklahoma", set, local, 1f, yaw));
        bool rigged = ExplorerModel.IsRealistic(smith);
        leftHand = rigged ? new Fingers(smith, true) : null;
        rightHand = rigged ? new Fingers(smith, false) : null;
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
        exposure.fixedExposure.Override(13.25f);
        // Sunlight reflected from the pale sill onto the recessed doorway.
        Light morning = Atmosphere.Bounce(set, new Vector3(-1.1f, 17.3f, -88.1f),
            new Color(.86f, .91f, 1f), 8.7f, 1820f);
        FarBlur(0f, 0f);
        Vector3 inside = new Vector3(0f, 15f, -93.2f), sill = new Vector3(0f, 15.25f, -89.17f);
        GameObject smith = Explorer(inside, 0f, "walk");
        CharacterAnimation acting = smith != null ? smith.GetComponent<CharacterAnimation>() : null;
        Vector3[] path = { new Vector3(4.5f, 14.2f, -80f), new Vector3(3.2f, 15.2f, -82.5f), new Vector3(2.2f, 15.9f, -84.5f) };
        Vector3[] looks = { new Vector3(0f, 16.4f, -92f), new Vector3(0f, 16.4f, -91f), new Vector3(0f, 16.6f, -90.2f) };
        bool stopped = false;
        yield return Fly(path, looks, 10f, 0.12f, "e1-dawn", t =>
        {
            if (smith != null)
            {
                var step = Vector3.Lerp(inside, sill, Mathf.Clamp01(t / 4.5f));
                step.y = Mathf.SmoothStep(inside.y, sill.y, Mathf.InverseLerp(-89.74f, -89.26f, step.z));
                smith.transform.position = set.TransformPoint(step);
            }
            if (!stopped && t > 4.5f) { stopped = true; acting?.Loop("idle", 0.4f); }
            Caption(t, 1f, 9.4f, "At dawn the five names became one, and the pyramid let its explorer go.");
        });
        Destroy(morning.gameObject);
        Destroy(smith);
    }

    IEnumerator EndShot2Descent()
    {
        // A wide view across the face: a small figure climbs down the broken courses of the
        // core, step by step, to the sand. His path follows the stone (found by looking down).
        SetSun(11f, 235f);
        exposure.fixedExposure.Override(13.69f);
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
            Caption(t, 1f, 13f, "He carried out only the dust of three thousand years.");
        });
        Destroy(smith);
    }

    IEnumerator EndShot3Camp()
    {
        // Golden evening light at the camp. He walks in past the palms and back to his tent.
        SetSun(4.9f, 300f);
        exposure.fixedExposure.Override(11.32f);
        FarBlur(16f, 80f);
        Vector3 from = Above(9f, 13f, 0f), to = Above(-.45f, .13f, 0f);
        Vector3 heading = to - from;
        heading.y = 0;
        GameObject smith = Explorer(from, Quaternion.LookRotation(heading).eulerAngles.y, "walk");
        GameObject fire = FilmSet.CampLight(camp);
        float seconds = 12f;
        var acting = smith ? smith.GetComponent<CharacterAnimation>() : null;
        bool stopped = false;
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
                if (!stopped && k >= 1f)
                {
                    stopped = true;
                    acting?.Loop("idle", .32f);
                }
            }
            Caption(t, 1f, 5.7f, "By evening he could see his lamp burning.");
            Caption(t, 6f, 11f, "The gold still lay where it belonged.");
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

    Material Unlit(Color colour, Texture2D picture = null)
    {
        Material source = Resources.Load<Material>("Materials/BaseUnlit");
        Material material = source != null ? new Material(source) : new Material(Shader.Find("HDRP/Unlit"));
        mapInk.Add(material);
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
            fade = Mathf.Clamp01(1f - Mathf.Min(t, seconds - t) / .9f);
            captionAlpha = 0;
            Caption(t, 1f, 7.4f, "West over Gibraltar and the Azores.");
            Caption(t, 7.6f, 14f, "After eleven years, one last flight home to Oklahoma.");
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
    // GPU readback stays on Unity's thread. Encode and write on workers, with
    // a bounded number of reusable pixel buffers. Wait only during an offline
    // render that has caught up to the encoder. A failed worker fails the take.
    readonly Queue<Task<byte[]>> writers = new Queue<Task<byte[]>>(4);

    void CaptureError(Exception error)
    {
        Debug.LogError("[Intro] Capture failed. " + error);
        captureFailed = skipped = true;
    }

    IEnumerator SaveFrames()
    {
        var end = new WaitForEndOfFrame();
        while (Playing && !captureFailed)
        {
            yield return end;
            // A coroutine hand-off or waiting for audio is not a camera frame.
            if (!frameReady && stillRequest == null) continue;
            Texture2D frame = null;
            try
            {
                frame = ScreenCapture.CaptureScreenshotAsTexture();
                var format = frame.graphicsFormat;
                uint width = (uint)frame.width, height = (uint)frame.height;
                var raw = frame.GetRawTextureData<byte>();
                int capacity = Mathf.Clamp(48000000 / raw.Length, 1, 4);
                byte[] pixels = writers.Count >= capacity ? writers.Dequeue().GetAwaiter().GetResult() : null;
                if (pixels == null || pixels.Length != raw.Length) pixels = new byte[raw.Length];
                raw.CopyTo(pixels);
                string sequence = frameReady ? "frame_" + recordedFrames.ToString("00000") : null;
                string still = stillRequest;
                string movieDir = recordFolder, stillDir = captureFolder;
                writers.Enqueue(Task.Run(() =>
                {
                    var png = ImageConversion.EncodeArrayToPNG(pixels, format, width, height);
                    if (png == null || png.Length < 32) throw new System.IO.IOException("Empty frame");
                    if (sequence != null) WriteFrame(movieDir, sequence, png);
                    if (still != null) WriteFrame(stillDir, "intro-" + still, png);
                    return pixels;
                }));
                if (frameReady) recordedFrames++;
                frameReady = false;
                if (still != null) Debug.Log("[Intro] still " + still);
                stillRequest = null;
            }
            catch (Exception e) { CaptureError(e); }
            finally { if (frame) Destroy(frame); }
        }
    }

    static void WriteFrame(string folder, string name, byte[] png)
    {
        using (var stream = new System.IO.FileStream(System.IO.Path.Combine(folder, name + ".png"),
            System.IO.FileMode.CreateNew, System.IO.FileAccess.Write, System.IO.FileShare.None))
            stream.Write(png, 0, png.Length);
    }

    // Black bars, captions and the title.
    void OnGUI()
    {
        if (current != this || Event.current.type != EventType.Repaint) return;
        GUI.depth = -120;
        if (returning)
        {
            GUI.color = new Color(0,0,0,fade);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            return;
        }
        if (CurrentShot == "preparing")
        {
            float size = Mathf.Min(Screen.height / 1080f, Screen.width / 1600f);
            TitleText.PrepareInlay(Screen.width * .323f, titleText, 108 * size);
            if (!noCaptions && captionStyle == null)
            {
                captionStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                    wordWrap = true, fontStyle = FontStyle.Normal, fontSize = Mathf.Max(12, Mathf.RoundToInt(33 * size)) };
                GUI.color = Color.black;
                GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "EGYPT, 1936", captionStyle);
            }
        }
        float bar = Screen.height * 0.11f;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, bar), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
        GUI.color = new Color(0, 0, 0, Mathf.Max(fade, dim));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);

        float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1600f);
        captionStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Normal };
        GUIStyle style = captionStyle;
        style.fontSize = Mathf.Max(12, Mathf.RoundToInt(33 * scale));
        if (!noCaptions && !string.IsNullOrEmpty(caption) && captionAlpha > 0f)
        {
            style.normal.textColor = new Color(1f, 0.92f, 0.75f, captionAlpha);
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width * 0.12f, Screen.height - bar, Screen.width * 0.76f, bar), caption, style);
        }
        if (titleAlpha > 0f)
        {
            GUI.color = new Color(1, 1, 1, titleAlpha);
            Rect plate = ending ? new Rect(0,Screen.height * .29f,Screen.width,170 * scale)
                : new Rect(Screen.width * .031f,Screen.height * .345f,Screen.width * .323f,126 * scale);
            TitleText.Inlaid(plate,titleText, (ending ? 137 : 108) * scale);
            GUI.color = Color.white;
            style.fontSize = Mathf.RoundToInt((ending ? 33 : 29) * scale);
            style.normal.textColor = new Color(1f,.92f,.75f,titleAlpha);
            GUI.Label(new Rect(plate.x,plate.yMax,plate.width,60*scale),subtitleText,style);
        }
        if (noCaptions || recordFolder != null || captureFolder != null) return;
        skipStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Normal, alignment = TextAnchor.LowerRight };
        GUIStyle hint = skipStyle;
        hint.fontSize = Mathf.Max(10, Mathf.RoundToInt(18 * scale));
        hint.normal.textColor = new Color(1, 1, 1, 0.5f);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, Screen.height - 40 * scale, Screen.width - 30 * scale, 34 * scale), "Press any key to skip", hint);
    }
}
