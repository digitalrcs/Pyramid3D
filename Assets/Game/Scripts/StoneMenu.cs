// The tablet and the four bars are separate original stone assets. Preserve
// the carved corners at every aspect ratio. UV coordinates use source pixels
// measured from the top left, independent of Unity's texture quality setting.
using UnityEngine;

internal static class StoneMenu
{
    internal enum Finish { Gilt, Bronze, Basalt, Limestone }
    static Texture2D tablet, bars;
    static bool loaded;

    internal static void Prepare()
    {
        if (loaded) return;
        loaded = true;
        tablet = Resources.Load<Texture2D>("Menu/Obsidian");
        bars = Resources.Load<Texture2D>("Menu/Masonry");
        ExpeditionMarks.Prepare();
    }

    static void Patch(Rect r, Texture2D source, float x, float y, float w, float h)
    {
        if (r.width <= 0 || r.height <= 0) return;
        var uv = new Rect(x / 1536f, 1 - (y + h) / 1024f, w / 1536f, h / 1024f);
        GUI.DrawTextureWithTexCoords(r, source, uv);
    }

    // Keep the perimeter continuous without stretching the corner inlays.
    static void Strip(Rect r, Texture2D source, float edge, float x, float y, float w, float h, float trim)
    {
        float a = Mathf.Round(r.x + edge), b = Mathf.Round(r.xMax - edge);
        Patch(new Rect(r.x, r.y, a - r.x, r.height), source, x, y, trim, h);
        Patch(new Rect(a, r.y, b - a, r.height), source, x + trim, y, w - 2 * trim, h);
        Patch(new Rect(b, r.y, r.xMax - b, r.height), source, x + w - trim, y, trim, h);
    }

    internal static void Tablet(Rect r)
    {
        if (Event.current.type != EventType.Repaint) return;
        Prepare();
        if (!tablet) { MenuView.Fill(r, MenuView.Slate); return; }
        float s = MenuView.Scale;
        float overhang = Mathf.Min(19 * s, r.x, r.y, Screen.width - r.xMax, Screen.height - r.yMax);
        r = Snap(new Rect(r.x - overhang, r.y - overhang, r.width + 2 * overhang, r.height + 2 * overhang));
        float e = Mathf.Round(Mathf.Min(60 * s, Mathf.Min(r.width, r.height) * .25f));
        MenuView.Fill(new Rect(r.x + 7 * s, r.y + 11 * s, r.width - 10 * s, r.height - s), new Color32(4, 3, 1, 103));
        Strip(new Rect(r.x, r.y, r.width, e), tablet, e, 9, 21, 1518, 144, 144);
        Strip(new Rect(r.x, r.y + e, r.width, r.height - 2 * e), tablet, e, 9, 165, 1518, 694, 144);
        Strip(new Rect(r.x, r.yMax - e, r.width, e), tablet, e, 9, 859, 1518, 144, 144);
    }

    static Rect Snap(Rect r) => Rect.MinMaxRect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.xMax), Mathf.Round(r.yMax));

    internal static void Bar(Rect r, Finish finish, bool hot = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        Prepare();
        bool pale = finish == Finish.Gilt || finish == Finish.Limestone;
        if (!bars) { MenuView.Fill(r, pale ? MenuView.Gold : MenuView.Slate); return; }
        float s = MenuView.Scale;
        r = Snap(r);
        int row = (int)finish;
        // The four reliefs have clear gutters. Draw the bevel without its gutter.
        float top = row == 0 ? 61 : row == 1 ? 302 : row == 2 ? 541 : 783;
        float edge = Mathf.Min(r.height * .32f, r.width * .18f);
        Color before = GUI.color;
        bool down = hot && GUIUtility.hotControl != 0;
        r.y += down ? Mathf.Max(1, 2 * s) : hot ? -s : 0;
        MenuView.Fill(new Rect(r.x + s, r.y + 4 * s, r.width - 2 * s, r.height - s), new Color32(5, 4, 2, 128));
        GUI.color = pale ? Color.white : hot ? new Color(1, .97f, .88f) : new Color(.86f, .91f, .93f);
        Strip(r, bars, edge, 17, top, 1502, 191, 63);
        GUI.color = before;
    }

    internal static void Divider(Rect r)
    {
        if (Event.current.type != EventType.Repaint) return;
        Prepare();
        float half = r.height * .65f, w = r.width * .5f - half;
        float y = r.center.y;
        var bronze = new Color32(211, 161, 89, 182);
        MenuView.Line(r.x, y + 1, w, Color.black);
        MenuView.Line(r.x, y, w, bronze);
        MenuView.Line(r.xMax - w, y + 1, w, Color.black);
        MenuView.Line(r.xMax - w, y, w, bronze);
        ExpeditionMarks.Draw(ExpeditionMarks.Mark.Scarab, r.center.x, y + 1, r.height, Color.black);
        ExpeditionMarks.Draw(ExpeditionMarks.Mark.Scarab, r.center.x, y, r.height, MenuView.Gold);
    }
}
