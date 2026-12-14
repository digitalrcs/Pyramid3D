// Small monochrome UI symbols drawn at a fixed resolution once. The same atlas
// works at every render scale, including a low-resolution upscaled camera.
using UnityEngine;

internal static class ExpeditionMarks
{
    public enum Mark { Scarab, Ankh, Coin, Potion, Pack, Gem, GemOutline, Dot, Ring, Count }
    const int Side = 64;
    static Texture2D atlas, fade;

    static float Segment(Vector2 p, float x, float y, float u, float v)
    {
        var q = new Vector2(p.x - x, p.y - y);
        var d = new Vector2(u - x, v - y);
        return (q - d * Mathf.Clamp01(Vector2.Dot(q, d) / d.sqrMagnitude)).magnitude;
    }

    static bool Inside(Mark mark, float x, float y)
    {
        var p = new Vector2(x, y);
        float r = p.magnitude;
        switch (mark)
        {
            case Mark.Scarab:
                // A sun disk above a scarab with separated wings and three pairs of legs.
                if (x * x + (y + 0.73f) * (y + 0.73f) < 0.043f) return true;
                if (x < 0.37f && (y + 0.12f) * (y + 0.12f) + x * x < 0.13f && y < -0.14f) return true;
                if (x > 0.05f && y > -0.05f && x * x * 3.6f + (y - 0.22f) * (y - 0.22f) * 2.9f < 0.8f) return true;
                return Segment(p, 0.43f, -0.19f, 0.68f, -0.39f) < 0.06f ||
                       Segment(p, 0.68f, -0.39f, 0.61f, -0.73f) < 0.06f ||
                       Segment(p, 0.58f, 0.12f, 0.88f, -0.13f) < 0.06f ||
                       Segment(p, 0.51f, 0.47f, 0.75f, 0.64f) < 0.06f ||
                       Segment(p, 0.75f, 0.64f, 0.61f, 0.9f) < 0.06f;
            case Mark.Ankh:
                float loop = x * x + (y + 0.47f) * (y + 0.47f) * 0.8f;
                return loop > 0.036f && loop < 0.134f || x < 0.66f && Mathf.Abs(y - 0.015f) < 0.1f ||
                    y > -0.16f && y < 0.94f && x < 0.094f + 0.043f * y;
            case Mark.Coin: return r < 0.9f && r > 0.72f || r < 0.61f && x + Mathf.Abs(y) > 0.29f;
            case Mark.Potion:
                float bulb = Mathf.Sqrt(x * x + (y - 0.22f) * (y - 0.22f));
                return y < -0.68f && y > -0.89f && x < 0.39f || y < -0.29f && y >= -0.68f && x > 0.12f && x < 0.28f ||
                    bulb < 0.68f && (bulb > 0.52f && (x > 0.12f || y > 0) || y > 0.14f && bulb < 0.44f);
            case Mark.Pack:
                return x < 0.82f && y >= -0.49f && y < 0.74f && (x > 0.67f || y > 0.57f || y < -0.34f ||
                    Mathf.Abs(y - 0.06f) < 0.07f || x < 0.1f && y > 0.06f && y < 0.35f) ||
                    x < 0.4f && y > -0.81f && y < -0.49f && (x > 0.23f || y < -0.66f);
            case Mark.Gem: return x * 1.33f + Mathf.Abs(y) < 0.96f;
            case Mark.GemOutline: return Mathf.Abs(x * 1.33f + Mathf.Abs(y) - 0.81f) < 0.14f;
            case Mark.Dot: return r < 0.88f;
            case Mark.Ring: return Mathf.Abs(r - 0.85f) < 0.059f;
            default: return false;
        }
    }

    static Texture2D Surface(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, true)
        { name = "Expedition marks", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };

    public static void Prepare()
    {
        if (atlas != null) return;
        int width = Side * (int)Mark.Count;
        atlas = Surface(width, Side);
        var pixels = new Color32[width * Side];
        for (int y = 0; y < Side; y++)
            for (int i = 0; i < width; i++)
            {
                float u = Mathf.Abs(2f * (i % Side + 0.5f) / Side - 1f);
                float v = 1f - 2f * (y + 0.5f) / Side;
                bool inside = Inside((Mark)(i / Side), u, v);
                pixels[y * width + i] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
            }
        atlas.SetPixels32(pixels);
        atlas.Apply(true, true);
        fade = Surface(64, 64);
        var alpha = new Color32[64 * 64];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float a = Mathf.SmoothStep(0, 1, (63f - x) / 32f) * Mathf.SmoothStep(0, 1, y / 39f);
                alpha[y * 64 + x] = new Color32(255, 255, 255, (byte)(244 * a));
            }
        fade.SetPixels32(alpha);
        fade.Apply(true, true);
    }

    public static void Draw(Mark mark, float cx, float cy, float size, Color colour)
    {
        Color old = GUI.color;
        GUI.color = colour;
        Rect uv = new Rect((float)mark / (int)Mark.Count, 0f, 1f / (int)Mark.Count, 1f);
        GUI.DrawTextureWithTexCoords(new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size), atlas, uv);
        GUI.color = old;
    }

    public static void Shade(float w, float h, bool right, bool bottom)
    {
        Color old = GUI.color;
        GUI.color = new Color32(7, 14, 17, 239);
        GUI.DrawTextureWithTexCoords(new Rect(right ? Screen.width - w : 0, bottom ? Screen.height - h : 0, w, h),
            fade, new Rect(right ? 1 : 0, bottom ? 1 : 0, right ? -1 : 1, bottom ? -1 : 1));
        GUI.color = old;
    }
}
