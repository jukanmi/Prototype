using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>부활 스크롤 — 사망 직전 가로채기 · 부활 무적.</summary>
    public class ReviveScrollTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        // ── 몸 ──────────────────────────────────────────

        [Test]
        public void LethalHit_WithScroll_RevivesWithoutDying()
        {
            Combat attacker = NewBody<Enemy>(), hero = NewBody<Ally>();
            var run = new RunProgression();
            run.AddScroll(Revive);
            Guard(hero, run);

            int deaths = 0;
            hero.OnDead += () => deaths++;

            attacker.Attack(hero, in Lethal);

            Assert.That(hero.IsDead, Is.False);
            Assert.That(deaths, Is.Zero, "OnDead가 새면 총공격이 끊기고 패배로 읽힌다");
            Assert.That(hero.Health.Ratio, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(hero.CombatState, Is.EqualTo(CombatState.Neutral), "되살린 그 타격에 경직되면 안 된다");
            Assert.That(run.Scrolls, Is.Empty);
        }

        [Test]
        public void Revived_IsInvulnerable_ThenCanDie()
        {
            Combat attacker = NewBody<Enemy>(), hero = NewBody<Ally>();
            var run = new RunProgression();
            run.AddScroll(Revive);
            Guard(hero, run);

            attacker.Attack(hero, in Lethal);
            Assert.That(attacker.Attack(hero, in Lethal), Is.False, "무적 중에는 안 맞는다");

            hero.Tick(2.1f);
            attacker.Attack(hero, in Lethal);

            Assert.That(hero.IsDead, Is.True, "스크롤이 없으면 그대로 죽는다");
        }

        // ── 준비물 ──────────────────────────────────────

        private static ScrollData Revive => AssetDatabase.LoadAssetAtPath<ScrollData>("Assets/Data/Scrolls/Scroll_Revive.asset");

        private static readonly HitData Lethal = new HitData
        {
            damageData = new DamageData(99999f),
            nextState = CombatState.LightHit,
            hitStunDuration = 0.3f,
        };

        /// <summary><c>PartyAssembler</c>가 주인공에게 거는 것과 같은 모양.</summary>
        private static void Guard(Combat body, RunProgression run) => body.DeathGuard = () =>
        {
            List<ScrollData> fired = run.FireScrolls(ScrollTrigger.Death, 1);
            if (fired.Count == 0) return false;
            body.Revive(fired[0].Sum(ScrollStat.Revive), 2f);
            return true;
        };

        /// <summary>에디트 모드는 Awake를 안 부른다. 직접 부른다.</summary>
        private Combat NewBody<T>() where T : Entity
        {
            var go = new GameObject(typeof(T).Name);
            spawned.Add(go);
            Entity body = go.AddComponent<T>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Physics).GetMethod("Awake", flags).Invoke(body.Physics, null);
            typeof(Combat).GetMethod("Awake", flags).Invoke(body.Combat, null);
            typeof(Entity).GetMethod("Awake", flags).Invoke(body, null);
            return body.Combat;
        }
    }
}
