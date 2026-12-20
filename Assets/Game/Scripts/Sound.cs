// Spatial one-shots share a bounded pool. Changing the effects level also
// affects sounds already in flight. Pitch never consumes the gameplay RNG.
using System.Collections.Generic;
using UnityEngine;

public static class Sound
{
    public static readonly bool Muted = RunOptions.Has("-noaudio");
    public static float Effects => Muted ? 0 : Settings.Current.effects;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly System.Random pitch = new System.Random();
    static readonly AudioSource[] sources = new AudioSource[20];
    static readonly float[] gains = new float[sources.Length];
    static readonly bool[] interfaceSound = new bool[sources.Length];
    static readonly string[] sand = { "sand0", "sand1", "sand2", "sand3" };
    static readonly string[] wade = { "wade0", "wade1", "wade2", "wade3" };
    static readonly string[] slab = { "slab0", "slab1", "slab2", "slab3" };
    static int next;
    static Transform holder;
    static TombAudio room;
    static float lastPage = -1;
    static Rect hovered;
    static int hoverFrame = -1, clickedFrame = -1;
    static float nextFocus = .35f;

    internal static AudioClip Clip(string name)
    {
        if (!clips.TryGetValue(name, out AudioClip clip))
        {
            clip = name is "toy_duck" or "toy_dog" or "toy_deflate"
                ? TrickAudio.Create(name)
                : Resources.Load<AudioClip>("Sounds/" + name);
            if (!clip) Debug.LogWarning("[Sound] Missing effect " + name);
            clips[name] = clip;
        }
        return clip;
    }

    // The creak lasts for a full draw. Releasing early must stop just
    // that sound, even if the effects pool has reused the original voice.
    internal static void EndBowDraw()
    {
        if (!clips.TryGetValue("bow_draw",out var draw) || !draw) return;
        foreach (var source in sources)
            if (source && source.clip == draw && source.isPlaying) source.Stop();
    }

    static float Trim(string name) => name switch
    {
        "bat_screech" => .19f,
        "fist_swing" => .31f,
        "sword_swing" or "axe_swing" => .51f,
        "shotgun_blast" => .58f,
        "cobra_hiss" or "priest_chant" => .29f,
        "wraith_wail" or "dial_click" or "charm" or "resolve" => .39f,
        "satchel" or "dynamite_fuse" or "axe_hit" => .45f,
        "death" or "parry" or "kill_confirm" or "impact" or "wraith_vanish" or "punch_hit" => .52f,
        "gates" or "counterweight" or "offering" or "renew" or "boss_roar" => .55f,
        "find" or "turn" or "exchange" or "dynamite_boom" or "pistol_shot" or "fireball" => .64f,
        _ => .8f
    };

    public static void Play(string name, float volume = 1f, float pitchVariation = .05f) =>
        PlayAt(name, Vector3.zero, volume, pitchVariation, false);

