using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// Punto único de entrada para vuelo acrobático, selección de objetivo y combate aéreo.
/// Compatible con teclado, gamepad y Logitech Flight Yoke + Throttle Quadrant.
/// </summary>
public static class GameInput
{
    public static bool InvertPitch = false;

    // ---- Hooks de FlightDeviceManager ----
    public static float AnalogRoll;
    public static float AnalogPitch;
    public static float AnalogThrottle;
    public static float ThrottleLever = -1f;

    public static bool ExtraConfirm;
    public static bool ExtraRestart;
    public static bool ExtraCycleTarget; // Conectado a C1 (antes Tonel Horizontal)
    public static bool ExtraEvadeUTurn;  // Conectado a C2 (Giro Drástico 180°)
    public static bool Blocked;

    public static bool HasThrottleLever => ThrottleLever >= 0f;

    const float DeadZone = 0.06f;
    static float Dz(float v) => Mathf.Abs(v) < DeadZone ? 0f : v;

#if ENABLE_INPUT_SYSTEM
    static bool Held(Key a, Key b)
    {
        var k = Keyboard.current;
        return k != null && (k[a].isPressed || k[b].isPressed);
    }

    static bool Pressed(Key a, Key b)
    {
        var k = Keyboard.current;
        return k != null && (k[a].wasPressedThisFrame || k[b].wasPressedThisFrame);
    }

    static Vector2 PadStick()
    {
        var g = Gamepad.current;
        if (g == null) return Vector2.zero;
        Vector2 v = g.leftStick.ReadValue();
        return new Vector2(Dz(v.x), Dz(v.y));
    }

    public static float Roll
    {
        get
        {
            float kb = (Held(Key.D, Key.RightArrow) ? 1f : 0f) - (Held(Key.A, Key.LeftArrow) ? 1f : 0f);
            return Mathf.Clamp(kb + PadStick().x + AnalogRoll, -1f, 1f);
        }
    }

    public static float Pitch
    {
        get
        {
            float kb = (Held(Key.S, Key.DownArrow) ? 1f : 0f) - (Held(Key.W, Key.UpArrow) ? 1f : 0f);
            float v = Mathf.Clamp(kb - PadStick().y, -1f, 1f);
            if (InvertPitch) v = -v;
            return Mathf.Clamp(v + AnalogPitch, -1f, 1f);
        }
    }

    public static float Yaw => (Held(Key.E, Key.E) ? 1f : 0f) - (Held(Key.Q, Key.Q) ? 1f : 0f);

    public static float Throttle
    {
        get
        {
            float kb = (Held(Key.LeftShift, Key.RightShift) ? 1f : 0f) - (Held(Key.LeftCtrl, Key.LeftCtrl) ? 1f : 0f);
            return Mathf.Clamp(kb + AnalogThrottle, -1f, 1f);
        }
    }

    public static bool FireCannonHeld
    {
        get
        {
            if (Blocked) return false;
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            bool kb = k != null && k[Key.Space].isPressed;
            bool mouse = m != null && m.leftButton.isPressed;
            bool pad = g != null && g.rightTrigger.ReadValue() > 0.3f;
            return kb || mouse || pad || AnyJoystickButtonHeld(0);
        }
    }

    public static bool FireMissilePressed
    {
        get
        {
            if (Blocked) return false;
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            bool kb = k != null && (k[Key.M].wasPressedThisFrame || k[Key.F].wasPressedThisFrame);
            bool mouse = m != null && m.rightButton.wasPressedThisFrame;
            bool pad = g != null && g.buttonEast.wasPressedThisFrame;
            return kb || mouse || pad || AnyJoystickButtonPressed(1);
        }
    }

    /// <summary>Cambiar objetivo fijado (C1 del Yoke, Tab, T o Z).</summary>
    public static bool CycleTargetPressed
    {
        get
        {
            if (Blocked) return false;
            var k = Keyboard.current;
            var g = Gamepad.current;
            bool kb = k != null && (k[Key.Tab].wasPressedThisFrame || k[Key.T].wasPressedThisFrame || k[Key.Z].wasPressedThisFrame);
            bool pad = g != null && g.buttonNorth.wasPressedThisFrame;
            return ExtraCycleTarget || kb || pad || AnyJoystickButtonPressed(2);
        }
    }

    public static bool DeployFlaresPressed
    {
        get
        {
            if (Blocked) return false;
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            bool kb = k != null && (k[Key.X].wasPressedThisFrame || k[Key.G].wasPressedThisFrame);
            bool mouse = m != null && m.middleButton.wasPressedThisFrame;
            bool pad = g != null && g.leftShoulder.wasPressedThisFrame;
            return kb || mouse || pad || AnyJoystickButtonPressed(3);
        }
    }

