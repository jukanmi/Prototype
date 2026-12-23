using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>부활 스크롤 — 보유 · 사망 직전 가로채기 · 부활 무적.</summary>
    public class ReviveScrollTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        // ── 보유 ────────────────────────────────────────

        [Test]
        public void Scrolls_StackAndAreUsedOneByOne()
        {
            var run = new RunProgression();
            run.AddReviveScroll();
            run.AddReviveScroll();

            Assert.That(run.TryUseReviveScroll(), Is.True);
            Assert.That(run.ReviveScrolls, Is.EqualTo(1));
            Assert.That(run.TryUseReviveScroll(), Is.True);
            Assert.That(run.TryUseReviveScroll(), Is.False, "없으면 못 쓴다");
        }

        [Test]
        public void NewRun_LosesScrolls()
        {
            var run = new RunProgression();
            run.AddReviveScroll(3);

            run.Reset();

            Assert.That(run.ReviveScrolls, Is.Zero);
        }

        [Test]
        public void EventChoice_GivesScrolls()
        {
            var run = new RunProgression();
            var choice = new RunEventChoice { reviveScrolls = 2 };

            RunEventRules.Apply(in choice, run, null, null, null, out _);

            Assert.That(run.ReviveScrolls, Is.EqualTo(2));
            Assert.That(RunEventRules.Summary(in choice), Is.EqualTo("부활 스크롤 2개"));
        }

        // ── 몸 ──────────────────────────────────────────

        [Test]
        public void LethalHit_WithScroll_RevivesWithoutDying()
        {
            Combat attacker = NewBody<Enemy>(), hero = NewBody<Ally>();
            var run = new RunProgression();
            run.AddReviveScroll();
            Guard(hero, run);

            int deaths = 0;
            hero.OnDead += () => deaths++;

            attacker.Attack(hero, in Lethal);

            Assert.That(hero.IsDead, Is.False);
            Assert.That(deaths, Is.Zero, "OnDead가 새면 총공격이 끊기고 패배로 읽힌다");
            Assert.That(hero.Health.Ratio, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(hero.CombatState, Is.EqualTo(CombatState.Neutral), "되살린 그 타격에 경직되면 안 된다");
            Assert.That(run.ReviveScrolls, Is.Zero);
        }

        [Test]
        public void Revived_IsInvulnerable_ThenCanDie()
        {
            Combat attacker = NewBody<Enemy>(), hero = NewBody<Ally>();
            var run = new RunProgression();
            run.AddReviveScroll();
            Guard(hero, run);

            attacker.Attack(hero, in Lethal);
            Assert.That(attacker.Attack(hero, in Lethal), Is.False, "무적 중에는 안 맞는다");

            hero.Tick(2.1f);
            attacker.Attack(hero, in Lethal);

            Assert.That(hero.IsDead, Is.True, "스크롤이 없으면 그대로 죽는다");
        }

        // ── 준비물 ──────────────────────────────────────

        private static readonly HitData Lethal = new HitData
        {
            damageData = new DamageData(99999f),
            nextState = CombatState.LightHit,
            hitStunDuration = 0.3f,
        };

        /// <summary><c>PartyAssembler</c>가 주인공에게 거는 것과 같은 모양.</summary>
        private static void Guard(Combat body, RunProgression run) => body.DeathGuard = () =>
        {
            if (!run.TryUseReviveScroll()) return false;
            body.Revive(0.5f, 2f);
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
