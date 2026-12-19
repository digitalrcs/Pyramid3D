// Voice.cs
// Spoken lines for the pyramid's characters: the sacred ibis, the stone
// serpent, Anubis, the voice of the gate and Ra at the shrines. The audio is
// made by ArtSource/build_voices.py (Resources/Voices/<id>.ogg) and the
// subtitles come from Resources/Voices/lines.json.
//
// Speak("ibis_need") plays a line once at a time (a new line replaces the old
// one) and shows the subtitle at the bottom of the screen while it plays.
// VoiceTrigger speaks a line the first time the explorer comes near.

using System.Collections.Generic;
using UnityEngine;

public static class Voice
{
    [System.Serializable] class LineData { public string id, speaker, text; }
    [System.Serializable] class LineList { public LineData[] lines; }

    static Dictionary<string, LineData> lines;
    static AudioSource source, previous;
    static float release;
    static string currentLine;
    internal static bool CobraSpeaking => currentLine is "serpent_greet" or "serpent_need" or "serpent_thanks";
    internal static void EndAnubis()
    {
        if (currentLine is not ("anubis_wake" or "anubis_fall")) return;
        // A defeat or a change of floor retires the subtitle immediately.
        // Let the source finish with the normal short dialogue fade.
        if (source && source.isPlaying)
        {
            if (previous && previous.isPlaying) previous.Stop();
            (previous, source) = (source, previous);
            release = .14f;
        }
        SubtitleUntil = 0;
        currentLine = Speaker = Subtitle = null;
    }
    internal static void EndHaunt()
    {
        if (currentLine == "daughter_haunt") Clear();
    }
    static readonly HashSet<string> spoken = new HashSet<string>();
    public static string Speaker, Subtitle;
    public static float SubtitleUntil;
    public static bool Speaking => source && source.isPlaying && source.volume > 0f;

    internal static void Tick(bool silence)
    {
        if (silence) Clear();
        else
        {
            if (source) source.volume = Settings.Current.voice;
            if (previous && previous.isPlaying)
            {
                release = Mathf.Max(0, release-Time.unscaledDeltaTime);
                previous.volume = Settings.Current.voice * release / .14f;
                if (release <= 0) previous.Stop();
            }
        }
    }

    static void Clear()
    {
        if (source && source.isPlaying) source.Stop();
        if (previous && previous.isPlaying) previous.Stop();
        SubtitleUntil = 0f;
        currentLine = Speaker = Subtitle = null;
    }

    static void Load()
    {
        if (lines != null) return;
        lines = new Dictionary<string, LineData>();
        TextAsset file = Resources.Load<TextAsset>("Voices/lines");
        if (file == null) return;
        foreach (LineData line in JsonUtility.FromJson<LineList>(file.text).lines) lines[line.id] = line;
    }

    // Plays a line. "once": only the first time this expedition (for greetings).
    public static void Speak(string id, bool once = false)
    {
        Load();
        if (!lines.TryGetValue(id, out LineData line)) return;
        if (once && !spoken.Add(id)) return;
        if (currentLine == id && source && source.isPlaying) return;
        AudioClip clip = Resources.Load<AudioClip>("Voices/" + id);
        // A new answer can replace a greeting. Fade the earlier voice
        // over its final syllable instead of cutting it off on a sample.
        if (source && source.isPlaying)
        {
            (previous, source) = (source, previous);
            release = .14f;
        }
        if (source == null)
        {
            source = new GameObject("Voice").AddComponent<AudioSource>();
            Object.DontDestroyOnLoad(source.gameObject);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
        }
        source.Stop();
        float length = 3f + line.text.Length * 0.05f;
        if (clip != null)
        {
            source.clip = clip;
            source.volume = Settings.Current.voice;
            if (!Sound.Muted) source.Play();
            length = clip.length + 0.6f;
        }
        currentLine = id;
        Speaker = line.speaker;
        Subtitle = line.text;
        SubtitleUntil = Time.unscaledTime + length;
        GameController.Instance?.Say("<color=#9FD8FF>" + line.speaker + ":</color> " + line.text,logOnly:true);
    }

    // Which lines a puzzle prop speaks: "<kind>_need" when the explorer lacks something,
    // "<kind>_thanks" when it is solved, "<kind>_greet" when first approached.
    public static void ForHotspot(string kind, string moment) => Speak(kind + "_" + moment);

    public static void NewExpedition() { Clear(); spoken.Clear(); }
}

public class VoiceTrigger : MonoBehaviour
{
    public string line;
    public float radius = 6f;

    void Update()
    {
        GameController game = GameController.Instance;
        if (game == null || game.Player == null || game.Paused) return;
        if (Vector3.Distance(game.Player.transform.position, transform.position) > radius) return;
        Voice.Speak(line, true);
        Destroy(this);
    }
}
