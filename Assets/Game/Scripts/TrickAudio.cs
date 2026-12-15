using UnityEngine;
using static System.Math;

// Short mono one-shots. Sound.Clip caches the result; Sound.PlayAt handles
// position, range, effects volume and pitch variation like any other effect.
internal static class TrickAudio
{
    const int SamplesPerMs = 24;
    const int Rate = 1000 * SamplesPerMs;
    const double RadiansPerHz = 2 * PI / Rate;

    internal static AudioClip Create(string name)
    {
        int length = name switch { "toy_duck" => 470, "toy_dog" => 365, _ => 545 };
        var pcm = new float[SamplesPerMs * length];
        uint seed = 27;

        // Integrate the pitch continuously. Rounded attacks and releases leave
        // both ends at zero, including the quiet gap between the two quacks.
        void Note(int startMs, int durationMs, double gain, double pitch = 1)
        {
            int count = durationMs * SamplesPerMs;
            double phase = 0, air = 0;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / (count - 1);
                double envelope = Ease(t * 16) * Ease((1-t) * 3.5);
                // A little filtered air noise from a local, repeatable sequence.
                seed = unchecked(seed * 1664525u + 1013904223u);
                air += .18 * ((seed >> 16) / 32768.0 - 1 - air);
                double sample;
                if (name == "toy_duck")
                {
                    // A reed opening quickly and slackening as the squeeze ends.
                    double hz = 380 + 330*(1-Exp(-17*t)) - 238*t - 78*t*t + 13*Sin(22*t);
                    phase += RadiansPerHz * pitch * hz;
                    double p = phase + .23*air;
                    sample = (1-.22*t) * (.55*Sin(p) + .44*Sin(2*p+.54*Sin(p)) + .14*Sin(3*p) + .12*air);
                }
                else if (name == "toy_dog")
                {
                    // A short bulb horn with a springy, slightly detuned overtone.
                    phase += RadiansPerHz * (158 + Exp(-3.7*t)*(186 + 109*Sin(24*t)));
                    sample = Exp(-2.1*t) * (.76*Sin(phase) + .29*Sin(2*phase) + .15*Sin(3.07*phase));
                }
                else
                {
                    // The squeal and its flutter both slow as the toy deflates.
                    double flutter = Sin(78*t - 24*t*t);
                    phase += RadiansPerHz * (110 + 815*(1-t)*(1-t) + 38*flutter + 64*air);
                    sample = (1+.18*flutter) * (.74*Sin(phase) + .2*Sin(2*phase) + .27*air);
                }
                pcm[startMs * SamplesPerMs + i] = (float)(gain * envelope * sample);
            }
        }

        if (name == "toy_duck")
        {
            Note(0, 174, .50, 1.04);
            Note(229, length - 229, .45, .89);
        }
        else Note(0, length, name == "toy_dog" ? .60 : .32);

        var clip = AudioClip.Create(name, pcm.Length, 1, Rate, false);
        clip.SetData(pcm, 0);
        return clip;
    }

    static double Ease(double t) => t >= 1 ? 1 : t*t*(3 - 2*t);
}
