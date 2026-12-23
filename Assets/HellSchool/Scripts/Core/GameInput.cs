using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace HellSchool
{
    /// <summary>
    /// One place for all controls. Works with both the legacy Input Manager
    /// and the new Input System package, whichever backend the project uses.
    /// Mouse clicks and touches are exposed through the same pointer API.
    /// </summary>
    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static Keyboard K => Keyboard.current;
        static bool Held(Key key) => K != null && K[key].isPressed;
        static bool Down(Key key) => K != null && K[key].wasPressedThisFrame;

        public static Vector2 Move
        {
            get
            {
                float x = (Held(Key.D) || Held(Key.RightArrow) ? 1f : 0f) - (Held(Key.A) || Held(Key.LeftArrow) ? 1f : 0f);
                float y = (Held(Key.W) || Held(Key.UpArrow) ? 1f : 0f) - (Held(Key.S) || Held(Key.DownArrow) ? 1f : 0f);
                return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
            }
        }

        public static bool Run => Held(Key.LeftShift) || Held(Key.RightShift);
        public static bool Interact => Down(Key.E);
        public static bool Pause => Down(Key.Escape);
        public static bool Restart => Down(Key.R);
        public static bool Crouch => Down(Key.C);
        public static bool Ability => Down(Key.V);
        public static bool Whistle => Down(Key.T);
        public static bool Slot1 => Down(Key.Digit1) || Down(Key.Numpad1);
        public static bool Slot2 => Down(Key.Digit2) || Down(Key.Numpad2);
        /// <summary>True on the frame the right mouse button went down.</summary>
        public static bool SecondaryDown => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

        /// <summary>True on the frame the left mouse button or a finger went up.</summary>
        public static bool PointerUp
        {
            get
            {
                var m = Mouse.current;
                if (m != null && m.leftButton.wasReleasedThisFrame) return true;
                var t = Touchscreen.current;
                return t != null && t.primaryTouch.press.wasReleasedThisFrame;
            }
        }

        /// <summary>True when <see cref="PointerScreenPosition"/> means something: a mouse, or a finger on the screen.</summary>
        public static bool HasPointer
        {
            get
            {
                var t = Touchscreen.current;
                if (t != null && (t.primaryTouch.press.isPressed || t.primaryTouch.press.wasReleasedThisFrame)) return true;
                return Mouse.current != null && !Application.isMobilePlatform;
            }
        }

        /// <summary>True on the frame the left mouse button or a finger went down.</summary>
        public static bool PointerDown
        {
            get
            {
                var m = Mouse.current;
                if (m != null && m.leftButton.wasPressedThisFrame) return true;
                var t = Touchscreen.current;
                return t != null && t.primaryTouch.press.wasPressedThisFrame;
            }
        }

        /// <summary>Screen position (pixels) of the active touch, otherwise of the mouse.</summary>
        public static Vector2 PointerScreenPosition
        {
            get
            {
                var t = Touchscreen.current;
                if (t != null && (t.primaryTouch.press.isPressed || t.primaryTouch.press.wasPressedThisFrame || t.primaryTouch.press.wasReleasedThisFrame))
                    return t.primaryTouch.position.ReadValue();
                var m = Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
            }
        }
#else
        public static Vector2 Move
        {
            get
            {
                float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                float y = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
            }
        }

        public static bool Run => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        public static bool Interact => Input.GetKeyDown(KeyCode.E);
        public static bool Pause => Input.GetKeyDown(KeyCode.Escape);
        public static bool Restart => Input.GetKeyDown(KeyCode.R);
        public static bool Crouch => Input.GetKeyDown(KeyCode.C);
        public static bool Ability => Input.GetKeyDown(KeyCode.V);
        public static bool Whistle => Input.GetKeyDown(KeyCode.T);
        public static bool Slot1 => Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        public static bool Slot2 => Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
        /// <summary>True on the frame the right mouse button went down.</summary>
        public static bool SecondaryDown => Input.GetMouseButtonDown(1);

        /// <summary>True on the frame the left mouse button or a finger went up.</summary>
        public static bool PointerUp
        {
            get
            {
                if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Ended) return true;
                return Input.GetMouseButtonUp(0);
            }
        }

        /// <summary>True when <see cref="PointerScreenPosition"/> means something: a mouse, or a finger on the screen.</summary>
        public static bool HasPointer => Input.touchCount > 0 || (Input.mousePresent && !Application.isMobilePlatform);

        /// <summary>True on the frame the left mouse button or a finger went down.</summary>
        public static bool PointerDown
        {
            get
            {
                if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
                return Input.GetMouseButtonDown(0);
            }
        }

        /// <summary>Screen position (pixels) of the active touch, otherwise of the mouse.</summary>
        public static Vector2 PointerScreenPosition
        {
            get
            {
                if (Input.touchCount > 0) return Input.GetTouch(0).position;
                return Input.mousePosition;
            }
        }
#endif
    }
}
