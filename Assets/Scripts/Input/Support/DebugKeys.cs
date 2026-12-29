using UnityEngine.InputSystem;

namespace Prototype
{
    /// <summary>개발 · 플레이 테스트용 고정 키. 리바인드 대상이 아니라 장치를 바로 읽는다(그래서 입력 층에 있다).</summary>
    public static class DebugKeys
    {
        public const string PlayLogLabel = "F8";

        /// <summary>플레이 기록 창 여닫기.</summary>
        public static bool PlayLogPressed => Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame;

        public const string CaptureLabel = "F9";

        /// <summary>지금 화면 · 로그 · 게임 상태를 폴더 하나로 저장.</summary>
        public static bool CapturePressed => Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public const string CombatPanelLabel = "F10";

        /// <summary>전투 디버그 패널 여닫기.</summary>
        public static bool CombatPanelPressed => Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame;
#endif
    }
}
