using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 몸 하나에 보유 유물의 효과를 건다. <b>유물이 없을 때의 값</b>을 기억해 두고 매번 거기서 다시 계산하므로
    /// 몇 번을 불러도 겹쳐 쌓이지 않는다. 표(<see cref="PlayerData"/> · <see cref="PartyMemberData"/>)가 적용된 뒤에 만들 것.
    /// </summary>
    public class RelicBody
    {
        private readonly Entity body;
        private readonly float maxHealth;
        private readonly float attackPower;
        private readonly float moveSpeed;

        public RelicBody(Entity body)
        {
            this.body = body;
            maxHealth = body.Combat.Health.MaxValue;
            attackPower = body.Stats.GetValue(StatType.AttackPower);
            moveSpeed = body.Stats.GetValue(StatType.MoveSpeed);
        }

        public void Apply(IReadOnlyList<RelicData> held)
        {
            if (body == null) return;   // 씬이 내려가는 중이다

            body.Stats.Set(StatType.AttackPower, attackPower * Scale(held, RelicStat.AttackPower));
            body.Stats.Set(StatType.MoveSpeed, moveSpeed * Scale(held, RelicStat.MoveSpeed));

            // 최대 체력이 0이 되면 살아 있는 채로 체력이 빈다.
            SetMaxHealth(System.Math.Max(1f, maxHealth * Scale(held, RelicStat.MaxHealth)));
        }

        /// <summary>잔여 <b>비율</b>을 지킨다 — 런 기록(<see cref="PartyState"/>)이 비율이라, 양을 지키면 방을 옮길 때 체력이 바뀐다.</summary>
        private void SetMaxHealth(float value)
        {
            Energy health = body.Combat.Health;
            if (UnityEngine.Mathf.Approximately(health.MaxValue, value)) return;

            float ratio = health.Ratio;
            body.Combat.SetMaxHealth(value, refill: false);
            health.SetRatio(ratio);
        }

        private static float Scale(IReadOnlyList<RelicData> held, RelicStat stat)
            => 1f + RelicRules.TotalPercent(held, stat);
    }
}
