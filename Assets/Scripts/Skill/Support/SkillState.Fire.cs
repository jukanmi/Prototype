// SkillState — 타격을 실제로 내보낸다. 근접 상자 · 부채꼴 · 장판 · 투사체.

using System;
using UnityEngine;

namespace Prototype
{
    public partial class SkillState
    {
        private void FireNextHit()
        {
            if (nextHitIndex >= HitCount) return;

            if (nextHitIndex == 0) CombatDebugSink.Current?.ActivateAction(this);

            // 타수는 첫 타 순간에 한 번만 정한다. 치는 도중 대상이 내려앉아도 줄지 않는다.
            if (nextHitIndex == 0 && data.aerialBonusHits > 0 && TargetIsAerial)
                bonusHits = data.aerialBonusHits;

            ctx.hitIndex = nextHitIndex;
            HitData hit = data.hitDataList[Mathf.Min(nextHitIndex, data.hitDataList.Count - 1)];

            // 카드가 실어 보낸 배율(황금 카드)을 곱한다.
            // 넉백은 건드리지 않는다 — 황금은 데미지만 키우는 물건이라, 밀어내는 힘까지
            // 커지면 콤보 연계 거리가 카드 등급에 따라 달라져 체인이 무너진다.
            hit.damageData.damage *= ctx.DamageScale;
            hit.damageData.label = data.skillName;

            bool last = nextHitIndex == HitCount - 1;

            // 시전자 이동 (일섬 파고들기, 백스탭, 돌진 등).
            // stepDistance가 지정되어 있으면 그 거리만큼 이동하고,
            // 레거시 호환으로 stepDistance == 0이어도 fixedOrigin 첫 타면 기존처럼 판정 깊이만큼 파고든다.
            float stepDist = hit.stepDistance;
            if (Mathf.Approximately(stepDist, 0f) && hit.fixedOrigin && nextHitIndex == 0)
                stepDist = CastRange(in hit).z;

            // 앞으로 파고드는 타는 옮긴 뒤 때리고, 물러나는 타(백스탭)는 때린 뒤 옮긴다 —
            // 먼저 물러나면 판정이 그만큼 뒤에서 열려 노린 적에게 안 닿는다.
            if (stepDist > 0.001f) StepCaster(stepDist);

            if (data.IsRanged) LaunchProjectile(in hit);
            else
                VictimEffects.Strike(data, in ctx, () =>
                {
                    if (TryOverrideHit(in hit)) return;
                    if (IsAreaCaster) FireArea(in hit);
                    else FireMelee(in hit);
                });

            if (stepDist < -0.001f) StepCaster(stepDist);

            // 돌진은 판정과 <b>같은 프레임</b>에 나가야 베고 지나가는 그림이 된다.
            // 타격보다 먼저 내면 선딜 동안 대상을 지나쳐 히트박스가 허공에서 열린다.
            if (last) ApplyLastHitEffects();

            // 전용 연출은 이동 · 판정이 다 끝난 뒤에 — 일섬 궤적이 도착점을 알아야 한다.
            fx?.OnHit(nextHitIndex);

            BattleLog.Log(LogCategory.Skill,
                $"  └ {data.skillName} {nextHitIndex + 1}/{HitCount}타 발동 (t={timer:0.##}s)", ctx.caster);

            nextHitIndex++;
            nextHitTime = HitTimeOf(nextHitIndex);
            if (last) CombatDebugSink.Current?.RecoverAction(this);
        }

        /// <summary>판정을 대신 치는 효과가 있으면 그쪽에 맡긴다.</summary>
        private bool TryOverrideHit(in HitData hit)
        {
            if (data.effects == null) return false;

            SkillVfx style = data.vfx.AsSkill();
            for (int i = 0; i < data.effects.Count; i++)
                if (data.effects[i] is IHitOverride instead && instead.TryStrike(in ctx, in hit, in style)) return true;
            return false;
        }

        /// <summary>시전자를 옮긴다. 양수면 전방/대상 방향, 음수면 후방(백스탭). 벽 앞에서 멈춘다.</summary>
        private void StepCaster(float stepDist)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return;

            Vector3 baseDir = phys.Facing;
            if (ctx.target != null && ctx.target.Physics != null)
            {
                Vector3 toTarget = ctx.target.Physics.GroundPosition - phys.GroundPosition;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f)
                    baseDir = toTarget.normalized;
            }

            Vector3 moveDir = stepDist > 0f ? baseDir : -baseDir;
            float targetDistance = Mathf.Abs(stepDist);

