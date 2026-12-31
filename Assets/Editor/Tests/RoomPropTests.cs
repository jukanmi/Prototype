using System.Collections.Generic;
using NUnit.Framework;
using Prototype;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>방 기믹 — 함정의 박자, 바닥 판정, 파괴물의 체력, 방 크기를 따라가는가.</summary>
    public class RoomPropTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned)
                if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        private T Prop<T>(Vector3 at) where T : Component
        {
            var go = new GameObject(typeof(T).Name);
            spawned.Add(go);
            go.transform.position = at;
            return go.AddComponent<T>();
        }

        // ── 함정의 박자 ─────────────────────────────────

        [TestCase(0f, TrapPhase.Idle)]
        [TestCase(1.9f, TrapPhase.Idle)]
        [TestCase(2.1f, TrapPhase.Telegraph)]
        [TestCase(2.9f, TrapPhase.Telegraph)]
        [TestCase(3.1f, TrapPhase.Active)]
        [TestCase(3.6f, TrapPhase.Idle)]    // 한 바퀴 3.5초
        public void Trap_GoesIdleTelegraphActive(float clock, TrapPhase expected)
            => Assert.That(TrapCycleRules.PhaseAt(clock, 2f, 1f, 0.5f), Is.EqualTo(expected));

        /// <summary>예고를 0으로 저작해도 예고 없이 켜지지 않는다.</summary>
        [Test]
        public void Trap_NeverSkipsTelegraph()
            => Assert.That(TrapCycleRules.PhaseAt(2.1f, 2f, 0f, 1f), Is.EqualTo(TrapPhase.Telegraph));

        [Test]
        public void Trap_WithoutIdle_IsAlwaysOn()
        {
            Assert.That(TrapCycleRules.PhaseAt(0f, 0f, 1f, 1f), Is.EqualTo(TrapPhase.Active));
            Assert.That(TrapCycleRules.PhaseAt(99f, 0f, 1f, 1f), Is.EqualTo(TrapPhase.Active));
        }

        [Test]
        public void Trap_RepeatsOnlyWhenItShould()
        {
            Assert.That(TrapCycleRules.RepeatAfter(0f, alwaysOn: false), Is.EqualTo(float.PositiveInfinity));
            Assert.That(TrapCycleRules.RepeatAfter(0.3f, alwaysOn: false), Is.EqualTo(0.3f));
            Assert.That(TrapCycleRules.RepeatAfter(0f, alwaysOn: true), Is.EqualTo(TrapCycleRules.MinRepeat));
        }

        // ── 누가 밟았나 (docs/Room_Prop_Rules.md) ───────

        [TestCase(true, false, false, false)]   // 적 · 켜졌다 꺼지는 함정: 경직까지 받는다
        [TestCase(true, false, true, true)]     // 적 · 늘 켜진 함정: 피해만
        [TestCase(true, true, false, true)]     // 보스: 언제나 피해만
        [TestCase(true, true, true, true)]
        [TestCase(false, false, true, false)]   // 아군: 언제나 그대로 맞는다
        [TestCase(false, false, false, false)]
        public void Trap_DamageOnly_ForBossesAndAlwaysOn(bool isEnemy, bool isBoss, bool alwaysOn, bool expected)
            => Assert.That(TrapVictimRules.DamageOnly(isEnemy, isBoss, alwaysOn), Is.EqualTo(expected));

        [Test]
        public void Trap_IsWeaker_OnlyForEnemiesOnAlwaysOnTraps()
        {
            Assert.That(TrapVictimRules.DamageScale(true, true, 0.3f), Is.EqualTo(0.3f));
            Assert.That(TrapVictimRules.DamageScale(true, false, 0.3f), Is.EqualTo(1f));
            Assert.That(TrapVictimRules.DamageScale(false, true, 0.3f), Is.EqualTo(1f));
        }

        /// <summary>적은 함정을 모르고 밟는다. 길막이로 등록되면 돌아가 버린다.</summary>
        [Test]
        public void Enemies_WalkAround_ObstaclesAndBreakables_ButNotTraps()
        {
            Assert.That(typeof(IWalkBlocker).IsAssignableFrom(typeof(ObstacleProp)), Is.True);
            Assert.That(typeof(IWalkBlocker).IsAssignableFrom(typeof(BreakableProp)), Is.True);
            Assert.That(typeof(IWalkBlocker).IsAssignableFrom(typeof(TrapProp)), Is.False);
        }

        // ── 바닥 판정 ───────────────────────────────────

        [Test]
        public void Trap_TouchesFeetOnIt_ButNotJumpingOver()
        {
            RoomRect area = RoomPropRules.Footprint(new Vector3(3f, 0f, 1f), new Vector2(2f, 1f));

            Assert.That(RoomPropRules.TrapTouches(in area, new Vector3(3.9f, 0f, 1.4f), 0f, 0.4f), Is.True);
            Assert.That(RoomPropRules.TrapTouches(in area, new Vector3(4.1f, 0f, 1f), 0f, 0.4f), Is.False);
            Assert.That(RoomPropRules.TrapTouches(in area, new Vector3(3f, 0f, 1.6f), 0f, 0.4f), Is.False);
            Assert.That(RoomPropRules.TrapTouches(in area, new Vector3(3f, 0f, 1f), 1f, 0.4f), Is.False);
        }

        [Test]
        public void FitsIn_CatchesPropsBuriedInWalls()
        {
            var room = new RoomRect(-6f, 6f, -3f, 3f);
            RoomRect inside = RoomPropRules.Footprint(new Vector3(5f, 0f, 0f), Vector2.one);
            RoomRect buried = RoomPropRules.Footprint(new Vector3(5.8f, 0f, 0f), Vector2.one);

            Assert.That(RoomPropRules.FitsIn(in room, in inside), Is.True);
            Assert.That(RoomPropRules.FitsIn(in room, in buried), Is.False);
        }

        // ── 파괴물 ──────────────────────────────────────

        [Test]
        public void Breakable_BreaksOnce_WhenHealthRunsOut()
        {
            BreakableProp crate = Prop<BreakableProp>(Vector3.zero);
            int broken = 0, struck = 0;
            System.Action<BreakableProp> count = p => { if (p == crate) broken++; };
            System.Action<BreakableProp> countStruck = p => { if (p == crate) struck++; };
            BreakableProp.Broken += count;
            BreakableProp.Struck += countStruck;

            try
            {
                var hit = new HitData { damageData = new DamageData(20f) };   // 기본 체력 30

                Assert.That(crate.Hit(in hit, null), Is.True);
                Assert.That(crate.IsBroken, Is.False);
                Assert.That(crate.HealthLeft, Is.EqualTo(10f));

                Assert.That(crate.Hit(in hit, null), Is.True);
                Assert.That(crate.IsBroken, Is.True);

                Assert.That(crate.Hit(in hit, null), Is.False, "부서진 뒤에도 투사체를 먹는다");
                Assert.That(broken, Is.EqualTo(1));
                Assert.That(struck, Is.EqualTo(1), "맞는 소리는 안 부서진 한 대에만 난다");
            }
            finally
            {
                BreakableProp.Broken -= count;
                BreakableProp.Struck -= countStruck;
            }
        }

        /// <summary>히트박스는 Wall 레이어를 무시한다. 파괴물이 닿는 레이어에 있어야 맞는다.</summary>
        [Test]
        public void HitboxLayers_ReachDefault_ButNotWall()
        {
            foreach (string hitbox in new[] { CombatLayers.AllyHitbox, CombatLayers.EnemyHitbox })
            {
                int mask = Attack.BuildSweepMask(LayerMask.NameToLayer(hitbox));
                Assert.That(mask & (1 << LayerMask.NameToLayer("Default")), Is.Not.Zero, hitbox);
                Assert.That(mask & (1 << LayerMask.NameToLayer("Wall")), Is.Zero, hitbox);
            }
        }

        // ── 비치는 기둥 ─────────────────────────────────

        [Test]
        public void SeeThrough_OpensOnlyBehindTheProp()
        {
            Assert.That(SeeThroughRules.IsBehind(1f, 0f), Is.True);
            Assert.That(SeeThroughRules.IsBehind(-1f, 0f), Is.False, "앞에 섰는데 기둥이 뚫린다");
        }

        [Test]
        public void SeeThrough_FadesInAndOut()
        {
            Assert.That(SeeThroughRules.Step(0f, true, 0.05f, 0.2f), Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(SeeThroughRules.Step(1f, false, 0.05f, 0.2f), Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(SeeThroughRules.Step(0.9f, true, 1f, 0.2f), Is.EqualTo(1f));
            Assert.That(SeeThroughRules.Step(0f, true, 0f, 0f), Is.EqualTo(1f), "0초면 바로 열린다");
        }

        // ── 방 크기 ─────────────────────────────────────

        /// <summary>배선하지 않아도 따라가고, 앵커 밑에 둔 것은 두 번 옮기지 않는다.</summary>
        [Test]
        public void Room_MovesProps_ExactlyOnce()
        {
            ObstacleProp loose = Prop<ObstacleProp>(new Vector3(6f, 0f, 2f));
            ObstacleProp wired = Prop<ObstacleProp>(new Vector3(6f, 0f, 2f));

            var holder = new GameObject("Anchor");
            spawned.Add(holder);
            wired.transform.SetParent(holder.transform, true);

            StageRoom room = Prop<StageRoom>(Vector3.zero);
            room.Configure(new RoomRect(-12f, 12f, -3f, 3f), anchorTargets: new[] { holder.transform });
            room.Apply(80);

            Assert.That(loose.transform.position.z, Is.EqualTo(1.6f).Within(0.001f));
            Assert.That(wired.transform.position.z, Is.EqualTo(2f).Within(0.001f), "앵커(원점)를 따라가야 한다");
        }
    }
}
