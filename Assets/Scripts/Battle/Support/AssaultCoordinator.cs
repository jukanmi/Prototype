using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 총공격 전담 조율기 — 게이지(<see cref="AssaultGauge"/>) · 최근 공격 대상 추적 ·
    /// 총공격 4슬롯 큐 생성 · 발동 가능 여부 판정(<see cref="AssaultRules"/>).
    /// 씬 실행기와 분리된 순수 클래스라 단위 테스트로 독립 검증한다.
    /// </summary>
    public sealed class AssaultCoordinator
    {
        private readonly AssaultGauge gauge;
        private readonly UnityEngine.Object logContext;

        /// <summary>가장 최근에 아군이 때린 적. 총공격은 이 대상만 노린다. 죽거나 사라지면 비운다.</summary>
        private Entity recentTarget;

        public AssaultCoordinator(UnityEngine.Object logContext = null)
        {
            this.logContext = logContext;
            gauge = new AssaultGauge(logContext);
        }

        public Energy Gauge => gauge.Gauge;

        /// <summary>게이지가 가득 찼는지. 적이 있는지, 주인공이 살아 있는지는 안 본다.</summary>
        public bool IsReady => gauge.IsReady;

        public void Tick(float dt, float chargeScale)
        {
            gauge.ChargeScale = Mathf.Max(0f, chargeScale);
            gauge.Tick(dt);
        }

        public void SpendGauge() => gauge.Spend();

        public void RewardParry(Combat defender) => gauge.RewardParry(defender);

        public bool RewardBasicHit(Combat attacker, Combat victim, int swing)
            => gauge.RewardBasicHit(attacker, victim, swing);

        public void TrackHit(Combat attacker, Combat victim)
        {
            if (attacker?.Owner?.Faction != Faction.Ally ||
                victim?.Owner?.Faction != Faction.Enemy || victim.IsDead) return;

            recentTarget = victim.Owner;
        }

        public void ClearTarget() => recentTarget = null;

        /// <summary>쓸 수 있는 최근 대상. 죽었거나 타게팅 불가면 null.</summary>
        public Entity RecentTargetOrNull()
        {
            Entity t = recentTarget;
            if (t == null || t.Combat == null || t.Combat.IsDead || !t.IsTargetable
                || !t.gameObject.activeInHierarchy)
            {
                recentTarget = null;
                return null;
            }

            return t;
        }

        /// <summary>
        /// 런의 총공격 4슬롯을 <see cref="CastRequest"/> 목록으로 조립한다.
        /// 합성 레벨(<see cref="SkillFusion"/>)은 데미지 배율로 실리고, 시전자가 없는 슬롯은 건너뛴다.
        /// </summary>
        public List<CastRequest> BuildQueue(RunProgression run, Func<Role, Ally> resolveCaster)
        {
            var requests = new List<CastRequest>(RunProgression.AssaultSlotCount);
            if (run == null || resolveCaster == null) return requests;

            Entity focus = RecentTargetOrNull();   // 없으면 스킬 자동 조준으로 폴백

            for (int i = 0; i < RunProgression.AssaultSlotCount; i++)
            {
                string name = run.AssaultSlots[i];
                if (name == null) continue;

                SkillData data = run.Resolve(name);
                Ally caster = data != null ? resolveCaster(data.role) : null;
                if (caster == null)
                {
                    BattleLog.Warn(LogCategory.Combo, $"총공격 슬롯 {i} 건너뜀 — {name}: 에셋 또는 시전자 없음", logContext);
                    continue;
                }

                requests.Add(new CastRequest(
                    caster,
                    data,
                    caster.AutoTarget(data),
                    SkillFusion.DamageMulFromCount(run.CountOf(name)),
                    bulletTime: true,
                    targetEntity: focus));
            }

            return requests;
        }

        /// <summary>
        /// 총공격 발동 가능 여부를 검사하고, 가능하면 실행할 <paramref name="requests"/>를 채워 돌려준다.
        /// 못 내면 그 이유(<see cref="AssaultBlock"/>)를 돌려주고 게이지는 건드리지 않는다.
        /// </summary>
        public AssaultBlock TryPrepareFire(bool running, bool heroDown, int aliveEnemies,
                                           RunProgression run, Func<Role, Ally> resolveCaster,
                                           out List<CastRequest> requests)
        {
            requests = null;
            AssaultBlock block = AssaultRules.CheckFire(running, heroDown, IsReady, aliveEnemies);

            // 슬롯은 나머지가 다 될 때만 지어 본다 — 시전자를 못 찾은 슬롯이 누를 때마다 경고를 남긴다.
            if (block == AssaultBlock.None)
            {
                List<CastRequest> built = BuildQueue(run, resolveCaster);
                block = AssaultRules.CheckQueue(built.Count);
                if (block == AssaultBlock.None) requests = built;
            }

            return block;
        }
    }
}
