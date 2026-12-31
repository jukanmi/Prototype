// 피해 계산의 계약 — 기획 "기본 데미지 계산식". 구현도 호출부도 아직 없다.
// 끼울 자리: 때리는 쪽 배율을 곱하는 Combat.Attack, 받는 쪽 배율을 곱하는 Combat.TakeDamage, 벽에 튕기는 Combat.HandleWallHit.
using System;

namespace Prototype
{
    /// <summary>맞는 쪽의 강인도. 그로기 배율(G)이 이것으로 갈린다.</summary>
    public enum ToughnessState
    {
        /// <summary>강인도가 없는 적. G = 1.0.</summary>
        None,

        /// <summary>강인도가 남아 있다. G = 0.8.</summary>
        Guarded,

        /// <summary>강인도가 0이라 그로기다. G는 계산식 문서 1.2, 전투 규칙 문서 1.5로 갈려 확인이 필요하다.</summary>
        Broken,
    }

    /// <summary>피해 한 번을 계산하는 데 드는 값. 다단히트는 타마다 하나씩 만든다.</summary>
    public struct DamageRequest
    {
        /// <summary>ATK. 동료 스킬도 플레이어 공격력을 쓴다.</summary>
        public float attack;

        /// <summary>M. 강화하지 않은 이 타의 계수. 60%면 0.6.</summary>
        public float coefficient;

        /// <summary>L. 스킬 강화 레벨. 0이면 강화 없음, 레벨당 기본 계수의 +30%(단리).</summary>
        public int skillLevel;

        /// <summary>P. 유물 · 버프 스크롤이 주는 피해 증가의 합. +20%면 0.2.</summary>
        public float damageBonus;

        /// <summary>치명타 확률(0~1). 기본 0.05.</summary>
        public float criticalChance;

        /// <summary>치명타 배율 1.5에 더하는 값.</summary>
        public float criticalBonus;

        public ToughnessState toughness;

        /// <summary>V. 맞는 쪽이 받는 피해 배율. 보통 1.</summary>
        public float takenScale;
    }

    /// <summary>계산 결과. 피해 숫자를 띄우는 쪽이 치명타를 구분할 수 있게 함께 돌려준다.</summary>
    public readonly struct DamageResult
    {
        public int Amount { get; }
        public bool Critical { get; }

        public DamageResult(int amount, bool critical)
        {
            Amount = amount;
            Critical = critical;
        }
    }

    /// <summary>피해 계산식. <c>max(1, round(ATK × M(L) × (1 + P) × G × C × V))</c>.</summary>
    public interface IDamageFormula
    {
        /// <param name="roll">0 이상 1 미만을 돌려주는 난수원. 치명타를 타마다 따로 굴린다.</param>
        DamageResult Compute(in DamageRequest request, Func<float> roll);

        /// <summary>
        /// 벽 바운드 추가 피해. 전투 규칙 문서는 밀어낸 스킬 계수의 60%, 스킬 목록은 +80%라 확인이 필요하다.
        /// </summary>
        /// <param name="push">벽으로 밀어낸 그 타격.</param>
        DamageResult ComputeWallBounce(in DamageRequest push, Func<float> roll);
    }
}
