using System.Threading.Tasks;
using UnityEngine;
using static System.Math;

// Both pairs live on the persistent game object. The upward sweep can ring
// across a floor rebuild, and the answer begins only when the landing is ready.
internal static class AscensionAudio
{
    static readonly AudioSource[] voices = new AudioSource[4];
    static readonly string[] names = { "Rising stone", "Sun barque", "Landing", "Threshold bells" };
    static Task<float[][]> render;
    static bool active;

    internal static void Prepare()
    {
        if (!Sound.Muted && render == null && !voices[0])
            render = Task.Run(AscensionScore.Render);
    }

    internal static void Depart() { Cancel(); Play(0); }
    internal static void Arrive() => Play(2);

    static void Play(int first)
    {
        if (Sound.Muted || !voices[first]) return;
        double start = AudioSettings.dspTime + .025;
        for (int i = first; i < first + 2; i++)
        {
            voices[i].volume = Gain(i);
            voices[i].PlayScheduled(start);
        }
        active = true;
    }

    internal static void Cancel()
    {
        if (!active) return;
        foreach (var source in voices) if (source) source.Stop();
        active = false;
    }

    static float Gain(int i) => i % 2 == 0 ? Sound.Effects : Music.Volume;

    // Only array synthesis runs on the worker. Upload once on the main thread
    // during warmup, never waiting for the result in a frame or at the gate.
    internal static bool Mix(GameController game)
    {
        if (render != null && render.IsCompleted)
        {
            var finished = render;
            render = null;
            if (finished.IsFaulted) Debug.LogException(finished.Exception);
            else for (int i = 0; i < voices.Length; i++)
            {
                var samples = finished.Result[i];
                var clip = AudioClip.Create(names[i], samples.Length / 2, 2, AscensionScore.Rate, false);
                clip.SetData(samples, 0);
                var source = voices[i] = game.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.priority = 12;
                source.clip = clip;
            }
        }
        if (!active) return false;
        if (game.TitleOpen || game.State.won || IntroFilm.Playing)
        {
            Cancel();
            return false;
        }
        active = false;
        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i] || !voices[i].isPlaying) continue;
            voices[i].volume = Gain(i);
            active = true;
        }
        return active && (Sound.Effects > 0 || Music.Volume > 0);
    }
}

// A two-beat pickup at the chamber score's 80 bpm. The harp climbs through
// D, E-flat, F-sharp and A, leaving the final high D for the answering bell.
internal static class AscensionScore
{
    internal const int Rate = 24000;
    const double Turn = 2 * PI;

    internal static float[][] Render()
    {
        var rise = new float[Rate * 9 / 4];
        var landing = new float[Rate * 2];
        int[] climb = { 50, 57, 62, 63, 66, 69, 74, 81 };
        for (int n = 0; n < climb.Length; n++)
            Strike(rise, .08 + .1875 * n, climb[n], .126 - .006 * n, 3.6);
        Strike(landing, 0, 50, .105, 2.45);
        Strike(landing, .026, 69, .084, 2.25);
        Strike(landing, .057, 74, .093, 1.95);
        Strike(landing, .105, 86, .037, 2.8);
        return new[] { Space(Wind(rise.Length, true)), Space(rise),
            Space(Wind(landing.Length, false)), Space(landing) };
    }

    static void Strike(float[] track, double at, int note, double gain, double decay)
    {
        double step = Turn * 440 * Pow(2, (note - 69) / 12.0) / Rate;
        int start = (int)(Rate * at);
        for (int i = start; i < track.Length; i++)
        {
            double t = (i - start) / (double)Rate;
            double phase = (i - start) * step;
            double body = Exp(-decay * t);
            double tone = Sin(phase) + .31 * Sin(phase * 1.003)
                + body * (.45 * Sin(phase * 2.006) + .22 * Sin(phase * 3.01) + .09 * Sin(phase * 5.23));
            track[i] += (float)(gain * (1 - Exp(-310 * t)) * body * tone);
        }
    }

    // Air moves from a low roar to a bright sweep over a resonating slab.
    // Filter noise from a private, deterministic sequence, independent of play.
    static float[] Wind(int length, bool rising)
    {
        var samples = new float[length];
        uint seed = rising ? 731u : 997u;
        double low = 0, high = 0, phase = 0;
        for (int i = 0; i < length; i++)
        {
            double t = i / (double)Rate;
            double lift = rising ? Min(1, t / 1.59) : Exp(-4 * t);
            double breath = rising ? (.12 + lift * lift) * Exp(-6 * Max(0, t - 1.59)) : lift;
            seed = unchecked(seed * 1664525u + 1013904223u);
            double noise = (seed >> 16) / 32768.0 - 1;
            high += (.09 + .42 * lift * lift) * (noise - high);
            low += .022 * (high - low);
            double strike = Exp(-5 * t);
            phase += Turn * (73.42 + 73.42 * Exp(-26 * t)) / Rate;
            double stone = ((rising ? .225 : .15) * strike + .05 * breath)
                * (Sin(phase) + .55 * Sin(phase * 2.014) + .45 * low);
            double air = .106 * (high - low) + .026 * Sin(Turn * 587.33 * t) * (1 + .55 * Sin(31 * t));
            samples[i] = (float)((stone + breath * air) * (1 - Exp(-100 * t)));
        }
        return samples;
    }

    static float[] Space(float[] mono)
    {
        // Diffuse, staggered reflections from the two walls of the stair.
        var stereo = new float[2 * mono.Length];
        const int left = Rate * 61 / 1000, right = Rate * 83 / 1000;
        for (int i = 0; i < mono.Length; i++)
        {
            int k = 2 * i;
            float fade = Min(1, (mono.Length - 1 - i) / (.32f * Rate));
            stereo[k] = fade * (mono[i] + (i >= left ? .31f * stereo[k - 2 * left + 1] : 0));
            stereo[k + 1] = fade * (mono[i] + (i >= right ? .34f * stereo[k - 2 * right] : 0));
        }
        return stereo;
    }
}
