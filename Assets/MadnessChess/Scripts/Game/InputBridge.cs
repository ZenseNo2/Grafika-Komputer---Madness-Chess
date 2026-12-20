using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MadnessChess
{
    public enum GameKey
    {
        Forward, Back, Left, Right, Up, Down, Sprint,
        Possess, Overview, Pause, Help, Restart, DebugMadness, MoveList,
        Promote1, Promote2, Promote3, Promote4,
        Item1, Item2, Item3,
        DebugItem, DebugMadnessUp
    }

    /// <summary>
    /// One place for all input. Works with the new Input System (Unity 6 default)
    /// and with the old Input Manager, so you never get the
    /// "You are trying to read Input using the UnityEngine.Input class" error.
    /// Change key bindings in the two Map functions below.
    /// </summary>
    public static class InputBridge
    {
        public static bool Held(GameKey k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            foreach (var key in Map(k)) if (kb[key].isPressed) return true;
            return false;
#else
            foreach (var key in Map(k)) if (Input.GetKey(key)) return true;
            return false;
#endif
        }

        public static bool Pressed(GameKey k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            foreach (var key in Map(k)) if (kb[key].wasPressedThisFrame) return true;
            return false;
#else
            foreach (var key in Map(k)) if (Input.GetKeyDown(key)) return true;
            return false;
#endif
        }

        /// <summary>WASD / arrows as a -1..1 vector (x = strafe, y = forward).</summary>
        public static Vector2 MoveAxis()
        {
            float x = (Held(GameKey.Right) ? 1f : 0f) - (Held(GameKey.Left) ? 1f : 0f);
            float y = (Held(GameKey.Forward) ? 1f : 0f) - (Held(GameKey.Back) ? 1f : 0f);
            var v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        /// <summary>Mouse movement this frame, scaled like the old "Mouse X/Y" axes.</summary>
        public static Vector2 LookDelta()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
#else
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif
        }

        public static Vector2 PointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m == null ? Vector2.zero : m.position.ReadValue();
#else
            return Input.mousePosition;
#endif
        }

        public static bool PrimaryClick()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null && m.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        public static bool SecondaryClick()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null && m.rightButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(1);
#endif
        }

        /// <summary>Scroll wheel in "notches" (positive = up).</summary>
        public static float Scroll()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m == null ? 0f : m.scroll.ReadValue().y / 120f;
#else
            return Input.GetAxis("Mouse ScrollWheel") * 10f;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static readonly Key[] None = new Key[0];
        private static Key[][] cache;

        private static Key[] Map(GameKey k)
        {
            if (cache == null)
            {
                var values = (GameKey[])System.Enum.GetValues(typeof(GameKey));
                cache = new Key[values.Length][];
                foreach (var v in values) cache[(int)v] = Build(v);
            }
            return cache[(int)k];
        }

        private static Key[] Build(GameKey k)
        {
            switch (k)
            {
                case GameKey.Forward: return new[] { Key.W, Key.UpArrow };
                case GameKey.Back: return new[] { Key.S, Key.DownArrow };
                case GameKey.Left: return new[] { Key.A, Key.LeftArrow };
                case GameKey.Right: return new[] { Key.D, Key.RightArrow };
                case GameKey.Up: return new[] { Key.E };
                case GameKey.Down: return new[] { Key.Q };
                case GameKey.Sprint: return new[] { Key.LeftShift, Key.RightShift };
                case GameKey.Possess: return new[] { Key.F };
                case GameKey.Overview: return new[] { Key.Tab };
                case GameKey.Pause: return new[] { Key.Escape };
                case GameKey.Help: return new[] { Key.H };
                case GameKey.Restart: return new[] { Key.R };
                case GameKey.DebugMadness: return new[] { Key.M };
                case GameKey.MoveList: return new[] { Key.L };
                case GameKey.DebugItem: return new[] { Key.I };
                case GameKey.DebugMadnessUp: return new[] { Key.N };
                case GameKey.Item1: return new[] { Key.Digit1, Key.Numpad1 };
                case GameKey.Item2: return new[] { Key.Digit2, Key.Numpad2 };
                case GameKey.Item3: return new[] { Key.Digit3, Key.Numpad3 };
                case GameKey.Promote1: return new[] { Key.Digit1, Key.Numpad1 };
                case GameKey.Promote2: return new[] { Key.Digit2, Key.Numpad2 };
                case GameKey.Promote3: return new[] { Key.Digit3, Key.Numpad3 };
                case GameKey.Promote4: return new[] { Key.Digit4, Key.Numpad4 };
                default: return None;
            }
        }
#else
        private static readonly KeyCode[] None = new KeyCode[0];
        private static KeyCode[][] cache;

        private static KeyCode[] Map(GameKey k)
        {
            if (cache == null)
            {
                var values = (GameKey[])System.Enum.GetValues(typeof(GameKey));
                cache = new KeyCode[values.Length][];
                foreach (var v in values) cache[(int)v] = Build(v);
            }
            return cache[(int)k];
        }

        private static KeyCode[] Build(GameKey k)
        {
            switch (k)
            {
                case GameKey.Forward: return new[] { KeyCode.W, KeyCode.UpArrow };
                case GameKey.Back: return new[] { KeyCode.S, KeyCode.DownArrow };
                case GameKey.Left: return new[] { KeyCode.A, KeyCode.LeftArrow };
                case GameKey.Right: return new[] { KeyCode.D, KeyCode.RightArrow };
                case GameKey.Up: return new[] { KeyCode.E };
                case GameKey.Down: return new[] { KeyCode.Q };
                case GameKey.Sprint: return new[] { KeyCode.LeftShift, KeyCode.RightShift };
                case GameKey.Possess: return new[] { KeyCode.F };
                case GameKey.Overview: return new[] { KeyCode.Tab };
                case GameKey.Pause: return new[] { KeyCode.Escape };
                case GameKey.Help: return new[] { KeyCode.H };
                case GameKey.Restart: return new[] { KeyCode.R };
                case GameKey.DebugMadness: return new[] { KeyCode.M };
                case GameKey.MoveList: return new[] { KeyCode.L };
                case GameKey.DebugItem: return new[] { KeyCode.I };
                case GameKey.DebugMadnessUp: return new[] { KeyCode.N };
                case GameKey.Item1: return new[] { KeyCode.Alpha1, KeyCode.Keypad1 };
                case GameKey.Item2: return new[] { KeyCode.Alpha2, KeyCode.Keypad2 };
                case GameKey.Item3: return new[] { KeyCode.Alpha3, KeyCode.Keypad3 };
                case GameKey.Promote1: return new[] { KeyCode.Alpha1, KeyCode.Keypad1 };
                case GameKey.Promote2: return new[] { KeyCode.Alpha2, KeyCode.Keypad2 };
                case GameKey.Promote3: return new[] { KeyCode.Alpha3, KeyCode.Keypad3 };
                case GameKey.Promote4: return new[] { KeyCode.Alpha4, KeyCode.Keypad4 };
                default: return None;
            }
        }
#endif
    }
}
