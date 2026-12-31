using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 새 기획의 마법사 8종(표식 4 · 빙결 4)과 독 · 냉기 중첩을 검증한다.
    /// 시전은 실제 에셋으로 한다 — 효과 참조가 끊기면 여기서 같이 걸린다.
    /// </summary>
    public class MageSkillTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => BattleRegistry.Clear();

        [TearDown]
        public void TearDown()
        {
            foreach (Installation inst in new List<Installation>(Installation.Live))
                if (inst != null) Object.DestroyImmediate(inst.gameObject);
            BattleRegistry.Clear();
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        // ── 에셋이 기획 표와 같은지 ──────────────────────

        [TestCase("독안개", SkillPhase.Starter, 3.5f, 0.25f, 0.5f, 1, 3f)]
        [TestCase("독침연탄", SkillPhase.Sustainer, 3f, 0.2f, 0.58f, 4, 3.5f)]
        [TestCase("부식산탄", SkillPhase.Sustainer, 3.5f, 0.25f, 0.6f, 3, 3.5f)]
        [TestCase("맹독폭파", SkillPhase.Finisher, 6f, 0.35f, 0.6f, 1, 10f)]
        [TestCase("서리파동", SkillPhase.Starter, 3.5f, 0.25f, 0.5f, 1, 5f)]
        [TestCase("고드름창", SkillPhase.Sustainer, 3f, 0.2f, 0.5f, 3, 4.5f)]
        [TestCase("얼음감옥", SkillPhase.Sustainer, 4f, 0.25f, 0.45f, 3, 4f)]
        [TestCase("빙하쇄빙", SkillPhase.Finisher, 6f, 0.35f, 0.6f, 1, 12f)]
        public void Asset_MatchesTheDesignTable(string name, SkillPhase phase, float cooldown,
                                                float castTime, float total, int hits, float damage)
        {
            SkillData s = Load(name);

            Assert.That(s.role, Is.EqualTo(Role.Wizard));
            Assert.That(s.phase, Is.EqualTo(phase));
            Assert.That(s.triggerCooldown, Is.EqualTo(cooldown).Within(0.001f));
            Assert.That(s.HitTime(0), Is.EqualTo(castTime).Within(0.001f));
            Assert.That(s.TotalDuration, Is.EqualTo(total).Within(0.001f));
            Assert.That(s.hitDataList.Count, Is.EqualTo(hits));
            foreach (HitData h in s.hitDataList)
                Assert.That(h.damageData.damage, Is.EqualTo(damage).Within(0.001f));
            Assert.That(s.effects, Is.Not.Empty.And.All.Not.Null, "효과 참조가 끊겼다");
        }

        /// <summary>문서의 가로 · 세로 · 높이는 에셋에서 z · x · y다.</summary>
        [TestCase("부식산탄", 4f, 3.2f, 1.5f)]
        [TestCase("맹독폭파", 3.2f, 2.5f, 1.5f)]
        [TestCase("서리파동", 4.2f, 3.2f, 1.3f)]
        [TestCase("빙하쇄빙", 4f, 3.2f, 1.6f)]
        public void Range_MatchesTheDesignTable(string name, float wide, float deep, float high)
        {
            foreach (HitData h in Load(name).hitDataList)
                Assert.That(h.castRangeScale, Is.EqualTo(new Vector3(deep, high, wide)));
        }

        /// <summary>설치기는 방향이 고정이라 x가 가로다.</summary>
        [Test]
        public void IcePrison_RangeMatchesTheDesignTable()
        {
            foreach (HitData h in Load("얼음감옥").hitDataList)
                Assert.That(h.castRangeScale, Is.EqualTo(new Vector3(4.5f, 1.4f, 3.5f)));
        }

        // ── 독 ───────────────────────────────────────────

        [Test]
        public void Poison_TicksEverySecond_ForSixSeconds()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            float full = enemy.Health.CurValue;

            Poison.Apply(enemy, 3);
            var poison = enemy.GetComponent<Poison>();
            for (int i = 0; i < 80; i++) poison.Tick(0.1f);

            Assert.That(full - enemy.Health.CurValue, Is.EqualTo(18f).Within(0.01f), "3스택 × 1 × 6초");
            Assert.That(Poison.StacksOn(enemy), Is.Zero);
        }

        [Test]
        public void Poison_CapsAtTen_AndRefreshesItsTime()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            Poison.Apply(enemy, 8);
            var poison = enemy.GetComponent<Poison>();
            poison.Tick(0.5f);
            Poison.Apply(enemy, 8);

            Assert.That(poison.Stacks, Is.EqualTo(Poison.MaxStacks));
            Assert.That(poison.Remaining, Is.EqualTo(Poison.Duration).Within(0.001f));
        }

        // ── 냉기 ─────────────────────────────────────────

        [Test]
        public void Chill_SlowsOnce_AndGivesTheSpeedBack()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            Entity body = enemy.Owner;
            body.Stats.Set(StatType.MoveSpeed, 10f);

            Chill.Apply(enemy, 1);
            Chill.Apply(enemy, 1);
            Assert.That(body.Stats.GetValue(StatType.MoveSpeed), Is.EqualTo(7f).Within(0.01f), "스택마다 느려지면 안 된다");
            Assert.That(body.AttackSpeedScale, Is.EqualTo(1f).Within(0.001f));

            enemy.GetComponent<Chill>().Tick(4.1f);
            Assert.That(body.Stats.GetValue(StatType.MoveSpeed), Is.EqualTo(10f).Within(0.01f));
            Assert.That(body.AttackSpeedScale, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ThirdChill_Freezes_AndFrozenBodiesTakeNoMore()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            Chill.Apply(enemy, 3);

            Assert.That(enemy.HasDebuff(Debuff.Freeze), Is.True);
            Assert.That(Chill.IsChilled(enemy), Is.False, "얼면 냉기는 초기화된다");
            Assert.That(enemy.Statuses.Remaining(StatusKind.Freeze), Is.EqualTo(2f).Within(0.001f));

            Chill.Apply(enemy, 3);
            Assert.That(Chill.IsChilled(enemy), Is.False);
        }

        [Test]
        public void FreezeExtension_WorksOnlyOncePerFreeze()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            Chill.Apply(enemy, 3);
            Chill.ExtendFreeze(enemy, 0.5f);
            Chill.ExtendFreeze(enemy, 0.5f);

            Assert.That(enemy.Statuses.Remaining(StatusKind.Freeze), Is.EqualTo(2.5f).Within(0.001f));
        }

        /// <summary>강인도를 가진 몸은 얼지 않고 동상에 걸린다.</summary>
        [Test]
        public void GuardedEnemy_GetsFrostbiteInsteadOfFreeze()
        {
            Combat boss = NewEnemy(Vector3.zero);
            boss.SetGuard(60f, 4f);
            float guard = boss.Guard.CurValue;

            Chill.Apply(boss, 3);

            Assert.That(boss.HasDebuff(Debuff.Freeze), Is.False);
            Assert.That(Chill.IsFrozen(boss), Is.True, "쇄빙은 동상에도 통한다");
            Assert.That(guard - boss.Guard.CurValue, Is.EqualTo(Chill.FrostbiteGuardDamage).Within(0.001f));
            Assert.That(boss.Owner.AttackSpeedScale, Is.EqualTo(0.6f).Within(0.001f));
        }

        // ── 시전 ─────────────────────────────────────────

        [Test]
        public void PoisonFog_MarksEveryoneInFront_ButNotBehind()
        {
            Combat near = NewEnemy(new Vector3(0f, 0f, 2f));
            Combat far = NewEnemy(new Vector3(2f, 0f, 7f));
            Combat behind = NewEnemy(new Vector3(0f, 0f, -3f));

            Cast("독안개", near);

            Assert.That(Poison.StacksOn(near), Is.EqualTo(1));
            Assert.That(Poison.StacksOn(far), Is.EqualTo(1));
            Assert.That(Poison.StacksOn(behind), Is.Zero);
        }

        [Test]
        public void PoisonNeedles_StackOnTheTargetOnly()
        {
            Combat target = NewEnemy(new Vector3(0f, 0f, 4f));
            Combat beside = NewEnemy(new Vector3(0.3f, 0f, 4f));

            Cast("독침연탄", target);

            Assert.That(Poison.StacksOn(target), Is.EqualTo(4));
            Assert.That(Poison.StacksOn(beside), Is.Zero);
        }

        [Test]
        public void CorrosiveShot_StacksOnEveryoneAround()
        {
            Combat target = NewEnemy(new Vector3(0f, 0f, 4f));
            Combat beside = NewEnemy(new Vector3(0.8f, 0f, 4f));

            Cast("부식산탄", target);

            Assert.That(Poison.StacksOn(target), Is.EqualTo(3));
            Assert.That(Poison.StacksOn(beside), Is.EqualTo(3));
        }

        /// <summary>폭발이 겹쳐도 한 명당 한 번. 독이 없는 옆 적은 기본 피해만 받는다.</summary>
        [Test]
        public void PoisonBurst_PaysPerStack_AndClearsThePoison()
        {
            Combat a = NewEnemy(new Vector3(0f, 0f, 4f));
            Combat b = NewEnemy(new Vector3(0.4f, 0f, 4f));
            Combat clean = NewEnemy(new Vector3(-0.4f, 0f, 4f));
            Combat away = NewEnemy(new Vector3(6f, 0f, 4f));
            Poison.Apply(a, 8);
            Poison.Apply(b, 2);

            Cast("맹독폭파", a);

            Assert.That(Lost(a), Is.EqualTo(46f).Within(0.01f), "10 + 8 × 4.5");
            Assert.That(Lost(b), Is.EqualTo(19f).Within(0.01f), "10 + 2 × 4.5");
            Assert.That(Lost(clean), Is.EqualTo(10f).Within(0.01f));
            Assert.That(Lost(away), Is.Zero);
            Assert.That(Poison.StacksOn(a) + Poison.StacksOn(b), Is.Zero);
        }

        [Test]
        public void PoisonBurst_WithoutPoison_StillHitsTheTarget()
        {
            Combat target = NewEnemy(new Vector3(0f, 0f, 4f));
            Cast("맹독폭파", target);
            Assert.That(Lost(target), Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void IcicleSpears_ChillOnTheFirstAndThirdHit()
        {
            Combat clean = NewEnemy(new Vector3(0f, 0f, 4f));
            Cast("고드름창", clean);
            Assert.That(clean.GetComponent<Chill>().Stacks, Is.EqualTo(2), "세 발이 다 쌓으면 혼자 얼린다");
            Assert.That(clean.HasDebuff(Debuff.Freeze), Is.False);

            BattleRegistry.Clear();   // 앞의 적도 냉기가 걸려 있어 남겨 두면 그쪽을 겨눈다
            Combat chilled = NewEnemy(new Vector3(0f, 0f, 4f));
            Chill.Apply(chilled, 1);
            Cast("고드름창", chilled);
            Assert.That(chilled.HasDebuff(Debuff.Freeze), Is.True);
        }

        [Test]
        public void IcicleSpears_ExtendTheFreezeOnce()
        {
            Combat target = NewEnemy(new Vector3(0f, 0f, 4f));
            Chill.Apply(target, 3);
            Cast("고드름창", target);
            Assert.That(target.Statuses.Remaining(StatusKind.Freeze), Is.EqualTo(2.5f).Within(0.001f));
        }

        /// <summary>언 적이 범위에 있으면 옆 적의 냉기가 한 틱에 2씩 쌓인다.</summary>
        [Test]
        public void IcePrison_SpreadsChillFromTheFrozen()
        {
            Combat target = NewEnemy(new Vector3(0f, 0f, 4f));
            Combat beside = NewEnemy(new Vector3(0.8f, 0f, 4f));
            Chill.Apply(target, 3);

            Cast("얼음감옥", target);
            Assert.That(Installation.Live.Count, Is.EqualTo(1));
            Installation.Live[0].Tick(0.3f);

            Assert.That(beside.GetComponent<Chill>().Stacks, Is.EqualTo(2));
        }

        [Test]
        public void GlacierShatter_KeepsTheFreeze_AndShardsHitTheRest()
        {
            Combat frozen = NewEnemy(new Vector3(0f, 0f, 4f));
            Combat beside = NewEnemy(new Vector3(0.8f, 0f, 4f));
            Chill.Apply(frozen, 3);

            Cast("빙하쇄빙", frozen);

            Assert.That(Lost(frozen), Is.EqualTo(27f).Within(0.01f));
            Assert.That(frozen.HasDebuff(Debuff.Freeze), Is.True, "쇄빙은 빙결을 풀지 않는다");
            Assert.That(Lost(beside), Is.EqualTo(10f).Within(0.01f));
            Assert.That(beside.GetComponent<Chill>().Stacks, Is.EqualTo(1));
        }

        /// <summary>언 적 둘 사이에 끼어도 파편은 한 번만 맞는다.</summary>
        [Test]
        public void GlacierShatter_ShardsHitEachEnemyOnlyOnce()
        {
            Combat a = NewEnemy(new Vector3(-0.4f, 0f, 4f));
            Combat b = NewEnemy(new Vector3(0.4f, 0f, 4f));
            Combat between = NewEnemy(new Vector3(0f, 0f, 4f));
            Chill.Apply(a, 3);
            Chill.Apply(b, 3);

            Cast("빙하쇄빙", a);

            Assert.That(Lost(between), Is.EqualTo(10f).Within(0.01f));
            Assert.That(between.GetComponent<Chill>().Stacks, Is.EqualTo(1));
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static float Lost(Combat c) => c.Health.MaxValue - c.Health.CurValue;

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/SK_WZ{name}.asset");
            Assert.IsNotNull(s, $"SK_WZ{name} 에셋이 없다");
            return s;
        }

        /// <summary>원점에 선 시전자가 target을 겨눠 끝까지 시전한다.</summary>
        private void Cast(string name, Combat target)
        {
            var go = new GameObject("Caster", typeof(Rigidbody), typeof(Physics), typeof(Combat), typeof(Entity));
            spawned.Add(go);
            EditModeLifecycle.AwakeEntity(go.GetComponent<Entity>());
            go.GetComponent<Physics>().Teleport(Vector3.zero, 0f);

            SkillData skill = Load(name);
            var state = (SkillState)skill.CreateState(new SkillContext
            {
                data = skill, caster = go.GetComponent<Entity>(), target = target.Owner,
                targetInfo = TargetInfo.None, damageScale = 1f,
            });
            state.Enter();
            state.Tick(skill.TotalDuration + 0.01f);
        }

        private Combat NewEnemy(Vector3 pos)
        {
            var go = new GameObject("Enemy");
            spawned.Add(go);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>();
            var enemy = EditModeLifecycle.AwakeEntity(go.AddComponent<Enemy>());
            BattleRegistry.RegisterEnemy(enemy);

            // 에디트모드에는 물리 스텝이 없다. 방금 세운 콜라이더를 훑기가 보려면 직접 맞춰 준다.
            UnityEngine.Physics.SyncTransforms();
            enemy.Combat.SetMaxHealth(1000f);
            return enemy.Combat;
        }
    }
}
