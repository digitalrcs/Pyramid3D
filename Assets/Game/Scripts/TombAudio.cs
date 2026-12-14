// A whole level can contain hundreds of lights. Only the two nearest audible
// fires get voices, with individual phase offsets and separate spatial origins.
using System.Collections.Generic;
using UnityEngine;

internal sealed class Hearth : MonoBehaviour
{
    internal static readonly List<Transform> All = new List<Transform>();
    void OnEnable() => All.Add(transform);
    void OnDisable() => All.Remove(transform);
}

internal sealed class TombAudio : MonoBehaviour
{
    readonly AudioSource[] beds = new AudioSource[5];
    readonly float[] targets = new float[5], levels = new float[5];
    readonly Transform[] fires = new Transform[2];
    readonly AudioLowPassFilter[] waterFilters = new AudioLowPassFilter[3];
    Transform listener;
    float nextSample, cut = 20000f;

    internal void StartListening(Transform owner)
    {
        listener = owner;
        nextSample = 0;
        if (beds[0]) return;
        for (int i = 0; i < beds.Length; i++)
        {
            string name = i switch { 0 => "dune", 1 => "vault", 2 => "reservoir", _ => "hearth" };
            AudioSource src = beds[i] = new GameObject(name).AddComponent<AudioSource>();
            src.transform.SetParent(transform);
            src.priority = 165;
            src.playOnAwake = false;
            src.volume = 0;
            src.clip = Sound.Clip(name);
            src.loop = true;
            if (i >= 3)
            {
                src.spatialBlend = 1f;
                src.dopplerLevel = 0;
                src.minDistance = 1.45f;
                src.maxDistance = 9f;
                src.rolloffMode = AudioRolloffMode.Linear;
            }
            else
            {
                waterFilters[i] = src.gameObject.AddComponent<AudioLowPassFilter>();
                waterFilters[i].cutoffFrequency = cut;
                waterFilters[i].enabled = false;
            }
            if (!src.clip) continue;
            if (i == 4) src.time = 5.72f;
            src.Play();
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
        Vector3 ear = game.Player.view.transform.position;
        Transform first = null, second = null;
        float near = 81, next = 81;
        foreach (Transform flame in Hearth.All)
        {
            if (!flame) continue;
            float d = (ear - flame.position).sqrMagnitude;
            if (d >= next) continue;
            if (d < near) { next = near; second = first; first = flame; near = d; }
            else { next = d; second = flame; }
        }
        // Preserve phase and left/right position when walking between bowls.
        if (first && first == fires[1] || second && second == fires[0])
            (first, second) = (second, first);
        PlaceFire(0, ear, first);
        PlaceFire(1, ear, second);
    }

    void PlaceFire(int index, Vector3 ear, Transform flame)
    {
        int i = index + 3;
        if (!flame || flame != fires[index] && levels[i] > .01f)
        {
            targets[i] = 0;
            return;
        }
        fires[index] = flame;
        Vector3 from = flame.position + Vector3.up * .2f;
        beds[i].transform.position = from;
        bool behindWall = Physics.Linecast(ear, from, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        targets[i] = behindWall ? .068f : .37f;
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
            levels[i] = Mathf.MoveTowards(levels[i], audible ? targets[i] : 0, dt * (i < 3 ? .38f : 1.8f));
            beds[i].volume = levels[i] * mix;
        }
    }

#if PYRAMID_QA
    internal AudioSource Bed(int i) => beds[i];
#endif
}
