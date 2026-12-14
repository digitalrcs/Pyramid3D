// TitleText.cs
// Version 2.15: the game's name in an Egyptian display font with an ankh on each side.
// The font is Cinzel Decorative Black (SIL Open Font License; the licence text is in
// ArtSource/Fonts/OFL-CinzelDecorative.txt and ships with the installer). The ankh image
// is made by ArtSource/make_title_art.py. Both live in Resources/Title.
// Three looks: Carved (dark letters cut into the ivory menu tablet), Outlined (pale
// letters with a dark edge, for screens without the tablet) and Glowing (gold letters
// with a warm glow, for the intro and ending films).
// If the font or ankh is missing, the normal menu font is used and the ankhs are left out.

using System.Collections.Generic;
using UnityEngine;

public static class TitleText
{
    static Font font;
    static Texture2D ankh;
    static bool loaded;
    static GUIStyle style;
    static readonly GUIContent content = new GUIContent();
    // Measured width of each text at each font size, so measuring makes no garbage each frame.
    static readonly Dictionary<(string, int), float> widths = new Dictionary<(string, int), float>();

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        font = Resources.Load<Font>("Title/CinzelDecorative-Black");
        ankh = Resources.Load<Texture2D>("Title/ankh");
    }

    // The shared title style at a font size and colour. Only call it inside OnGUI.
    static GUIStyle Styled(int size, Color colour)
    {
        Load();
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = false, clipping = TextClipping.Overflow };
            if (font != null) style.font = font;
            else style.fontStyle = FontStyle.Bold;
        }
        style.fontSize = size;
        style.normal.textColor = colour;
        return style;
    }

    static float Width(string text, int size)
    {
        if (widths.TryGetValue((text, size), out float width)) return width;
        content.text = text;
        width = Styled(size, Color.white).CalcSize(content).x;
        if (widths.Count > 64) widths.Clear();
        widths[(text, size)] = width;
        return width;
    }

    // Picks a font size no bigger than asked for that leaves room for the ankhs in the area.
    static int Fit(Rect area, string text, float size, bool ankhs)
    {
        int fitted = Mathf.Max(8, Mathf.RoundToInt(size));
        float room = area.width - (ankhs && ankh != null ? fitted * 1.1f : 0f);
        float width = Width(text, fitted);
        if (width > room && width > 0f)
        {
            fitted = Mathf.Max(8, Mathf.FloorToInt(fitted * room / width));
        }
        return fitted;
    }

    // Draws an ankh on each side of the text, tinted, the height of the capital letters.
    static void Ankhs(Rect area, string text, int size, Color colour)
    {
        if (ankh == null) return;
        float height = size * 0.8f;
        float width = height * ankh.width / ankh.height;
        float half = Width(text, size) / 2f;
        float gap = size * 0.18f;
        float y = area.center.y - height / 2f;
        Color before = GUI.color;
        GUI.color = colour;
        GUI.DrawTexture(new Rect(area.center.x - half - gap - width, y, width, height), ankh, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(area.center.x + half + gap, y, width, height), ankh, ScaleMode.StretchToFill, true);
        GUI.color = before;
    }

    // Dark letters cut into the ivory tablet: a pale lip below and right, then the ink.
    public static void Carved(Rect area, string text, float size, Color ink, bool ankhs = true)
    {
        Load();
        int fitted = Fit(area, text, size, ankhs);
        Color lip = new Color(1f, 0.96f, 0.86f, 0.55f);
        Rect lower = new Rect(area.x + 1.5f, area.y + 2f, area.width, area.height);
        if (ankhs) Ankhs(lower, text, fitted, lip);
        GUI.Label(lower, text, Styled(fitted, lip));
        if (ankhs) Ankhs(area, text, fitted, ink);
        GUI.Label(area, text, Styled(fitted, ink));
    }

    // Pale letters with a dark edge, for screens drawn over the game without the tablet.
    public static void Outlined(Rect area, string text, float size, Color colour, bool ankhs = true)
    {
        Load();
        int fitted = Fit(area, text, size, ankhs);
        Color edge = new Color(0f, 0f, 0f, colour.a * 0.9f);
        GUIStyle look = Styled(fitted, edge);
        for (int dx = -1; dx <= 1; dx += 2)
            for (int dy = -1; dy <= 1; dy += 2)
                GUI.Label(new Rect(area.x + dx * 2f, area.y + dy * 2f, area.width, area.height), text, look);
        if (ankhs) Ankhs(area, text, fitted, colour);
        GUI.Label(area, text, Styled(fitted, colour));
    }

    // Call in a repaint while the screen is still covered. The first visible
    // title frame should not need to load a font or rasterize its characters.
    internal static void PrepareInlay(float width, string text, float size)
    {
        Load();
        int fitted = Fit(new Rect(0, 0, width, size * 2), text, size, false);
        if (font && font.dynamic) font.RequestCharactersInTexture(text, fitted, FontStyle.Normal);
    }

    // A dark cut in the tablet, a burnished lower edge and the face of the metal.
    public static void Inlaid(Rect area, string text, float size)
    {
        if (Event.current.type != EventType.Repaint) return;
        Load();
        int fitted = Fit(area, text, size, false);
        float e = Mathf.Max(1, size / 58f);
        void Layer(float dx, float dy, Color shade)
        {
            GUI.Label(new Rect(area.x + dx * e, area.y + dy * e, area.width, area.height), text, Styled(fitted, shade));
        }
        Layer(0, 3, new Color(0, 0, 0, .85f));
        Layer(1, 2, new Color32(91, 45, 12, 255));
        Layer(.5f, .95f, new Color32(175, 98, 32, 255));
        Layer(-.45f, -.86f, new Color32(255, 234, 167, 255));
        Layer(0, 0, new Color32(242, 181, 83, 255));
    }

    // Gold letters with a soft warm glow, for the films. The glow is a ring of faint copies.
    public static void Glowing(Rect area, string text, float size, Color colour, bool ankhs = true)
    {
        Load();
        int fitted = Fit(area, text, size, ankhs);
        Color glow = new Color(colour.r, colour.g * 0.8f, colour.b * 0.5f, colour.a * 0.07f);
        GUIStyle look = Styled(fitted, glow);
        for (int ring = 1; ring <= 3; ring++)
        {
            float reach = fitted * 0.035f * ring;
            for (int step = 0; step < 8; step++)
            {
                float angle = step * Mathf.PI / 4f;
                GUI.Label(new Rect(area.x + Mathf.Cos(angle) * reach, area.y + Mathf.Sin(angle) * reach, area.width, area.height), text, look);
            }
        }
        if (ankhs) Ankhs(area, text, fitted, colour);
        GUI.Label(area, text, Styled(fitted, colour));
    }
}
