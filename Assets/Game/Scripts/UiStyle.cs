// UiStyle.cs
// One button look for every menu. Since version 2.9 the menus look like an old carved
// ivory tablet (art drawn by ArtSource/make_menu_art.py, in Resources/Menu): a button is
// a plaque cut into the ivory with dark lettering; when the mouse is over it the plaque
// turns warm gold, and brighter gold when pressed. If the art is missing, the older dark
// panel with a gold border is made in code instead.

using UnityEngine;
using UnityEngine.InputSystem;

public static class UiStyle
{
    static Texture2D normal, hover, active, tabletWide, tabletTall;
    public static readonly Color Gold = new Color(0.88f, 0.69f, 0.29f);

    // Lettering cut into the ivory: dark brown, a softer brown for notes, and a deep
    // red-ochre for names and highlights (use it in rich text as #8A3A12).
    public static readonly Color Ink = new Color(0.13f, 0.085f, 0.05f);
    public static readonly Color InkSoft = new Color(0.25f, 0.17f, 0.1f);
    public const string Ochre = "#8A3A12";

    // Draws the ivory tablet over an area: wide (4:3) for the title screen, tall for the
    // pause menu. Returns false when the art is missing, so the caller draws a plain panel.
    public static bool Tablet(Rect area, bool wide)
    {
        if (tabletWide == null) tabletWide = Resources.Load<Texture2D>("Menu/tablet_wide");
        if (tabletTall == null) tabletTall = Resources.Load<Texture2D>("Menu/tablet_tall");
        Texture2D art = wide ? tabletWide : tabletTall;
        if (art == null) return false;
        GUI.DrawTexture(area, art, ScaleMode.StretchToFill, true);
        return true;
    }

    static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("</?color[^>]*>");

    // Text cut into the tablet: a pale lip just below and to the right, then the dark letters.
    public static void Carved(Rect area, string content, GUIStyle style)
    {
        GUIStyle lip = new GUIStyle(style);
        lip.normal.textColor = new Color(1f, 0.96f, 0.86f, 0.55f);
        GUI.Label(new Rect(area.x + 1.2f, area.y + 1.5f, area.width, area.height), Tags.Replace(content, ""), lip);
        GUI.Label(area, content, style);
    }

    // A copy of a style with the tablet's dark lettering.
    public static GUIStyle Inked(GUIStyle style, Color colour)
    {
        GUIStyle inked = new GUIStyle(style);
        inked.normal.textColor = colour;
        return inked;
    }

    // A small square texture: a border colour around a fill colour (stretched by the style's border).
    static Texture2D Panel(Color fill, Color edge)
    {
        const int size = 16;
        Texture2D texture = new Texture2D(size, size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                texture.SetPixel(x, y, x < 2 || y < 2 || x >= size - 2 || y >= size - 2 ? edge : fill);
        texture.Apply();
        return texture;
    }

    // A button that lights up while the mouse is over it. The mouse position comes
    // from the Input System, so the hover shows even when the menu has not had a
    // mouse-move event yet.
    public static bool Button(Rect area, string label, GUIStyle style)
    {
        GUIStyle look = style;
        if (MouseOver(area))
        {
            look = new GUIStyle(style);
            look.normal.background = style.hover.background;
            look.normal.textColor = style.hover.textColor;
        }
        return GUI.Button(area, label, look);
    }

    // The same for buttons placed by GUILayout.
    public static bool LayoutButton(string label, GUIStyle style, params GUILayoutOption[] options)
    {
        Rect area = GUILayoutUtility.GetRect(new GUIContent(label), style, options);
        return Button(area, label, style);
    }

    static bool MouseOver(Rect area)
    {
        if (Mouse.current == null) return false;
        Vector2 screen = Mouse.current.position.ReadValue();
        Vector2 local = GUIUtility.ScreenToGUIPoint(new Vector2(screen.x, Screen.height - screen.y));
        return area.Contains(local);
    }

    public static GUIStyle Button(float scale, int fontSize = 22)
    {
        if (normal == null)
        {
            normal = Resources.Load<Texture2D>("Menu/button_normal");
            hover = Resources.Load<Texture2D>("Menu/button_hover");
            active = Resources.Load<Texture2D>("Menu/button_active");
        }
        if (normal == null || hover == null || active == null)
        {
            normal = Panel(new Color(0.09f, 0.065f, 0.035f, 0.92f), new Color(0.62f, 0.47f, 0.18f));
            hover = Panel(new Color(0.78f, 0.58f, 0.22f, 0.97f), new Color(1f, 0.88f, 0.55f));
            active = Panel(new Color(0.95f, 0.78f, 0.38f, 1f), Color.white);
        }
        bool carved = normal.width > 16;     // The made-in-code panel is 16 pixels square.
        // The plaque art is 256 x 128; its carved edge is kept unstretched by the border.
        int edge = carved ? 14 : 3;
        GUIStyle style = new GUIStyle(GUI.skin.button)
        {
            fontSize = Mathf.RoundToInt(fontSize * scale),
            border = new RectOffset(edge, edge, edge, edge),
            alignment = TextAnchor.MiddleCenter,
            richText = true,
        };
        Color rest = carved ? Ink : Gold;
        style.normal.background = normal;
        style.normal.textColor = rest;
        style.hover.background = hover;
        style.hover.textColor = new Color(0.08f, 0.05f, 0.02f);
        style.active.background = active;
        style.active.textColor = new Color(0.05f, 0.03f, 0.01f);
        style.focused.background = normal;
        style.focused.textColor = rest;
        return style;
    }
}
