// Music.cs
// Plays low background music and blends in a tense track while a Mummy is
// hunting the player nearby. Odd-numbered levels use "Osiris Tomb", even
// levels the calmer desert piece; "danger" is the fight loop. All three are
// CC0 tracks from OpenGameArt (see ArtSource/LICENSES-music.md).
// The music volume is saved between sessions and can be changed in the menu.

using UnityEngine;

public class Music : MonoBehaviour
{
    public static float Volume = 0.6f;     // 0 to 1, set from the pause menu.

    const float CalmLevel = 0.35f;         // Calm music volume (before the player's setting).
    const float DangerLevel = 0.6f;
    const float FadeSpeed = 0.5f;          // Volume change per second when blending.

    AudioSource calm, danger;
    float threat;          // 0 when safe, 1 when a Mummy is hunting nearby.
    float nextCheck;
    int playingLevel = -1;

    void Start()
    {
        Volume = PlayerPrefs.GetFloat("musicVolume", 0.6f);
        calm = NewSource();
        danger = NewSource();
        danger.clip = Resources.Load<AudioClip>("Music/music_danger");
        danger.volume = 0f;
        if (danger.clip != null) danger.Play();
    }

    AudioSource NewSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        return source;
    }

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat("musicVolume", Volume);
    }

    void Update()
    {
        GameController game = GameController.Instance;
        if (game == null || game.State == null) return;

        // Change the calm track when the level changes.
        if (game.State.level != playingLevel)
        {
            playingLevel = game.State.level;
            AudioClip clip = Resources.Load<AudioClip>(playingLevel % 2 == 1 ? "Music/music_tomb" : "Music/music_desert");
            if (clip != null && clip != calm.clip) { calm.clip = clip; calm.Play(); }
        }

        // Twice a second, see whether any Mummy is hunting within 20 metres.
        if (Time.time > nextCheck)
        {
            nextCheck = Time.time + 0.5f;
            bool hunted = false;
            if (game.Player != null)
                foreach (Mummy mummy in FindObjectsByType<Mummy>())
                    if (mummy.IsHunting && Vector3.Distance(mummy.transform.position, game.Player.transform.position) < 20f) { hunted = true; break; }
            target = hunted ? 1f : 0f;
        }
        threat = Mathf.MoveTowards(threat, target, FadeSpeed * Time.deltaTime);

        float quiet = IntroFilm.Playing ? 0f : 1f;       // The film has its own score.
        calm.volume = Volume * CalmLevel * (1f - 0.7f * threat) * quiet;
        danger.volume = Volume * DangerLevel * threat * quiet;
    }

    float target;
}
