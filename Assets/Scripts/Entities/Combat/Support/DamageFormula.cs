using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>기획 "기본 데미지 계산식"의 구현. 상태를 들지 않는다.</summary>
    public sealed class DamageFormula : IDamageFormula
    {
        public const float BonusPerSkillLevel = 0.3f;
        public const float CriticalMultiplier = 1.5f;
        public const float GuardedScale = 0.8f;

        /// <summary>계산식 문서의 값. 전투 규칙 문서는 1.5라 확인이 필요하다.</summary>
        public const float BrokenScale = 1.2f;

        /// <summary>전투 규칙 문서의 값. 스킬 목록은 +80%라 확인이 필요하다. 아직 부르는 곳이 없다.</summary>
        public const float WallBounceScale = 0.6f;

        /// <summary>10 × 0.45가 4.4999가 되어 내려가지 않게 하는 여유.</summary>
        private const float RoundingSlack = 0.0001f;

        public DamageResult Compute(in DamageRequest request, Func<float> roll) => Compute(in request, 1f, roll);

        public DamageResult ComputeWallBounce(in DamageRequest push, Func<float> roll)
            => Compute(in push, WallBounceScale, roll);

        private static DamageResult Compute(in DamageRequest r, float scale, Func<float> roll)
        {
            float raw = r.attack * r.coefficient * (1f + BonusPerSkillLevel * r.skillLevel) * (1f + r.damageBonus) * scale;

            // 패링 반격처럼 피해 없이 경직만 주는 타격은 0으로 남는다. 최소 1은 피해가 있는 타격에만 보장한다.
            if (raw <= 0f) return new DamageResult(0, false);

            bool critical = r.criticalChance > 0f && roll != null && roll() < r.criticalChance;
            float total = raw * GroggyScale(r.toughness) * CriticalScale(critical, r.criticalBonus) * r.takenScale;
            return new DamageResult(Round(total), critical);
        }

        public static float GroggyScale(ToughnessState toughness)
        {
            switch (toughness)
            {
                case ToughnessState.Guarded: return GuardedScale;
                case ToughnessState.Broken:  return BrokenScale;
                default:                     return 1f;
            }
        }

        public static float CriticalScale(bool critical, float bonus) => critical ? CriticalMultiplier + bonus : 1f;

        /// <summary>반올림하고 최소 1을 보장한다. <see cref="Mathf.Round"/>는 4.5를 4로 만들어서 안 쓴다.</summary>
        private static int Round(float value) => Mathf.Max(1, Mathf.FloorToInt(value + 0.5f + RoundingSlack));
    }
}
