using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 싸우는 동안 스크롤을 돌보는 쪽 — 효과 시간을 흘리고, 체력 저하 · 강화 개체 등장을 지켜보다 스크롤을 쓴다.
    /// <see cref="PartyAssembler"/>가 매 프레임 부른다. 전투 시작 · 상점 · 모닥불은 그 일을 아는 쪽이 직접 쓴다.
    /// </summary>
    public sealed class ScrollWatcher
    {
        /// <summary>회복 스크롤을 연달아 쓰지 않게 두는 간격(초).</summary>
        public const float LowHealthCooldown = 2f;

        private readonly HashSet<Enemy> seen = new HashSet<Enemy>();
        private float lowHealthTimer;

        public void Tick(RunProgression run, Combat hero, IReadOnlyList<Entity> enemies, float dt)
        {
            // 적이 있을 때만 시간이 흐른다 — 화면이 열리는 동안이나 방 사이 통로에서 10초짜리가 닳지 않게.
            if (AnyAlive(enemies)) run.TickScrolls(dt);

            WatchElites(run, enemies);
            SlowEnemies(run, enemies);
            WatchHealth(run, hero, dt);
        }

        private void WatchElites(RunProgression run, IReadOnlyList<Entity> enemies)
        {
            bool appeared = false;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] is Enemy e && IsEliteOrBoss(e) && !e.Combat.IsDead && seen.Add(e)) appeared = true;

            if (appeared) run.FireScrolls(ScrollTrigger.EliteSpawn);

            float scale = Mathf.Max(0f, 1f + run.ScrollTotal(ScrollStat.EliteDamage));
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] is Enemy e && IsEliteOrBoss(e)) e.Combat.OutgoingDamageScale = scale;
        }

        /// <summary>매 프레임 다시 적는다 — 효과 도중에 나온 적도 걸리고, 끝나면 저절로 풀린다.</summary>
        private static void SlowEnemies(RunProgression run, IReadOnlyList<Entity> enemies)
        {
            float walk = Mathf.Max(0f, 1f + run.ScrollTotal(ScrollStat.EnemyMoveSpeed));
            float windup = Mathf.Max(RelicBody.MinPace, 1f + run.ScrollTotal(ScrollStat.EnemyWindupSpeed));

            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null) continue;
                enemies[i].WalkSpeedScale = walk;
                enemies[i].WindupSpeedScale = windup;
            }
        }

        private void WatchHealth(RunProgression run, Combat hero, float dt)
        {
            if (lowHealthTimer > 0f) lowHealthTimer -= dt;
            if (lowHealthTimer > 0f || hero == null || hero.IsDead) return;

            float ratio = hero.Health.Ratio;
            List<ScrollData> fired = run.FireScrolls(ScrollTrigger.LowHealth, 1, s => ratio <= s.triggerValue);
            if (fired.Count == 0) return;

            lowHealthTimer = LowHealthCooldown;
            hero.Health.Recover(hero.Health.MaxValue * fired[0].Sum(ScrollStat.Heal));
        }

        private static bool AnyAlive(IReadOnlyList<Entity> enemies)
        {
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && !enemies[i].Combat.IsDead) return true;

            return false;
        }

        /// <summary>보스 표시가 따로 없어 두뇌로 가린다 — 보스 표(EnemyData)만 보스 두뇌를 쓴다.</summary>
        private static bool IsEliteOrBoss(Enemy e) => e.IsElite || (e.Data != null && e.Data.brain is BossBrainAsset);
    }
}
