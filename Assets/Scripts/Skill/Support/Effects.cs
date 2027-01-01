// 스킬 효과 — 인터페이스 · 구현 모음.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    // ══ ISkillEffect ═══════════════════════════════════════════

    /// <summary>
    /// 스킬의 부가 효과 한 조각.
    /// 스킬 종류를 switch로 분기하는 대신 이 인터페이스의 <b>조합</b>으로 24종을 커버한다.
    /// 새 스킬 = SO 에셋 1개 추가. 기존 코드 수정 0.
    /// </summary>
    public interface ISkillEffect
    {
        void Apply(in SkillContext ctx);
    }

    /// <summary>
    /// 시전 순간이 아니라 <b>마지막 타격에</b> 도는 효과.
    ///
    /// 기본은 시전 순간(<c>SkillState.Enter</c>)이다. 그런데 시전자를 움직이는 효과는
    /// 그 시점에 돌면 안 된다 — 선딜 동안 먼저 날아가 버려서, 정작 히트박스가 열릴 때는
    /// 이미 대상을 지나쳐 있다. 돌진 베기가 그래서 헛쳤다(선딜 0.12s 동안 약 2유닛 이동).
    ///
    /// 타격과 같이 내면 <b>베고 지나가는</b> 그림이 되고 판정도 붙는다.
    /// 이 인터페이스만 달면 되고 <see cref="ISkillEffect"/> 계약은 그대로다 —
    /// 나머지 효과는 한 줄도 안 바뀐다.
    /// </summary>
    public interface ILastHitEffect : ISkillEffect
    {
    }

    /// <summary>
    /// <b>맞은 적에게</b> 거는 효과. 시전 순간에는 아무 일도 안 한다.
    /// 투사체와, 그 자리에서 바로 판정이 끝나는 타격(대상 중심 상자 · 장판 · 설치기)이 부른다.
    /// 시전자 몸의 히트박스로 때리는 근접은 켠 순간 닿아 있던 적까지만 알려 준다.
    /// </summary>
    public interface IVictimEffect : ISkillEffect
    {
        void OnHit(in SkillContext ctx, Combat victim);
    }

    /// <summary>한 타에 <b>같이 맞은 적들</b>을 한꺼번에 보는 효과. 투사체에서는 안 불린다.</summary>
    public interface IStrikeEffect : ISkillEffect
    {
        void OnStrike(in SkillContext ctx, IReadOnlyList<Combat> victims);
    }

    /// <summary>
    /// 한 타의 판정을 <b>통째로 대신</b> 치는 효과. 맞을 적을 범위가 아니라 상태로 고르는 스킬(폭파 · 쇄빙)이 쓴다.
    /// false를 돌려주면 원래 판정이 나간다. 설치기와 투사체에는 걸리지 않는다.
    /// </summary>
    public interface IHitOverride : ISkillEffect
    {
        bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style);
    }

    /// <summary>타격 한 번을 내고, 그 사이 맞은 적에게 적중 효과를 건다.</summary>
    public static class VictimEffects
    {
        public static void Strike(SkillData data, in SkillContext ctx, Action strike)
        {
            Combat attacker = ctx.CasterCombat;
            if (attacker == null || !HasAny(data)) { strike(); return; }

            var victims = new List<Combat>();
            void Collect(Combat from, Combat victim)
            {
                if (from == attacker && !victims.Contains(victim)) victims.Add(victim);
            }

            CombatEvents.OnAnyHitLanded += Collect;
            try { strike(); }
            finally { CombatEvents.OnAnyHitLanded -= Collect; }

            for (int i = 0; i < data.effects.Count; i++)
            {
                if (data.effects[i] is IStrikeEffect group && victims.Count > 0) group.OnStrike(in ctx, victims);
                if (data.effects[i] is IVictimEffect single)
                    foreach (Combat victim in victims) single.OnHit(in ctx, victim);
            }
        }

        private static bool HasAny(SkillData data)
        {
            if (data.effects == null) return false;
            for (int i = 0; i < data.effects.Count; i++)
                if (data.effects[i] is IVictimEffect || data.effects[i] is IStrikeEffect) return true;
            return false;
        }
    }

    // ══ Effects ═══════════════════════════════════════════

    /// <summary>
    /// 균열 화살 — 그로기인 적에게만 취약을 건다. 강인도를 깨뜨린 그 타격도 센다.
    /// </summary>
    [Serializable]
    public class GroggyVulnerabilityEffect : IVictimEffect
    {
        [Tooltip("받는 피해 배율. 1.3이면 30% 더 아프다.")]
        [SerializeField] private float damageTaken = 1.3f;
        [Tooltip("지속 시간(초). 기획 4초.")]
        [SerializeField] private float duration = 4f;

        public void Apply(in SkillContext ctx) { }

        public void OnHit(in SkillContext ctx, Combat victim)
        {
            if (victim == null || victim.IsDead || !victim.IsGuardBroken) return;
            Vulnerability.Apply(victim, damageTaken, duration);
        }
    }

    /// <summary>
    /// 보호막. <b>주인공에게</b> 건다 — 시전하는 동료는 원래 무적(<see cref="Combat.AssistInvulnerable"/>)이라
    /// 자기한테 걸면 아무 효과가 없다.
    /// </summary>
    [Serializable]
    public class ShieldEffect : ISkillEffect
    {
        [SerializeField] private float amount = 30f;
        [SerializeField] private float duration = 5f;

        /// <summary>받은 몸에서 번쩍이는 크기.</summary>
        private const float VfxRadius = 1.2f;

        public void Apply(in SkillContext ctx)
        {
            Entity hero = BattleRegistry.Controlled;
            if (hero == null) hero = ctx.caster;
            Combat target = hero != null ? hero.Combat : null;
            if (target == null) return;

            target.AddShield(amount);

            // 때리는 타가 없는 스킬이라 시전 연출이 안 나온다(SkillState.EmitCastVfx). 받은 몸에서 낸다.
            if (ctx.data != null && hero.Physics != null)
            {
                SkillVfx style = ctx.data.vfx.AsSkill();
                BattleVfxSink.Current?.Cast(hero.Physics.GroundPosition, VfxRadius, in style);
            }

            // 지속시간을 Combat이 들고 있어야 머리 위 게이지가 남은 시간을 그린다.
            target.Statuses.Apply(StatusKind.Shield, duration, () => target.ClearShield());
        }
    }

    /// <summary>
    /// 성역 붕괴 — 탱커가 깐 장판을 <b>전부</b> 터뜨리고 없앤다. 장판마다 그 안의 적이 따로 맞고,
    /// 남아 있던 틱 피해도 이때 한꺼번에 들어간다.
    /// 경직 · OTG는 이 스킬의 마지막 타를 그대로 쓰고 피해만 따로 갖는다.
    /// </summary>
    [Serializable]
    public class DetonateFieldsEffect : ILastHitEffect
    {
        [Tooltip("장판 하나가 터질 때의 피해. 남은 틱 피해는 따로 더한다. 기획 40%.")]
        [SerializeField] private float damage = 4f;

        public void Apply(in SkillContext ctx)
        {
            if (ctx.data == null || ctx.data.hitDataList == null || ctx.data.hitDataList.Count == 0) return;

            HitData hit = ctx.data.hitDataList[ctx.data.hitDataList.Count - 1];
            hit.damageData.damage = damage * ctx.DamageScale;
            hit.damageData.label = ctx.data.skillName;

            SkillVfx style = ctx.data.vfx.AsSkill();
            Installation.DetonateFields(ctx.CasterCombat, in hit, in style);
        }
    }

}
