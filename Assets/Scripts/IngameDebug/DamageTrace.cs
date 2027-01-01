using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 피해 한 번의 계산 기록. <see cref="Combat.TakeDamage"/>가 <b>실제로 쓴 값</b>을 그대로 담는다.
    /// 공격력 · 계수 · 강화 · 피해 증가는 <see cref="Raw"/>에 이미 하나로 곱해져 들어와서 <see cref="Coefficient"/>로 되짚는다.
    /// </summary>
    internal readonly struct DamageTrace
    {
        internal readonly string Label;
        internal readonly string Attacker;
        internal readonly string Victim;
        internal readonly bool HitsEnemy;

        /// <summary>때린 쪽의 지금 공격력. 때린 쪽이 없는 피해(독 · 함정)는 0이다.</summary>
        internal readonly float AttackPower;
        internal readonly float Raw;
        internal readonly ToughnessState Toughness;
        internal readonly bool Critical;
        internal readonly float CriticalChance;
        internal readonly float CriticalScale;
        internal readonly float TakenScale;
        internal readonly int Final;
        internal readonly float Absorbed;
        internal readonly float HealthLost;

        internal DamageTrace(Combat attacker, Combat victim, in DamageData data, in DamageRequest request,
                             in DamageResult result, float absorbed, float healthLost)
        {
            Entity from = attacker != null ? attacker.Owner : null;
            Label = !string.IsNullOrEmpty(data.label) ? data.label : "기타";
            Attacker = attacker != null ? CleanName(attacker.name) : "-";
            Victim = CleanName(victim.name);
            HitsEnemy = victim.Owner != null && victim.Owner.Faction == Faction.Enemy;
            AttackPower = from != null ? from.Stats.GetValue(StatType.AttackPower) : 0f;
            Raw = request.attack * request.coefficient;
            Toughness = request.toughness;
            Critical = result.Critical;
            CriticalChance = request.criticalChance;
            CriticalScale = DamageFormula.CriticalScale(result.Critical, request.criticalBonus);
            TakenScale = request.takenScale;
            Final = result.Amount;
            Absorbed = absorbed;
            HealthLost = healthLost;
        }

        /// <summary>실효 계수 = 원본 ÷ 공격력. 스킬 강화와 주는 피해 배율까지 들어 있다.</summary>
        internal float Coefficient => AttackPower > 0f ? Raw / AttackPower : 0f;

        internal float GroggyScale => DamageFormula.GroggyScale(Toughness);
        internal float AfterGroggy => Raw * GroggyScale;
        internal float AfterCritical => AfterGroggy * CriticalScale;
        internal float AfterTaken => AfterCritical * TakenScale;

        /// <summary>남은 체력보다 많이 들어가 버려진 양.</summary>
        internal float Overkill => Mathf.Max(0f, Final - Absorbed - HealthLost);

        internal string Source => AttackPower > 0f ? $"ATK {AttackPower:0.##} × 실효 계수 {Coefficient * 100f:0.#}%" : "고정 피해";

        internal string ToughnessName
            => Toughness == ToughnessState.Broken ? "그로기" : Toughness == ToughnessState.Guarded ? "강인도 남음" : "강인도 없음";

        internal string CriticalName
            => CriticalChance <= 0f ? "치명타 없음" : $"{(Critical ? "치명타" : "치명타 실패")} (확률 {CriticalChance * 100f:0.#}%)";

        internal string Outcome
            => (Absorbed > 0f ? $"보호막 -{Absorbed:0.#}   " : "") + $"HP -{HealthLost:0.#}" +
               (Overkill > 0f ? $"   초과 {Overkill:0.#}" : "");

        public override string ToString()
            => $"{Label}  {Attacker} → {Victim}  |  {Source} = {Raw:0.##}  × G {GroggyScale:0.##} ({ToughnessName})" +
               $"  × C {CriticalScale:0.##}  × V {TakenScale:0.##}  = {AfterTaken:0.##} → {Final}  |  {Outcome}";

        private static string CleanName(string name) => name.Replace("(Clone)", "").Trim();
    }
}
