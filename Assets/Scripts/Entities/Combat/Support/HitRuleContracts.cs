// 피격 규칙의 계약 — 기획 "전투 조작, 판정 및 상태 규칙" 1 · 2 · 3 · 4장. 구현도 호출부도 아직 없다.
// 끼울 자리: 타격을 받는 Combat.Hit, 밀림 거리를 정하는 Combat.Impact, 무적 시간을 재는 DefenseWindows, 가드를 깎는 GuardMeter.
namespace Prototype
{
    /// <summary>몬스터의 무게 등급. 밀림 · 띄움 배율이 이것으로 갈린다.</summary>
    public enum WeightClass
    {
        /// <summary>밀림 1.0배, 띄움 1.0배.</summary>
        Standard,

        /// <summary>밀림 1.5배, 띄움 1.3배.</summary>
        Light,

        /// <summary>강인도를 가진 적. 밀림 0.3배, 띄우기 불가. 그로기 동안에는 정상으로 띄워지고 벽에 부딪힌다.</summary>
        Tough,
    }

    /// <summary>
    /// 피격 규칙. 판단만 하고 상태를 들지 않는다 — 시간을 재고 적용하는 건 <see cref="Combat"/> 쪽 몫이다.
    /// </summary>
    public interface IHitRules
    {
        /// <summary>맞은 뒤 이어지는 무적(초). 플레이어만 0.5, 나머지는 0.</summary>
        float InvulnAfterHit(bool isPlayer);

        /// <summary>이 타격이 지금 상태의 몸에 닿는가. 공중에 뜬 적은 지상 평타에 안 맞는다.</summary>
        bool CanHit(in HitData hit, CombatState victimState);

        /// <summary>밀림 배율.</summary>
        float PushScale(WeightClass weight, bool guardBroken);

        /// <summary>띄움 배율. 0이면 띄울 수 없다.</summary>
        float LaunchScale(WeightClass weight, bool guardBroken);

        /// <summary>공중에서 너무 많이 맞아 강제로 떨어뜨려야 하는가. 기준은 <see cref="CombatStateRules.MaxAirHit"/>.</summary>
        bool ShouldForceDrop(int airHitCount);

        /// <summary>대시 패링에 성공했을 때 공격한 적이 잃는 강인도. 기획 35.</summary>
        float ParryGuardDamage { get; }
    }
}
