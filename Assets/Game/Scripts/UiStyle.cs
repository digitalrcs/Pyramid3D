// UiStyle.cs
// One button look for every menu: dark panel with a thin gold border and gold
// text; when the mouse is over it the button fills with warm gold and the text
// turns dark; when pressed it turns brighter. Textures are made once in code.

using UnityEngine;
using UnityEngine.InputSystem;

public static class UiStyle
{
    static Texture2D normal, hover, active;
    public static readonly Color Gold = new Color(0.88f, 0.69f, 0.29f);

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
            normal = Panel(new Color(0.09f, 0.065f, 0.035f, 0.92f), new Color(0.62f, 0.47f, 0.18f));
            hover = Panel(new Color(0.78f, 0.58f, 0.22f, 0.97f), new Color(1f, 0.88f, 0.55f));
            active = Panel(new Color(0.95f, 0.78f, 0.38f, 1f), Color.white);
        }
        GUIStyle style = new GUIStyle(GUI.skin.button)
        {
            fontSize = Mathf.RoundToInt(fontSize * scale),
            border = new RectOffset(3, 3, 3, 3),
            alignment = TextAnchor.MiddleCenter,
            richText = true,
        };
        style.normal.background = normal;
        style.normal.textColor = Gold;
        style.hover.background = hover;
        style.hover.textColor = new Color(0.08f, 0.05f, 0.02f);
        style.active.background = active;
        style.active.textColor = new Color(0.05f, 0.03f, 0.01f);
        style.focused.background = normal;
        style.focused.textColor = Gold;
        return style;
    }
}
