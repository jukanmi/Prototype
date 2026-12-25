using UnityEngine.InputSystem;

namespace Prototype
{
    /// <summary>
    /// 전면 창의 넘기기 · 취소. 조작 컨트롤러가 없는 씬(지도)에서도 눌린다.
    /// 컨트롤러가 있으면 그쪽 바인딩을 따르고, 없으면 기본 키(Enter · F · ESC, 게임패드 A · Y · B)를 본다.
    /// </summary>
    public static class MenuKeys
    {
        public static bool ConfirmPressed
        {
            get
            {
                if (PlayerInputController.Instance != null) return PlayerInputController.Instance.MenuConfirmPressed;
                Keyboard k = Keyboard.current;
                Gamepad g = Gamepad.current;
                return (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame
                                      || k.fKey.wasPressedThisFrame))
                       || (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame));
            }
        }

        public static bool CancelPressed
            => PlayerInputController.Instance != null
                ? PlayerInputController.Instance.CancelPressed
                : (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || GamepadCancelPressed;

        /// <summary>
        /// 게임패드 B. 키 변경 대기 중에는 액션 맵이 전부 꺼져 있어 버튼을 직접 본다.
        /// </summary>
        public static bool GamepadCancelPressed
            => Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        /// <summary>키 변경에 들어갈 수 있는 키를 하나라도 쥐고 있는가.</summary>
        public static bool AnyKeyHeld => Keyboard.current != null && Keyboard.current.anyKey.isPressed;

        /// <summary>
        /// 조작 컨트롤러가 없는 타이틀의 세로 이동. 이번 프레임에 위를 눌렀으면 -1, 아래면 +1, 아니면 0.
        /// </summary>
        public static int VerticalStep
        {
            get
            {
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) return Used(false, -1);
                    if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) return Used(false, 1);
                }

                Gamepad g = Gamepad.current;
                if (g != null)
                {
                    if (g.dpad.up.wasPressedThisFrame || g.leftStick.up.wasPressedThisFrame) return Used(true, -1);
                    if (g.dpad.down.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame) return Used(true, 1);
                }

                return 0;
            }
        }

        private static int Used(bool gamepad, int step)
        {
            ActiveInput.Remembered = gamepad;
            return step;
        }
    }
}
