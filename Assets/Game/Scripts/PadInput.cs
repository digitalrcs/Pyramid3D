// PadInput.cs
// Version 2.9.1: game controllers on PC (Xbox, PlayStation and other gamepads, through
// Unity's Input System).
//
//   Active        true while the explorer is playing with a controller: the last thing
//                 touched was the pad, not the mouse or keyboard. Prompts then name pad
//                 buttons, and the menus show which button is picked.
//   Label()       the pad button for an action, in Xbox names (A B X Y, LB RB) or
//                 PlayStation names (Cross Circle Square Triangle, L1 R1).
//   Rumble()      a short vibration (Settings: Controller vibration).
//   Back()        the button that closes a screen (B, or Circle).
//
// Controller layout in play:
//   Left stick move (click: run)      Right stick look (click: first / third person)
//   RT attack (hold: heavy)           LT block
//   A use                             B dodge (swimming: A up, B down)
//   X potion                          Y lamp
//   LB / RB previous / next weapon    D-pad up (hold): weapon wheel
//   D-pad left journal                D-pad right inventory
//   D-pad down hint (tap); co-op voice chat: hold to talk
//   View (Back) map                   Start menu
// In menus: D-pad or left stick to move, A to choose, B to go back, left and right to
// change a slider.

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

public static class PadInput
{
    public static bool Active { get; private set; }
    public static bool Forced;       // Developer console "pad": act as if a controller is in use.
    static float rumbleUntil;
    static bool rumbling;

    // Called once a frame (GameController.Update): notices which device was used last.
    public static void Tick(bool paused)
    {
        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.leftStick.ReadValue().magnitude > 0.35f || pad.rightStick.ReadValue().magnitude > 0.35f
            || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
            || pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame
            || pad.dpad.ReadValue().magnitude > 0.5f || pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame
            || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame))
            Active = true;
        Mouse mouse = Mouse.current;
        Keyboard keys = Keyboard.current;
        if ((mouse != null && (mouse.delta.ReadValue().magnitude > 3f || mouse.leftButton.wasPressedThisFrame))
            || (keys != null && keys.anyKey.wasPressedThisFrame))
            Active = false;
        if (pad == null) Active = false;
        if (Forced) Active = true;

        // Stop a vibration when it has run its time, or as soon as the game pauses.
        if (rumbling && (Time.unscaledTime > rumbleUntil || paused || pad == null))
        {
            if (pad != null) pad.SetMotorSpeeds(0f, 0f);
            rumbling = false;
        }
    }

    // A short vibration: low is the heavy (left) motor, high the light (right) one, 0 to 1.
    public static void Rumble(float low, float high, float seconds)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null || !Settings.Current.vibration) return;
        pad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
        rumbleUntil = Mathf.Max(rumbleUntil, Time.unscaledTime + seconds);
        rumbling = true;
    }

    public static void StopRumble()
    {
        if (Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0f, 0f);
        rumbling = false;
    }

    static bool PlayStation => Gamepad.current is DualShockGamepad;

    // The pad button for an action, for prompts on the screen.
    public static string Label(string action)
    {
        bool ps = PlayStation;
        switch (action)
        {
            case "Forward": case "Back": case "Left": case "Right": return "Left stick";
            case "Run": return ps ? "L3" : "Left stick click";
            case "Use": return ps ? "Cross" : "A";
            case "Jump / swim up": return ps ? "Cross" : "A";
            case "Crouch": return ps ? "Hold R3" : "Hold right stick";
            case "Dash": return ps ? "Circle" : "B";
            case "Swim down": return ps ? "Circle (hold)" : "B (hold)";
            case "Potion": return ps ? "Square" : "X";
            case "Lamp": return ps ? "Triangle" : "Y";
            case "View": return ps ? "R3" : "Right stick click";
            case "Map": return ps ? "Share" : "View";
            case "Journal": return "D-pad left";
            case "Hint": return "D-pad down (tap)";
            case "Push to talk": return "D-pad down (hold)";
            case "Text chat": return "keyboard Enter";
            case "Inventory": return "D-pad right";
            case "Next weapon": return ps ? "R1" : "RB";
            case "Previous weapon": return ps ? "L1" : "LB";
            case "Weapon wheel (hold)": return "D-pad up (hold)";
            case "Attack": return ps ? "R2" : "RT";
            case "Block": return ps ? "L2" : "LT";
            case "Menu": return ps ? "Options" : "Start";
            case "Back to game": return ps ? "Circle" : "B";
        }
        return action;
    }

    // The "go back" button: closes the open screen.
    public static bool Back() => Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
}
