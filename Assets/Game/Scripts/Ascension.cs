using System.Threading.Tasks;
using UnityEngine;

// One continuous passage. The effect and its audio belong to the persistent
// game, not the portal or either floor. Never move the collision capsule.
internal sealed class Ascension
{
    internal const float Crossing = 1.65f, Duration = 2.95f;
    internal bool Active { get; private set; }
    internal float Age { get; private set; }
    internal bool Departing => Active && !arrived;
    internal bool WideShot => Departing && cinematic;
    internal float Cover => Ease(1.02f, 1.49f, Age) * (1 - Ease(1.83f, 2.57f, Age));
    bool arrived, reduced, cinematic;
    int origin;
    string destination, floor;
    AscensionBeam beam;
    Texture2D veil, wings, sky;
    Task<(Color32[] veil, Color32[] wings, Color32[] sky)> paint;
    internal Material Horizon { get; private set; }
    static float Ease(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

    // Build pixel arrays without touching Unity objects or the gameplay RNG.
    // Upload on the main thread. Never block on a worker at portal contact.
    internal void WarmUp() => paint = Task.Run(() => (SunVeil(), WingedSun(), NightSky()));

    internal void Prepare(GameController game)
    {
        beam ??= new AscensionBeam(game.transform);
        AscensionAudio.Prepare();
        if (paint == null || !paint.IsCompleted) return;
        var done = paint;
        paint = null;
        if (done.IsFaulted) { Debug.LogException(done.Exception); return; }
        var pixels = done.Result;
        veil = Picture(512, 256, pixels.veil);
        wings = Picture(1024, 256, pixels.wings);
        sky = Picture(384, 512, pixels.sky);
        var unlit = Resources.Load<Material>("Materials/BaseUnlit");
        if (unlit)
        {
            Horizon = new Material(unlit) { name = "The field of stars" };
            Horizon.SetTexture("_UnlitColorMap", sky);
            Horizon.SetColor("_UnlitColor", Color.white * 1.8f);
        }
    }

    internal bool Begin(GameController game)
    {
        if (Active || !game.Player || !game.LevelFinished || game.State.won) return false;
        origin = game.State.level;
        var next = LevelLoader.Load(origin + 1);
        if (next == null) return false;
        Prepare(game);
        floor = "L E V E L   " + next.number;
        destination = next.name.ToUpperInvariant();
        reduced = !Settings.Current.cameraShake;
        cinematic = !reduced && Settings.Current.finisherCamera && !game.Paused && game.Player.CanFrameAscent();
        game.HurtFlash = game.ArmourFlash = 0;
        Age = 0;
        arrived = false;
        Active = true;
        AscensionAudio.Depart();
        if (RunOptions.Automated) Debug.Log("[Ascent] Depart " + origin + " to " + next.number);
        return true;
    }

    internal void Tick(GameController game)
    {
        if (game.State.level != origin + (arrived ? 1 : 0)) { Cancel(); return; }
        // Never skip the opaque frames on either side of the rebuild, even on a slow disk.
        Age += Mathf.Min(Time.unscaledDeltaTime, .09f);
        if (!arrived && Age >= Crossing)
        {
            arrived = true;
            Age = Crossing;
            game.AdvanceLevel();
            AscensionAudio.Arrive();
            if (RunOptions.Automated) Debug.Log("[Ascent] Arrive " + game.State.level + " at opacity " + Cover);
        }
        if (Age >= Duration)
        {
            Active = false;
            beam.Hide();
            if (RunOptions.Automated) Debug.Log("[Ascent] Restored control " + game.State.level);
            return;
        }
        float strength = Ease(0, .64f, Age) * (1 - Ease(1.95f, Duration, Age));
        beam.Show(game.Player.transform.position, Age, strength, reduced);
    }

    internal void Cancel()
    {
        if (!Active) return;
        Active = false;
        beam.Hide();
        AscensionAudio.Cancel();
        Time.timeScale = 1f;
    }

    internal void Dispose()
    {
        Cancel();
        beam?.Dispose();
        if (veil) Object.Destroy(veil);
        if (wings) Object.Destroy(wings);
        if (sky) Object.Destroy(sky);
        if (Horizon) Object.Destroy(Horizon);
    }

    // Keep the destination legible across the change of scenery. This layer
    // also masks the load when the player uses the HUD-free camera.
    internal void Draw(bool captions)
    {
        if (Cover <= 0) return;
        float width = Screen.width, height = Screen.height;
        float mid = width * .5f, scale = Mathf.Min(width / 1240f, height / 900f);
        var old = GUI.color;
        GUI.color = veil ? new Color(1, 1, 1, Cover) : new Color(.02f,.12f,.17f,Cover);
        float zoom = reduced ? 0 : .13f * Ease(1, 2.6f, Age);
        GUI.DrawTexture(new Rect(-width * zoom, -height * zoom, width * (1 + 2 * zoom), height * (1 + 2 * zoom)), veil ? veil : Texture2D.whiteTexture);
        float y = height * .5f;
        float lift = reduced ? 0 : (1 - Ease(1, 2.4f, Age)) * scale * 30;
        if (wings) GUI.DrawTexture(new Rect(mid - 312 * scale, y - (captions ? 200 : 78) * scale + lift, 624 * scale, 156 * scale), wings);
        GUI.color = old;
        if (!captions) return;
        float opacity = Ease(1.08f, 1.44f, Age) * (1 - Ease(2.12f, 2.63f, Age));
        TitleText.Outlined(new Rect(0, y - 26 * scale + lift, width, 48 * scale), floor,
            22 * scale, new Color(.69f, .98f, .96f, opacity), false);
        TitleText.Outlined(new Rect(.075f * width, y + 22 * scale + lift, .85f * width, 96 * scale), destination,
            55 * scale, new Color(1, .855f, .55f, opacity), false);
    }

    static Texture2D Picture(int w, int h, Color32[] pixels)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    static Color32[] NightSky()
    {
        const int w = 384, h = 512;
        var pixels = new Color32[w * h];
        var stars = new System.Random(591);
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            float x = (i - w*.5f) / (w*.5f), y = (j - h*.47f) / (w*.5f);
            float d = Mathf.Sqrt(x*x + y*y);
            float a = Mathf.Atan2(y, x) + d * 3.65f;
            float u = 8 + Mathf.Cos(a) * d, v = 8 + Mathf.Sin(a) * d;
            float mist = .51f * Mathf.PerlinNoise(u*2, v*2) + .27f * Mathf.PerlinNoise(u*6, v*6)
                + .14f * Mathf.PerlinNoise(u*16, v*16) + .08f * Mathf.PerlinNoise(u*48, v*48);
            float dust = Mathf.Clamp01(2.6f * (mist - .32f));
            float rim = Mathf.Exp(-Mathf.Abs(d - .62f - .3f * (mist - .5f)) * 9);
            float aurora = dust*dust * (.28f + .59f * rim) + .13f * rim;
            float gold = .24f * Mathf.Pow(dust, 5) + (stars.NextDouble() < .003 ? .77f : 0);
            float core = .22f / (1 + 33*d*d);
            pixels[i + j*w] = new Color(.015f + .16f*aurora + gold + core, .056f + .72f*aurora + gold*.79f + core*.77f,
                .132f + .86f*aurora + gold*.51f + core*.4f);
        }
        return pixels;
    }

