using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 몸 하나에 보유 유물 · 스크롤 · 제단 강화의 효과를 건다. <b>아무것도 안 걸렸을 때의 값</b>을 기억해 두고 매번 거기서 다시 계산하므로
    /// 몇 번을 불러도 겹쳐 쌓이지 않는다. 표(<see cref="PlayerData"/> · <see cref="PartyMemberData"/>)가 적용된 뒤에 만들 것.
    /// </summary>
    public class BodyBonuses
    {
        /// <summary>동작 빠르기의 바닥. 0이면 공격이 영영 안 끝난다.</summary>
        public const float MinPace = 0.1f;

        private readonly Entity body;
        private readonly float maxHealth;
        private readonly float attackPower;
        private readonly float moveSpeed;
        private readonly float dashCooldown;

        public BodyBonuses(Entity body)
        {
            this.body = body;
            maxHealth = body.Combat.Health.MaxValue;
            attackPower = body.Stats.GetValue(StatType.AttackPower);
            moveSpeed = body.Stats.GetValue(StatType.MoveSpeed);
            dashCooldown = body.Stats.GetValue(StatType.DashCooldown);
        }

        /// <param name="run">스크롤 효과를 읽는 곳. 비우면 유물만 건다.</param>
        /// <param name="extraMaxHealth">최대 체력에 비율보다 먼저 더하는 양.</param>
        /// <param name="meta">제단 강화를 읽는 곳. 비우면 안 건다.</param>
        public void Apply(IReadOnlyList<RelicData> held, RunProgression run = null, float extraMaxHealth = 0f,
                          MetaProgression meta = null)
        {
            if (body == null) return;   // 씬이 내려가는 중이다

            // 유물 · 스크롤 · 제단은 전부 기본값 대비라 서로 곱하지 않고 더한다.
            float Scale(MetaUpgrade upgrade, RelicStat? relic = null, ScrollStat? scroll = null)
                => Math.Max(0f, 1f + (relic.HasValue ? RelicRules.TotalPercent(held, relic.Value) : 0f) +
                                (run != null && scroll.HasValue ? run.ScrollTotal(scroll.Value) : 0f) +
                                (meta != null ? meta.StatBonus(upgrade) : 0f));

            // 평타는 공격력 스탯을, 스킬은 배율을 읽는다. 같은 강화가 둘 다에 걸린다.
            float attack = Scale(MetaUpgrade.AttackPower, RelicStat.AttackPower, ScrollStat.AttackPower);
            body.Stats.Set(StatType.AttackPower, attackPower * attack);
            body.SkillDamageScale = attack;
            body.Stats.Set(StatType.MoveSpeed,
                           moveSpeed * Scale(MetaUpgrade.MoveSpeed, RelicStat.MoveSpeed, ScrollStat.MoveSpeed));
            body.Stats.Set(StatType.DashCooldown,
                           dashCooldown * Scale(MetaUpgrade.DashCooldown, scroll: ScrollStat.DashCooldown));

            body.AttackSpeedScale = Math.Max(MinPace, Scale(MetaUpgrade.AttackSpeed, scroll: ScrollStat.AttackSpeed));
            body.Combat.IncomingDamageScale = Scale(MetaUpgrade.Defense);

            // 최대 체력이 0이 되면 살아 있는 채로 체력이 빈다.
            SetMaxHealth(Math.Max(1f, (maxHealth + extraMaxHealth) * Scale(MetaUpgrade.MaxHealth, RelicStat.MaxHealth)));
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
