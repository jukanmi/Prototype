using NUnit.Framework;
using Prototype;

namespace Prototype.Tests
{
    /// <summary>
    /// 동시 공격 제한. 이 규칙이 없으면 여섯이 둘러싼 순간 <b>피할 수 있는 틈이 아예 없어진다</b> —
    /// 난이도가 아니라 설계 실패라, 여기서 순수 함수로 못 박아 둔다.
    ///
    /// 가장 중요한 항목은 <b>만료</b>다. 반납을 놓치는 경로(공격 중 사망 · 씬 언로드 ·
    /// 상태머신이 공격을 거절)는 반드시 생기고, 한 번 새면 그 자리는 영영 안 돌아온다.
    /// 증상은 "어느 순간부터 적이 아무도 안 때린다"라 원인을 짚기가 대단히 어렵다.
    /// </summary>
    public class AttackTokenPoolTests
    {
        private AttackTokenPool pool;

        [SetUp]
        public void SetUp()
        {
            pool = new AttackTokenPool();
            pool.SetCapacity(2);
            EnemyAttackTokens.ResetAll();
        }

        [TearDown]
        public void TearDown() => EnemyAttackTokens.ResetAll();

        // ── 정원 ────────────────────────────────────────

        [Test]
        public void UpToCapacity_Succeeds()
        {
            Assert.That(pool.TryAcquire(1, 0f, 1f), Is.True);
            Assert.That(pool.TryAcquire(2, 0f, 1f), Is.True);
        }

        [Test]
        public void BeyondCapacity_IsRefused()
        {
            pool.TryAcquire(1, 0f, 1f);
            pool.TryAcquire(2, 0f, 1f);

            Assert.That(pool.TryAcquire(3, 0f, 1f), Is.False, "세 번째가 동시에 휘두른다");
            Assert.That(pool.ActiveCount(0f), Is.EqualTo(2));
        }

        [Test]
        public void ReleasedSlot_GoesToTheNextInLine()
        {
            pool.TryAcquire(1, 0f, 1f);
            pool.TryAcquire(2, 0f, 1f);
            pool.Release(1);

            Assert.That(pool.TryAcquire(3, 0f, 1f), Is.True);
        }

        /// <summary>
        /// 이미 쥔 쪽은 언제나 성공한다. 연타 도중에 정원이 줄었다고 휘두르던 팔이 멈추면
        /// 그게 더 이상하다 — 갱신은 새 자리를 요구하지 않는다.
        /// </summary>
        [Test]
        public void Holder_CanAlwaysRenew_EvenWhenFull()
        {
            pool.TryAcquire(1, 0f, 1f);
            pool.TryAcquire(2, 0f, 1f);

            Assert.That(pool.TryAcquire(1, 0.5f, 1f), Is.True);
            Assert.That(pool.ActiveCount(0.5f), Is.EqualTo(2), "갱신이 자리를 하나 더 먹었다");
        }

        [Test]
        public void ReleasingSomethingWeNeverHeld_IsHarmless()
        {
            Assert.DoesNotThrow(() => pool.Release(42));
            Assert.That(pool.ActiveCount(0f), Is.Zero);
        }

        // ── 만료 ────────────────────────────────────────

        /// <summary>공격 도중에 죽은 적의 자리. 반납이 안 와도 임대가 끝나면 열린다.</summary>
        [Test]
        public void ExpiredLease_FreesTheSlot()
        {
            pool.SetCapacity(1);
            pool.TryAcquire(1, 0f, 2f);

            Assert.That(pool.TryAcquire(2, 1f, 2f), Is.False, "아직 임대 중인데 자리가 열렸다");
            Assert.That(pool.TryAcquire(2, 2.5f, 2f), Is.True, "임대가 끝났는데 자리가 안 열린다");
        }

        [Test]
        public void Holds_FollowsTheLeaseClock()
        {
            pool.TryAcquire(1, 0f, 2f);

            Assert.That(pool.Holds(1, 1f), Is.True);
            Assert.That(pool.Holds(1, 3f), Is.False);
            Assert.That(pool.Holds(99, 1f), Is.False);
        }

