using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>휴식 적용 결과 — 최종 회복 비율과 발동된 휴식 스크롤.</summary>
    public readonly struct RestOutcome
    {
        public float HealRatio { get; }
        public IReadOnlyList<ScrollData> UsedScrolls { get; }

        public RestOutcome(float healRatio, IReadOnlyList<ScrollData> usedScrolls)
        {
            HealRatio = healRatio;
            UsedScrolls = usedScrolls ?? Array.Empty<ScrollData>();
        }
    }

    /// <summary>
    /// 휴식 노드(모닥불 · 씬 없는 지도 휴식)의 규칙. 숫자는 스테이지 에셋(<see cref="RunStageData"/>)에 있다.
    /// 순수 함수라 씬 없이 검증한다(<c>RestRulesTests</c>).
    /// </summary>
    public static class RestRules
    {
        /// <summary>휴식 회복 비율 — 스테이지의 값 + 유산 제단 강화(<see cref="MetaRules.RestHealBonus"/>).</summary>
        public static float HealRatio(RestData rest, MetaProgression meta = null)
        {
            float baseRatio = rest != null ? rest.healRatio : 0f;
            MetaProgression source = meta ?? MetaProgression.Current;
            return baseRatio + MetaRules.RestHealBonus(source.LevelOf(MetaUpgrade.RestHeal));
        }

        /// <summary>휴식을 적용한다 — 휴식 스크롤을 발동하고 파티 전원의 체력을 회복한다.</summary>
        public static RestOutcome Apply(RunProgression run, RestData rest,
                                        IReadOnlyList<PartyMemberData> roster,
                                        MetaProgression meta = null)
        {
            if (run == null) return new RestOutcome(0f, Array.Empty<ScrollData>());

            List<ScrollData> used = run.FireScrolls(ScrollTrigger.Rest);
            float heal = HealRatio(rest, meta);
            run.Party.ChangeHp(heal, roster);
            return new RestOutcome(heal, used);
        }
    }
}
