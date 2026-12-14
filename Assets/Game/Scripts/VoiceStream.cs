// VoiceStream.cs
// Version 2.14: plays one voice smoothly although its packets arrive unevenly.
//
// VoiceStream is a "jitter buffer". Voice frames (20 ms each) cross the
// network at uneven times, sometimes out of order, and now and then not at all.
// The stream keeps a few frames in hand before it starts to play, puts late
// arrivals back in order, and covers a missing frame by fading out the last
// good one, so a lost packet is a soft blip instead of a click or a gap.
//
// It measures how uneven the arrivals are and keeps just enough in hand:
// about 50 ms on a steady home network, up to 240 ms on a bumpy internet link.
// If too much piles up (after a pause on one PC) it plays slightly faster
// (2 to 3.5 per cent, too little to hear) until it has caught up.
//
// VoicePlayer plays a stream through Unity's audio, turning the voice's
// 16,000 samples a second into the sound card's rate (usually 48,000) with
// smooth (Hermite) interpolation.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

public class VoiceStream
{
    public const int StartFlag = 1, EndFlag = 2;
    static readonly Stopwatch clock = Stopwatch.StartNew();
    public static double NowMs => clock.Elapsed.TotalMilliseconds;     // Safe on any thread.

    readonly object gate = new object();
    readonly SortedDictionary<int, float[]> frames = new SortedDictionary<int, float[]>();
    readonly bool live;            // A partner's voice (false: the microphone test's recording).
    int highest = -1;              // Highest frame number seen (counting past 65535).
    int next;                      // The frame to play next.
    bool playing;
    int endAt = -1;                // Last frame of the current spell of talking.
    int missing;                   // Frames in a row that were covered over.
    readonly float[] lastGood = new float[VoiceCodec.FrameSamples];
    readonly float[] cover = new float[VoiceCodec.FrameSamples];
    float coverGain;
    double jitter;                 // How uneven the arrivals are, in ms (smoothed).
    int lastSeq = -1;
    double lastArrival;

    public float TargetFrames = 3f;          // Frames kept in hand before playing.
    public int Received, Lost, Late, Covered, Rebuffers;
    public volatile float Level;             // Loudness (peak) of the frame now playing.
    double lastVoice = -10000;               // When a frame with real speech last played.

    public VoiceStream(bool live) { this.live = live; }

    public bool Speaking => NowMs - lastVoice < 300;
    public double JitterMs => jitter;

    public int Buffered { get { lock (gate) return frames.Count; } }

    public void Clear()
    {
        lock (gate) { frames.Clear(); playing = false; endAt = -1; missing = 0; highest = -1; next = 0; lastSeq = -1; }
    }

    // Frame numbers are sent as 0 to 65535; this counts on past the wrap.
    int Extend(int seq16)
    {
        if (highest < 0) return seq16;
        int step = (short)(seq16 - (highest & 0xFFFF));
        return highest + step;
    }

    // A frame has arrived (any thread).
    public void Push(int seq16, int flags, float[] pcm)
    {
        lock (gate)
        {
            int seq = Extend(seq16);
            if (seq < next && (playing || frames.Count > 0)) { Late++; return; }
            if (seq > highest) highest = seq;
            double now = NowMs;
            // Unevenness: compare the gap between arrivals with the gap they were sent at.
            if (lastSeq >= 0 && seq > lastSeq && seq - lastSeq < 10)
            {
                double surprise = Math.Abs((now - lastArrival) - (seq - lastSeq) * VoiceCodec.FrameMs);
                jitter += (surprise - jitter) / 16.0;
            }
            if (seq > lastSeq) { lastSeq = seq; lastArrival = now; }
            if (live) TargetFrames = Mathf.Clamp((float)((jitter * 2.5 + 30.0) / VoiceCodec.FrameMs), 2f, 12f);
            frames[seq] = pcm;
            Received++;
            if ((flags & EndFlag) != 0) endAt = seq;
            // Far too much in hand (the other PC stalled, then sent everything at once): drop the oldest.
            if (live)
                while (frames.Count > TargetFrames + 15) { int oldest = First(); frames.Remove(oldest); next = oldest + 1; Lost++; }
        }
    }

    int First() { foreach (int key in frames.Keys) return key; return -1; }
    int Last() { int last = -1; foreach (int key in frames.Keys) last = key; return last; }

