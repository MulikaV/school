using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace HellSchool
{
    /// <summary>
    /// One place for all controls. Works with both the legacy Input Manager
    /// and the new Input System package, whichever backend the project uses.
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

        public static Vector2 Look
        {
            get
            {
                var m = Mouse.current;
                return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
            }
        }

        public static bool Run => Held(Key.LeftShift) || Held(Key.RightShift);
        public static bool CrouchToggle => Down(Key.C) || Down(Key.LeftCtrl);
        public static bool Interact => Down(Key.E);
        public static bool Ability => Down(Key.Q);
        public static bool FastForward => Held(Key.T);
        public static bool Pause => Down(Key.Escape);
        public static bool Restart => Down(Key.R);
        public static bool Help => Down(Key.F1) || Down(Key.H);
        public static bool ChooseLeo => Down(Key.Digit1) || Down(Key.Numpad1);
        public static bool ChooseZoe => Down(Key.Digit2) || Down(Key.Numpad2);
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

        public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        public static bool Run => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        public static bool CrouchToggle => Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl);
        public static bool Interact => Input.GetKeyDown(KeyCode.E);
        public static bool Ability => Input.GetKeyDown(KeyCode.Q);
        public static bool FastForward => Input.GetKey(KeyCode.T);
        public static bool Pause => Input.GetKeyDown(KeyCode.Escape);
        public static bool Restart => Input.GetKeyDown(KeyCode.R);
        public static bool Help => Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.H);
        public static bool ChooseLeo => Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        public static bool ChooseZoe => Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
#endif
    }
}