    /// <summary>Maniobra evasiva única: Giro drástico 180° hacia atrás (C2 del Yoke o V).</summary>
    public static bool EvadeTurn180Pressed
    {
        get
        {
            if (Blocked) return false;
            var k = Keyboard.current;
            var g = Gamepad.current;
            bool kb = k != null && k[Key.V].wasPressedThisFrame;
            bool pad = g != null && g.buttonWest.wasPressedThisFrame;
            return ExtraEvadeUTurn || kb || pad || AnyJoystickButtonPressed(5);
        }
    }

    static bool AnyJoystickButtonHeld(int buttonIndex)
    {
        foreach (var d in InputSystem.devices)
        {
            if (!(d is Joystick || d is UnityEngine.InputSystem.HID.HID)) continue;
            int idx = 0;
            foreach (var c in d.allControls)
            {
                if (c.parent == d && c is ButtonControl bc)
                {
                    if (idx == buttonIndex) return bc.isPressed;
                    idx++;
                }
            }
        }
        return false;
    }

    static bool AnyJoystickButtonPressed(int buttonIndex)
    {
        foreach (var d in InputSystem.devices)
        {
            if (!(d is Joystick || d is UnityEngine.InputSystem.HID.HID)) continue;
            int idx = 0;
            foreach (var c in d.allControls)
            {
                if (c.parent == d && c is ButtonControl bc)
                {
                    if (idx == buttonIndex) return bc.wasPressedThisFrame;
                    idx++;
                }
            }
        }
        return false;
    }

    public static bool ConfirmPressed => !Blocked && (ExtraConfirm || Pressed(Key.Space, Key.Space));
    public static bool RestartPressed => !Blocked && (ExtraRestart || Pressed(Key.R, Key.R));
#else
    static bool Held(KeyCode a, KeyCode b) => Input.GetKey(a) || Input.GetKey(b);

    public static float Roll =>
        Mathf.Clamp((Held(KeyCode.D, KeyCode.RightArrow) ? 1f : 0f) - (Held(KeyCode.A, KeyCode.LeftArrow) ? 1f : 0f) + AnalogRoll, -1f, 1f);

    public static float Pitch
    {
        get
        {
            float kb = (Held(KeyCode.S, KeyCode.DownArrow) ? 1f : 0f) - (Held(KeyCode.W, KeyCode.UpArrow) ? 1f : 0f);
            float v = Mathf.Clamp(kb, -1f, 1f);
            if (InvertPitch) v = -v;
            return Mathf.Clamp(v + AnalogPitch, -1f, 1f);
        }
    }

    public static float Yaw => (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);

    public static float Throttle =>
        Mathf.Clamp((Held(KeyCode.LeftShift, KeyCode.RightShift) ? 1f : 0f) - (Held(KeyCode.LeftControl, KeyCode.RightControl) ? 1f : 0f) + AnalogThrottle, -1f, 1f);

    static bool ClassicJoyButtonHeld(int idx) => idx >= 0 && idx < 20 && Input.GetKey(KeyCode.JoystickButton0 + idx);
    static bool ClassicJoyButtonDown(int idx) => idx >= 0 && idx < 20 && Input.GetKeyDown(KeyCode.JoystickButton0 + idx);

    public static bool FireCannonHeld =>
        !Blocked && (Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0) || ClassicJoyButtonHeld(0));

    public static bool FireMissilePressed =>
        !Blocked && (Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.F) || Input.GetMouseButtonDown(1) || ClassicJoyButtonDown(1));

    /// <summary>Cambiar objetivo fijado (C1 del Yoke, Tab, T o Z).</summary>
    public static bool CycleTargetPressed =>
        !Blocked && (ExtraCycleTarget || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.Z) || ClassicJoyButtonDown(2));

    public static bool DeployFlaresPressed =>
        !Blocked && (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.G) || Input.GetMouseButtonDown(2) || ClassicJoyButtonDown(3));

    /// <summary>Maniobra evasiva única: Giro drástico 180° hacia atrás (C2 del Yoke o V).</summary>
    public static bool EvadeTurn180Pressed =>
        !Blocked && (ExtraEvadeUTurn || Input.GetKeyDown(KeyCode.V) || ClassicJoyButtonDown(5));

    public static bool ConfirmPressed => !Blocked && (ExtraConfirm || Input.GetKeyDown(KeyCode.Space));
    public static bool RestartPressed => !Blocked && (ExtraRestart || Input.GetKeyDown(KeyCode.R));
#endif
}