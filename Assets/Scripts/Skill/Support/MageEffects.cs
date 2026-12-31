// 마법사(표식 · 빙결) 전용 효과 — 적중 효과와, 한 타를 통째로 대신 치는 효과.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    // ══ 적중 효과 ═══════════════════════════════════════════

    /// <summary>맞을 때마다 독을 쌓는다.</summary>
    [Serializable]
    public class PoisonStackEffect : IVictimEffect
    {
        [SerializeField] private int stacks = 1;
        [Tooltip("보스에게 쌓는 수. 기획서 '단일 보스 2스택' 행이다.")]
        [SerializeField] private int bossStacks = 1;

        public void Apply(in SkillContext ctx) { }

        public void OnHit(in SkillContext ctx, Combat victim)
            => Poison.Apply(victim, MageRules.StacksFor(victim, stacks, bossStacks), ctx.DamageScale);
    }

    /// <summary>맞을 때마다 냉기를 쌓는다. 이미 얼어 있으면 그 시간을 늘린다.</summary>
    [Serializable]
    public class ChillStackEffect : IVictimEffect
    {
        [SerializeField] private int stacks = 1;
        [Tooltip("보스에게 쌓는 수. 기획서 '단일 보스 2스택' 행이다.")]
        [SerializeField] private int bossStacks = 1;
        [Tooltip("이미 언 적을 맞히면 늘리는 빙결 시간(초). 한 번 얼 때마다 1회. 0이면 안 늘린다.")]
        [SerializeField] private float freezeExtend;
        [Tooltip("몇 타마다 쌓는지. 1이면 매 타, 2면 1 · 3타(고드름 창)만. 빙결 연장은 이 값과 무관하게 매 타 본다.")]
        [Min(1)] [SerializeField] private int everyHits = 1;

        public void Apply(in SkillContext ctx) { }

        public void OnHit(in SkillContext ctx, Combat victim)
        {
            if (Chill.IsFrozen(victim)) { Chill.ExtendFreeze(victim, freezeExtend); return; }
            if (ctx.hitIndex % Mathf.Max(1, everyHits) != 0) return;
            Chill.Apply(victim, MageRules.StacksFor(victim, stacks, bossStacks), ctx.CasterCombat);
        }
    }

    /// <summary>
    /// 얼음 감옥 — 같이 맞은 적 중에 언 적이 있으면 나머지에게 냉기를 1 더 옮긴다.
    /// 이번 타로 언 적은 세지 않는다. 그래서 <see cref="ChillStackEffect"/>보다 <b>앞에</b> 적어야 한다.
    /// </summary>
    [Serializable]
    public class FrozenSpreadEffect : IStrikeEffect
    {
        [SerializeField] private int stacks = 1;

        public void Apply(in SkillContext ctx) { }

        public void OnStrike(in SkillContext ctx, IReadOnlyList<Combat> victims)
        {
            bool any = false;
            for (int i = 0; i < victims.Count; i++) any |= Chill.IsFrozen(victims[i]);
            if (!any) return;

            for (int i = 0; i < victims.Count; i++) Chill.Apply(victims[i], stacks, ctx.CasterCombat);
        }
    }

    // ══ 한 타를 대신 치는 효과 ═══════════════════════════════

    /// <summary>독침 연탄 · 고드름 창 · 저격 — 겨눈 적 <b>한 명만</b> 맞힌다. 옆에 붙은 적은 안 맞는다.</summary>
    [Serializable]
    public class TargetOnlyEffect : IHitOverride
    {
        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            if (ctx.target == null) return false;

            MageRules.StrikeBody(in ctx, ctx.target.Combat, in hit, in style);
            return true;
        }
    }

    /// <summary>독안개 — 시전자 앞 상자 안의 적 전원. 높이는 보지 않는다(뜬 적도 맞는다).</summary>
    [Serializable]
    public class FrontSweepEffect : IHitOverride
    {
        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 center = phys.GroundPosition + phys.Facing * (size.z * 0.5f);
            foreach (Combat c in MageRules.LiveEnemies())
                if (MageRules.InBox(center, size, phys.Facing, c, ignoreHeight: true))
                    MageRules.StrikeBody(in ctx, c, in hit, in style);
            return true;
        }
    }

    /// <summary>
    /// 맹독 폭파 — 독이 걸린 적마다 따로 터지고 독이 사라진다. 스택만큼 더 아프다.
    /// 폭발에 휩쓸린 옆 적은 기본 피해만 받는다. 폭발이 겹쳐도 <b>한 명당 한 번</b>만 맞는다.
    /// 독 걸린 적이 없으면 대상 자리에서 기본 폭발만 난다.
    /// </summary>
    [Serializable]
    public class PoisonBurstEffect : IHitOverride
    {
        [Tooltip("스택 하나가 더하는 피해. 기획 45%.")]
        [SerializeField] private float damagePerStack = 4.5f;

        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            List<Combat> enemies = MageRules.LiveEnemies();
            List<Combat> marked = enemies.FindAll(c => Poison.StacksOn(c) > 0);
            if (marked.Count == 0) return false;

            // 휩쓸릴 적은 때리기 전에 정한다. 먼저 때리면 죽거나 밀려 범위가 달라진다.
            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 facing = phys.Facing;
            List<Combat> caught = enemies.FindAll(c => !marked.Contains(c) &&
                marked.Exists(m => MageRules.InBox(MageRules.CenterOf(m), size, facing, c)));

            foreach (Combat c in marked)
            {
                HitData blast = hit;
                blast.damageData.damage += Poison.Consume(c) * damagePerStack * ctx.DamageScale;
                BattleVfxSink.Current?.Cast(c.Physics.GroundPosition, size.z * 0.5f, in style);
                MageRules.StrikeBody(in ctx, c, in blast, in style);
            }

            foreach (Combat c in caught) MageRules.StrikeBody(in ctx, c, in hit, in style);
            return true;
        }
    }

    /// <summary>
    /// 빙하 쇄빙 — 빙결 · 동상인 적 전부에게 추가 피해를 준다. <b>빙결은 풀지 않는다.</b>
    /// 주변에는 파편(피해 + 냉기 1)이 튄다. 파편은 여러 번 겹쳐도 <b>한 명당 한 번</b>만 맞는다.
    /// 언 적이 없으면 대상 자리에서 기본 폭발만 난다.
    /// </summary>
    [Serializable]
    public class ShatterEffect : IHitOverride
    {
        [Tooltip("빙결 · 동상인 적이 더 받는 피해. 기획 150%.")]
        [SerializeField] private float bonusDamage = 15f;
        [Tooltip("파편 피해. 기획 100%.")]
        [SerializeField] private float shardDamage = 10f;
        [SerializeField] private int shardChill = 1;

        public void Apply(in SkillContext ctx) { }

        public bool TryStrike(in SkillContext ctx, in HitData hit, in SkillVfx style)
        {
            Physics phys = ctx.CasterPhysics;
            if (phys == null) return false;

            List<Combat> enemies = MageRules.LiveEnemies();
            List<Combat> frozen = enemies.FindAll(Chill.IsFrozen);
            if (frozen.Count == 0) return false;

            // 파편을 맞을 적은 때리기 전에 정한다. 먼저 때리면 죽거나 밀려 범위가 달라진다.
            Vector3 size = MageRules.SizeOf(in ctx, in hit);
            Vector3 facing = phys.Facing;
            List<Combat> shards = enemies.FindAll(c => frozen.Exists(source => source != c &&
                MageRules.InBox(MageRules.CenterOf(source), size, facing, c)));

            HitData burst = hit;
            burst.damageData.damage += bonusDamage * ctx.DamageScale;
            foreach (Combat c in frozen)
            {
                BattleVfxSink.Current?.Cast(c.Physics.GroundPosition, size.z * 0.5f, in style);
                MageRules.StrikeBody(in ctx, c, in burst, in style);
            }

            HitData shard = hit;
            shard.damageData.damage = shardDamage * ctx.DamageScale;
            foreach (Combat c in shards)
                if (MageRules.StrikeBody(in ctx, c, in shard, in style))
                    Chill.Apply(c, shardChill, ctx.CasterCombat);
            return true;
        }
    }

    // ══ 공통 ════════════════════════════════════════════════

    /// <summary>위 효과들이 같이 쓰는 판정.</summary>
    internal static class MageRules
    {
        private const float ImpactHeight = 0.7f;
        private const float ImpactRadius = 0.55f;

        public static int StacksFor(Combat victim, int normal, int boss)
            => victim != null && victim.Owner != null && victim.Owner.IsBoss ? boss : normal;

        /// <summary>지금 살아 있는 적의 사본. 때리다 죽으면 원본 목록이 바뀐다.</summary>
        public static List<Combat> LiveEnemies()
        {
            var list = new List<Combat>();
            IReadOnlyList<Entity> enemies = BattleRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Entity e = enemies[i];
                if (e != null && e.IsTargetable && e.Physics != null && e.Combat != null && !e.Combat.IsDead)
                    list.Add(e.Combat);
            }
            return list;
        }

        public static Vector3 SizeOf(in SkillContext ctx, in HitData hit)
            => Vector3.Scale(ctx.caster.HurtboxSize, hit.castRangeScale);

        /// <summary>몸의 판정 중심. <see cref="EffectUtil.BoxStrike"/>와 같은 높이 기준이다.</summary>
        public static Vector3 CenterOf(Combat c)
            => c.Physics.GroundPosition + Vector3.up * (c.Physics.Height * 0.5f);

        public static bool InBox(Vector3 center, Vector3 size, Vector3 facing, Combat c, bool ignoreHeight = false)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude <= 0.0001f) facing = Vector3.forward;

            Vector3 d = Quaternion.Inverse(Quaternion.LookRotation(facing, Vector3.up)) * (CenterOf(c) - center);
            return Mathf.Abs(d.x) <= size.x * 0.5f && Mathf.Abs(d.z) <= size.z * 0.5f
                && (ignoreHeight || Mathf.Abs(d.y) <= size.y * 0.5f);
        }

        /// <summary>범위를 안 재고 이 몸을 바로 때린다. 무적 · 패링으로 흘리면 false.</summary>
        public static bool StrikeBody(in SkillContext ctx, Combat victim, in HitData hit, in SkillVfx style)
        {
            Combat attacker = ctx.CasterCombat;
            if (attacker == null || victim == null || victim.IsDead) return false;
            if (!attacker.Attack(victim, in hit)) return false;

            if (victim.Physics != null)
            {
                Vector3 ground = victim.Physics.GroundPosition;
                Vector3 facing = ctx.CasterPhysics != null ? ctx.CasterPhysics.Facing : Vector3.right;
                BattleVfxSink.Current?.Impact(ground, victim.Physics.Height + ImpactHeight, facing, ImpactRadius, in style);
            }
            return true;
        }
    }
}
