// Shared visual language for the front end and the pause, co-op and developer screens.
// Layout uses physical pixels. UI scale is independent of the camera's render scale.
using System.Collections.Generic;
using UnityEngine;

public static class MenuView
{
    public static readonly Color Paper = new Color32(255, 242, 214, 255);
    public static readonly Color Gold = new Color32(255, 208, 122, 255);
    public static readonly Color Muted = new Color32(199, 202, 191, 255);
    public static readonly Color Jade = new Color32(140, 224, 204, 255);
    public static readonly Color Warning = new Color32(255, 177, 131, 255);
    public static readonly Color Ink = new Color32(26, 23, 17, 255);
    public static readonly Color Slate = new Color32(13, 23, 26, 248);
    public static readonly Color Rule = new Color32(231, 195, 129, 82);

    static readonly Dictionary<(int, TextAnchor, bool, bool), GUIStyle> labels = new Dictionary<(int, TextAnchor, bool, bool), GUIStyle>();
    static readonly GUIContent measure = new GUIContent();
    static GUIStyle field;
    static GUISkin skin;
    static Texture2D scene, shade;
    static bool triedScene;

    // 1080p is the design size. Keep compact screens usable down to a 4:3 window.
    public static float Scale => Mathf.Min(Screen.height / 1080f, Screen.width / 1360f);
    public static Rect ScreenArea => new Rect(0, 0, Screen.width, Screen.height);

    static GUIStyle Label(int pixels, TextAnchor alignment, bool bold, bool wrap)
    {
        if (skin != GUI.skin) { skin = GUI.skin; labels.Clear(); field = null; }
        var key = (pixels, alignment, bold, wrap);
        if (labels.TryGetValue(key, out GUIStyle style)) return style;
        if (labels.Count > 192) labels.Clear();
        style = new GUIStyle(GUI.skin.label)
        {
            fontSize = pixels, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = alignment,
            wordWrap = wrap, richText = false, clipping = TextClipping.Clip, padding = new RectOffset()
        };
        labels[key] = style;
        return style;
    }

    public static float Height(string words, float width, float size, bool bold = false)
    {
        measure.text = words;
        return Mathf.Ceil(Label(Mathf.Max(10, Mathf.RoundToInt(size)), TextAnchor.UpperLeft, bold, true).CalcHeight(measure, width)) + 2f;
    }

