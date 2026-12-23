using UnityEditor;
using UnityEngine;

namespace Prototype.EditorTools
{
    /// <summary>플레이 중에 스크롤을 바로 얻는 확인용 메뉴. 얻는 곳이 정해지기 전에도 효과를 볼 수 있게.</summary>
    public static class ScrollCheats
    {
        private const string Menu = "Prototype/확인용 - 스크롤 한 개씩 얻기 (플레이 중)";

        [MenuItem(Menu, true)]
        private static bool CanGive() => Application.isPlaying;

        [MenuItem(Menu)]
        private static void Give()
        {
            foreach (ScrollData s in ScrollCatalog.All()) RunProgression.Current.AddScroll(s);
        }
    }
}