    public static void PlayAt(string name, Vector3 position, float volume = 1f, float pitchVariation = .05f, bool spatial = true)
    {
        if (Effects <= 0 || volume <= 0 || IntroFilm.Playing || string.IsNullOrEmpty(name)) return;
        bool ui = name is "seal" or "inlay" or "folio";
        var game = GameController.Instance;
        if (!ui && game && game.TitleOpen) return;
        name = name switch
        {
            "relic" or "find_important" => "find", "puzzle" => "turn", "find_coin" => "exchange",
            "gate_open" => "gates", "door_grind" => "counterweight", "mummy_wake" => "awaken",
            "mummy_groan1" => "breath1", "mummy_groan2" => "breath2", "mummy_groan3" => "breath3",
            "mummy_death" => "lastbreath", "pickup" => "satchel",
            "player_hurt" or "enemy_hit" => "impact", "shrine_activate" => "offering", "ankh_heal" => "renew",
            "combo_up" => "resolve", "find_small" => "charm", _ => name
        };
        AudioClip clip = Clip(name);
        if (!clip) return;
        int index = next;
        for (int i = 0; i < sources.Length; i++)
        {
            int k = (next + i) % sources.Length;
            if (!sources[k] || !sources[k].isPlaying) { index = k; break; }
        }
        next = (index + 1) % sources.Length;
        var src = sources[index];
        if (!src)
        {
            if (!holder) holder = new GameObject("Effects").transform;
            src = sources[index] = new GameObject("One shot " + index).AddComponent<AudioSource>();
            src.transform.SetParent(holder);
            src.playOnAwake = false;
            src.dopplerLevel = 0;
            src.minDistance = 1.8f;
            src.rolloffMode = AudioRolloffMode.Linear;
        }
        src.Stop();
        src.transform.position = position;
        src.clip = clip;
        src.priority = ui ? 45 : spatial ? 118 : 65;
        // A distant wall strike must still carry back to the shooter.
        // Sources are pooled, so restore the room range for other sounds.
        src.maxDistance = name.StartsWith("bullet_", System.StringComparison.Ordinal) ? 90f :
            name.StartsWith("arrow_", System.StringComparison.Ordinal) ? 48f : 26f;
        src.spatialBlend = spatial ? 1f : 0f;
        src.pitch = 1f + (float)(pitch.NextDouble() * 2 - 1) * Mathf.Min(.4f, Mathf.Abs(pitchVariation));
        interfaceSound[index] = ui;
        gains[index] = Mathf.Clamp01(volume * Trim(name));
        src.volume = gains[index] * Effects;
        src.Play();
    }

#if PYRAMID_QA
    internal static bool PlayingAt(string name, Vector3 point)
    {
        var src = sources[(next + sources.Length - 1) % sources.Length];
        return src && src.clip == Clip(name) && src.isPlaying && src.volume > 0 && src.spatialBlend == 1
            && (src.transform.position - point).sqrMagnitude < .0001f;
    }
#endif

    internal static void Button(Rect area, bool active, bool clicked)
    {
        if (Muted || !GUI.enabled) return;
        int frame = Time.frameCount;
        if (clicked && clickedFrame != frame)
        {
            clickedFrame = frame;
            nextFocus = Time.unscaledTime + .24f;
            Play("seal", .27f, .025f);
        }
        else if (active && Event.current.type == EventType.Repaint)
        {
            // A sliding panel can move every repaint. Quantise the target and
            // only sound the first visit, never the held state.
            if ((hovered.center - area.center).sqrMagnitude > 100 || frame > hoverFrame + 1)
            {
                if (Time.unscaledTime > nextFocus) Play("inlay", .115f, .044f);
                nextFocus = Time.unscaledTime + .105f;
            }
            hoverFrame = frame;
            hovered = area;
        }
    }

    internal static void Page()
    {
        if (Time.unscaledTime - lastPage < .15f) return;
        lastPage = Time.unscaledTime;
        Play("folio", .23f);
    }

    internal static void Step(int variant, bool running, Vector3 position)
    {
        var game = GameController.Instance;
        var water = game?.View?.shallows;
        bool wet = water && water.Step(position,running);
        if (Muted) return;
        if (wet)
        {
            Play(wade[variant%4],running ? .69f : .51f,.067f);
            Play(slab[variant%4],running ? .16f : .105f,.06f);
            return;
        }
        bool outside = TombAudio.InCamp(game, position);
        Play((outside ? sand : slab)[variant % 4], running ? .49f : .34f, .076f);
    }

    public static void StartAmbience(Transform listener)
    {
        if (Muted || !listener) return;
        if (!room) room = new GameObject("Acoustics").AddComponent<TombAudio>();
        room.StartListening(listener);
    }

    internal static void Tick(GameController game, float dt)
    {
        for (int i = 0; i < sources.Length; i++)
        {
            var src = sources[i];
            if (!src || !src.isPlaying) continue;
            if (IntroFilm.Playing || game.TitleOpen && !interfaceSound[i]) src.Stop();
            else src.volume = gains[i] * Effects;
        }
        if (room) room.Mix(game, dt);
    }
}
