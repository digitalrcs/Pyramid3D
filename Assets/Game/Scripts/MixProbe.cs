#if PYRAMID_QA
// Added only to the test player's own listener. No desktop or microphone
// capture. The mixer thread copies into a bounded buffer without doing I/O.
using System;
using System.IO;
using UnityEngine;

internal sealed class MixProbe : MonoBehaviour
{
    float[] samples;
    volatile int used;
    volatile bool recording;
    int rate, channels;

    internal void Begin()
    {
        rate = AudioSettings.outputSampleRate;
        samples = new float[rate * 2 * 64];
        recording = true;
    }

    void OnAudioFilterRead(float[] data, int width)
    {
        if (!recording || used + data.Length > samples.Length) return;
        channels = width;
        Array.Copy(data, 0, samples, used, data.Length);
        used += data.Length;
    }

    internal float Save()
    {
        recording = false;
        int count = used;
        if (channels < 1 || count < rate * channels) throw new InvalidOperationException("No game audio reached the listener.");
        using var file = File.Open(Path.Combine(RunOptions.DataRoot, "mix.wav"), FileMode.CreateNew);
        using var writer = new BinaryWriter(file);
        writer.Write(0x46464952);
        writer.Write(36 + count * 4);
        writer.Write(0x45564157);
        writer.Write(0x20746d66);
        writer.Write(16);
        writer.Write((short)3);
        writer.Write((short)channels);
        writer.Write(rate);
        writer.Write(rate * 4 * channels);
        writer.Write((short)(4 * channels));
        writer.Write((short)32);
        writer.Write(0x61746164);
        writer.Write(count * 4);
        var bytes = new byte[count * 4];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        writer.Write(bytes);
        float peak = 0;
        for (int i = 0; i < count; i++) peak = Math.Max(peak, Math.Abs(samples[i]));
        Debug.Log($"[Mix] {rate}Hz, {channels} channels, {(float)count / channels / rate:F2}s, peak {peak:F4}");
        return peak;
    }
}
#endif
