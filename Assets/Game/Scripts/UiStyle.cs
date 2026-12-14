// Menu interaction shared by the expedition screens and the carved in-game buttons.
// Only the topmost window owns navigation. Typed text stays with its active field.

using System.Collections.Generic;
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
    // With a controller (PadInput.Active), the picked button shows the gold look instead,
    // and the A button presses it.
    // New screens draw their own states. Return hover/focus even for a blank label.
    public static bool Hit(Rect area, out bool highlight)
    {
        bool focused = Spot(area, false);
        highlight = focused || (!Navigating && MouseOver(area));
        bool click = GUI.Button(area, GUIContent.none, GUIStyle.none) || ConsumePress(focused);
        Sound.Button(area, highlight, click);
        return click;
    }

    static bool ConsumePress(bool focused)
    {
        if (!focused || Event.current.type != EventType.Repaint || pressFrame != Time.frameCount) return false;
        pressFrame = -1;
        return true;
    }

    static readonly Dictionary<(GUIStyle, bool), GUIStyle> states = new Dictionary<(GUIStyle, bool), GUIStyle>();
    public static bool Button(Rect area, string label, GUIStyle style)
    {
        bool focused = Spot(area, false);
        GUIStyle look = style;
        bool lit = focused || (!Navigating && MouseOver(area));
        if (lit || Navigating)
        {
            if (!states.TryGetValue((style, lit), out look))
            {
                if (states.Count > 64) states.Clear();
                look = new GUIStyle(style);
                if (lit) { look.normal.background = style.hover.background; look.normal.textColor = style.hover.textColor; }
                else { look.hover.background = style.normal.background; look.hover.textColor = style.normal.textColor; }
                states[(style, lit)] = look;
            }
        }
        bool clicked = GUI.Button(area, label, look);
        if (focused) Ring(area);
        clicked = clicked || ConsumePress(focused);
        Sound.Button(area, lit, clicked);
        return clicked;
    }

    // The same for buttons placed by GUILayout.
    public static bool LayoutButton(string label, GUIStyle style, params GUILayoutOption[] options)
    {
        Rect area = GUILayoutUtility.GetRect(new GUIContent(label), style, options);
        return Button(area, label, style);
    }

    // A slider a controller can also move: when it is picked, left and right step it by a
    // twentieth of its range.
    public static float Slider(Rect area, float value, float min, float max)
    {
        bool focused = Spot(area, true);
        // Retain Unity's pointer capture and dragging, then draw a deep
        // channel with a contrasting metal grip and a filled portion.
        Color previous = GUI.color;
        GUI.color = Color.clear;
        value = GUI.HorizontalSlider(area, value, min, max);
        GUI.color = previous;
        if (focused)
        {
            Ring(area);
            if (Event.current.type == EventType.Repaint && sliderFrame == Time.frameCount) { value = Mathf.Clamp(value + sliderStep * (max - min) / 20f, min, max); sliderFrame = -1; GUI.changed = true; }
        }
        if (Event.current.type == EventType.Repaint)
        {
            float s = MenuView.Scale;
            float y = area.center.y;
            float x = Mathf.Lerp(area.x + 9 * s, area.xMax - 9 * s, Mathf.InverseLerp(min, max, value));
            MenuView.Line(area.x, y - 4 * s, area.width, new Color32(7, 10, 11, 245), 11 * s);
            MenuView.Line(area.x, y + 7 * s, area.width, MenuView.Rule, Mathf.Max(1, s));
            MenuView.Line(area.x + 2 * s, y - 2 * s, x - area.x - 2 * s, MenuView.Gold, 5 * s);
            StoneMenu.Bar(new Rect(x - 11 * s, y - 16 * s, 22 * s, 32 * s),
                focused || MouseOver(area) ? StoneMenu.Finish.Limestone : StoneMenu.Finish.Gilt);
        }
        return value;
    }

    public static float LayoutSlider(float value, float min, float max, params GUILayoutOption[] options)
    {
        Rect area = GUILayoutUtility.GetRect(GUIContent.none, GUI.skin.horizontalSlider, options);
        return Slider(area, value, min, max);
    }

    static void Ring(Rect area)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color before = GUI.color;
        GUI.color = Gold;
        GUI.DrawTexture(new Rect(area.x - 4, area.y - 4, area.width + 8, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(area.x - 4, area.yMax + 2, area.width + 8, 2), Texture2D.whiteTexture);
        GUI.color = before;
    }

    // ----- Picking buttons with a controller -----
    // Every button and slider drawn in a frame is noted with its place on the screen and
    // its screen's layer (GUI.depth: the screen on top has the lowest). The next frame, the
    // D-pad or left stick moves the pick to the nearest one in that direction on the top
    // layer, and A presses it.

    struct Place { public Rect screen; public int depth; public bool slider; }
    static List<Place> building = new List<Place>(), shown = new List<Place>();
    static int buildFrame = -10, pressFrame = -1, sliderFrame = -1, sliderStep;
    static Rect focus;
    static bool hasFocus, focusIsSlider;
    static float repeatAt;
    static bool keyboard;
    static int focusedDepth, suppressUntil;
    static bool Navigating => PadInput.Active || keyboard;
    public static bool Focus(out Rect screen) { screen = focus; return hasFocus && Navigating; }

    public static int ControlCount => building.Count;

    public static bool FocusSince(int first, out Rect screen)
    {
        if (Focus(out screen))
            for (int i = first; i < building.Count; i++)
                if (Same(building[i].screen, screen)) return true;
        return false;
    }

    public static void ScrollFocus(float move, int first = -1)
    {
        focus.y -= move;
        if (first < 0) return;
        for (int i = first; i < building.Count; ++i)
        {
            var place = building[i];
            place.screen.y -= move;
            building[i] = place;
        }
    }

    public static void ChangedScreen()
    {
        hasFocus = false;
        pressFrame = sliderFrame = -1;
        repeatAt = 0f;
        suppressUntil = Time.frameCount + 1;
        if (Event.current != null) GUI.FocusControl(null);
    }

    // Notes a control and says whether it is the picked one.
    static bool Spot(Rect area, bool slider)
    {
        Rect screen = new Rect(GUIUtility.GUIToScreenPoint(area.position), area.size);
        if (Event.current.type == EventType.Repaint)
        {
            NewFrame();
            building.Add(new Place { screen = screen, depth = GUI.depth, slider = slider });
        }
        return Navigating && hasFocus && GUI.depth == focusedDepth && Same(screen, focus);
    }

    static bool Same(Rect a, Rect b) => Mathf.Abs(a.x - b.x) < 2f && Mathf.Abs(a.y - b.y) < 2f && Mathf.Abs(a.width - b.width) < 2f;

    static void NewFrame()
    {
        if (Time.frameCount == buildFrame) return;
        bool gap = Time.frameCount != buildFrame + 1;    // No buttons last frame: a new screen.
        buildFrame = Time.frameCount;
        List<Place> last = building;
        building = shown;
        building.Clear();
        shown = last;
        if (gap) { shown.Clear(); hasFocus = false; return; }
        int top = int.MaxValue;
        foreach (Place place in shown) top = Mathf.Min(top, place.depth);
        for (int i = shown.Count - 1; i >= 0; i--) if (shown[i].depth != top) shown.RemoveAt(i);
        if (focusedDepth != top) { hasFocus = false; focusedDepth = top; }
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        bool editing = !string.IsNullOrEmpty(GUI.GetNameOfFocusedControl());
        if (editing || PadInput.Active || (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 1f || mouse.leftButton.wasPressedThisFrame))) keyboard = false;
        else if (keys != null && (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame ||
            keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame)) keyboard = true;
        if (Navigating && Time.frameCount > suppressUntil) Navigate();
        else hasFocus = false;
    }

    static void Navigate()
    {
        if (shown.Count == 0) { hasFocus = false; return; }
        int current = shown.FindIndex(place => Same(place.screen, focus));
        if (!hasFocus || current < 0)
        {
            // Start on the first control, top left.
            int first = 0;
            for (int i = 1; i < shown.Count; i++)
                if (shown[i].screen.y < shown[first].screen.y - 2f || (Mathf.Abs(shown[i].screen.y - shown[first].screen.y) <= 2f && shown[i].screen.x < shown[first].screen.x)) first = i;
            focus = shown[first].screen;
            focusIsSlider = shown[first].slider;
            hasFocus = true;
            return;
        }
        var pad = Gamepad.current;
        var keys = Keyboard.current;
        Vector2Int move = Vector2Int.zero;
        if (keyboard && keys != null)
        {
            if (keys.downArrowKey.wasPressedThisFrame) move.y = 1;
            if (keys.upArrowKey.wasPressedThisFrame) move.y = -1;
            if (keys.leftArrowKey.wasPressedThisFrame) move.x = -1;
            if (keys.rightArrowKey.wasPressedThisFrame) move.x = 1;
            if (keys.tabKey.wasPressedThisFrame)
            {
                int next = (current + (keys.shiftKey.isPressed ? -1 : 1) + shown.Count) % shown.Count;
                focus = shown[next].screen;
                focusIsSlider = shown[next].slider;
                return;
            }
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) pressFrame = Time.frameCount;
        }
        else if (pad != null)
        {
            Vector2 stick = pad.leftStick.ReadValue() + pad.dpad.ReadValue();
            if (stick.magnitude > 0.5f)
            {
                bool fresh = pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;
                if (fresh || Time.unscaledTime >= repeatAt)
                {
                    move = Mathf.Abs(stick.x) > Mathf.Abs(stick.y) ? new Vector2Int(stick.x > 0 ? 1 : -1, 0) : new Vector2Int(0, stick.y > 0 ? -1 : 1);
                    repeatAt = Time.unscaledTime + (fresh ? 0.4f : 0.16f);
                }
            }
            else repeatAt = 0f;
            if (pad.buttonSouth.wasPressedThisFrame) pressFrame = Time.frameCount;
        }
        if (move == Vector2Int.zero) return;
        if (focusIsSlider && move.x != 0) { sliderStep = move.x; sliderFrame = Time.frameCount; return; }

        // The nearest control in that direction, favouring ones straight ahead.
        Vector2 from = focus.center;
        float best = float.MaxValue;
        int pick = -1;
        for (int i = 0; i < shown.Count; i++)
        {
            if (i == current) continue;
            Vector2 d = shown[i].screen.center - from;
            float ahead = move.x != 0 ? d.x * move.x : d.y * move.y;
            float aside = move.x != 0 ? Mathf.Abs(d.y) : Mathf.Abs(d.x);
            if (ahead < 4f) continue;
            float score = ahead + aside * 2.5f;
            if (score < best) { best = score; pick = i; }
        }
        if (pick < 0) return;
        focus = shown[pick].screen;
        focusIsSlider = shown[pick].slider;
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
