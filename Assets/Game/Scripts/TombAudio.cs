using UnityEngine;

// Environmental sound is independent of the number and position of flames.
// Weapon launch and impact sounds use the effects mixer.
internal sealed class TombAudio : MonoBehaviour
{
    static readonly string[] Cues = { "dune", "vault", "reservoir" };
    readonly AudioSource[] beds = new AudioSource[Cues.Length];
    readonly float[] targets = new float[Cues.Length], levels = new float[Cues.Length];
    readonly AudioLowPassFilter[] waterFilters = new AudioLowPassFilter[Cues.Length];
    Transform listener;
    float nextSample, cut = 20000f;

    internal void StartListening(Transform owner)
    {
        listener = owner;
        nextSample = 0;
        if (beds[0]) return;
        for (int i = 0; i < beds.Length; i++)
        {
            string name = Cues[i];
            AudioSource src = beds[i] = new GameObject(name).AddComponent<AudioSource>();
            src.transform.SetParent(transform);
            src.priority = 165;
            src.playOnAwake = false;
            src.volume = 0;
            src.clip = Sound.Clip(name);
            src.loop = true;
            waterFilters[i] = src.gameObject.AddComponent<AudioLowPassFilter>();
            waterFilters[i].cutoffFrequency = cut;
            waterFilters[i].enabled = false;
            if (src.clip) src.Play();
        }
    }

    internal static bool InCamp(GameController game, Vector3 point)
    {
        var room = game.CurrentRoom;
        return room != null && room.lit && GameController.InsideRoom(room, point);
    }

    void Listen(GameController game)
    {
        Vector3 p = listener.position;
        bool open = InCamp(game, p);
        float wet = Underworld.WaterSound(p);
        targets[0] = open ? .26f : 0;
        targets[1] = open ? .04f : .24f - .13f * wet;
        targets[2] = wet * .41f;
    }

    internal void Mix(GameController game, float dt)
    {
        bool audible = listener && game.Player && !game.TitleOpen && !IntroFilm.Playing;
        if (audible && Time.unscaledTime >= nextSample)
        {
            nextSample = Time.unscaledTime + .18f;
            Listen(game);
        }
        float targetCut = audible && game.Player.HeadUnderwater ? 720f : 20000f;
        if (cut != targetCut)
        {
            cut = Mathf.MoveTowards(cut, targetCut, dt * 38000);
            foreach (var filter in waterFilters)
            {
                filter.enabled = cut < 20000f;
                filter.cutoffFrequency = cut;
            }
        }
        float mix = audible ? Settings.Current.ambience * (Voice.Speaking ? .66f : 1f) : 0f;
        for (int i = 0; i < beds.Length; i++)
        {
            levels[i] = Mathf.MoveTowards(levels[i], audible ? targets[i] : 0, dt * .38f);
            beds[i].volume = levels[i] * mix;
        }
    }

#if PYRAMID_QA
    internal int BedCount => beds.Length;
    internal AudioSource Bed(int i) => beds[i];
#endif
}
