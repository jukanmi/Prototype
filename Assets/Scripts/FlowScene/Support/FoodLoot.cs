// 음식 — 체력 회복 수단. 전투 칸 클리어 보상으로 바닥에 떨어지고(ClearLoot), 상점에서도 산다(ShopWindow).
// 개수 뽑기(FoodRules)는 순수 함수, 회복(PartyHeal)은 모닥불과 같은 길(몸 → 기록 → 몸)을 탄다.

using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prototype
{
    /// <summary>추가로 더 떨어지는 음식 한 줄 — 이 확률로 이만큼 더.</summary>
    [Serializable]
    public struct FoodBonus
    {
        [Tooltip("이 줄이 뽑힐 확률(0~1).")]
        [Range(0f, 1f)] public float chance;

        [Tooltip("뽑히면 확정 개수에 더하는 개수.")]
        [Min(0)] public int extra;
    }

    /// <summary>
    /// 전투 칸 클리어 때 떨어지는 음식 — 개수 표와 하나당 회복량. <see cref="BattleSceneController"/>의 인스펙터에서 조절한다.
    /// </summary>
    [Serializable]
    public class FoodDropTable
    {
        [Tooltip("확정으로 떨어지는 개수.")]
        [Min(0)] public int guaranteed = 1;

        [Tooltip("추가 개수. 한 번 굴린 값으로 위에서부터 차례로 확률을 쌓아 하나만 고른다(겹치지 않는다).\n" +
                 "기본: 25% 1개 더 · 10% 2개 더 · 나머지 65%는 확정분만.")]
        public FoodBonus[] bonuses =
        {
            new FoodBonus { chance = 0.25f, extra = 1 },
            new FoodBonus { chance = 0.10f, extra = 2 },
        };

        [Tooltip("하나 먹으면 파티 전원이 회복하는 체력(최대 체력 대비 비율). 모닥불과 같은 방식이다.")]
        [Range(0f, 1f)] public float healRatio = 0.2f;
    }

    // ══ FoodRules ═══════════════════════════════════════════

    /// <summary>떨어질 음식 개수. 순수 함수라 씬 없이 검증한다(<c>FoodRulesTests</c>).</summary>
    public static class FoodRules
    {
        /// <param name="roll">[0, 1) 사이 난수 하나.</param>
        public static int DropCount(FoodDropTable table, float roll)
        {
            if (table == null) return 0;

            int count = Mathf.Max(0, table.guaranteed);
            if (table.bonuses == null) return count;

            float acc = 0f;
            foreach (FoodBonus b in table.bonuses)
            {
                acc += Mathf.Max(0f, b.chance);
                if (roll < acc) return count + Mathf.Max(0, b.extra);
            }

            return count;
        }
    }

    // ══ PartyHeal ═══════════════════════════════════════════

    /// <summary>
    /// 몸이 서 있는 방에서 파티 전원을 회복한다 — 모닥불(<see cref="NodeSceneController.Rest"/>)과 같은 길이다.
    /// 몸 → 기록(<see cref="PartyState.Capture"/>), 기록을 바꾸고(<see cref="PartyState.ChangeHp"/>),
    /// 기록 → 몸(<see cref="PartyAssembler.RestoreFromRecord"/>). 죽은 동료는 그대로 죽어 있다.
    /// </summary>
    public static class PartyHeal
    {
        public static void Apply(float ratio)
        {
            if (ratio <= 0f) return;

            RunProgression run = RunProgression.Current;

            // 비활성까지 본다 — 주인공을 못 찾으면 동료 기록까지 통째로 못 찍는다(BattleSceneController와 같은 이유).
            Player[] found = Object.FindObjectsByType<Player>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found.Length > 0) run.Party.Capture(found[0]);

            IReadOnlyList<PartyMemberData> roster =
                GameManager.Instance != null && GameManager.Instance.Loadout != null
                    ? GameManager.Instance.Loadout.Members
                    : null;
            run.Party.ChangeHp(ratio, roster);

            PartyAssembler assembler = Object.FindAnyObjectByType<PartyAssembler>();
            if (assembler != null) assembler.RestoreFromRecord();
        }
    }
}
