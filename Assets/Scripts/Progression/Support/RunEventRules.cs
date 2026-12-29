using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    // ══ RunEventRules ═══════════════════════════════════════════

    /// <summary>이벤트 후보 선택과 선택지 판단. 순수 함수라 씬 없이 검증한다.</summary>
    public static class RunEventRules
    {
        /// <summary>null을 제외한 후보 중 하나를 고른다. 후보가 없거나 <paramref name="roll"/>이 null이면 null.</summary>
        public static RunEventData Pick(IReadOnlyList<RunEventData> candidates, Func<float> roll)
        {
            if (candidates == null || roll == null) return null;

            var pool = new List<RunEventData>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i] != null) pool.Add(candidates[i]);

            if (pool.Count == 0) return null;

            int index = Mathf.Clamp((int)(roll() * pool.Count), 0, pool.Count - 1);
            return pool[index];
        }

        /// <summary>
        /// 고를 수 있는가. <b>골드가 모자라면 막는다</b> — 반만 내고 결과를 다 받는 것도,
        /// 결과만 받고 한 푼도 안 내는 것도 둘 다 공짜가 된다.
        /// </summary>
        public static bool CanChoose(in RunEventChoice choice, int gold)
            => choice.goldDelta >= 0 || gold >= -choice.goldDelta;

        /// <summary>
        /// 스킬을 지우는 선택지인데 지울 스킬이 없는가. 싸움은 이긴 뒤에 지우므로 미리 막지 않는다.
        /// </summary>
        public static bool LacksSkillToRemove(in RunEventChoice choice, RunProgression run)
            => choice.removeSkill && !choice.fight && !run.HasSkills;

        /// <summary>
        /// 선택지를 적용한다. 고를 수 없으면 <b>아무것도 안 바꾸고</b> 거짓이다.
        ///
        /// 스킬은 <paramref name="pool"/>에서 하나를 뽑는다.
        /// 스킬 삭제(<see cref="RunEventChoice.removeSkill"/>)는 여기서 안 한다 — 어느 것을 지울지 플레이어가 창에서 고른다.
        /// 모집단이 비어 있으면 스킬만 빠지고 나머지는 적용된다 — 표 배선이 빠진 것이지
        /// 플레이어가 고른 것을 되돌릴 이유는 아니다.
        /// </summary>
        public static bool Apply(in RunEventChoice choice, RunProgression run,
                                 IReadOnlyList<PartyMemberData> roster,
                                 IReadOnlyList<SkillData> pool, Func<float> roll,
                                 out SkillData granted)
        {
            granted = null;
            if (run == null || !CanChoose(in choice, run.Gold)) return false;

            if (choice.goldDelta > 0) run.AddGold(choice.goldDelta);
            else if (choice.goldDelta < 0) run.TrySpendGold(-choice.goldDelta);

            run.Party.ChangeHp(choice.hpDelta, roster);

            if (choice.scrolls != null)
                foreach (ScrollData s in choice.scrolls) run.AddScroll(s);

            if (choice.grantSkill && roll != null)
            {
                List<SkillOffer> offers = SkillOfferRules.Build(pool, 1, roll);
                if (offers.Count > 0) granted = run.AcquireSkill(offers[0]);
            }

            return true;
        }

        /// <summary>결과 글이 비었을 때 대신 적는 수치 요약. 아무 변화도 없으면 "아무 일도 없었다".</summary>
        public static string Summary(in RunEventChoice choice)
        {
            var parts = new List<string>(3);

            if (choice.goldDelta != 0) parts.Add($"골드 {choice.goldDelta:+#;-#}");
            if (!Mathf.Approximately(choice.hpDelta, 0f)) parts.Add($"체력 {choice.hpDelta:+0%;-0%}");
            if (choice.grantSkill) parts.Add("스킬 1개");

            if (choice.removeSkill) parts.Add("스킬 1개 삭제");

            if (choice.scrolls != null)
                foreach (ScrollData s in choice.scrolls)
                    if (s != null) parts.Add(s.Label);

            return parts.Count > 0 ? string.Join(" · ", parts) : "아무 일도 없었다";
        }
    }
}
