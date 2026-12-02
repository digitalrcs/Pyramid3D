// Music.cs
// Background music that changes with the level and over time.
//
// Each level has its own playlist of three calm pieces. One plays, and when
// it ends (or after about four minutes) it fades into the next, so the music
// keeps changing as you explore. A tense fight loop blends in while an enemy
// is hunting the player nearby, and Anubis has his own battle theme. All
// tracks are CC0 from OpenGameArt (see ArtSource/LICENSES-music.md).
// The music volume is saved between sessions and can be changed in Settings.

using UnityEngine;

public class Music : MonoBehaviour
{
    public static float Volume = 0.6f;     // 0 to 1, set from the settings.

    const float CalmLevel = 0.35f;         // Calm music volume (before the player's setting).
    const float DangerLevel = 0.55f;
    const float BossLevel = 0.7f;
    const float FadeSpeed = 0.5f;          // Volume change per second when blending.
    const float CrossfadeSeconds = 5f;
    const float LongestPiece = 240f;       // Move on after this long even if a piece loops.

    // The calm playlist for each level (Level 1 is index 0).
    static readonly string[][] Playlists =
    {
        new[] { "music_tomb", "music_meditation", "music_hidden_temple" },
        new[] { "music_desert", "music_caravan", "music_forgotten_tomb1" },
        new[] { "music_white_limestone", "music_tomb", "music_desert_creep" },
        new[] { "music_forgotten_tomb2", "music_hidden_temple", "music_settlement" },
        new[] { "music_meditation", "music_desert_loop", "music_white_limestone" },
        new[] { "music_settlement", "music_forgotten_tomb1", "music_tomb" },
    };

    AudioSource calmA, calmB, danger, boss;
    AudioSource current;                   // The calm source playing now (the other fades out).
    float threat, bossThreat, target, bossTarget;
    float nextCheck, pieceStarted;
    int playingLevel = -1, pieceIndex;

    void Start()
    {
        Volume = PlayerPrefs.GetFloat("musicVolume", 0.6f);
        calmA = NewSource(false);
        calmB = NewSource(false);
        danger = NewSource(true);
        boss = NewSource(true);
        danger.clip = Resources.Load<AudioClip>("Music/music_danger");
        boss.clip = Resources.Load<AudioClip>("Music/music_boss");
        danger.volume = boss.volume = 0f;
        if (danger.clip != null) danger.Play();
        if (boss.clip != null) boss.Play();
        current = calmA;
    }

    AudioSource NewSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.loop = loop;
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.volume = 0f;
        return source;
    }

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat("musicVolume", Volume);
    }

    // Starts the next piece of this level's playlist on the idle source; the old one fades out.
    void NextPiece()
    {
        string[] list = Playlists[Mathf.Clamp(playingLevel - 1, 0, Playlists.Length - 1)];
        AudioClip clip = Resources.Load<AudioClip>("Music/" + list[pieceIndex % list.Length]);
        pieceIndex++;
        if (clip == null) return;
        current = current == calmA ? calmB : calmA;
        current.clip = clip;
        current.volume = 0f;
        current.Play();
        pieceStarted = Time.time;
    }

    void Update()
    {
        GameController game = GameController.Instance;
        if (game == null || game.State == null) return;

        // A new level starts its own playlist.
        if (game.State.level != playingLevel)
        {
            playingLevel = game.State.level;
            pieceIndex = 0;
            NextPiece();
        }
        // Move on when the piece ends, or after a few minutes.
        if (current.clip != null && (!current.isPlaying || Time.time - pieceStarted > Mathf.Min(LongestPiece, current.clip.length * 2f) - CrossfadeSeconds))
            NextPiece();

        // Twice a second, see whether an enemy is hunting within 20 metres (and whether it is Anubis).
        if (Time.time > nextCheck)
        {
            nextCheck = Time.time + 0.5f;
            target = bossTarget = 0f;
            if (game.Player != null)
                foreach (Mummy enemy in Mummy.All)
                {
                    if (!enemy.IsHunting || Vector3.Distance(enemy.transform.position, game.Player.transform.position) > 20f) continue;
                    if (enemy.IsBoss) bossTarget = 1f; else target = 1f;
                }
        }
        threat = Mathf.MoveTowards(threat, Mathf.Max(target, bossTarget * 0.3f), FadeSpeed * Time.deltaTime);
        bossThreat = Mathf.MoveTowards(bossThreat, bossTarget, FadeSpeed * Time.deltaTime);

        float quiet = IntroFilm.Playing ? 0f : 1f;       // The film has its own score.
        float calmVolume = Volume * CalmLevel * (1f - 0.7f * Mathf.Max(threat, bossThreat)) * quiet;
        AudioSource other = current == calmA ? calmB : calmA;
        current.volume = Mathf.MoveTowards(current.volume, calmVolume, Time.deltaTime / CrossfadeSeconds * Mathf.Max(0.05f, Volume));
        if (current.volume > calmVolume) current.volume = calmVolume;
        other.volume = Mathf.MoveTowards(other.volume, 0f, Time.deltaTime / CrossfadeSeconds * Mathf.Max(0.05f, Volume));
        if (other.volume <= 0f && other.isPlaying) other.Stop();
        danger.volume = Volume * DangerLevel * threat * (1f - bossThreat) * quiet;
        boss.volume = Volume * BossLevel * bossThreat * quiet;
    }
}
