using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>부활 스크롤과 제단 부활 — 사망 직전 가로채기 · 부활 무적.</summary>
    public class ReviveScrollTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private IRunHost hostBefore;

        private sealed class Host : IRunHost
        {
            public RunProgression Run { get; } = new RunProgression();
            public SkillStartupMode SkillStartupMode => SkillStartupMode.Party;
            public PartyLoadout Loadout => null;
        }

        [SetUp]
        public void SetUp()
        {
            hostBefore = RunHost.Current;
            RunHost.Current = new Host();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) Object.DestroyImmediate(go);
            spawned.Clear();
            BalanceStub.Clear();
            RunHost.Current = hostBefore;
        }

        // ── 부활 ────────────────────────────────────────

        /// <summary>스크롤로 일어나든 제단으로 일어나든 체력과 무적은 에셋 하나가 정한다.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void LethalHit_RevivesWithoutDying_WithTheNumbersInTheAsset(bool byScroll)
        {
            BalanceStub.Use<ReviveBalance>(("hpRatio", 0.45f), ("invulnSeconds", 5f));
            Combat attacker = NewBody<Enemy>(), hero = NewHero();
            RunProgression run = RunProgression.Current;
            if (byScroll) run.AddScroll(Revive);
            else run.SetRevives(1);

            int deaths = 0;
            hero.OnDead += () => deaths++;

            attacker.Attack(hero, in Lethal);

            Assert.That(hero.IsDead, Is.False);
            Assert.That(deaths, Is.Zero, "OnDead가 새면 총공격이 끊기고 패배로 읽힌다");
            Assert.That(hero.Health.Ratio, Is.EqualTo(0.45f).Within(0.001f));
            Assert.That(hero.CombatState, Is.EqualTo(CombatState.Neutral), "되살린 그 타격에 경직되면 안 된다");
            Assert.That(run.Scrolls, Is.Empty);
            Assert.That(run.Revives, Is.Zero);

            Assert.That(attacker.Attack(hero, in Lethal), Is.False, "무적 중에는 안 맞는다");
            hero.Tick(4.9f);
            Assert.That(hero.IsReviveInvulnerable, Is.True);
            hero.Tick(0.2f);
            attacker.Attack(hero, in Lethal);

            Assert.That(hero.IsDead, Is.True, "남은 부활이 없으면 그대로 죽는다");
        }

        [Test]
        public void WithBoth_TheScrollGoesFirst()
        {
            Combat attacker = NewBody<Enemy>(), hero = NewHero();
            RunProgression run = RunProgression.Current;
            run.AddScroll(Revive);
            run.SetRevives(1);

            attacker.Attack(hero, in Lethal);

            Assert.That(run.Scrolls, Is.Empty);
            Assert.That(run.Revives, Is.EqualTo(1));
        }

        /// <summary>설명 글에 체력이 숫자로 적혀 있다. 에셋만 고치면 글이 거짓말이 된다.</summary>
        [Test]
        public void ScrollText_SaysTheRealHealth()
        {
            Assert.That(Revive.description, Does.Contain($"{Mathf.RoundToInt(Balance.Get<ReviveBalance>().HpRatio * 100f)}%"));
        }

        // ── 준비물 ──────────────────────────────────────

        private static ScrollData Revive => AssetDatabase.LoadAssetAtPath<ScrollData>("Assets/Data/Scrolls/Scroll_Revive.asset");

        private static readonly HitData Lethal = new HitData
        {
            damageData = new DamageData(99999f),
            nextState = CombatState.LightHit,
            hitStunDuration = 0.3f,
        };

        /// <summary>게임과 같은 부활(<see cref="PartyAssembler"/>)이 걸린 주인공. Start가 거는 것을 직접 건다.</summary>
        private Combat NewHero()
        {
            Combat hero = NewBody<Player>();
            var go = new GameObject("Assembler");
            spawned.Add(go);
            var assembler = go.AddComponent<PartyAssembler>();
            typeof(PartyAssembler).GetProperty(nameof(PartyAssembler.Hero)).SetValue(assembler, hero.Owner);
            hero.DeathGuard = (System.Func<bool>)System.Delegate.CreateDelegate(typeof(System.Func<bool>), assembler,
                typeof(PartyAssembler).GetMethod("TryRevive", BindingFlags.Instance | BindingFlags.NonPublic));
            return hero;
        }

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
