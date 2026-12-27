// 음식 — 체력 회복 수단. 전투 칸 클리어 보상으로 바닥에 떨어지고(ClearLoot), 상점에서도 산다(ShopWindow).
// 개수 뽑기(FoodRules)는 순수 함수, 회복(PartyHeal)은 모닥불과 같은 길(몸 → 기록 → 몸)을 탄다.

using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prototype
{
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
    /// 기록 → 몸(<see cref="PartyAssembler.RestoreFromRecord"/>).
    /// </summary>
    public static class PartyHeal
    {
        public static void Apply(float ratio)
        {
            if (ratio <= 0f) return;

            RunProgression run = RunProgression.Current;

            PartyBodies.Capture();

            IReadOnlyList<PartyMemberData> roster =
                GameManager.Instance != null && GameManager.Instance.Loadout != null
                    ? GameManager.Instance.Loadout.Members
                    : null;
            run.Party.ChangeHp(ratio, roster);

            PartyBodies.Restore();
        }
    }
}