    public static void Text(Rect r, string words, float size, Color color, bool bold = false,
        TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false, bool carved = false)
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(words)) return;
        int px = Mathf.Max(10, Mathf.RoundToInt(size));
        GUIStyle style = Label(px, align, bold, wrap);
        measure.text = words;
        if (!wrap)
        {
            float needed = style.CalcSize(measure).x;
            if (needed > r.width && needed > 0) style = Label(Mathf.Max(10, Mathf.FloorToInt(px * r.width / needed)), align, bold, false);
        }
        if (carved)
        {
            bool recess = color.grayscale < .35f;
            float offset = Mathf.Max(1, Mathf.Round(Scale * 1.2f));
            Rect edge = new Rect(r.x, r.y + offset, r.width, r.height);
            style.normal.textColor = recess ? new Color(1, .88f, .58f, .65f) : new Color(0, 0, 0, .92f);
            style.Draw(edge, measure, false, false, false, false);
            if (px >= 18 && !recess)
            {
                edge.y = r.y - offset;
                style.normal.textColor = new Color(0, 0, 0, .78f);
                style.Draw(edge, measure, false, false, false, false);
            }
        }
        style.normal.textColor = color;
        style.Draw(r, measure, false, false, false, false);
    }

    public static string Input(Rect r, string name, string value, int max, float size, bool centered = false)
    {
        GUI.SetNextControlName(name);
        if (field == null) field = new GUIStyle(GUI.skin.textField)
        {
            richText = false, padding = new RectOffset(12, 12, 0, 0), clipping = TextClipping.Clip
        };
        field.fontSize = Mathf.Max(11, Mathf.RoundToInt(size));
        field.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        field.normal.textColor = field.focused.textColor = field.hover.textColor = field.active.textColor = Paper;
        Fill(r, new Color32(4, 12, 14, 238));
        string result = GUI.TextField(r, value ?? "", max, field);
        Line(r.x, r.yMax - 2f, r.width, GUI.GetNameOfFocusedControl() == name ? Gold : Rule, 2f);
        return result;
    }

    public static void Fill(Rect r, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color before = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = before;
    }
    public static void Line(float x, float y, float w, Color color, float thickness = 1f)
        => Fill(new Rect(x, Mathf.Round(y), w, Mathf.Max(1f, thickness)), color);

    public static void Background(bool dim = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!triedScene)
        {
            triedScene = true;
            scene = Resources.Load<Texture2D>("Menu/Threshold");
            shade = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 128; i++)
                shade.SetPixel(i, 0, new Color(0.018f, 0.043f, 0.047f, Mathf.SmoothStep(0.83f, 0f, Mathf.InverseLerp(0.12f, 1f, i / 127f))));
            shade.Apply(false, true);
        }
        Fill(ScreenArea, new Color32(7, 14, 16, 255));
        if (scene == null) return;
        // Preserve the explorer and apex on narrow windows. Extend the shaded doorway on ultrawide.
        float h = Mathf.Max(Screen.height, Mathf.Min(Screen.width * 0.5625f, Screen.height * 1.28f));
        float w = h * scene.width / scene.height;
        float x = w > Screen.width ? (Screen.width - w) * 0.72f : Screen.width - w;
        GUI.DrawTexture(new Rect(x, (Screen.height - h) * 0.48f, w, h), scene, ScaleMode.StretchToFill);
        GUI.DrawTexture(new Rect(0, 0, Mathf.Max(Screen.width * 0.52f, 950f * Scale), Screen.height), shade);
        if (dim) Fill(ScreenArea, new Color32(3, 12, 15, 194));
    }

    public static void Panel(Rect r) => StoneMenu.Tablet(r);

    // One action per row. A short explanation is optional. No action is taken just by focusing.
    public static bool Row(Rect r, string label, string detail = null, bool primary = false, bool danger = false, float size = 25)
    {
        bool clicked = UiStyle.Hit(r, out bool hot);
        if (Event.current.type != EventType.Repaint) return clicked;
        float s = Scale;
        bool light = primary || hot;
        Color foreground = light ? Ink : danger ? Warning : Paper;
        StoneMenu.Bar(r, hot ? StoneMenu.Finish.Limestone : primary ? StoneMenu.Finish.Gilt : StoneMenu.Finish.Basalt, hot);
        float left = r.x + 31 * s;
        float width = r.width - 70 * s;
        bool split = !string.IsNullOrEmpty(detail);
        Text(new Rect(left, r.y + (split ? 8 * s : 0), width, split ? r.height * .46f : r.height),
            label, size * s, foreground, true, carved: true);
        if (split) Text(new Rect(left, r.y + r.height * .49f, width, r.height * .38f),
            detail, 20 * s, light ? new Color32(49, 29, 12, 255) : Paper, false, carved: true);
        if (light) Text(new Rect(r.xMax - 45 * s, r.y, 25 * s, r.height), "›", 38 * s, Ink, true, TextAnchor.MiddleCenter, carved: true);
        return clicked;
    }

    public static bool Button(Rect r, string label, bool primary = false, float size = 22)
    {
        bool clicked = UiStyle.Hit(r, out bool hot);
        bool lit = primary || hot;
        StoneMenu.Bar(r, hot ? StoneMenu.Finish.Limestone : primary ? StoneMenu.Finish.Gilt : StoneMenu.Finish.Basalt, hot);
        float pad = Mathf.Min(15 * Scale, r.width * .12f);
        Text(new Rect(r.x + pad, r.y, r.width - 2 * pad, r.height), label, size * Scale, lit ? Ink : Paper,
            true, TextAnchor.MiddleCenter, carved: true);
        return clicked;
    }
}
