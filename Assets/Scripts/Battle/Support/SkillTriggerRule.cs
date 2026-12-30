using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>기획(<c>스킬 발동 규칙.docx</c>)의 발동 확률 보정 분류.</summary>
    public enum SkillTriggerCategory
    {
        /// <summary>시동기 (+4%p).</summary>
        Starter,
        /// <summary>유지기 (+2.5%p).</summary>
        Sustainer,
        /// <summary>마무리 (+0%p).</summary>
        Finisher,
    }

    /// <summary>
    /// <see cref="SkillData"/>에서 발동 분류와 쿨타임을 읽는 어댑터.
    ///
    /// 현재 <see cref="SkillData"/>(스킬 담당 폴더)에는 분류 · 쿨타임 필드가 아직 없어
    /// 옛 <see cref="AttackType"/>으로 임시 매핑하고 쿨타임은 0초를 돌려준다.
    /// 추후 <see cref="SkillData"/>에 정식 필드가 추가되면 이 클래스 두 줄만 바꾸면 된다.
    /// </summary>
    public static class SkillTriggerAdapter
    {
        public static SkillTriggerCategory CategoryOf(SkillData skill)
        {
            if (skill == null) return SkillTriggerCategory.Finisher;

            switch (skill.attackType)
            {
                case AttackType.Gather:
                case AttackType.Launcher:
                    return SkillTriggerCategory.Starter;
                case AttackType.Strike:
                    return SkillTriggerCategory.Sustainer;
                case AttackType.Push:
                default:
                    return SkillTriggerCategory.Finisher;
            }
        }

        public static float CooldownOf(SkillData skill) => 0f;
    }

    /// <summary>
    /// 평타 적중 시 스킬 하나의 발동 확률을 계산하는 전략 인터페이스.
    /// 발동 방식을 바꿀 때 이 인터페이스 구현체 파일 하나만 갈아 끼우면 된다.
    /// </summary>
    public interface ISkillTriggerRule
    {
        /// <param name="skill">판정 대상 스킬.</param>
        /// <param name="hitStage">평타 단계 인덱스(0=1타, 1=2타, 2=3타).</param>
        /// <param name="chanceScale">스크롤 · 버프 등이 거는 최종 확률 배율(1이면 그대로).</param>
        float ChanceOf(SkillData skill, int hitStage, float chanceScale);
    }

    /// <summary>
    /// <c>스킬 발동 규칙.docx</c> 기준 개별 확률 규칙:
    /// <c>(기본 발동 확률 + 분류 보정) × 평타 타수 배율 × 확률 배율</c>.
    /// 숫자는 <see cref="SkillTriggerBalance"/> 에셋에서 읽는다.
    /// </summary>
    public sealed class PerSkillTriggerRule : ISkillTriggerRule
    {
        private readonly Func<SkillData, SkillTriggerCategory> categoryOf;

        public PerSkillTriggerRule(Func<SkillData, SkillTriggerCategory> categoryOf = null)
        {
            this.categoryOf = categoryOf ?? SkillTriggerAdapter.CategoryOf;
        }

        public float ChanceOf(SkillData skill, int hitStage, float chanceScale)
        {
            if (skill == null || chanceScale <= 0f) return 0f;

            SkillTriggerBalance numbers = Balance.Get<SkillTriggerBalance>();
            float raw = (numbers.BaseChance + numbers.CategoryBonus(categoryOf(skill)))
                        * numbers.HitMultiplier(hitStage)
                        * chanceScale;
            return Mathf.Clamp01(raw);
        }
    }

    /// <summary>스킬 키별 발동 쿨타임 추적기. 순수 클래스라 씬 없이 검증한다.</summary>
    public sealed class SkillCooldownTracker
    {
        private readonly Dictionary<string, float> remaining = new Dictionary<string, float>();
        private readonly List<string> keysBuffer = new List<string>();

        public void Start(string key, float seconds)
        {
            if (string.IsNullOrEmpty(key) || seconds <= 0f) return;
            remaining[key] = seconds;
        }

        public bool IsOnCooldown(string key)
            => !string.IsNullOrEmpty(key) && remaining.TryGetValue(key, out float left) && left > 0f;

        public float Remaining(string key)
            => !string.IsNullOrEmpty(key) && remaining.TryGetValue(key, out float left) ? left : 0f;

        public void Tick(float dt)
        {
            if (dt <= 0f || remaining.Count == 0) return;

            keysBuffer.Clear();
            foreach (string key in remaining.Keys) keysBuffer.Add(key);

            for (int i = 0; i < keysBuffer.Count; i++)
            {
                string key = keysBuffer[i];
                float next = remaining[key] - dt;
                if (next <= 0f) remaining.Remove(key);
                else remaining[key] = next;
            }
        }

        public void Clear() => remaining.Clear();
    }
}
