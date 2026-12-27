using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 테스트를 Assets/Tests/EditMode/ 가 아니라 여기(Assembly-CSharp-Editor)에 둔다.
    /// asmdef로 만든 어셈블리는 Assembly-CSharp(게임 코드)를 참조할 수 없다는 유니티 제약 때문에,
    /// 게임 코드 전체를 asmdef로 쪼개기 전까지는 이 위치가 유일하게 동작하는 자리다.
    /// </summary>
    public class RecentHitEnemyHUDTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private RecentHitEnemyHUD hud;

        private const string PrefabPath = "Assets/Prefabs/CombatManager.prefab";
        private const string CanvasName = "RecentHitEnemyCanvas";

        /// <summary>
        /// <b>프리팹에서 떠 온다.</b> 화면 조립이 코드에서 프리팹으로 옮겨 간 뒤로는
        /// 빈 GameObject에 컴포넌트만 붙이면 판도 체력 바도 없어 <c>IsVisible</c>이 늘 false다 —
        /// 이 클래스의 검사 대부분이 조용히 무의미해진다.
        ///
        /// <c>CombatManager</c> 전체가 아니라 <c>RecentHitEnemyCanvas</c> 자식만 떠 온다. 이 화면만 보면 된다.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, $"{PrefabPath} 를 못 찾았다.");

            Transform canvas = prefab.transform.Find(CanvasName);
            Assert.That(canvas, Is.Not.Null,
                $"{PrefabPath} 에 {CanvasName} 자식이 없다 — 프리팹 계층이 바뀌었다.");

            GameObject go = Object.Instantiate(canvas.gameObject);
            spawned.Add(go);

            hud = go.GetComponent<RecentHitEnemyHUD>();
            Assert.That(hud, Is.Not.Null, $"{CanvasName} 에 RecentHitEnemyHUD 가 없다.");

            // 에디트 모드는 OnEnable을 안 부른다. 직접 불러 static 이벤트를 구독하게 한다.
            Call("OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            // OnDisable도 안 부른다. 직접 불러 static 구독을 떼어내야 다음 테스트가 오염되지 않는다.
            if (hud != null) Call("OnDisable");

            for (int i = 0; i < spawned.Count; i++)
                Object.DestroyImmediate(spawned[i]);

            spawned.Clear();
            hud = null;
        }

        [Test]
        public void AlliedAttackOnEnemy_ShowsTheEnemy()
        {
            Combat attacker = NewAlly();
            Combat target = NewEnemy();

            attacker.Attack(target, in Poke);

            Assert.That(hud.IsVisible, Is.True);
            Assert.That(hud.CurrentTarget, Is.SameAs(target));
        }

        [Test]
        public void EnemyAttackOnAlly_StaysHidden()
        {
            Combat attacker = NewEnemy();
            Combat target = NewAlly();

            attacker.Attack(target, in Poke);

            Assert.That(hud.IsVisible, Is.False);
            Assert.That(hud.CurrentTarget, Is.Null);
        }

        [Test]
        public void NewerAlliedHit_ReplacesTarget()
        {
            Combat attacker = NewAlly();
            Combat first = NewEnemy();
            Combat second = NewEnemy();

            attacker.Attack(first, in Poke);
            attacker.Attack(second, in Poke);

            Assert.That(hud.CurrentTarget, Is.SameAs(second));
            Assert.That(hud.IsVisible, Is.True);
        }

        [Test]
        public void HitRejectedByInvincibility_DoesNotRetrack()
        {
            Combat attacker = NewAlly();
            Combat downed = NewEnemy();
            Combat other = NewEnemy();

            attacker.Attack(downed, in Knockdown);   // 다운 = 무적 상태로 진입
            Assert.That(downed.CombatState, Is.EqualTo(CombatState.Down));

            attacker.Attack(other, in Poke);         // 표시를 다른 적으로 옮긴다
            Assert.That(hud.CurrentTarget, Is.SameAs(other));

            // 무적인 적을 OTG 아닌 공격으로 때린다 — 적중이 성립하지 않으므로 표시가 옮겨가면 안 된다.
            attacker.Attack(downed, in Poke);

            Assert.That(hud.CurrentTarget, Is.SameAs(other));
        }

        [Test]
        public void HealthBar_ShrinksWithTargetHealth()
        {
            Combat attacker = NewAlly();
            Combat target = NewEnemy();
            float half = target.Health.MaxValue * 0.5f;

            var chunk = new HitData
            {
                damageData = new DamageData(half),
                targetState = CombatState.Neutral,
                nextState = CombatState.LightHit,
                mode = KnockbackMode.Fixed,
                fixedDir = Vector3.forward,
            };
            attacker.Attack(target, in chunk);

            Assert.That(target.Health.Ratio, Is.EqualTo(0.5f).Within(0.01f), "선행 조건: 체력이 절반이어야 한다");
            Assert.That(hud.HealthFillRatio, Is.EqualTo(0.5f).Within(0.01f));
        }

        /// <summary>막대 밑에 "현재/최대"가 따라 붙는다.</summary>
        [Test]
        public void Numbers_FollowTargetHealth()
        {
            Combat attacker = NewAlly();
            Combat target = NewEnemy();

            attacker.Attack(target, in Poke);

            Assert.That(hud.CurrentNumbers,
                        Is.EqualTo(RecentHitEnemyHUD.FormatNumbers(target.Health.CurValue, target.Health.MaxValue)));
        }

        [TestCase(27.3f, 165f, "28/165")]
        [TestCase(0.4f, 100f, "1/100")]
        [TestCase(0f, 100f, "0/100")]
        [TestCase(-3f, 100f, "0/100")]
        public void FormatNumbers_RoundsUp_AndClampsAtZero(float cur, float max, string expected)
        {
            Assert.That(RecentHitEnemyHUD.FormatNumbers(cur, max), Is.EqualTo(expected));
        }

        [Test]
        public void AfterVisibleDuration_Hides()
        {
            Combat attacker = NewAlly();
            Combat target = NewEnemy();
            attacker.Attack(target, in Poke);

            hud.TickExpiry(Time.unscaledTime);
            Assert.That(hud.IsVisible, Is.True, "만료 전에는 계속 보여야 한다");

            hud.TickExpiry(Time.unscaledTime + 100f);

            Assert.That(hud.IsVisible, Is.False);
            Assert.That(hud.CurrentTarget, Is.Null);
        }

        [Test]
        public void TargetDeath_Hides()
        {
            Combat attacker = NewAlly();
            Combat target = NewEnemy();
            attacker.Attack(target, in Poke);
            Assert.That(hud.IsVisible, Is.True);

            target.TakeDamage(new DamageData(9999f));

            Assert.That(target.IsDead, Is.True);
            Assert.That(hud.IsVisible, Is.False);
            Assert.That(hud.CurrentTarget, Is.Null);
        }

        // ── 적마다 따로 ───────────────────────────────────

        /// <summary>광역기로 둘을 맞히면 막대도 둘이다 — 나중에 맞은 쪽이 먼저 것을 지우지 않는다.</summary>
        [Test]
        public void TwoEnemiesHit_EachGetsOwnBar()
        {
            Combat attacker = NewAlly();
            Combat first = NewEnemy();
            Combat second = NewEnemy();

            attacker.Attack(first, in Poke);
            attacker.Attack(second, in Poke);

            Assert.That(hud.VisibleCount, Is.EqualTo(2));
            Assert.That(hud.IsShowing(first), Is.True);
            Assert.That(hud.IsShowing(second), Is.True);
        }

        [Test]
        public void OneOfTwoDies_OnlyItsBarHides()
        {
            Combat attacker = NewAlly();
            Combat dying = NewEnemy();
            Combat other = NewEnemy();

            attacker.Attack(dying, in Poke);
            attacker.Attack(other, in Poke);

            dying.TakeDamage(new DamageData(9999f));

            Assert.That(hud.IsShowing(dying), Is.False);
            Assert.That(hud.IsShowing(other), Is.True);
            Assert.That(hud.CurrentTarget, Is.SameAs(other));
        }

        /// <summary>같은 적을 연타해도 막대는 하나다 — 맞을 때마다 새로 복제하면 겹겹이 쌓인다.</summary>
        [Test]
        public void SameEnemyHitTwice_KeepsOneBar()
        {
            Combat attacker = NewAlly();
            Combat target = NewEnemy();

            attacker.Attack(target, in Poke);
            attacker.Attack(target, in Poke);

            Assert.That(hud.VisibleCount, Is.EqualTo(1));
        }

        /// <summary>안 맞은 적에게는 막대가 없다 — 맞아야 켜진다.</summary>
        [Test]
        public void UntouchedEnemy_HasNoBar()
        {
            Combat attacker = NewAlly();
            Combat hit = NewEnemy();
            Combat idle = NewEnemy();

            attacker.Attack(hit, in Poke);

            Assert.That(hud.IsShowing(idle), Is.False);
        }

        // ── 헬퍼 ─────────────────────────────────────────

        /// <summary>죽지 않을 만큼 약한 한 대. 상태 전이만 일으킨다.</summary>
        private static readonly HitData Poke = new HitData
        {
            damageData = new DamageData(1f),
            targetState = CombatState.Neutral,
            nextState = CombatState.LightHit,
            mode = KnockbackMode.Fixed,
            fixedDir = Vector3.forward,
        };

        /// <summary>대상을 Down(= 무적)으로 보내는 한 대. canOtg가 false인 공격을 흘리게 된다.</summary>
        private static readonly HitData Knockdown = new HitData
        {
            damageData = new DamageData(1f),
            targetState = CombatState.Neutral,
            nextState = CombatState.Down,
            mode = KnockbackMode.Fixed,
            fixedDir = Vector3.forward,
        };

        private void Call(string method)
            => typeof(RecentHitEnemyHUD).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);

        private Combat NewAlly() => NewCombatant<Ally>("Ally");

        private Combat NewEnemy() => NewCombatant<Enemy>("Enemy");

        /// <summary>에디트 모드는 Awake를 안 부른다. 직접 부른다.</summary>
        private Combat NewCombatant<T>(string name) where T : Entity
        {
            Entity body = NewObject(name).AddComponent<T>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Physics).GetMethod("Awake", flags).Invoke(body.Physics, null);
            typeof(Combat).GetMethod("Awake", flags).Invoke(body.Combat, null);
            typeof(Entity).GetMethod("Awake", flags).Invoke(body, null);
            return body.Combat;
        }

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go;
        }
    }
}