        [Test]
        public void ActiveCount_DropsAsLeasesExpire()
        {
            pool.SetCapacity(3);
            pool.TryAcquire(1, 0f, 1f);
            pool.TryAcquire(2, 0f, 3f);

            Assert.That(pool.ActiveCount(0f), Is.EqualTo(2));
            Assert.That(pool.ActiveCount(2f), Is.EqualTo(1));
            Assert.That(pool.ActiveCount(4f), Is.Zero);
        }

        // ── 정원 변경 ───────────────────────────────────

        /// <summary>0으로 두면 아무도 공격하지 못하는 방이 조용히 만들어진다.</summary>
        [Test]
        public void CapacityNeverDropsBelowOne()
        {
            pool.SetCapacity(0);
            Assert.That(pool.Capacity, Is.EqualTo(1));

            pool.SetCapacity(-5);
            Assert.That(pool.Capacity, Is.EqualTo(1));
        }

        [Test]
        public void ResetAll_ClearsLeasesAndCapacity()
        {
            pool.SetCapacity(5);
            pool.TryAcquire(1, 0f, 10f);

            pool.ResetAll();

            Assert.That(pool.ActiveCount(0f), Is.Zero);
            Assert.That(pool.Capacity, Is.EqualTo(AttackTokenPool.DefaultCapacity));
        }

        /// <summary>웨이브가 바뀔 때 부른다. 지난 웨이브의 임대가 새 정원을 차지하면 안 된다.</summary>
        [Test]
        public void Clear_EmptiesEveryLease()
        {
            pool.TryAcquire(1, 0f, 10f);
            pool.TryAcquire(2, 0f, 10f);

            pool.Clear();

            Assert.That(pool.ActiveCount(0f), Is.Zero);
            Assert.That(pool.TryAcquire(3, 0f, 1f), Is.True);
        }

        // ── 전체 상한 ────────────────────────────────────

        private static bool Take(AttackTokenCategory category, object holder, float now = 0f)
            => EnemyAttackTokens.TryAcquire(category, holder, now, 10f);

        /// <summary>웨이브 숫자는 종류를 합친 수다. 풀마다 따로 세면 3이라 적고 여섯이 때린다.</summary>
        [Test]
        public void Total_CountsEveryCategoryTogether()
        {
            EnemyAttackTokens.SetCapacity(3, 1);

            Assert.That(Take(AttackTokenCategory.Melee, 1), Is.True);
            Assert.That(Take(AttackTokenCategory.Ranged, 2), Is.True);
            Assert.That(Take(AttackTokenCategory.Heavy, 3), Is.True);

            Assert.That(Take(AttackTokenCategory.Melee, 4), Is.False);
            Assert.That(Take(AttackTokenCategory.Ranged, 5), Is.False);
            Assert.That(Take(AttackTokenCategory.Melee, 1), Is.True, "쥔 쪽의 갱신이 막혔다");
        }

        [Test]
        public void CategoryCaps_StillApplyInsideTheTotal()
        {
            EnemyAttackTokens.SetCapacity(3, 1);

            Assert.That(Take(AttackTokenCategory.Ranged, 1), Is.True);
            Assert.That(Take(AttackTokenCategory.Ranged, 2), Is.True);
            Assert.That(Take(AttackTokenCategory.Ranged, 3), Is.False, "원거리가 자리를 다 먹는다");
            Assert.That(Take(AttackTokenCategory.Melee, 4), Is.True);
        }

        [Test]
        public void SpecialCap_FollowsTheWave()
        {
            EnemyAttackTokens.SetCapacity(3, 2);

            Assert.That(Take(AttackTokenCategory.Heavy, 1), Is.True);
            Assert.That(Take(AttackTokenCategory.Heavy, 2), Is.True);
            Assert.That(Take(AttackTokenCategory.Heavy, 3), Is.False);

            EnemyAttackTokens.ResetAll();
            Assert.That(EnemyAttackTokens.Heavy.Capacity, Is.EqualTo(EnemyAttackTokens.DefaultSpecialCapacity));
            Assert.That(EnemyAttackTokens.TotalCapacity, Is.EqualTo(AttackTokenPool.DefaultCapacity));
        }

