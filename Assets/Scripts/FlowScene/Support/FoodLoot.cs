// 음식 회복 — 씬에 서 있는 파티 전원을 회복한다.
// 개수 뽑기(FoodRules)는 Progression/Support/FoodRules.cs에 있다.

using System.Collections.Generic;

namespace Prototype
{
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
