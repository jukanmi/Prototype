using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 폭탄 폭발 규칙 · 기본값 불변 검사(docs/Bomb_Explosion_Plan.md).
    /// </summary>
    public class BombExplosionTests
    {
        // ── BombRules.ShouldDetonate ──

        [Test]
        public void ShouldDetonate_HitWithBlastRadius_IsAlwaysTrue()
        {
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Hit, 1.0f, false, false), Is.True);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Hit, 1.0f, false, true), Is.True);
        }

        [Test]
        public void ShouldDetonate_ZeroRadius_NeverDetonates()
        {
            // 화살 · 마력탄처럼 반경이 0인 기존 투사체는 어떤 사유에서도 절대 터지지 않는다.
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Hit, 0f, true, true), Is.False);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Expire, 0f, true, true), Is.False);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Wall, 0f, true, true), Is.False);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Expire, -1f, true, true), Is.False);
        }

        [Test]
        public void ShouldDetonate_Expire_RequiresArrivalOrExpireOption()
        {
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Expire, 1.0f, false, false), Is.False);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Expire, 1.4f, true, false), Is.True);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Expire, 1.0f, false, true), Is.True);
        }

        [Test]
        public void ShouldDetonate_Wall_OnlyWhenDetonateOnExpireEnabled()
        {
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Wall, 1.0f, false, false), Is.False);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Wall, 1.4f, true, false), Is.False);
            Assert.That(BombRules.ShouldDetonate(ProjectileEndReason.Wall, 1.0f, false, true), Is.True);
        }

        // ── BombRules.DamageScaleFor ──

        [Test]
        public void DamageScaleFor_HitAndLobbedArrivalStayFull_ExpireAndWallUseScale()
        {
            Assert.That(BombRules.DamageScaleFor(ProjectileEndReason.Hit, false, 0.5f), Is.EqualTo(1f));
            Assert.That(BombRules.DamageScaleFor(ProjectileEndReason.Expire, detonateOnArrival: true, 0.5f),
                Is.EqualTo(1f), "곡사 폭탄 도착 폭발에 사거리 끝 배율이 적용되면 안 된다");
            Assert.That(BombRules.DamageScaleFor(ProjectileEndReason.Expire, detonateOnArrival: false, 0.5f),
                Is.EqualTo(0.5f));
            Assert.That(BombRules.DamageScaleFor(ProjectileEndReason.Wall, detonateOnArrival: false, 0.5f),
                Is.EqualTo(0.5f));
            Assert.That(BombRules.DamageScaleFor(ProjectileEndReason.Expire, detonateOnArrival: false, -0.2f),
                Is.EqualTo(0f));
        }

        // ── BombRules.BurstHeight & WallDetonationPoint ──

        [Test]
        public void BurstHeight_LobbedUsesGround_FlatUsesFlightHeight()
        {
            Assert.That(BombRules.BurstHeight(detonateOnArrival: true, flightY: 0.6f), Is.EqualTo(0f));
            Assert.That(BombRules.BurstHeight(detonateOnArrival: false, flightY: 0.6f), Is.EqualTo(0.6f));
        }

        [Test]
        public void WallDetonationPoint_PullsBackInFrontOfWall_WithoutGoingBehindOrigin()
        {
            Vector3 origin = new Vector3(1f, 0.6f, 2f);
            Vector3 dir = Vector3.right;

            Vector3 pulled = BombRules.WallDetonationPoint(origin, dir, hitDistance: 0.5f);
            Assert.That(pulled.x, Is.EqualTo(1f + 0.5f - BombRules.WallPullback).Within(1e-5f));
            Assert.That(pulled.y, Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(pulled.z, Is.EqualTo(2f).Within(1e-5f));

            // 이미 벽 코앞에서 쏜 경우 발사점 뒤로 물러나지 않는다.
            Vector3 clamped = BombRules.WallDetonationPoint(origin, dir, hitDistance: 0.05f);
            Assert.That(clamped, Is.EqualTo(origin));
        }

        // ── 기본값 고정 — 기존 적 · 스킬 투사체 동작 불변 ──

        [Test]
        public void BasicAttackProfile_NewExplosionOptionsDefaultOffAndFullScale()
        {
            var go = new GameObject("DefaultProfile");
            try
            {
                var profile = go.AddComponent<BasicAttackProfile>();
                Assert.That(profile.ProjectileBurst, Is.False);
                Assert.That(profile.ProjectileDetonateOnExpire, Is.False);
                Assert.That(profile.ProjectileExpireDamageScale, Is.EqualTo(1f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EnemyPattern_DefaultThrowBurstIsOff()
        {
            EnemyPattern p = default;
            Assert.That(p.throwBurst, Is.False);
        }
    }
}