            // 밀어내는 게 아니라 건너뛴다. 충격량으로 파고들면 솔버가 시전자 몸으로
            // 적을 같이 밀어버린다 — 베고 지나가는 그림이 아니라 밀고 가는 그림이 된다.
            float toWall = WallFinder.DistanceToWall(phys.GroundPosition, moveDir, phys.WallMask);
            float step = Mathf.Min(targetDistance, Mathf.Max(0f, toWall - ctx.caster.HurtboxSize.z * 0.5f));

            // 전방 파고들기면 타겟을 보고, 후방 백스탭이면 시선(전방 타겟)을 유지한 채 뒤로 빠진다.
            if (stepDist > 0f)
                phys.Face(baseDir);

            phys.Teleport(phys.GroundPosition + moveDir * step, phys.Height);
            phys.ResetInertia();

            BattleLog.Log(LogCategory.Skill,
                $"  └ {data.skillName} {(stepDist > 0f ? "파고들기" : "백스탭")} {step:0.##} 유닛 (목표 {targetDistance:0.##})", ctx.caster);
        }

        /// <summary>
        /// 장판 — 시전 기준점 반경 안의 적을 한 번에 때린다.
        /// 반경은 <see cref="SkillData.radius"/>를 그대로 쓴다 —
        /// 조준 링 · 헛침 경고 · 시전 연출이 전부 같은 값을 그리고 있으므로
        /// 판정만 다른 기준을 쓰면 "보이는 곳과 맞는 곳"이 어긋난다.
        /// </summary>
        private void FireArea(in HitData hit)
        {
            Combat attacker = ctx.CasterCombat;
            if (attacker == null) return;

            SkillVfx style = data.vfx.AsSkill();
            float r = BlastRadius(in hit);

            // 띄운 대상은 발밑이 아니라 그 고도에서 터뜨린다. 발밑 구는 공중의 몸에 안 닿아
            // 공중 적을 노리는 장판(사슬 속박)이 정확히 고른 그 적을 헛친다. 지상 대상은 고도 0이라 그대로다.
            Vector3 center = ctx.Origin;
            if (ctx.target != null && ctx.target.Physics != null)
                center.y += ctx.target.Physics.Height;

            int hits = EffectUtil.AreaStrike(center, r, attacker, in hit, in style);

            if (hits == 0)
                BattleLog.Log(LogCategory.Skill,
                    $"  └ {data.skillName} 반경 {r:0.#} 안에 적 없음 — 헛침", ctx.caster);
        }

        /// <summary>근접 — 시전자에게 붙은 히트박스를 켠다. 부채꼴 스킬은 히트박스를 안 쓴다.</summary>
        private void FireMelee(in HitData hit)
        {
            if (hit.IsCone) { FireCone(in hit); return; }

            // impactOffset이 지정되어 있으면 시전자 앞이 아닌 대상 적 위치를 중심으로 BoxStrike를 친다.
            if (hit.HasTargetOrigin && ctx.target != null)
            {
                Combat attacker = ctx.CasterCombat;
                Physics phys = ctx.CasterPhysics;
                if (attacker != null && phys != null)
                {
                    Vector3 range = CastRange(in hit);
                    if (range == Vector3.zero && ctx.caster != null)
                        range = ctx.caster.HurtboxSize;
                    Vector3 center = GetTargetImpactCenter(in hit);
                    SkillVfx targetStyle = data.vfx.AsSkill();
                    EffectUtil.BoxStrike(center, range, phys.Facing, attacker, in hit, in targetStyle);
                    return;
                }
            }

            // 때리고 물러나는 타 — 몸에 붙은 히트박스를 쓰면 켜진 채 같이 물러나 뒤에 있던 적까지 긁는다.
            // 서 있던 자리 앞을 한 번에 때린다.
            if (hit.stepDistance < 0f && hit.HasCastRange)
            {
                Combat attacker = ctx.CasterCombat;
                Physics phys = ctx.CasterPhysics;
                if (attacker != null && phys != null)
                {
                    Vector3 range = CastRange(in hit);
                    Vector3 center = phys.GroundPosition + phys.Facing * (range.z * 0.5f)
                                     + Vector3.up * (AerialTargetHeight() * 0.5f);   // BoxStrike의 높이 기준에 맞춘다
                    SkillVfx stepStyle = data.vfx.AsSkill();
                    EffectUtil.BoxStrike(center, range, phys.Facing, attacker, in hit, in stepStyle);
                    return;
                }
            }

            // 고정 궤적 타격 — 시전자가 돌진으로 지나가도 시전 시작점 궤적에 남아 공간을 벤다.
            if (hit.fixedOrigin)
            {
                Combat attacker = ctx.CasterCombat;
                Physics phys = ctx.CasterPhysics;
                if (attacker != null && phys != null)
                {
                    Vector3 range = CastRange(in hit);
                    Vector3 center = castOrigin + phys.Facing * (range.z * 0.5f)
                                     + Vector3.up * (AerialTargetHeight() * 0.5f);   // BoxStrike의 높이 기준에 맞춘다
                    SkillVfx fixedStyle = data.vfx.AsSkill();
                    EffectUtil.BoxStrike(center, range, phys.Facing, attacker, in hit, in fixedStyle);
                    return;
                }
            }

            // 타격마다 다시 맞춘다. 시전 시작에 한 번만 올려 두면 시전자는 그대로 낙하하는데
            // 대상은 부양(airHitLift)으로 떠 있어서, 다단히트 뒤쪽 타가 아래에서 헛돈다.
            MatchTargetHeight();

            Attack box = ctx.caster != null ? ctx.caster.SkillAttack : null;
            if (box == null) return;

            if (box.Attacker == null && ctx.caster != null)
                box.Attacker = ctx.caster.Combat;

            // 히트박스는 스킬끼리 공유된다(SkillAttack). 켤 때마다 이번 스킬 색과 범위를 다시 실어 준다.
            // AsSkill()로 스킬 표시를 같이 넘겨야 평타보다 크게 그려진다.
            SkillVfx style = data.vfx.AsSkill();
            box.Begin(in hit, in style, CastRange(in hit));
        }

        /// <summary>
        /// 근접 — <b>전방 부채꼴</b>. 콜라이더로는 만들 수 없는 모양이라 직접 훑는다.
        /// 반지름은 범위 배수의 x를 쓴다(SkillData.castConeAngle 주석과 같은 규약).
        /// </summary>
        private void FireCone(in HitData hit)
        {
            Physics phys = ctx.CasterPhysics;
            Combat attacker = ctx.CasterCombat;
            if (phys == null || attacker == null) return;

            Vector3 origin = phys.GroundPosition;
            float radius = ConeRadius(in hit);

            // 모으기 기준점을 먼저 실어 둔다 — 넉백 방향과 Z 정렬이 전부 이 점을 본다.
            HitData swing = hit.pullAnchorRatio > 0f
                ? hit.WithOrigin(origin + phys.Facing.normalized * (radius * hit.pullAnchorRatio))
                : hit;

            SkillVfx style = data.vfx.AsSkill();
            int hits = EffectUtil.ConeStrike(origin, phys.Facing, radius, hit.castConeAngle,
                                             attacker, in swing, in style);

            if (hits == 0)
                BattleLog.Log(LogCategory.Skill,
                    $"  └ {data.skillName} 부채꼴 반지름 {radius:0.#} · {hit.castConeAngle:0}도 안에 적 없음 — 헛침",
                    ctx.caster);
        }

        /// <summary>부채꼴 반지름. 범위 배수의 x를 시전자 피격 가로폭에 곱한다.</summary>
        private float ConeRadius(in HitData hit)
        {
            if (ctx.caster == null) return 0f;
            return ctx.caster.HurtboxSize.x * hit.castRangeScale.x;
        }

        /// <summary>
        /// 이 타의 근접 히트박스 크기. 기획서는 범위를 <b>시전자 피격 범위의 배수</b>로 적으므로
        /// 여기서 실제 유닛으로 편다. 범위를 안 적은 타는 0 — 프리팹 모양 그대로 간다.
        ///
        /// 범위는 타별이다(연격 — 벨수록 위로 넓어진다).
        /// </summary>
        private Vector3 CastRange(in HitData hit)
        {
            if (ctx.caster == null) return Vector3.zero;

            if (!hit.HasCastRange) return Vector3.zero;

            Vector3 scale = hit.castRangeScale;
            Vector3 hurtbox = ctx.caster.HurtboxSize;

            return new Vector3(hurtbox.x * scale.x, hurtbox.y * scale.y, hurtbox.z * scale.z);
        }

        /// <summary>원거리 — 타격마다 투사체를 하나씩 쏜다.</summary>
        private void LaunchProjectile(in HitData hit)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null || ctx.caster == null) return;

            Projectile shot = UnityEngine.Object.Instantiate(data.projectile);

            // 전용 연출(마력 화살)이 탄을 대신 그리면 투사체 그림만 끈다. 판정 · 착탄 이펙트는 그대로.
            if (fx != null && fx.HidesProjectile) SkillFxSink.Current?.HideRenderers(shot.gameObject);

            // 히트박스 레이어를 그대로 물려받아야 충돌 매트릭스가 맞는다.
            int layer = ctx.caster.BasicAttack != null
                ? ctx.caster.BasicAttack.gameObject.layer
                : ctx.caster.gameObject.layer;

            SkillVfx style = data.vfx.AsSkill();

            // 원거리는 이동하지 않으므로 대상이 사거리 밖이면 아무 일도 없이 소멸한다.
            // 반경 기반 헛침 경고로는 안 잡히는 경우라 여기서 남긴다.
            if (ctx.target != null)
            {
                Vector3 gap = ctx.target.Physics.GroundPosition - phys.GroundPosition;
                gap.y = 0f;

                if (gap.magnitude > data.projectileRange)
                    BattleLog.Warn(LogCategory.Skill,
                        $"  └ {data.skillName} 사거리 밖 — 대상까지 {gap.magnitude:0.#} > 사거리 {data.projectileRange:0.#}. 투사체가 도중에 사라진다",
                        ctx.caster);
            }

            Vector3 from = shot.Muzzle(phys);
            Vector3 dir = AimDirection(phys, shot, from);
            // 범위를 적은 투사체(관통 연사)는 그 폭만큼 굵게 쓸고 지나간다. 이 탄 한 발에만 적용된다.
            if (hit.HasCastRange && shot.TryGetComponent(out SphereCollider ball))
                ball.radius = CastRange(in hit).x * 0.5f;

            HookVictimEffects(shot);

            shot.Launch(ctx.caster.Combat, in hit,
                        from, dir,
                        data.projectileSpeed, data.projectileRange, data.projectilePierce,
                        phys.WallMask, layer, in style, BlastRadius(in hit));
        }

        /// <summary>
        /// 맞은 적에게 거는 효과를 탄에 매단다. 시전이 끝난 뒤에 맞아도 걸려야 해서 상태가 아니라 탄이 들고 간다.
        /// </summary>
        private void HookVictimEffects(Projectile shot)
        {
            if (data.effects == null || !shot.TryGetComponent(out Attack hitbox)) return;

            SkillContext cast = ctx;
            for (int i = 0; i < data.effects.Count; i++)
                if (data.effects[i] is IVictimEffect effect)
                    hitbox.OnHit += victim => effect.OnHit(in cast, victim);
        }

        /// <summary>
        /// 대상 위치 기준 타격(BoxStrike)의 판정 중심 — 대상 위치 + 타별 impactOffset(대상 크기 배수).
        /// 높이는 BoxStrike의 판정(GroundPosition.y + Height * 0.5f)에 맞춘다. 대상이 없으면 ctx.Origin.
        /// </summary>
        private Vector3 GetTargetImpactCenter(in HitData hit)
        {
            if (ctx.target == null || ctx.target.Physics == null) return ctx.Origin;

            return ctx.target.Physics.GroundPosition
                 + Vector3.up * (ctx.target.Physics.Height * 0.5f)
                 + Vector3.Scale(hit.impactOffset, ctx.target.HurtboxSize);
        }

        /// <summary>
        /// 발사 방향(3D). 원거리는 제자리에서 쏘므로 <b>대상을 우선</b> 겨눈다 —
        /// 찍은 좌표를 그대로 쏘면 그 사이에 적이 움직인 만큼 빗나간다.
        ///
        /// 대상이 있으면 그 총구 높이로 오르내린다 — 띄운 적을 지상에서 쏘면 올려 쏴서 공중 콤보 마무리가
        /// 닿는다(아처 체인: 그물사격 → 상승 화살 → 연속 사격 → 강력 사격). 방향 · 바닥 좌표 조준은
        /// 수평이다 — 바닥 좌표로 기울이면 그 자리에서 땅에 박힌다.
        /// </summary>
        private Vector3 AimDirection(Physics phys, Projectile shot, Vector3 from)
        {
            Vector3 flat;

            if (ctx.targetInfo.type == TargetingType.Direction)
                flat = ctx.targetInfo.direction;
            else if (ctx.target != null && ctx.target.Physics != null)
                return shot.Muzzle(ctx.target.Physics) - from;
            else if (ctx.targetInfo.type == TargetingType.GroundPoint)
                flat = ctx.targetInfo.point - from;
            else
                flat = phys.Facing;

            flat.y = 0f;
            return flat;
        }
    }
}
