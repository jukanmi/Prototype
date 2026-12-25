// 스킬 효과 — 인터페이스 · 구현 모음.

using System;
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

    // ══ Effects ═══════════════════════════════════════════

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
    /// 차징 · 돌진. 시전자를 지정 방향으로 밀어낸다.
    ///
    /// <see cref="ILastHitEffect"/>라 <b>마지막 타격과 같이</b> 나간다. 시전 순간에 내면
    /// 선딜 동안 먼저 달려가 히트박스가 열릴 때는 대상을 지나쳐 있다.
    /// </summary>
    [Serializable]
    public class ChargeEffect : ILastHitEffect
    {
        [SerializeField] private float speed = 20f;

        public void Apply(in SkillContext ctx)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return;

            // 방향 지정이면 그대로, 아니면 확정된 대상 쪽으로 파고든다.
            Vector3 dir = phys.Facing;
            if (ctx.targetInfo.type == TargetingType.Direction && ctx.targetInfo.direction.sqrMagnitude > 0.0001f)
                dir = ctx.targetInfo.direction;
            else if (ctx.target != null)
                dir = ctx.target.Physics.GroundPosition - phys.GroundPosition;

            phys.Dash(dir, speed);
        }
    }

}
