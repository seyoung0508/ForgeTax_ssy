using UnityEngine;
using UnityEngine.InputSystem;

namespace Smithy
{
    /// <summary>
    /// 이 프로젝트는 새 Input System 전용(Active Input Handling = Input System Package)이다.
    /// 장치를 직접 읽어서 .inputactions 에셋 없이도 동작하게 했다.
    /// </summary>
    public static class GameInput
    {
        public static Vector2 PointerPosition =>
            Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        public static bool PrimaryDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool PrimaryHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool SecondaryDown => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

        public static bool ViewLeft => Pressed(Key.A) || Pressed(Key.LeftArrow);
        public static bool ViewRight => Pressed(Key.D) || Pressed(Key.RightArrow);
        public static bool View1 => Pressed(Key.Digit1);
        public static bool View2 => Pressed(Key.Digit2);
        public static bool View3 => Pressed(Key.Digit3);
        public static bool Cancel => Pressed(Key.Escape);
        public static bool Confirm => Pressed(Key.Enter) || Pressed(Key.NumpadEnter);
        public static bool Restart => Pressed(Key.R);

        static bool Pressed(Key key)
        {
            var kb = Keyboard.current;
            return kb != null && kb[key].wasPressedThisFrame;
        }
    }
}
