// The chamber score consists of five arrangements of the same 32 bars.
// One DSP start keeps every downbeat aligned through combat and solo pause.
// Classic preserves the level playlists and overlaps their last few seconds.
using UnityEngine;

public sealed class Music : MonoBehaviour
{
    public static float Volume { get; private set; } = .6f;
    public static void SetVolume(float value) => Volume = Mathf.Clamp01(value);
    const int Danger = 3, Boss = 4;
    const float Cycle = 96f;
    static readonly string[] Arrangements = { "shadow", "cistern", "starlight", "pursuit", "guardian" };
    static readonly string[][] Playlists =
    {
        new[] { "music_tomb", "music_meditation", "music_hidden_temple" },
        new[] { "music_desert", "music_caravan", "music_forgotten_tomb1" },
        new[] { "music_white_limestone", "music_tomb", "music_desert_creep" },
        new[] { "music_forgotten_tomb2", "music_hidden_temple", "music_settlement" },
        new[] { "music_meditation", "music_desert_loop", "music_white_limestone" },
        new[] { "music_settlement", "music_forgotten_tomb1", "music_tomb" },
    };


    readonly AudioSource[] parts = new AudioSource[5];
    AudioSource summit;
    float summitBlend;
    AudioSource gallery;
    float galleryBlend;
    readonly float[] trims = new float[5];
    int level = -1, lead, piece;
    bool classic, ready;
    double downbeat;
    float entry, blend, crossfade, checkAt, threat, boss, quiet = 1f;
    bool hunting, bossNear;

    // The original playlist spans nearly 25 LU. Trim the hotter recordings
    // before the mixer so a new piece doesn't force a volume adjustment.
    static float ClassicGain(string name) => name switch
    {
        "music_boss" => .20f, "music_hidden_temple" => .35f,
        "music_tomb" => .36f, "music_white_limestone" => .40f,
        "music_meditation" => .52f, "music_settlement" => .54f,
        "music_desert" => .73f, "music_danger" => .81f,
        "music_desert_loop" => .91f, "music_caravan" => 2.2f,
        "music_desert_creep" => 1.8f, _ => 1f
    };

    void Start()
    {
        SetVolume(Settings.Current.music);
        if (Sound.Muted) return;
        AscensionAudio.Prepare();
        for (int i = 0; i < parts.Length; i++)
        {
            var source = parts[i] = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.priority = 8;
            source.volume = source.spatialBlend = 0;
        }
    }

    void Assign(int index, string id, bool loop)
    {
        AudioSource src = parts[index];
        src.Stop();
        src.volume = 0f;
        src.loop = loop;
        src.clip = Resources.Load<AudioClip>("Music/" + id);
        trims[index] = classic ? ClassicGain(id) : 1f;
        if (src.clip) src.clip.LoadAudioData();
        else Debug.LogWarning("[Sound] Missing music cue " + id);
    }

    string Piece(int offset)
    {
        var list = Playlists[Mathf.Clamp(level - 1, 0, Playlists.Length - 1)];
        return list[(piece + offset) % list.Length];
    }

    void Prepare(int nextLevel)
    {
        if (summit) summit.Stop();
        summitBlend = 0;
        if (gallery) gallery.Stop();
        galleryBlend = 0;
        foreach (var src in parts)
        {
            src.Stop();
            src.volume = 0;
            src.clip = null;
        }
        level = nextLevel;
        classic = Settings.Current.classicMusic;
        ready = hunting = bossNear = false;
        lead = piece = 0;
        checkAt = threat = boss = blend = entry = 0;
        if (level == 0) Assign(0, classic ? "music_tomb" : "court", true);
        else if (classic)
        {
            Assign(0, Piece(0), false);
            Assign(1, Piece(1), false);
            Assign(Danger, "music_danger", true);
            Assign(Boss, "music_boss", true);
        }
        else for (int i = 0; i < Arrangements.Length; i++) Assign(i, Arrangements[i], true);
    }

