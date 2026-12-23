using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 몸 하나에 보유 유물과 스크롤의 효과를 건다. <b>아무것도 안 걸렸을 때의 값</b>을 기억해 두고 매번 거기서 다시 계산하므로
    /// 몇 번을 불러도 겹쳐 쌓이지 않는다. 표(<see cref="PlayerData"/> · <see cref="PartyMemberData"/>)가 적용된 뒤에 만들 것.
    /// </summary>
    public class RelicBody
    {
        /// <summary>동작 빠르기의 바닥. 0이면 공격이 영영 안 끝난다.</summary>
        public const float MinPace = 0.1f;

        private readonly Entity body;
        private readonly float maxHealth;
        private readonly float attackPower;
        private readonly float moveSpeed;
        private readonly float dashCooldown;

        public RelicBody(Entity body)
        {
            this.body = body;
            maxHealth = body.Combat.Health.MaxValue;
            attackPower = body.Stats.GetValue(StatType.AttackPower);
            moveSpeed = body.Stats.GetValue(StatType.MoveSpeed);
            dashCooldown = body.Stats.GetValue(StatType.DashCooldown);
        }

        /// <param name="run">스크롤 효과를 읽는 곳. 비우면 유물만 건다.</param>
        /// <param name="extraMaxHealth">최대 체력에 비율보다 먼저 더하는 양.</param>
        public void Apply(IReadOnlyList<RelicData> held, RunProgression run = null, float extraMaxHealth = 0f)
        {
            if (body == null) return;   // 씬이 내려가는 중이다

            // 유물과 스크롤은 둘 다 기본값 대비라 서로 곱하지 않고 더한다.
            float Scale(RelicStat relic, ScrollStat? scroll = null)
                => Math.Max(0f, 1f + RelicRules.TotalPercent(held, relic) +
                                (run != null && scroll.HasValue ? run.ScrollTotal(scroll.Value) : 0f));

            body.Stats.Set(StatType.AttackPower, attackPower * Scale(RelicStat.AttackPower, ScrollStat.AttackPower));
            body.Stats.Set(StatType.MoveSpeed, moveSpeed * Scale(RelicStat.MoveSpeed, ScrollStat.MoveSpeed));

            float dash = run != null ? run.ScrollTotal(ScrollStat.DashCooldown) : 0f;
            body.Stats.Set(StatType.DashCooldown, dashCooldown * Math.Max(0f, 1f + dash));

            body.AttackSpeedScale = Math.Max(MinPace, 1f + (run != null ? run.ScrollTotal(ScrollStat.AttackSpeed) : 0f));

            // 최대 체력이 0이 되면 살아 있는 채로 체력이 빈다.
            SetMaxHealth(Math.Max(1f, (maxHealth + extraMaxHealth) * Scale(RelicStat.MaxHealth)));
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
    }
}