        /// <summary>쿨타임 중인 자리도 전체에서 센다. 안 세면 다른 종류가 그 틈에 바로 들어온다.</summary>
        [Test]
        public void Total_CountsCoolingSlots()
        {
            EnemyAttackTokens.SetCapacity(1, 1);
            Take(AttackTokenCategory.Melee, 1);
            EnemyAttackTokens.Melee.Release(1, 1f, 2f);

            Assert.That(Take(AttackTokenCategory.Ranged, 2, 2f), Is.False);
            Assert.That(Take(AttackTokenCategory.Ranged, 2, 3f), Is.True);
        }

        /// <summary>근접 자리를 쥔 고블린이 특수로 바꿀 수 있는지. 자기 자리를 남의 것으로 세면 영영 못 바꾼다.</summary>
        [Test]
        public void CanAcquire_TreatsOwnOtherSlotAsASwap()
        {
            EnemyAttackTokens.SetCapacity(1, 1);
            Take(AttackTokenCategory.Melee, 1);

            Assert.That(EnemyAttackTokens.CanAcquire(AttackTokenCategory.Heavy, 1, 0f), Is.True);
            Assert.That(EnemyAttackTokens.CanAcquire(AttackTokenCategory.Heavy, 2, 0f), Is.False);
            Assert.That(EnemyAttackTokens.Heavy.ActiveCount(0f), Is.Zero, "묻기만 했는데 자리를 가져갔다");
        }

        [Test]
        public void CanAcquire_IsFalse_WhenSpecialIsTaken()
        {
            EnemyAttackTokens.SetCapacity(3, 1);
            Take(AttackTokenCategory.Heavy, 1);

            Assert.That(EnemyAttackTokens.CanAcquire(AttackTokenCategory.Heavy, 2, 0f), Is.False);
            Assert.That(EnemyAttackTokens.CanAcquire(AttackTokenCategory.Heavy, 1, 0f), Is.True);
        }

        // ── 공격 뒤 반납 ─────────────────────────────────

        [Test]
        public void Approaching_OnlyBeforeTheFirstSwing()
        {
            Assert.That(AttackTokenRules.IsApproaching(true, false, false), Is.True, "덮치러 가는 적이 자리를 잃는다");
            Assert.That(AttackTokenRules.IsApproaching(true, true, true), Is.False);
            Assert.That(AttackTokenRules.IsApproaching(true, true, false), Is.False,
                        "공격을 마친 적이 다시 쫓으면서 자리를 계속 붙든다");
            Assert.That(AttackTokenRules.IsApproaching(false, false, false), Is.False);
        }

        [Test]
        public void NormalEnemy_LeavesAGapBeforeTheNextAttacker()
        {
            pool.SetCapacity(1);
            pool.TryAcquire(1, 0f, 4f);
            pool.Release(1, 1f, AttackTokenRules.HandoffCooldownFor(isBoss: false));

            Assert.That(pool.TryAcquire(2, 1.1f, 4f), Is.False, "끝내자마자 다음 적이 휘두른다");
            Assert.That(pool.TryAcquire(2, 1f + AttackTokenPool.HandoffCooldown, 4f), Is.True);
        }

        [Test]
        public void Boss_IsNotBlockedByItsOwnHandoff()
        {
            pool.SetCapacity(1);
            pool.TryAcquire(1, 0f, 4f);
            pool.Release(1, 1f, AttackTokenRules.HandoffCooldownFor(isBoss: true));

            Assert.That(pool.TryAcquire(1, 1f, 4f), Is.True, "보스가 자기 쿨타임에 걸려 서 있는다");
        }

        // ── 임대 길이 ───────────────────────────────────

        /// <summary>돌진은 예고+발동+후딜로 평타보다 훨씬 길다. 같은 임대를 쓰면 중간에 잘린다.</summary>
        [Test]
        public void SpecialLease_OutlastsBasicLease()
        {
            Assert.That(AttackTokenPool.SpecialLease, Is.GreaterThan(AttackTokenPool.BasicLease));
        }
    }
}