    // The next 20 ms to play, or null for silence (audio thread).
    float[] NextFrame()
    {
        lock (gate)
        {
            averageInHand = Mathf.Lerp(averageInHand, frames.Count, 0.02f);
            if (!playing)
            {
                if (frames.Count == 0) return null;
                bool wholeTalkHere = endAt >= 0 && endAt >= Last() && endAt >= First();
                if (frames.Count < TargetFrames && !wholeTalkHere) return null;
                playing = true;
                next = First();
                missing = 0;
            }
            if (frames.TryGetValue(next, out float[] frame))
            {
                frames.Remove(next);
                if (next == endAt) playing = false;
                next++;
                missing = 0;
                Array.Copy(frame, lastGood, frame.Length);
                coverGain = 1f;
                return frame;
            }
            // The frame is missing. Talking has ended: stop quietly.
            if (endAt >= 0 && endAt == next - 1 && frames.Count == 0) { playing = false; return null; }
            missing++;
            if (frames.Count > 0)
            {
                // Later frames are here, so this one was lost: cover it and move on.
                next++;
                Lost++;
                return Cover();
            }
            // Nothing in hand: the network is running late. Cover briefly, then wait
            // and keep a little more in hand from now on.
            if (missing <= 2) return Cover();
            playing = false;
            Rebuffers++;
            if (live) TargetFrames = Mathf.Min(12f, TargetFrames + 1f);
            return null;
        }
    }

    // The last good frame again, fading away (a lost frame is a soft blip, not a click).
    float[] Cover()
    {
        Covered++;
        float from = coverGain, to = coverGain * 0.5f;
        for (int i = 0; i < cover.Length; i++) cover[i] = lastGood[i] * Mathf.Lerp(from, to, i / (float)cover.Length);
        coverGain = to;
        return cover;
    }

    // ----- Reading samples (audio thread) -----

    float[] current;
    int currentAt = VoiceCodec.FrameSamples;
    float fade;

    public float NextSample()
    {
        if (currentAt >= VoiceCodec.FrameSamples)
        {
            current = NextFrame();
            currentAt = 0;
            float peak = 0f;
            if (current != null) foreach (float s in current) peak = Mathf.Max(peak, Mathf.Abs(s));
            Level = peak;
            if (peak > 0.03f) lastVoice = NowMs;
        }
        float value = current != null ? current[currentAt] : 0f;
        currentAt++;
        fade = Mathf.MoveTowards(fade, current != null ? 1f : 0f, 1f / 48f);   // 3 ms in and out: no clicks.
        return value * fade;
    }

    // How much faster to play to catch up when too much is in hand (1 = normal speed).
    // It follows the average amount in hand over about a second, so the ordinary
    // coming and going of packets never changes the speed.
    float averageInHand;
    public double CatchUp
    {
        get
        {
            if (!live) return 1.0;
            if (averageInHand > TargetFrames + 6f) return 1.035;
            if (averageInHand > TargetFrames + 2.5f) return 1.02;
            return 1.0;
        }
    }
}

// Plays a VoiceStream through Unity's audio, on its own 2D audio source.
public class VoicePlayer : MonoBehaviour
{
    [System.NonSerialized] public VoiceStream Stream;
    public volatile float Volume = 1f;
    int outputRate;
    double position;
    float x0, x1, x2, x3;

    public static VoicePlayer Create(string name, Transform parent, VoiceStream stream)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        AudioSource source = holder.AddComponent<AudioSource>();
        VoicePlayer player = holder.AddComponent<VoicePlayer>();
        player.Stream = stream;
        player.outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        // A silent looping clip keeps the source running; OnAudioFilterRead writes the voice over it.
        source.clip = AudioClip.Create(name + " carrier", player.outputRate, 1, player.outputRate, false);
        source.loop = true;
        source.spatialBlend = 0f;              // Heard like a radio, the same wherever the partner stands.
        source.priority = 0;                   // Never dropped when many sounds play.
        source.ignoreListenerPause = true;
        source.bypassReverbZones = true;
        source.Play();
        return player;
    }

    static float Hermite(float a, float b, float c, float d, float t)
    {
        float c1 = 0.5f * (c - a);
        float c2 = a - 2.5f * b + 2f * c - 0.5f * d;
        float c3 = 0.5f * (d - a) + 1.5f * (b - c);
        return ((c3 * t + c2) * t + c1) * t + b;
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        if (Stream == null) { Array.Clear(data, 0, data.Length); return; }
        double step = (double)VoiceCodec.Rate / outputRate * Stream.CatchUp;
        float volume = Volume;
        for (int i = 0; i < data.Length; i += channels)
        {
            while (position >= 1.0)
            {
                x0 = x1; x1 = x2; x2 = x3;
                x3 = Stream.NextSample();
                position -= 1.0;
            }
            float value = Hermite(x0, x1, x2, x3, (float)position) * volume;
            for (int c = 0; c < channels; c++) data[i + c] = value;
            position += step;
        }
    }
}
