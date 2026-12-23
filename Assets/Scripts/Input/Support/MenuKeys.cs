using UnityEngine.InputSystem;

namespace Prototype
{
    /// <summary>
    /// 전면 창의 넘기기 · 취소. 조작 컨트롤러가 없는 씬(지도)에서도 눌린다.
    /// 컨트롤러가 있으면 그쪽 바인딩을 따르고, 없으면 기본 키(Enter · F · ESC)를 본다.
    /// </summary>
    public static class MenuKeys
    {
        public static bool ConfirmPressed
        {
            get
            {
                if (PlayerInputController.Instance != null) return PlayerInputController.Instance.MenuConfirmPressed;
                Keyboard k = Keyboard.current;
                return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame
                                     || k.fKey.wasPressedThisFrame);
            }
        }

        public static bool CancelPressed
            => PlayerInputController.Instance != null
                ? PlayerInputController.Instance.CancelPressed
                : Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }
}
