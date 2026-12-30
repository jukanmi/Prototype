using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 평타 적중 시 동료 스킬 발동 확률 규칙의 숫자(<c>스킬 발동 규칙.docx</c> 기준).
    /// 계산은 <see cref="PerSkillTriggerRule"/>이 한다.
    /// </summary>
    [CreateAssetMenu(fileName = "SkillTriggerBalance", menuName = "Prototype/Balance/Skill Trigger")]
    public class SkillTriggerBalance : BalanceAsset
    {
        [Header("기본 확률 · 분류 보정")]
        [Tooltip("스킬 기본 발동 확률(0.045 = 4.5%). 추후 아티팩트 · 기억보관소로 성장 가능.")]
        [Range(0f, 1f)] [SerializeField] private float baseChance = 0.045f;

        [Tooltip("시동기 분류 보정(+0.04 = +4%p).")]
        [Range(0f, 1f)] [SerializeField] private float starterBonus = 0.04f;

        [Tooltip("유지기 분류 보정(+0.025 = +2.5%p).")]
        [Range(0f, 1f)] [SerializeField] private float sustainerBonus = 0.025f;

        [Tooltip("마무리 분류 보정(+0.0 = +0%p).")]
        [Range(0f, 1f)] [SerializeField] private float finisherBonus = 0f;

        [Header("평타 타수 배율")]
        [Tooltip("1 · 2타 발동 확률 배율.")]
        [Min(0f)] [SerializeField] private float normalHitMultiplier = 1f;

        [Tooltip("3타 이상 발동 확률 배율(끊어 치기 방지).")]
        [Min(0f)] [SerializeField] private float thirdHitMultiplier = 1.5f;

        [Tooltip("3타 배율이 적용되는 평타 단계 인덱스(0=1타, 1=2타, 2=3타).")]
        [Min(0)] [SerializeField] private int thirdHitStageIndex = 2;

        public float BaseChance => baseChance;
        public float StarterBonus => starterBonus;
        public float SustainerBonus => sustainerBonus;
        public float FinisherBonus => finisherBonus;
        public float NormalHitMultiplier => normalHitMultiplier;
        public float ThirdHitMultiplier => thirdHitMultiplier;
        public int ThirdHitStageIndex => thirdHitStageIndex;

        public float CategoryBonus(SkillTriggerCategory category)
        {
            switch (category)
            {
                case SkillTriggerCategory.Starter:   return starterBonus;
                case SkillTriggerCategory.Sustainer: return sustainerBonus;
                case SkillTriggerCategory.Finisher:  return finisherBonus;
                default:                             return 0f;
            }
        }

        public float HitMultiplier(int hitStage)
            => hitStage >= thirdHitStageIndex ? thirdHitMultiplier : normalHitMultiplier;
    }
}
