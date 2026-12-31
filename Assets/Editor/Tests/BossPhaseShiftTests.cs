using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 보스 페이즈 전환 — 체력이 반이 되면 하던 것을 끊고 포효하고, 그동안 무적이다.
    /// 무적이 안 풀리면 판을 못 끝내므로 <b>풀리는 쪽</b>을 더 꼼꼼히 본다.
    /// </summary>
    public class BossPhaseShiftTests
    {
        private const string PrefabPath = "Assets/Prefabs/Enemy/Enemy_Boss.prefab";
        private const string BrainPath = "Assets/Data/Enemy/Brain_Boss.asset";

        private GameObject go, foe;
        private Enemy boss;
        private EnemyPatternAction action;
        private Entity target;

        [SetUp]
        public void SetUp()
        {
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            boss = go.GetComponent<Enemy>();
            action = go.GetComponent<EnemyPatternAction>();

            // 에디터 테스트에서는 유니티가 불러 주지 않는다.
            Wake(boss.Physics); Wake(boss.Combat); Wake(go.GetComponent<EnemyControl>()); Wake(boss); Wake(action);
            foreach (Attack box in go.GetComponentsInChildren<Attack>(true)) Wake(box);
            Call(action, "Start");

            foe = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            target = foe.GetComponent<Entity>();
            foe.transform.position = Vector3.right * 2f;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(foe);
        }

        [Test]
        public void HugeHit_StopsAtTheThreshold_AndNothingLandsAfter()
        {
            Combat c = boss.Combat;
            Assert.That(c.HitDamageOnly(Damage(c.Health.MaxValue * 5f)), Is.True);

            Assert.That(c.IsDead, Is.False, "큰 한 방이 전환을 건너뛰었다");
            Assert.That(c.Health.Ratio, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(action.ShiftPending, Is.True);
            Assert.That(c.HitDamageOnly(Damage(50f)), Is.False, "전환을 기다리는 동안 맞았다");
        }

        [Test]
        public void AboveTheThreshold_NothingHappens()
        {
            Combat c = boss.Combat;
            c.HitDamageOnly(Damage(c.Health.MaxValue * 0.4f));

            Assert.That(action.ShiftPending, Is.False);
            Assert.That(c.AssistInvulnerable, Is.False);
        }

        [Test]
        public void Invulnerable_UntilTheBurstEnds_ThenHittable_AndOnlyOnce()
        {
            Combat c = boss.Combat;
            EnemyPattern p = action.Patterns[0];
            BeginShift();

            Run(p.telegraph + p.active - 0.1f);
            Assert.That(action.IsShifting, Is.True);
            Assert.That(c.HitDamageOnly(Damage(10f)), Is.False, "연출 도중에 맞았다");

            Run(0.2f);
            Assert.That(action.IsShifting, Is.False);
            Assert.That(action.Phase, Is.EqualTo(EnemySpecialPhase.Recovery));
            Assert.That(c.HitDamageOnly(Damage(10f)), Is.True, "무적이 안 풀렸다");
            Assert.That(action.ShiftPending, Is.False, "두 번 전환한다");

            c.HitDamageOnly(Damage(c.Health.MaxValue * 5f));
            Assert.That(c.Health.IsEmpty, Is.True, "두 번째 페이즈에서 안 죽는다");
        }

        [Test]
        public void Cancelled_ClearsInvulnerability()
        {
            BeginShift();
            action.Cancel();

            Assert.That(action.IsShifting, Is.False);
            Assert.That(boss.Combat.AssistInvulnerable, Is.False, "끊긴 뒤에도 무적이 남았다");
        }

        [Test]
        public void BrokenGuard_IsRestored()
        {
            Combat c = boss.Combat;
            bool? broken = null;
            c.OnGuardBreakChanged += b => broken = b;

            typeof(GuardMeter).GetField("breakTimer", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(typeof(Combat).GetProperty("GuardM", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c), 3f);
            Assert.That(c.IsGuardBroken, Is.True);

            BeginShift();

            Assert.That(c.IsGuardBroken, Is.False);
            Assert.That(broken, Is.False, "무방비가 풀린 걸 화면이 모른다");
        }

        /// <summary>두 곳에 적힌 문턱이 어긋나면 전환 전에 격노가 먼저 나가 버린다.</summary>
        [Test]
        public void Threshold_MatchesTheBrainRule()
        {
            var brain = AssetDatabase.LoadAssetAtPath<BossBrainAsset>(BrainPath);
            EnemyPattern[] patterns = action.Patterns;
            int found = 0;

            foreach (BossBrainAsset.PatternRule r in brain.patterns)
            {
                float shift = patterns[r.index].shiftHealthRatio;
                if (shift <= 0f) continue;
                found++;
                Assert.That(r.maxHealthRatio, Is.EqualTo(shift), r.label);
                Assert.That(patterns[r.index].once, Is.True, $"{r.label}: 전환인데 1회성이 아니다");
            }

            Assert.That(found, Is.EqualTo(1));
        }

        /// <summary>때리는 게 아니라 충격파에 튕겨 나가는 연출이다. 붙어 있던 주인공은 멀리 밀리되 체력은 그대로여야 한다.</summary>
        [Test]
        public void Shockwave_PushesWithoutDamage()
        {
            BeginShift();
            HitData hit = (HitData)typeof(EnemyPatternAction)
                .GetMethod("BuildHit", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(action, new object[] { action.Patterns[0] });

            Assert.That(hit.damageData.damage, Is.Zero);
            Assert.That(hit.mode, Is.EqualTo(KnockbackMode.AwayFromCaster), "사방으로 밀지 않는다");
            Assert.That(hit.pushDistance, Is.GreaterThan(3.2f), "충격파 밖까지 안 밀린다");
        }

        /// <summary>전환이 끝난 뒤 이미 쓴 격노만 계속 고르면 보스가 2페이즈 내내 서 있기만 한다.</summary>
        [Test]
        public void AfterTheShift_TheBossKeepsAttacking()
        {
            var control = go.GetComponent<EnemyControl>();
            FieldInfo current = typeof(EnemyPatternAction).GetField("current", BindingFlags.Instance | BindingFlags.NonPublic);
            boss.Combat.HitDamageOnly(Damage(boss.Combat.Health.MaxValue));

            bool shifted = false, attacked = false;
            for (float t = 0f; t < 6f && !attacked; t += 0.02f)
            {
                control.SetTarget(target);
                control.Tick(0.02f);
                shifted |= action.IsShifting;
                attacked = shifted && action.IsRunning && (int)current.GetValue(action) != action.ShiftIndex;
            }

            Assert.That(shifted, Is.True, "전환이 시작되지 않았다");
            Assert.That(attacked, Is.True, "전환 뒤로 아무 패턴도 쓰지 않는다");
        }

        private void BeginShift()
        {
            boss.Combat.HitDamageOnly(Damage(boss.Combat.Health.MaxValue));
            Assert.That(action.TryBeginShift(target), Is.True);
        }

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.02f) action.Tick(0.02f);
        }

        private static DamageData Damage(float amount) => new DamageData { damage = amount };

        private static void Wake(object component) => Call(component, "Awake");

        private static void Call(object component, string method)
        {
            for (System.Type t = component.GetType(); t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (m == null) continue;
                m.Invoke(component, null);
                return;
            }
        }
    }
}
