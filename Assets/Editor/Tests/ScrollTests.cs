using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>스크롤 — 버프칸에서 기다림 · 조건에서 저절로 하나씩 · 효과 시간 · 재시작.</summary>
    public class ScrollTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
            BalanceStub.Clear();
        }

        // ── 기다림 · 발동 ───────────────────────────────

        [Test]
        public void EventReward_WaitsWithoutEffect_UntilBattleStarts()
        {
            var run = new RunProgression();
            ScrollData dash = Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f);
            var choice = new RunEventChoice { scrolls = new[] { dash } };

            RunEventRules.Apply(in choice, run, null, null, null, out _);

            Assert.That(run.Scrolls, Is.EqualTo(new[] { dash }), "버프칸에 떠 있다");
            Assert.That(run.ScrollTotal(ScrollStat.MoveSpeed), Is.Zero, "아직 효과는 없다");
            Assert.That(RunEventRules.Summary(in choice), Is.EqualTo("MoveSpeed"));

            Battle(run);

            Assert.That(run.Scrolls, Is.Empty);
            Assert.That(run.ScrollTotal(ScrollStat.MoveSpeed), Is.EqualTo(0.3f).Within(0.0001f));
        }

        [Test]
        public void Fires_OnePerKind_AndSavesTheSpare()
        {
            var run = new RunProgression();
            ScrollData a = Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f);
            ScrollData b = Scroll(ScrollTrigger.BattleStart, ScrollStat.GaugeCharge, 1f);
            ScrollData other = Scroll(ScrollTrigger.Shop, ScrollStat.Gold, 50f);
            foreach (ScrollData s in new[] { a, a, b, other }) run.AddScroll(s);

            Assert.That(Battle(run), Is.EqualTo(new[] { a, b }));
            Assert.That(run.Scrolls, Is.EqualTo(new[] { a, other }));

            Assert.That(run.FireScrolls(ScrollTrigger.BattleStart), Is.Empty, "도는 동안에는 같은 것을 아낀다");
        }

        [Test]
        public void TimedScroll_Expires_BattleLongScroll_EndsWithTheNode()
        {
            var run = new RunProgression();
            run.AddScroll(Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f, seconds: 10f));
            run.AddScroll(Scroll(ScrollTrigger.BattleStart, ScrollStat.AttackPower, 0.2f));
            Battle(run);

            run.TickScrolls(9f);
            Assert.That(run.ActiveScrolls.Count, Is.EqualTo(2));

            run.TickScrolls(1.5f);
            Assert.That(run.ScrollTotal(ScrollStat.MoveSpeed), Is.Zero);
            Assert.That(run.ScrollTotal(ScrollStat.AttackPower), Is.EqualTo(0.2f).Within(0.0001f));

            run.EndBattle();
            Assert.That(run.ActiveScrolls, Is.Empty);
        }

        [Test]
        public void Gold_AndMaxHealth_ApplyOnce_AndLeaveNothingRunning()
        {
            var run = new RunProgression();
            run.AddScroll(Scroll(ScrollTrigger.Shop, ScrollStat.Gold, 50f));
            run.AddScroll(Scroll(ScrollTrigger.Rest, ScrollStat.MaxHealth, 10f));

            run.FireScrolls(ScrollTrigger.Shop);
            run.FireScrolls(ScrollTrigger.Rest);

            Assert.That(run.Gold, Is.EqualTo(50));
            Assert.That(run.BonusMaxHealth, Is.EqualTo(10f));
            Assert.That(run.ActiveScrolls, Is.Empty);
        }

        [Test]
        public void Restart_ReturnsScrollsToNodeEntry()
        {
            var run = new RunProgression();
            ScrollData dash = Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f);
            run.AddScroll(dash);
            run.MarkScrolls();
            Battle(run);

            run.RestoreScrolls();

            Assert.That(run.Scrolls, Is.EqualTo(new[] { dash }));
            Assert.That(run.ActiveScrolls, Is.Empty);
        }

        [Test]
        public void NewRun_LosesEverything()
        {
            var run = new RunProgression();
            ScrollData dash = Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f);
            run.AddScroll(dash);
            run.AddScroll(dash);
            run.AddScroll(Scroll(ScrollTrigger.Rest, ScrollStat.MaxHealth, 10f));
            run.MarkScrolls();
            run.FireScrolls(ScrollTrigger.Rest);
            Battle(run);

            run.Reset();

            Assert.That(run.Scrolls, Is.Empty);
            Assert.That(run.ActiveScrolls, Is.Empty);
            Assert.That(run.BonusMaxHealth, Is.Zero);

            run.RestoreScrolls();
            Assert.That(run.Scrolls, Is.Empty, "지난 런의 기록으로 되살아나면 안 된다");
        }

        // ── 혼돈의 연금술 항아리 ────────────────────────

        [Test]
        public void ChaosJar_UsesTwoOthers_EachBattle_WithoutSpendingHeldOnes()
        {
            var run = new RunProgression();
            run.AddRelic(Jar());
            ScrollData[] pool =
            {
                Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f),
                Scroll(ScrollTrigger.Death, ScrollStat.Heal, 0.3f),
                Scroll(ScrollTrigger.BattleStart, ScrollStat.GaugeCharge, 1f),
                Scroll(ScrollTrigger.BattleStart, ScrollStat.SkillChance, 1f),
            };
            run.AddScroll(pool[0]);
            run.AddScroll(pool[0]);

            List<ScrollData> used = run.BeginBattle(pool, () => 0f);

            Assert.That(used, Is.EqualTo(new[] { pool[0], pool[2], pool[3] }), "가진 것 1 + 안 겹치는 전투 시작 스크롤 2");
            Assert.That(run.Scrolls.Count, Is.EqualTo(1));

            run.BeginBattle(pool, () => 0f);
            Assert.That(run.ActiveScrolls.Count, Is.EqualTo(3), "다시 시작해도 쌓이지 않는다");
        }

        [Test]
        public void ChaosJar_WithTooFewScrolls_UsesWhatThereIs()
        {
            var run = new RunProgression();
            run.AddRelic(Jar());

            Assert.That(run.BeginBattle(new ScrollData[0], () => 0f), Is.Empty);
            Assert.That(run.BeginBattle(new[] { Scroll(ScrollTrigger.BattleStart, ScrollStat.MoveSpeed, 0.3f) }, () => 0.99f),
                        Has.Count.EqualTo(1));
        }

        private static RelicData Jar()
        {
            var jar = AssetDatabase.LoadAssetAtPath<RelicData>("Assets/Data/Relics/Relic_ChaosJar.asset");
            Assert.That(jar, Is.Not.Null);
            Assert.That(jar.battleStartScrolls, Is.EqualTo(2));
            return jar;
        }

        // ── 몸 ──────────────────────────────────────────

        [Test]
        public void Body_GetsSpeedDashAndMaxHealth_AndGoesBack()
        {
            Entity body = NewBody<Ally>();
            body.Stats.Set(StatType.DashCooldown, 0.6f);
            body.Stats.Set(StatType.MoveSpeed, 6f);
            float max = body.Combat.Health.MaxValue;
            var relics = new BodyBonuses(body);
            var run = new RunProgression();
            run.AddScroll(Asset("DashRun"));
            Battle(run);

            relics.Apply(run.Relics, run, 10f);

            Assert.That(body.Stats.GetValue(StatType.MoveSpeed), Is.EqualTo(7.8f).Within(0.001f));
            Assert.That(body.Stats.GetValue(StatType.DashCooldown), Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(body.Combat.Health.MaxValue, Is.EqualTo(max + 10f).Within(0.001f));

            run.EndBattle();
            relics.Apply(run.Relics, run);
            Assert.That(body.Stats.GetValue(StatType.MoveSpeed), Is.EqualTo(6f).Within(0.001f));
            Assert.That(body.Stats.GetValue(StatType.DashCooldown), Is.EqualTo(0.6f).Within(0.001f));
        }

        [Test]
        public void Recovery_HealsOnceAtTwentyPercent_ThenWaits()
        {
            Combat hero = NewBody<Ally>().Combat;
            var run = new RunProgression();
            run.AddScroll(Asset("Recovery"));
            run.AddScroll(Asset("Recovery"));
            var watcher = new ScrollWatcher();
            var none = new Entity[0];

            hero.Health.SetRatio(0.25f);
            watcher.Tick(run, hero, none, 0.1f);
            Assert.That(run.Scrolls.Count, Is.EqualTo(2), "20%보다 많으면 안 쓴다");

            hero.Health.SetRatio(0.1f);
            watcher.Tick(run, hero, none, 0.1f);
            Assert.That(hero.Health.Ratio, Is.EqualTo(0.3f).Within(0.001f));

            hero.Health.SetRatio(0.1f);
            watcher.Tick(run, hero, none, 0.1f);
            Assert.That(run.Scrolls.Count, Is.EqualTo(1), "2초 안에는 또 안 쓴다");

            watcher.Tick(run, hero, none, 2f);
            Assert.That(run.Scrolls, Is.Empty);
        }

        [Test]
        public void Atrophy_WeakensElites_OnlyWhileItLasts()
        {
            var elite = (Enemy)NewBody<Enemy>();
            var normal = (Enemy)NewBody<Enemy>();
            var run = new RunProgression();
            run.AddScroll(Asset("Atrophy"));
            var watcher = new ScrollWatcher();

            watcher.Tick(run, null, new Entity[] { normal }, 0.1f);
            Assert.That(run.Scrolls.Count, Is.EqualTo(1), "일반 적에는 안 쓴다");

            elite.ApplyEliteScale(2f, 1.25f);
            var both = new Entity[] { normal, elite };
            watcher.Tick(run, null, both, 0.1f);

            Assert.That(elite.Combat.OutgoingDamageScale, Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(normal.Combat.OutgoingDamageScale, Is.EqualTo(1f));

            watcher.Tick(run, null, both, 10.1f);
            Assert.That(elite.Combat.OutgoingDamageScale, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Swiftness_SpeedsUpAttacks_UntilTheBattleEnds()
        {
            Entity body = NewBody<Ally>();
            var relics = new BodyBonuses(body);
            var run = new RunProgression();
            run.AddScroll(Asset("Swiftness"));
            Battle(run);

            relics.Apply(run.Relics, run);
            Assert.That(body.AttackSpeedScale, Is.EqualTo(1.35f).Within(0.001f));

            run.EndBattle();
            relics.Apply(run.Relics, run);
            Assert.That(body.AttackSpeedScale, Is.EqualTo(1f));
        }

        [Test]
        public void Strength_RaisesAttackPower_UntilTheBattleEnds()
        {
            Entity body = NewBody<Ally>();
            float atk = body.Stats.GetValue(StatType.AttackPower);
            var relics = new BodyBonuses(body);
            var run = new RunProgression();
            run.AddScroll(Asset("Strength"));
            Battle(run);

            relics.Apply(run.Relics, run);
            Assert.That(body.Stats.GetValue(StatType.AttackPower), Is.EqualTo(atk * 1.2f).Within(0.001f));
            Assert.That(body.SkillDamageScale, Is.EqualTo(1.2f).Within(0.001f), "스킬도 같은 비율");

            run.EndBattle();
            relics.Apply(run.Relics, run);
            Assert.That(body.Stats.GetValue(StatType.AttackPower), Is.EqualTo(atk).Within(0.001f));
            Assert.That(body.SkillDamageScale, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Thorns_ReturnsDamageOnce_OnTheNextTick()
        {
            Combat enemy = NewBody<Enemy>().Combat, hero = NewBody<Ally>().Combat;
            var run = new RunProgression();
            run.AddScroll(Asset("Thorns"));
            var watcher = new ScrollWatcher();
            var none = new Entity[0];
            float full = enemy.Health.CurValue;

            watcher.OnDamage(run, enemy, hero, 5f);
            watcher.Tick(run, hero, none, 0.1f);
            Assert.That(enemy.Health.CurValue, Is.EqualTo(full), "효과가 돌기 전에는 안 돌려준다");

            Battle(run);
            watcher.OnDamage(run, hero, enemy, 5f);
            watcher.Tick(run, hero, none, 0.1f);
            Assert.That(enemy.Health.CurValue, Is.EqualTo(full), "내가 때린 건 안 돌려준다");

            watcher.OnDamage(run, enemy, hero, 5f);
            Assert.That(enemy.Health.CurValue, Is.EqualTo(full), "타격 처리 중에는 안 때린다");

            watcher.Tick(run, hero, none, 0.1f);
            watcher.Tick(run, hero, none, 0.1f);
            Assert.That(enemy.Health.CurValue, Is.EqualTo(full - 5f).Within(0.001f));
            Assert.That(enemy.CombatState, Is.EqualTo(CombatState.LightHit));
        }

        /// <summary>회복 스크롤 간격과 가시 경직은 표(<see cref="ScrollCatalog"/>)의 값을 쓴다.</summary>
        [Test]
        public void Watcher_UsesTheNumbersInTheCatalog()
        {
            var table = new SerializedObject(ScrollCatalog.Current);
            float cooldown = ScrollCatalog.Current.LowHealthCooldown, stun = ScrollCatalog.Current.ThornsStun;
            Set(5f, 0.6f);
            try
            {
                Combat enemy = NewBody<Enemy>().Combat, hero = NewBody<Ally>().Combat;
                var run = new RunProgression();
                run.AddScroll(Asset("Thorns"));
                run.AddScroll(Asset("Recovery"));
                run.AddScroll(Asset("Recovery"));
                Battle(run);
                var watcher = new ScrollWatcher();
                var none = new Entity[0];

                watcher.OnDamage(run, enemy, hero, 1f);
                hero.Health.SetRatio(0.1f);
                watcher.Tick(run, hero, none, 0.1f);
                enemy.Tick(0.5f);
                Assert.That(enemy.CombatState, Is.EqualTo(CombatState.LightHit), "0.6초 동안 굳는다");
                enemy.Tick(0.2f);
                Assert.That(enemy.CombatState, Is.EqualTo(CombatState.Neutral));

                hero.Health.SetRatio(0.1f);
                watcher.Tick(run, hero, none, 4.9f);
                Assert.That(run.Scrolls.Count, Is.EqualTo(1), "5초 안에는 또 안 쓴다");
                watcher.Tick(run, hero, none, 0.2f);
                Assert.That(run.Scrolls, Is.Empty);
            }
            finally { Set(cooldown, stun); }

            void Set(float seconds, float stunSeconds)
            {
                table.FindProperty("lowHealthCooldown").floatValue = seconds;
                table.FindProperty("thornsStun").floatValue = stunSeconds;
                table.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        [Test]
        public void Sticky_SlowsEveryEnemy_IncludingLateOnes_ThenLetsGo()
        {
            Entity first = NewBody<Enemy>(), late = NewBody<Enemy>();
            var run = new RunProgression();
            run.AddScroll(Asset("Sticky"));
            Battle(run);
            var watcher = new ScrollWatcher();

            watcher.Tick(run, null, new[] { first }, 1f);
            watcher.Tick(run, null, new[] { first, late }, 1f);
            foreach (Entity e in new[] { first, late })
            {
                Assert.That(e.WalkSpeedScale, Is.EqualTo(0.7f).Within(0.001f));
                Assert.That(e.WindupSpeedScale, Is.EqualTo(0.7f).Within(0.001f));
            }

            watcher.Tick(run, null, new[] { first, late }, 8.1f);
            Assert.That(first.WalkSpeedScale, Is.EqualTo(1f));
            Assert.That(late.WindupSpeedScale, Is.EqualTo(1f));
        }

        /// <summary>전조 감속은 선딜만 늘리고, 공격 속도는 전체를 줄인다.</summary>
        [TestCase(1f, 1f)]
        [TestCase(1.35f, 1f)]
        [TestCase(1f, 0.7f)]
        public void BasicAttack_TakesTheScaledTime(float attackSpeed, float windupSpeed)
        {
            Entity body = NewBody<Enemy>();
            body.gameObject.AddComponent<BasicAttackProfile>();   // 평타 시간은 이 컴포넌트가 든다
            BasicAttackTiming t = body.GetBasicStageTiming(0);
            Assert.That(t.windup, Is.GreaterThan(0f), "선행 조건: 선딜이 있어야 전조 감속을 잴 수 있다");
            body.AttackSpeedScale = attackSpeed;
            body.WindupSpeedScale = windupSpeed;

            body.StateMachine.TryChangeState(body.AttackState);
            const float dt = 0.001f;
            float time = 0f;
            while (body.StateMachine.CurState == body.AttackState && time < 10f)
            {
                body.StateMachine.CurState.Tick(dt);
                time += dt;
            }

            float expected = (t.windup / windupSpeed + (t.total - t.windup)) / attackSpeed;
            Assert.That(time, Is.EqualTo(expected).Within(0.01f));
            Assert.That(body.ActionPace, Is.EqualTo(1f), "끝나면 모션 빠르기가 돌아온다");
        }

        [Test]
        public void EffectTime_StopsWhileNoEnemyIsAlive()
        {
            var run = new RunProgression();
            run.AddScroll(Asset("DashRun"));
            Battle(run);
            var watcher = new ScrollWatcher();

            watcher.Tick(run, null, new Entity[0], 100f);
            Assert.That(run.ActiveScrolls.Count, Is.EqualTo(1));

            watcher.Tick(run, null, new[] { NewBody<Enemy>() }, 100f);
            Assert.That(run.ActiveScrolls, Is.Empty);
        }

        [Test]
        public void OutgoingDamageScale_ChangesDamage()
        {
            Combat enemy = NewBody<Enemy>().Combat, hero = NewBody<Ally>().Combat;
            hero.SetMaxHealth(100f);
            enemy.OutgoingDamageScale = 0.7f;

            enemy.Attack(hero, new HitData { damageData = new DamageData(10f), nextState = CombatState.LightHit });

            Assert.That(hero.Health.CurValue, Is.EqualTo(93f).Within(0.01f));
        }

        [Test]
        public void ChargeScale_DoublesGaugeRegen()
        {
            BalanceStub.Use<AssaultGaugeBalance>(("max", 100f), ("regen", 5f));
            var gauge = new AssaultGauge { ChargeScale = 2f };
            gauge.Spend();

            gauge.Tick(1f);

            Assert.That(gauge.Gauge.CurValue, Is.EqualTo(10f).Within(0.001f));
        }

        // ── 화면 ────────────────────────────────────────

        [Test]
        public void BuffBar_ShowsOneCellPerKind_WithCountThenSeconds()
        {
            RunProgression run = RunProgression.Current;
            run.Reset();
            var owner = new GameObject("Owner", typeof(RectTransform));
            spawned.Add(owner);

            try
            {
                BuffBarHUD bar = RunBarHUD.Create(owner.transform, RunBarHUD.Mode.Battle).Buffs;
                bar.Refresh();
                Assert.That(bar.VisibleCount, Is.Zero);

                run.AddScroll(Asset("DashRun"));
                run.AddScroll(Asset("DashRun"));
                run.AddScroll(Asset("Revive"));
                bar.Refresh();
                Assert.That(bar.VisibleCount, Is.EqualTo(2));
                Assert.That(bar.LetterAt(0), Is.EqualTo("질"));
                Assert.That(bar.CountAt(0), Is.EqualTo("2"));

                Battle(run);
                bar.Refresh();
                Assert.That(bar.VisibleCount, Is.EqualTo(2), "도는 것과 남은 것이 한 칸이다");
                Assert.That(bar.LetterAt(0), Is.EqualTo("15"));
                Assert.That(bar.CountAt(0), Is.EqualTo("1"));
            }
            finally
            {
                run.Reset();
            }
        }

        // ── 에셋 ────────────────────────────────────────

        [Test]
        public void EveryScrollAsset_IsFilledAndInCatalog()
        {
            Assert.That(ScrollCatalog.All(), Has.Count.EqualTo(12));
            Assert.That(ScrollCatalog.All(), Has.None.Null, "표에 빈 칸이 있다");

            foreach (string path in AssetDatabase.FindAssets("t:ScrollData").Select(AssetDatabase.GUIDToAssetPath))
            {
                var scroll = AssetDatabase.LoadAssetAtPath<ScrollData>(path);
                Assert.That(scroll.scrollName, Is.Not.Empty, $"{path}: 이름이 없다");
                Assert.That(scroll.description, Is.Not.Empty, $"{path}: 설명이 없다");
                if (scroll.trigger != ScrollTrigger.Death)   // 부활의 숫자는 ReviveBalance에 있다
                    Assert.That(scroll.effects, Is.Not.Empty, $"{path}: 효과가 없다");
                Assert.That(ScrollCatalog.All().Contains(scroll), Is.True, $"{path}: ScrollCatalog에 안 넣었다");
            }
        }

        // ── 준비물 ──────────────────────────────────────

        private static List<ScrollData> Battle(RunProgression run) => run.BeginBattle(new ScrollData[0], () => 0f);

        private static ScrollData Asset(string id)
        {
            var scroll = AssetDatabase.LoadAssetAtPath<ScrollData>($"Assets/Data/Scrolls/Scroll_{id}.asset");
            Assert.That(scroll, Is.Not.Null);
            return scroll;
        }

        private ScrollData Scroll(ScrollTrigger trigger, ScrollStat stat, float value, float seconds = 0f)
        {
            var s = ScriptableObject.CreateInstance<ScrollData>();
            spawned.Add(s);
            s.scrollName = stat.ToString();
            s.trigger = trigger;
            s.duration = seconds;
            s.effects.Add(new ScrollEffect { stat = stat, value = value });
            return s;
        }

        /// <summary>에디트 모드는 Awake를 안 부른다. 직접 부른다.</summary>
        private Entity NewBody<T>() where T : Entity
        {
            var go = new GameObject(typeof(T).Name);
            spawned.Add(go);
            Entity body = go.AddComponent<T>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Physics).GetMethod("Awake", flags).Invoke(body.Physics, null);
            typeof(Combat).GetMethod("Awake", flags).Invoke(body.Combat, null);
            typeof(Entity).GetMethod("Awake", flags).Invoke(body, null);
            return body;
        }
    }
}
