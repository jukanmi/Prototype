using UnityEngine;

namespace Prototype
{
    /// <summary>투사체 비행이 끝난 이유.</summary>
    public enum ProjectileEndReason
    {
        Hit,
        Expire,
        Wall,
    }

    /// <summary>
    /// 투사체 폭발 규칙(docs/Bomb_Explosion_Plan.md). 순수 함수라 테스트가 직접 부른다.
    ///
    /// <list type="bullet">
    /// <item>반경이 0 이하인 투사체(화살 · 마력탄)는 어떤 사유로 끝나도 절대 터지지 않는다.</item>
    /// <item>사거리 끝 · 벽 폭발은 <c>detonateOnExpire</c>가 켜졌을 때만, 곡사 도착은 <c>detonateOnArrival</c>로 터진다.</item>
    /// <item>직격 · 곡사 도착은 피해 배율 1, 사거리 끝 · 벽 폭발만 <c>expireDamageScale</c>을 쓴다.</item>
    /// </list>
    /// </summary>
    public static class BombRules
    {
        /// <summary>벽에 막혔을 때 벽 앞으로 물리는 거리(유닛). 벽 너머에서 터지지 않게 한다.</summary>
        public const float WallPullback = 0.15f;

        /// <summary>이 종료 사유에서 광역 폭발(<see cref="Projectile"/>)이 나가야 하는지.</summary>
        public static bool ShouldDetonate(ProjectileEndReason reason, float blastRadius,
                                          bool detonateOnArrival, bool detonateOnExpire)
        {
            if (blastRadius <= 0f) return false;

            switch (reason)
            {
                case ProjectileEndReason.Hit:
                    return true;
                case ProjectileEndReason.Expire:
                    return detonateOnArrival || detonateOnExpire;
                case ProjectileEndReason.Wall:
                    return detonateOnExpire;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 이번 폭발의 피해 배율. 직격 · 곡사 도착은 1, 사거리 끝 · 벽 폭발만 <paramref name="expireDamageScale"/>.
        /// 0 이하는 0(그림만, 판정 없음)으로 접는다.
        /// </summary>
        public static float DamageScaleFor(ProjectileEndReason reason, bool detonateOnArrival,
                                           float expireDamageScale)
        {
            if (reason == ProjectileEndReason.Hit) return 1f;
            if (reason == ProjectileEndReason.Expire && detonateOnArrival) return 1f;
            return expireDamageScale > 0f ? expireDamageScale : 0f;
        }

        /// <summary>
        /// 폭발 중심 연출을 그릴 높이. 곡사 도착(<paramref name="detonateOnArrival"/>)은 바닥 예고 원과
        /// 정확히 겹쳐야 하므로 0, 직선 투척은 날던 높이(<paramref name="flightY"/>).
        /// </summary>
        public static float BurstHeight(bool detonateOnArrival, float flightY)
            => detonateOnArrival ? 0f : flightY;

        /// <summary>
        /// 벽 적중 지점에서 <see cref="WallPullback"/>만큼 물린 폭발 중심.
        /// 이미 벽 코앞(<c>hitDistance &lt; WallPullback</c>)이어도 발사점 뒤로 물러나지 않는다.
        /// </summary>
        public static Vector3 WallDetonationPoint(Vector3 logical, Vector3 direction, float hitDistance)
        {
            float travel = Mathf.Max(0f, hitDistance - WallPullback);
            return logical + direction * travel;
        }
    }
}
