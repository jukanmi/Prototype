using UnityEditor;
using UnityEngine;

namespace Prototype.EditorTools
{
    /// <summary>
    /// 플레이 중에 유물 교체 창을 바로 여는 확인용 메뉴. 등록된 유물이 한도보다 적어도 창을 볼 수 있게
    /// 모자란 만큼 가짜 유물로 채운다 — 가짜는 에셋이 아니라 그 런에만 있다.
    /// </summary>
    public static class RelicCheats
    {
        private const string Menu = "Prototype/확인용 - 유물 교체 창 열기 (플레이 중)";

        [MenuItem(Menu, true)]
        private static bool CanOpen() => Application.isPlaying && !GameplayModal.IsOpen;

        [MenuItem(Menu)]
        private static void Open()
        {
            RelicCatalog catalog = RelicCatalog.Get();
            int max = catalog != null && catalog.MaxHeld > 0 ? catalog.MaxHeld : 5;

            RunProgression run = RunProgression.Current;
            while (run.Relics.Count < max) run.AddRelic(Fake(run.Relics.Count));

            RelicSwapWindow.Open(Fake(max), result => Debug.Log($"[RelicCheats] 교체 창 결과 — {result}"));
        }

        private static RelicData Fake(int i)
        {
            var stat = (RelicStat)(i % 3);
            float percent = 0.05f * (i + 1);

            var relic = ScriptableObject.CreateInstance<RelicData>();
            relic.relicName = $"확인용 유물 {i + 1}";
            relic.rarity = (RelicRarity)(i % 5);
            relic.description = $"확인용. {stat} {percent:+0%}";
            relic.bonuses.Add(new RelicBonus { stat = stat, percent = percent });
            return relic;
        }
    }
}
