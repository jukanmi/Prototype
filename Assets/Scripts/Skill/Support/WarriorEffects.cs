// 전사(파쇄) 전용 효과 — 그로기 확정 치명타와 그로기 충격파.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 분쇄 회전 — 그로기인 적은 무조건 치명타로, 강인도가 없는 적은 더 오래 굳게 때린다.
    /// 치명타 시스템이 아직 없어 배율을 여기서 직접 곱한다. 생기면 이 배율 대신 확정 치명타로 넘기면 된다.
    /// </summary>
    [Serializable]
    public class GroggyCritEffect : IHitOverride
    {
        [Tooltip("그로기인 적이 받는 피해 배율. 기획의 치명타 배율 1.5배.")]
        [SerializeField] private float critical = 1.5f;
        [Tooltip("강인도가 없는 적의 경직에 타마다 더하는 시간(초).")]
        [SerializeField] private float softStunBonus = 0.1f;

        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 center = MeleeRules.ImpactCenter(in ctx, in size);

            foreach (Combat c in MageRules.LiveEnemies())
            {
                if (!MageRules.InBox(center, size, phys.Facing, c)) continue;

                HitData swing = hit;
                if (c.IsGuardBroken) swing.damageData.damage *= critical;
                else if (!c.HasGuard) swing.hitStunDuration += softStunBonus;
                MageRules.StrikeBody(in ctx, c, in swing, in style);
            }
            MeleeRules.StrikeProps(in ctx, center, size, in hit, in style);
            return true;
        }
    }

    /// <summary>
    /// 파쇄 일격 — 맞은 적 중에 그로기가 있으면 그 적마다 충격파가 터진다. 본인도 맞는다.
    /// 충격파는 피해와 강인도를 한 번 더 깎고, 여러 개가 겹쳐도 <b>한 명당 한 번</b>만 맞는다.
    /// 이 타로 막 그로기가 된 적도 센다.
    /// </summary>
    [Serializable]
    public class GroggyShockwaveEffect : IHitOverride
    {
        [Tooltip("충격파 피해. 기획 80%.")]
        [SerializeField] private float shockDamage = 8f;

        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 center = MeleeRules.ImpactCenter(in ctx, in size);
            Vector3 facing = phys.Facing;

            HitData smash = hit.WithOrigin(center);
            var sources = new List<Vector3>();
            foreach (Combat c in MageRules.LiveEnemies())
            {
                if (!MageRules.InBox(center, size, facing, c)) continue;

                bool groggy = c.IsGuardBroken;      // 이 타로 죽어도 충격파는 터진다
                Vector3 at = MageRules.CenterOf(c);
                if (MageRules.StrikeBody(in ctx, c, in smash, in style) && (groggy || c.IsGuardBroken)) sources.Add(at);
            }
            MeleeRules.StrikeProps(in ctx, center, size, in hit, in style);
            if (sources.Count == 0) return true;

            HitData shock = hit;
            shock.damageData.damage = shockDamage * ctx.DamageScale;
            foreach (Vector3 at in sources) BattleVfxSink.Current?.Cast(at, size.z * 0.5f, in style);
            foreach (Combat c in MageRules.LiveEnemies())
            {
                int from = sources.FindIndex(at => MageRules.InBox(at, size, facing, c));
                if (from < 0) continue;

                HitData wave = shock.WithOrigin(sources[from]);
                MageRules.StrikeBody(in ctx, c, in wave, in style);
            }
            return true;
        }
    }
}