    bool Begin()
    {
        foreach (var src in parts)
            if (src.clip && src.clip.loadState == AudioDataLoadState.Loading) return false;
        downbeat = AudioSettings.dspTime + .12;
        for (int i = 0; i < parts.Length; i++)
        {
            if (classic && i == 1) continue;   // Preloaded, waiting for the first transition.
            var src = parts[i];
            if (src.clip && src.clip.loadState == AudioDataLoadState.Loaded) src.PlayScheduled(downbeat);
        }
        return ready = true;
    }

    internal static float BlendSeconds(float length) => Mathf.Clamp(length * .5f, 0f, 5f);

    void ClassicMix(float gain, float dt)
    {
        var src = parts[lead];
        var other = parts[1 - lead];
        float length = src.clip ? Mathf.Min(240f, src.clip.length) : 0;
        float fade = BlendSeconds(length);
        if (blend >= 1 && other.clip && other.clip.loadState == AudioDataLoadState.Loaded &&
            (!src.isPlaying || src.time >= length - fade))
        {
            crossfade = src.isPlaying ? fade : .15f;
            other.Play();
            lead = 1 - lead;
            piece++;
            blend = 0;
        }
        if (blend < 1)
        {
            blend = Mathf.MoveTowards(blend, 1f, dt / Mathf.Max(.02f, crossfade));
            if (blend >= 1) Assign(1 - lead, Piece(1), false);
        }
        parts[lead].volume = trims[lead] * gain * Mathf.Sin(blend * Mathf.PI * .5f);
        parts[1 - lead].volume = trims[1 - lead] * gain * Mathf.Cos(blend * Mathf.PI * .5f);
    }