    // Shafts fan out from the sun above the name.
    static Color32[] SunVeil()
    {
        const int w = 512, h = 256;
        var pixels = new Color32[w * h];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            float x = (i - w * .5f) / h, y = j / (float)h - .635f;
            float d = x*x + y*y, angle = Mathf.Atan2(y, x);
            float ray = .44f + .16f * Mathf.Sin(43 * angle) + .12f * Mathf.Cos(89 * angle)
                + .07f * Mathf.Sin(161 * angle + d * 3) + .04f * Mathf.Cos(274 * angle);
            ray = Mathf.Lerp(.45f, ray, Ease(.002f, .037f, d));
            float blue = (.09f + ray * ray) / (1 + d * 12);
            float gold = (.26f + ray) / (1 + d * 160);
            pixels[i + j*w] = new Color(.012f + gold, .043f + blue * .64f + gold * .61f, .08f + blue * .69f + gold * .15f);
        }
        return pixels;
    }

    // Mirrored rows of gold-edged lapis feathers around the solar disc.
    static Color32[] WingedSun()
    {
        const int w = 1024, h = 256;
        var pixels = new Color32[w * h];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w / 2; i++)
        {
            float x = (w * .5f - i - .5f) / (h * .5f), y = (j + .5f) / (h * .5f) - 1;
            float r = Mathf.Sqrt(x*x + y*y);
            Color c = Color.clear;
            Color sun = new Color(1, .77f, .27f), glint = new Color(1, .97f, .69f);
            if (r < .67f)
            {
                c = r < .5f ? Color.Lerp(glint, new Color(1, .39f, .065f), Mathf.Clamp01(r * 1.73f - y * .38f)) :
                    r < .535f || r > .643f ? glint : r < .568f || r > .615f ? new Color(.41f,.19f,.045f) : sun;
            }
            else if (x > .42f && x < 3.92f)
            {
                float t = (x - .42f) / 3.5f;
                float top = .4f + .42f * t * t - .14f * Mathf.Sin(t * 4.1f);
                float v = (top - y) / (1.15f - .93f * t*t);
                float feather = Mathf.Repeat(t * 23 + v * (1.72f - t * 4.2f), 1f);
                float bevel = Mathf.Abs(feather - .5f) * 2;
                if (v >= 0 && v < 1 - .08f * bevel * bevel)
                {
                    bool edge = v < .087f || Mathf.Abs(v - .31f) < .026f || bevel > .87f || v > .93f - .08f * bevel * bevel;
                    c = edge ? Color.Lerp(sun, glint, 1 - v)
                        : Color.Lerp(new Color(.01f,.14f,.25f), new Color(.12f,.88f,.89f), (1 - bevel * .7f) * (1 - .57f*v));
                }
            }
            pixels[i + j*w] = pixels[w - 1 - i + j*w] = c;
        }
        return pixels;
    }
}
