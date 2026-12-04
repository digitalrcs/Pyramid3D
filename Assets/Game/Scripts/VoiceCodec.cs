// VoiceCodec.cs
// Version 2.14: packs co-op voice chat small enough to send 50 times a second.
//
// The voice is 16,000 samples a second (wideband, clearer than a telephone),
// cut into 20 ms frames of 320 samples. Each frame is packed with IMA ADPCM:
// four bits a sample, so a frame is 160 bytes plus a 3-byte header (64 kbit/s,
// a small share of any home connection). IMA ADPCM is a long-published, free
// method; this is our own code.
//
// Each frame's header holds the coder's starting state, so every frame can be
// unpacked on its own: one lost packet never spoils the ones after it.

using UnityEngine;

public static class VoiceCodec
{
    public const int Rate = 16000;              // Samples a second.
    public const int FrameSamples = 320;        // 20 ms.
    public const int FrameBytes = FrameSamples / 2 + 3;
    public const float FrameMs = 20f;

    static readonly int[] Steps =
    {
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
        50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
        337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066,
        2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899,
        15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
    };
    static readonly int[] IndexMove = { -1, -1, -1, -1, 2, 4, 6, 8 };

    // The coder's running state, carried from one frame to the next while talking.
    public struct State { public int predictor, index; }

    // Packs 320 samples (-1 to 1) into FrameBytes bytes at output[offset].
    public static void Encode(float[] pcm, byte[] output, int offset, ref State state)
    {
        output[offset] = (byte)(state.predictor & 0xFF);
        output[offset + 1] = (byte)((state.predictor >> 8) & 0xFF);
        output[offset + 2] = (byte)state.index;
        int predictor = state.predictor, index = state.index;
        for (int i = 0; i < FrameSamples; i++)
        {
            int sample = Mathf.Clamp(Mathf.RoundToInt(pcm[i] * 32767f), -32768, 32767);
            int diff = sample - predictor;
            int code = 0;
            if (diff < 0) { code = 8; diff = -diff; }
            int step = Steps[index];
            int delta = step >> 3;
            if (diff >= step) { code |= 4; diff -= step; delta += step; }
            step >>= 1;
            if (diff >= step) { code |= 2; diff -= step; delta += step; }
            step >>= 1;
            if (diff >= step) { code |= 1; delta += step; }
            predictor = Mathf.Clamp(predictor + ((code & 8) != 0 ? -delta : delta), -32768, 32767);
            index = Mathf.Clamp(index + IndexMove[code & 7], 0, 88);
            int at = offset + 3 + i / 2;
            if ((i & 1) == 0) output[at] = (byte)code;
            else output[at] |= (byte)(code << 4);
        }
        state.predictor = predictor;
        state.index = index;
    }

    // Unpacks one frame (FrameBytes bytes at input[offset]) into 320 samples.
    public static void Decode(byte[] input, int offset, float[] pcm)
    {
        int predictor = (short)(input[offset] | (input[offset + 1] << 8));
        int index = Mathf.Clamp(input[offset + 2], 0, 88);
        for (int i = 0; i < FrameSamples; i++)
        {
            int packed = input[offset + 3 + i / 2];
            int code = (i & 1) == 0 ? packed & 0x0F : packed >> 4;
            int step = Steps[index];
            int delta = step >> 3;
            if ((code & 4) != 0) delta += step;
            if ((code & 2) != 0) delta += step >> 1;
            if ((code & 1) != 0) delta += step >> 2;
            predictor = Mathf.Clamp(predictor + ((code & 8) != 0 ? -delta : delta), -32768, 32767);
            index = Mathf.Clamp(index + IndexMove[code & 7], 0, 88);
            pcm[i] = predictor / 32768f;
        }
    }
}
