// 탱커(바운드) 전용 효과 — 양쪽 넉백과 강제 바운드.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 방패 파동 — 대상을 중심으로 왼쪽 적은 왼쪽으로, 오른쪽 적은 오른쪽으로 민다.
    /// 한가운데 선 적은 시전자 반대쪽으로 간다. 벽에 부딪히면 추가 피해를 받고 낮게 튕겨 오른다.
    /// </summary>
    [Serializable]
    public class SplitPushEffect : IHitOverride
    {
        [Tooltip("벽에 부딪힐 때의 추가 피해. 기획은 이 타 계수(75%)의 60%라 45%다.")]
        [SerializeField] private float wallDamage = 4.5f;
        [Tooltip("벽에서 튕겨 오르는 높이(유닛).")]
        [SerializeField] private float wallBounceHeight = 0.6f;
        [Tooltip("벽에서 안쪽으로 되밀리는 거리(유닛).")]
        [SerializeField] private float wallRebound = 1.5f;
        [SerializeField] private float wallStun = 0.45f;

        /// <summary>중심에서 이만큼도 안 떨어졌으면 한가운데로 친다.</summary>
        private const float CenterBand = 0.05f;

        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 center = MeleeRules.ImpactCenter(in ctx, in size);
            float away = center.x >= phys.GroundPosition.x ? 1f : -1f;

            var onWall = new HitData
            {
                damageData = new DamageData(wallDamage * ctx.DamageScale * ctx.CasterCombat.OutgoingDamageScale)
                {
                    label = "벽 충돌",
                },
                nextState = CombatState.AerialHit,
                mode = KnockbackMode.AwayFromCaster,
                pushDistance = wallRebound,
                airborneHeight = wallBounceHeight,
                capAirborne = true,
                hitStunDuration = wallStun,
            };

            foreach (Combat c in MageRules.LiveEnemies())
            {
                if (!MageRules.InBox(center, size, phys.Facing, c)) continue;

                float dx = c.Physics.GroundPosition.x - center.x;
                Vector3 dir = Vector3.right * (Mathf.Abs(dx) > CenterBand ? Mathf.Sign(dx) : away);

                // 넉백은 기준점의 반대쪽으로 나간다. 기준점을 바로 옆에 두면 방향이 정확히 좌우가 된다.
                HitData push = hit.WithOrigin(c.transform.position - dir);
                push.mode = KnockbackMode.AwayFromCaster;
                if (MageRules.StrikeBody(in ctx, c, in push, in style))
                    Bounce.AtWall(c, ctx.CasterCombat, dir, in onWall);
            }
            MeleeRules.StrikeProps(in ctx, center, size, in hit, in style);
            return true;
        }
    }

    /// <summary>
    /// 성채 투하 — 범위 안의 적을 전부 바닥에서 튕겨 올린다(높이는 그 타의 airborneHeight).
    /// 뜬 적은 먼저 바닥으로 꽂히고 추가 피해를 받는다.
    /// </summary>
    [Serializable]
    public class ForcedBounceEffect : IHitOverride
    {
        [Tooltip("뜬 적이 더 받는 피해. 기획 70%.")]
        [SerializeField] private float aerialBonusDamage = 7f;
        [Tooltip("뜬 적을 꽂는 세기. 이 높이까지 띄울 힘을 아래로 쓴다.")]
        [SerializeField] private float slamHeight = 6.666667f;

        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 center = MeleeRules.ImpactCenter(in ctx, in size);

            HitData slam = hit;
            slam.damageData.damage += aerialBonusDamage * ctx.DamageScale;
            slam.airborneHeight = -slamHeight;

            HitData rebound = hit;
            rebound.damageData.damage = 0f;   // 바닥 바운드 추가 피해는 위의 추가 피해와 겹치지 않는다
            rebound.canOtg = true;            // 닿는 순간 이미 쓰러진 상태다

            foreach (Combat c in MageRules.LiveEnemies())
            {
                if (!MageRules.InBox(center, size, phys.Facing, c)) continue;

                if (!Bounce.IsAirborne(c)) MageRules.StrikeBody(in ctx, c, in hit, in style);
                else if (MageRules.StrikeBody(in ctx, c, in slam, in style))
                    Bounce.AtFloor(c, ctx.CasterCombat, in rebound);
            }
            MeleeRules.StrikeProps(in ctx, center, size, in hit, in style);
            return true;
        }
    }

    /// <summary>탱커 · 전사의 대상 중심 상자 판정.</summary>
    internal static class MeleeRules
    {
        /// <summary>상자 안의 파괴물을 한 번씩 때린다. 한 타를 대신 치는 효과는 원래 판정을 건너뛰므로 직접 챙겨야 한다.</summary>
        public static void StrikeProps(in SkillContext ctx, Vector3 center, Vector3 size, in HitData hit, in SkillVfx style)
        {
            Vector3 facing = ctx.CasterPhysics.Facing;
            facing.y = 0f;
            Quaternion rot = facing.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity;

            // 먼저 다 모으고 때린다. 부서지면서 다른 판정을 부를 수 있다.
            var found = new Dictionary<IHittable, Vector3>();
            foreach (Collider other in UnityEngine.Physics.OverlapBox(center, size * 0.5f, rot,
                         UnityEngine.Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                IHittable prop = other.GetComponentInParent<IHittable>();
                if (prop != null && !(prop is Combat)) found[prop] = other.bounds.center;
            }

            HitData swing = hit.WithOrigin(center);
            foreach (KeyValuePair<IHittable, Vector3> prop in found)
                if (EffectUtil.StrikeProp(ctx.CasterCombat, prop.Key, in swing))
                    BattleVfxSink.Current?.Impact(new Vector3(prop.Value.x, 0f, prop.Value.z), 0.7f, facing, 0.55f, in style);
        }

        /// <summary>대상 중심. 대상이 없으면 시전자 바로 앞이다.</summary>
        public static Vector3 ImpactCenter(in SkillContext ctx, in Vector3 size)
        {
            if (ctx.target != null && ctx.target.Combat != null && ctx.target.Physics != null)
                return MageRules.CenterOf(ctx.target.Combat);

            Physics phys = ctx.CasterPhysics;
            return phys.GroundPosition + phys.Facing * (size.z * 0.5f);
        }
    }
}
