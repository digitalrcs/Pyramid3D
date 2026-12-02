// Sound.cs
// Plays the sound effects in Assets/Resources/Sounds (made by
// ArtSource/build_sounds.py). Sounds with a position are 3D, so a Mummy's
// groan comes from where the Mummy is; sounds without one play at full
// volume in both ears.

using System.Collections.Generic;
using UnityEngine;

public static class Sound
{
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static AudioSource ambience;

    static AudioClip Clip(string name)
    {
        if (!clips.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>("Sounds/" + name);
            clips[name] = clip;
        }
        return clip;
    }

    // A sound heard everywhere (pickups, the player's own actions).
    public static void Play(string name, float volume = 1f, float pitchVariation = 0.05f)
    {
        PlayAt(name, Vector3.zero, volume, pitchVariation, false);
    }

    // A sound coming from a place in the world.
    public static void PlayAt(string name, Vector3 position, float volume = 1f, float pitchVariation = 0.05f, bool spatial = true)
    {
        AudioClip clip = Clip(name);
        if (clip == null) return;
        GameObject holder = new GameObject("Sound " + name);
        holder.transform.position = position;
        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume * Settings.Current.effects;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.spatialBlend = spatial ? 1f : 0f;
        source.minDistance = 2f;
        source.maxDistance = 30f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.Play();
        Object.Destroy(holder, clip.length / source.pitch + 0.1f);
    }

    // The looping tomb ambience, attached to the player.
    public static void StartAmbience(Transform listener)
    {
        if (ambience != null) return;
        AudioClip clip = Clip("ambience");
        if (clip == null) return;
        ambience = listener.gameObject.AddComponent<AudioSource>();
        ambience.clip = clip;
        ambience.loop = true;
        ambience.volume = 0.3f;   // Kept low under the music.
        ambience.spatialBlend = 0f;
        ambience.Play();
    }
}