    void ChamberMix(float gain, double elapsed)
    {
        int cycles = (int)(elapsed / Cycle);
        int now = (cycles + level - 1) % 3;
        int next = (now + 1) % 3;
        float local = (float)(elapsed - cycles * Cycle);
        float change = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Cycle - 6, Cycle, local));
        for (int i = 0; i < 3; i++)
            parts[i].volume = gain * (i == now ? 1 - change : i == next ? change : 0);
    }

    void CheckThreat(GameController game)
    {
        if (Time.unscaledTime < checkAt) return;
        checkAt = Time.unscaledTime + .25f;
        hunting = bossNear = false;
        if (level == 0 || !game.Player || game.State.won) return;
        Vector3 position = game.Player.transform.position;
        foreach (Mummy enemy in Mummy.All)
        {
            if (!enemy || enemy.IsDead || !enemy.IsHunting ||
                (enemy.transform.position - position).sqrMagnitude > 400f) continue;
            if (enemy.IsBoss) bossNear = true;
            else hunting = true;
        }
    }

    // The hidden gallery belongs to the local listener. Keep the ordinary
    // score running underneath so leaving resumes the same musical phrase.
    float GalleryMix(GameController game, float dt, float gain, bool ascending)
    {
        var room = QuestTribute.Current;
        if (room && !gallery)
        {
            gallery = gameObject.AddComponent<AudioSource>();
            gallery.playOnAwake = false;
            gallery.priority = 8;
            gallery.volume = gallery.spatialBlend = 0;
            gallery.loop = true;
            gallery.clip = Resources.Load<AudioClip>("Music/quest_gallery");
            if (gallery.clip) gallery.clip.LoadAudioData();
        }
        bool inside = room && game.Player && !ascending && !game.State.won && !game.TitleOpen &&
            room.Contains(game.Player.transform.position) && gallery.clip &&
            gallery.clip.loadState == AudioDataLoadState.Loaded;
        if (inside && !gallery.isPlaying) gallery.Play();
        galleryBlend = Mathf.MoveTowards(galleryBlend, inside ? 1 : 0, dt * 1.65f);
        if (gallery)
        {
            // A short crossfade preserves the notes at the doorway. The
            // soundtrack loops in the chamber and restarts on a fresh visit.
            if (galleryBlend <= 0 && gallery.isPlaying) gallery.Stop();
            gallery.volume = gain * .62f * galleryBlend;
        }
        return gain * (1 - galleryBlend);
    }

    // Keep both score modes running silently underneath. Fade on the room
    // side of the threshold so no part of this cue plays on the stairs.
    float SummitMix(GameController game, float dt, float gain, bool ascending)
    {
        var hill = game.View?.summit;
        float depth = 0;
        if (hill && game.Player && !ascending && !game.State.won && !game.TitleOpen)
        {
            var at = game.Player.transform.position;
            if (hill.Contains(at))
            {
                var local = hill.Room.InverseTransformPoint(at);
                if (local.y >= -.25f && local.y < GoldenSummit.Peak)
                    depth = local.z + GoldenSummit.Radius;
            }
        }
        if (depth <= 0)
        {
            if (summit && summit.isPlaying) summit.Stop();
            summitBlend = 0;
            return gain;
        }
        if (!summit)
        {
            summit = gameObject.AddComponent<AudioSource>();
            summit.playOnAwake = false;
            summit.priority = 8;
            summit.volume = summit.spatialBlend = 0;
            summit.loop = true;
            summit.clip = Resources.Load<AudioClip>("Music/pyramid_summit_loop");
            if (summit.clip) summit.clip.LoadAudioData();
            else Debug.LogWarning("[Sound] Missing summit music");
        }
        if (!summit.clip || summit.clip.loadState != AudioDataLoadState.Loaded) return gain;
        if (!summit.isPlaying) summit.Play();
        summitBlend = Mathf.Min(Mathf.Clamp01(depth / 1.5f), summitBlend + dt * 1.65f);
        summit.volume = gain * .52f * summitBlend;
        return gain * (1 - summitBlend);
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || game.State == null || Sound.Muted) return;
        float dt = Mathf.Min(.12f, Time.unscaledDeltaTime);
        Sound.Tick(game, dt);
        Voice.Tick(game.TitleOpen || IntroFilm.Playing);
        bool ascending = AscensionAudio.Mix(game);
        // Load the gameplay stems while the opaque opening transition is
        // already preparing the cameras. They must stay silent until control
        // returns, even if this film interrupted a playing menu or classic cue.
        int desired = game.TitleOpen ? 0 : Mathf.Max(1, game.State.level);
        bool switchTrack = level != desired || classic != Settings.Current.classicMusic;
        if (IntroFilm.Playing)
        {
            if (switchTrack || ready) Prepare(desired);
            return;
        }
        if (switchTrack && entry <= 0) { Prepare(desired); switchTrack = false; }
        if (!ready && !Begin()) return;
        double elapsed = AudioSettings.dspTime - downbeat;
        if (elapsed < 0) return;

        CheckThreat(game);
        entry = Mathf.MoveTowards(entry, switchTrack ? 0 : 1, dt * (switchTrack ? 4f : 1.45f));
        float duck = Voice.Speaking || SettingsScreen.PreviewingVoice ? .48f : 1f;
        if (ascending) duck *= .34f;
        if (level > 0 && game.Paused && !Coop.Active) duck *= .68f;
        quiet = Mathf.MoveTowards(quiet, duck, dt * (duck < quiet ? 3.6f : .72f));
        float mix = Volume * entry * quiet;
        if (level == 0) { parts[0].volume = .73f * trims[0] * mix; return; }
        mix = SummitMix(game, dt, mix, ascending);
        mix = GalleryMix(game, dt, mix, ascending);

        // Classic's first song starts with the entry ramp, no outgoing track.
        if (classic && piece == 0) blend = 1;
        threat = Mathf.MoveTowards(threat, hunting ? 1 : 0, dt * (hunting ? .76f : .28f));
        boss = Mathf.MoveTowards(boss, bossNear ? 1 : 0, dt * (bossNear ? .85f : .32f));
        float calm = mix * .58f * (1 - Mathf.Max(threat, boss) * (classic ? 1f : .87f));
        if (classic) ClassicMix(calm, dt);
        else ChamberMix(calm, elapsed);
        parts[Danger].volume = trims[Danger] * mix * .65f * threat * (1 - boss);
        parts[Boss].volume = trims[Boss] * mix * .77f * boss;
    }

#if PYRAMID_QA
    internal AudioSource Summit => summit;
    internal AudioSource Gallery => gallery;
    internal AudioSource Part(int index) => parts[index];
    internal float Duck => quiet;
    internal int PieceIndex => piece;
#endif
}
